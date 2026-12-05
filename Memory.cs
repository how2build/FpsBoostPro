using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
namespace FpsBoostPro.Core;

public class MemItem
{
    public string Name = "";
    public int Count;
    public long Mb;
    public bool HasWindow;
    public List<int> Pids = new();
}

/// Lists the apps using the most RAM and closes the ones the user ticks.
/// Windows, drivers, security, anti-cheat, game launchers and the games themselves are never listed.
public static class MemoryTool
{
    static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        // Windows shell and core
        "explorer","dwm","csrss","winlogon","wininit","services","lsass","svchost","system","idle","registry","smss",
        "taskmgr","ctfmon","sihost","fontdrvhost","searchhost","searchindexer","startmenuexperiencehost",
        "shellexperiencehost","textinputhost","runtimebroker","audiodg","conhost","dllhost","wmiprvse","spoolsv",
        "lockapp","applicationframehost","systemsettings","widgets","memcompression","userinit",
        // Security
        "securityhealthsystray","securityhealthservice","msmpeng","nissrv","mpdefendercoreservice",
        // Anti-cheat
        "vgc","vgtray","easyanticheat","easyanticheat_eos","beservice","battleye","faceit",
        // GPU drivers and overlays
        "nvcontainer","nvdisplay.container","nvidia share","nvidia overlay","nvsphelper64","rtss","msiafterburner",
        "radeonsoftware","amdrssrcext","cncmd","atieclxx","atiesrxx",
        // Game launchers (closing them before a game launches would break it)
        "steam","steamservice","steamwebhelper","epicgameslauncher","epicwebhelper","riotclientservices","riotclientux",
        "riotclientuxrender","battle.net","agent","eadesktop","origin","upc","ubisoftconnect","galaxyclient",
        "minecraftlauncher","roblox","robloxplayerlauncher",
        // This app
        "fpsboostpro"
    };

    public static List<MemItem> Scan()
    {
        var games = Games.All.SelectMany(g => g.Exes)
            .Select(e => Path.GetFileNameWithoutExtension(e)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int session = Process.GetCurrentProcess().SessionId;
        int self = Environment.ProcessId;
        var map = new Dictionary<string, MemItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                using (p)
                {
                    if (p.Id == self || p.SessionId != session) continue;
                    var name = p.ProcessName;
                    if (Protected.Contains(name) || games.Contains(name)) continue;
                    if (!map.TryGetValue(name, out var it)) map[name] = it = new MemItem { Name = name };
                    it.Count++;
                    it.Pids.Add(p.Id);
                    it.Mb += p.WorkingSet64 / 1048576;
                    if (p.MainWindowHandle != IntPtr.Zero) it.HasWindow = true;
                }
            }
            catch { }
        }
        return map.Values.Where(i => i.Mb >= 40).OrderByDescending(i => i.Mb).Take(40).ToList();
    }

    /// Asks apps with windows to close politely (they can refuse to save your work).
    /// Windowless background processes are ended.
    public static (int closed, int refused, long freedMb) Close(IEnumerable<MemItem> items)
    {
        var list = items.ToList();
        var procs = new Dictionary<MemItem, List<Process>>();
        foreach (var it in list)
        {
            var ps = new List<Process>();
            foreach (var id in it.Pids) { try { ps.Add(Process.GetProcessById(id)); } catch { } }
            procs[it] = ps;
            foreach (var p in ps) { try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { } }
        }

        Thread.Sleep(3000);   // give apps time to close on their own

        int closed = 0, refused = 0;
        long freed = 0;
        foreach (var it in list)
        {
            foreach (var p in procs[it])
            {
                try { if (!p.HasExited && !it.HasWindow) p.Kill(); } catch { }
            }
            Thread.Sleep(150);
            long left = 0;
            bool windowStillOpen = false;
            foreach (var p in procs[it])
            {
                try
                {
                    p.Refresh();
                    if (p.HasExited) continue;
                    left += p.WorkingSet64 / 1048576;
                    if (p.MainWindowHandle != IntPtr.Zero) windowStillOpen = true;
                }
                catch { }
            }
            freed += Math.Max(0, it.Mb - left);
            if (windowStillOpen) refused++; else closed++;
            foreach (var p in procs[it]) p.Dispose();
        }
        return (closed, refused, freed);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GlobalMemoryStatusEx(ref MemStatus s);

    public static (double usedGb, double totalGb, int percent) Usage()
    {
        var m = new MemStatus { dwLength = (uint)Marshal.SizeOf<MemStatus>() };
        if (!GlobalMemoryStatusEx(ref m)) return (0, 0, 0);
        double total = m.ullTotalPhys / 1073741824.0, avail = m.ullAvailPhys / 1073741824.0;
        return (total - avail, total, (int)m.dwMemoryLoad);
    }
}
