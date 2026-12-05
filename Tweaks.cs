using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace FpsBoostPro.Core;

public enum Tier { Safe, Moderate, Advanced }

public class Tweak
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public Tier Tier { get; set; }
    public string Gain { get; set; }
    public bool OneShot { get; set; }     // action with nothing to undo (e.g. flush DNS)
    public bool DefaultOn { get; set; }
    public string Warning { get; set; }   // shown in a confirm box before applying
    public int MinBuild { get; set; }                  // Windows build this tweak needs (Win10 2004 = 19041, Win11 = 22000)
    public int MaxBuild { get; set; } = int.MaxValue;
    public bool Supported => Environment.OSVersion.Version.Build >= MinBuild && Environment.OSVersion.Version.Build <= MaxBuild;
    public Func<UndoLog, string> Apply { get; set; }
    public Action<UndoLog> Revert { get; set; }
}

public static class TweakCatalog
{
    const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    const string WifiSub = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1";
    const string WifiSet = "12bbebe6-58d6-4636-95bb-3217ef867c1a";
    const RegistryValueKind D = RegistryValueKind.DWord;
    const RegistryValueKind Str = RegistryValueKind.String;
    static readonly Regex GuidRx = new(@"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");

    static Tweak R(string id, string name, string desc, Tier tier, string gain, bool on,
                   params (string Key, string Name, object Val, RegistryValueKind Kind)[] items) => new()
    {
        Id = id, Name = name, Description = desc, Tier = tier, Gain = gain, DefaultOn = on,
        Apply = log => { foreach (var i in items) log.SetReg(id, i.Key, i.Name, i.Val, i.Kind); return "applied"; },
        Revert = log => log.RestoreReg(id)
    };

    static long CleanDir(string dir, TimeSpan minAge)
    {
        long freed = 0;
        try
        {
            var files = new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).ToList();
            foreach (var f in files)
                try { if (DateTime.UtcNow - f.LastWriteTimeUtc > minAge) { long s = f.Length; f.Delete(); freed += s; } } catch { }
        }
        catch { }
        return freed;
    }

    static Tweak Min(Tweak t, int build) { t.MinBuild = build; return t; }

    static bool HasBattery()
    {
        try { using var s = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_Battery"); return s.Get().Count > 0; }
        catch { return true; }   // unsure: treat as laptop, the safer choice
    }

    // Activates a power plan. Hidden plans (Ultimate, or High Performance on some PCs) are duplicated first.
    static bool TryPlan(UndoLog log, string baseGuid)
    {
        if (baseGuid == HighPerf && Shell.Run("powercfg", "/setactive " + baseGuid).code == 0) return true;
        var g = GuidRx.Match(Shell.Run("powercfg", "/duplicatescheme " + baseGuid).output).Value;
        if (g == "") return false;
        if (Shell.Run("powercfg", "/setactive " + g).code != 0) { Shell.Run("powercfg", "/delete " + g); return false; }
        log.SetNote("power_plan", "created", g);
        return true;
    }

    public static List<Tweak> All() => new()
    {
        new Tweak
        {
            Id = "power_plan", Name = "Max performance power plan", Tier = Tier.Safe, Gain = "Medium on laptops and older CPUs, small on new desktops", DefaultOn = true,
            Description = "Keeps the CPU at full speed instead of ramping up late. Desktops get Ultimate Performance, laptops get High Performance. Uses more power and runs warmer.",
            Apply = log =>
            {
                var cur = GuidRx.Match(Shell.Run("powercfg", "/getactivescheme").output).Value;
                log.SetNote("power_plan", "previous", cur);
                if (!HasBattery() && TryPlan(log, Ultimate)) return "Ultimate Performance is active";
                if (TryPlan(log, HighPerf)) return "High Performance is active";
                throw new Exception("This PC does not allow a high performance plan");
            },
            Revert = log =>
            {
                var prev = log.GetNote("power_plan", "previous");
                if (prev != "") Shell.Run("powercfg", "/setactive " + prev);
                var made = log.GetNote("power_plan", "created");
                if (made != "") Shell.Run("powercfg", "/delete " + made);
                log.ClearNotes("power_plan");
            }
        },
        R("game_mode", "Windows Game Mode on", "Tells Windows to favor your game over background work.", Tier.Safe, "Small", true,
            (@"HKCU\Software\Microsoft\GameBar", "AllowAutoGameMode", 1, D),
            (@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, D)),
        R("gamebar_off", "Turn off Xbox Game Bar recording", "Stops background capture, a common cause of random FPS drops.", Tier.Safe, "Small to medium (fewer drops)", true,
            (@"HKCU\System\GameConfigStore", "GameDVR_Enabled", 0, D),
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, D),
            (@"HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0, D)),
        new Tweak
        {
            Id = "wifi_power", Name = "Wi-Fi maximum performance", Tier = Tier.Safe, Gain = "Medium (ping spikes)", DefaultOn = true,
            Description = "Stops the Wi-Fi adapter from napping between packets, the main cause of Wi-Fi ping spikes. No effect on a LAN cable.",
            Apply = log =>
            {
                var sch = GuidRx.Match(Shell.Run("powercfg", "/getactivescheme").output).Value;
                var o = Shell.Run("powercfg", $"/query {sch} {WifiSub} {WifiSet}").output;
                var hx = Regex.Matches(o, "0x[0-9a-fA-F]{8}");
                if (sch == "" || hx.Count < 2) return "No Wi-Fi power setting on this PC (skipped)";
                log.SetNote("wifi_power", "scheme", sch);
                log.SetNote("wifi_power", "ac", Convert.ToInt32(hx[^2].Value, 16).ToString());
                log.SetNote("wifi_power", "dc", Convert.ToInt32(hx[^1].Value, 16).ToString());
                Shell.Run("powercfg", $"/setacvalueindex {sch} {WifiSub} {WifiSet} 0");
                Shell.Run("powercfg", $"/setdcvalueindex {sch} {WifiSub} {WifiSet} 0");
                Shell.Run("powercfg", "/setactive " + sch);
                return "Wi-Fi power saving set to maximum performance";
            },
            Revert = log =>
            {
                var sch = log.GetNote("wifi_power", "scheme");
                if (sch == "") return;
                Shell.Run("powercfg", $"/setacvalueindex {sch} {WifiSub} {WifiSet} {log.GetNote("wifi_power", "ac")}");
                Shell.Run("powercfg", $"/setdcvalueindex {sch} {WifiSub} {WifiSet} {log.GetNote("wifi_power", "dc")}");
                Shell.Run("powercfg", "/setactive SCHEME_CURRENT");
                log.ClearNotes("wifi_power");
            }
        },
        R("delivery_opt", "Stop Windows Update uploading to others", "Delivery Optimization can use your bandwidth in the background and cause lag.", Tier.Safe, "Small (ping)", true,
            (@"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, D)),
        R("anim_off", "Reduce Windows animations and transparency", "Frees a little GPU and RAM, mostly on integrated graphics.", Tier.Safe, "Small", true,
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0, D),
            (@"HKCU\Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", Str),
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0, D)),
        R("no_suggest", "Stop Windows reinstalling sponsored apps", "Turns off the sponsored app and suggestion features that keep adding bloat.", Tier.Safe, "Small", true,
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0, D),
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0, D),
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled", 0, D),
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "OemPreInstalledAppsEnabled", 0, D)),
        new Tweak
        {
            Id = "flush_dns", Name = "Flush DNS cache", Tier = Tier.Safe, Gain = "Small (ping)", OneShot = true, DefaultOn = true,
            Description = "Clears stale network lookups. Nothing to undo.",
            Apply = log => { Shell.Run("ipconfig", "/flushdns"); return "DNS cache flushed"; },
            Revert = log => { }
        },
        new Tweak
        {
            Id = "clean_temp", Name = "Clean old temp files", Tier = Tier.Safe, Gain = "Small", OneShot = true, DefaultOn = true,
            Description = "Deletes temp files older than 2 days. Files in use are skipped and nothing else is touched.",
            Apply = log =>
            {
                long n = CleanDir(Path.GetTempPath(), TimeSpan.FromDays(2))
                       + CleanDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), TimeSpan.FromDays(2));
                return $"Freed {n / 1048576} MB";
            },
            Revert = log => { }
        },
        R("bg_apps", "Stop Store apps running in the background", "Saves RAM and CPU. Some Store apps may stop sending notifications while closed.", Tier.Moderate, "Medium", true,
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1, D),
            (@"HKCU\Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0, D),
            (@"HKLM\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2, D)),   // documented policy, works on Win10 and Win11
        new Tweak
        {
            Id = "dns_cf", Name = "Faster DNS (Cloudflare 1.1.1.1)", Tier = Tier.Moderate, Gain = "Small (ping)", DefaultOn = true,
            Description = "Quicker lookups and often steadier connections. Undo returns DNS to automatic.",
            Apply = log =>
            {
                var n = NetUtil.Active();
                if (n == null) throw new Exception("No active network connection");
                int idx = NetUtil.Index(n);
                log.SetNote("dns_cf", "if", idx.ToString());
                var r = Shell.PowerShell($"Set-DnsClientServerAddress -InterfaceIndex {idx} -ServerAddresses ('1.1.1.1','1.0.0.1')");
                if (r.code != 0) throw new Exception(r.output);
                return "DNS set on " + n.Name;
            },
            Revert = log =>
            {
                var i = log.GetNote("dns_cf", "if");
                if (i != "") Shell.PowerShell($"Set-DnsClientServerAddress -InterfaceIndex {i} -ResetServerAddresses");
                log.ClearNotes("dns_cf");
            }
        },
        Min(R("hags", "Hardware-accelerated GPU scheduling", "Independent tests found no real FPS change on most PCs, and a small loss on some. Only try it on a recent GPU, restart, and compare.", Tier.Moderate, "Usually none", false,
            (@"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, D)), 19041),
        R("fso_off", "Turn off fullscreen optimizations (all games)", "Helps with stutter in some games and hurts in others. Test it.", Tier.Moderate, "Varies", false,
            (@"HKCU\System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2, D),
            (@"HKCU\System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1, D),
            (@"HKCU\System\GameConfigStore", "GameDVR_FSEBehavior", 2, D),
            (@"HKCU\System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", 1, D)),
        R("mouse_accel", "Turn off mouse acceleration", "Makes aim consistent, since the cursor moves the same distance every time. Improves feel, not FPS. Applies after you sign out and back in.", Tier.Safe, "Feel, not FPS", false,
            (@"HKCU\Control Panel\Mouse", "MouseSpeed", "0", Str),
            (@"HKCU\Control Panel\Mouse", "MouseThreshold1", "0", Str),
            (@"HKCU\Control Panel\Mouse", "MouseThreshold2", "0", Str)),
        R("mmcss_games", "Higher scheduler priority for games", "Raises the Windows multimedia scheduler priority for the Games task. Helps a little when other apps compete for the CPU. Effects are small and vary by PC.", Tier.Moderate, "Small", false,
            (@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority", 6, D),
            (@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Scheduling Category", "High", Str),
            (@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "SFIO Priority", "High", Str)),
        new Tweak
        {
            Id = "timer_res", Name = "Fix Windows 11 timer resolution (frame pacing)", Tier = Tier.Moderate, Gain = "Frame pacing only, no FPS", DefaultOn = false, MinBuild = 22000,
            Description = "Windows 11 can leave the system timer at about 15.6 ms even when a game asks for finer timing, which can cause uneven frame delivery. This restores the older behavior. Windows 11 desktops only. No published benchmarks yet, so test it. Restart needed.",
            Apply = log =>
            {
                if (HasBattery()) throw new Exception("Not applied on laptops (higher power use and battery drain)");
                log.SetReg("timer_res", @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1, D);
                return "Applied. Restart to take effect";
            },
            Revert = log => log.RestoreReg("timer_res")
        },
        new Tweak
        {
            Id = "hvci_off", Name = "Turn off Memory Integrity (core isolation)", Tier = Tier.Advanced, Gain = "Up to about 5%, none on many PCs", DefaultOn = false,
            Description = "Memory Integrity adds virtualization overhead. Tests measured up to about 5% FPS back, mostly on fast GPUs at 1080p, and 0% in many games. It is a real security feature. Restart needed.",
            Warning = "Memory Integrity protects Windows from some malware that runs inside the kernel. Turning it off gives up that protection. Only do this on a PC where you install software from trusted sources. Undo turns it back on.",
            Apply = log =>
            {
                log.SetReg("hvci_off", @"HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, D);
                return "Memory Integrity off after restart";
            },
            Revert = log => log.RestoreReg("hvci_off")
        },
        new Tweak
        {
            Id = "net_reset", Name = "Reset network stack", Tier = Tier.Advanced, Gain = "Only if your network is broken", OneShot = true, DefaultOn = false,
            Description = "Runs the Winsock and IP reset. Restart needed. It can remove custom VPN or proxy settings, so use it only for real network problems.",
            Apply = log => { Shell.Run("netsh", "winsock reset"); Shell.Run("netsh", "int ip reset"); return "Done. Restart your PC to finish"; },
            Revert = log => { }
        },
    };
}
