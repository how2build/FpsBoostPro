using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace FpsBoostPro.Core;

public class HardwareInfo
{
    public string Cpu = "Unknown", Gpu = "Unknown", GpuDriver = "", Storage = "Unknown", Display = "Unknown",
                  Net = "Unknown", Os = "", TierName = "Low", Headline = "";
    public int Cores, Threads, RamSticks, RamSpeed, RamRated, Score, Build;
    public string RamType = "";
    public double RamGb;
    public long VramMb;
    public DateTime? GpuDriverDate;
    public bool IsIntegrated, HasHybridGpu, HasSsd, HasHdd, IsLaptop;
    public List<string> Findings = new();
}

public static class NetUtil
{
    public static NetworkInterface Active()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                    && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel
                    && !Regex.IsMatch(n.Description, "Virtual|VMware|Hyper-V|VirtualBox|Bluetooth", RegexOptions.IgnoreCase)
                    && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
                .OrderByDescending(n => n.Speed).FirstOrDefault();
        }
        catch { return null; }
    }

    public static int Index(NetworkInterface n)
    {
        try { return n.GetIPProperties().GetIPv4Properties().Index; } catch { return -1; }
    }

    public static string Gateway(NetworkInterface n) =>
        n?.GetIPProperties().GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
}

public static class HardwareScanner
{
    static List<ManagementObject> Q(string query, string scope = @"root\cimv2")
    {
        var l = new List<ManagementObject>();
        try { using var s = new ManagementObjectSearcher(scope, query); foreach (ManagementObject m in s.Get()) l.Add(m); }
        catch { }
        return l;
    }

    static string S(ManagementBaseObject m, string p) { try { return (m[p]?.ToString() ?? "").Trim(); } catch { return ""; } }
    static int I(ManagementBaseObject m, string p) { try { return Convert.ToInt32(m[p] ?? 0); } catch { return 0; } }
    static long L(ManagementBaseObject m, string p) { try { return Convert.ToInt64(m[p] ?? 0); } catch { return 0; } }

    static bool IsIgpu(string n) =>
        !Regex.IsMatch(n, "GeForce|GTX|RTX|Quadro|Radeon RX|Radeon Pro|Arc ", RegexOptions.IgnoreCase)
        && Regex.IsMatch(n, "Intel|UHD|Iris|Vega|Radeon.*Graphics|Radeon\\(TM\\)|Basic Render|Mobile Graphics", RegexOptions.IgnoreCase);

    static long VramMb(string gpuName, long adapterRam)
    {
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            foreach (var sub in cls.GetSubKeyNames())
            {
                if (!sub.All(char.IsDigit)) continue;
                using var k = cls.OpenSubKey(sub);
                if ((k?.GetValue("DriverDesc") as string) != gpuName) continue;
                var v = k.GetValue("HardwareInformation.qwMemorySize");
                if (v is long l && l > 0) return l / 1048576;
                if (v is byte[] b && b.Length >= 8) { var n = BitConverter.ToInt64(b, 0); if (n > 0) return n / 1048576; }
            }
        }
        catch { }
        return adapterRam / 1048576;
    }

    public static HardwareInfo Scan()
    {
        var h = new HardwareInfo();

        var cpu = Q("SELECT Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor").FirstOrDefault();
        if (cpu != null)
        {
            h.Cpu = Regex.Replace(S(cpu, "Name"), @"\s+", " ");
            h.Cores = I(cpu, "NumberOfCores");
            h.Threads = I(cpu, "NumberOfLogicalProcessors");
        }

        var gpus = Q("SELECT Name,AdapterRAM,DriverVersion,DriverDate,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate FROM Win32_VideoController")
            .Where(g => !Regex.IsMatch(S(g, "Name"), "Virtual|Parsec|Remote|Mirage|DisplayLink|Citrix|Meta ")).ToList();
        var dedicated = gpus.Where(g => !IsIgpu(S(g, "Name"))).ToList();
        var primary = dedicated.FirstOrDefault() ?? gpus.FirstOrDefault();
        h.HasHybridGpu = dedicated.Count > 0 && gpus.Count > dedicated.Count;
        if (primary != null)
        {
            h.Gpu = S(primary, "Name");
            h.IsIntegrated = IsIgpu(h.Gpu);
            h.GpuDriver = S(primary, "DriverVersion");
            var ds = S(primary, "DriverDate");
            if (ds.Length >= 8 && DateTime.TryParseExact(ds[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dd))
                h.GpuDriverDate = dd;
            h.VramMb = VramMb(h.Gpu, L(primary, "AdapterRAM"));
        }
        var disp = gpus.FirstOrDefault(g => I(g, "CurrentHorizontalResolution") > 0);
        if (disp != null)
            h.Display = $"{I(disp, "CurrentHorizontalResolution")}x{I(disp, "CurrentVerticalResolution")} at {I(disp, "CurrentRefreshRate")} Hz";

        var mem = Q("SELECT Capacity,Speed,ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory");
        long total = mem.Sum(m => L(m, "Capacity"));
        if (total == 0) total = Q("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem").Select(m => L(m, "TotalPhysicalMemory")).FirstOrDefault();
        h.RamGb = Math.Round(total / 1073741824.0);
        h.RamSticks = mem.Count;
        if (mem.Count > 0)
        {
            h.RamSpeed = mem.Max(m => I(m, "ConfiguredClockSpeed") > 0 ? I(m, "ConfiguredClockSpeed") : I(m, "Speed"));
            h.RamRated = mem.Max(m => I(m, "Speed"));
            h.RamType = I(mem[0], "SMBIOSMemoryType") switch { 26 => "DDR4", 34 => "DDR5", 24 => "DDR3", _ => "" };
        }

        var disks = Q("SELECT MediaType FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage");
        h.HasSsd = disks.Any(d => I(d, "MediaType") == 4);
        h.HasHdd = disks.Any(d => I(d, "MediaType") == 3);
        h.Storage = h.HasSsd && h.HasHdd ? "SSD + HDD" : h.HasSsd ? "SSD" : h.HasHdd ? "HDD" : "Unknown";

        h.IsLaptop = Q("SELECT Name FROM Win32_Battery").Count > 0;

        var nic = NetUtil.Active();
        h.Net = nic == null ? "Offline" : nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet";

        int build = Environment.OSVersion.Version.Build;
        h.Build = build;
        h.Os = $"Windows {(build >= 22000 ? "11" : "10")} (build {build})";
        return h;
    }
}

public static class Advisor
{
    public static void Evaluate(HardwareInfo h)
    {
        int gpu = h.IsIntegrated ? 0 : h.VramMb >= 6000 ? 3 : h.VramMb >= 3000 ? 2 : 1;
        int ram = h.RamGb >= 16 ? 2 : h.RamGb >= 8 ? 1 : 0;
        int cpu = h.Cores >= 6 ? 2 : h.Cores >= 4 ? 1 : 0;
        h.Score = gpu * 2 + ram + cpu - (h.HasHdd && !h.HasSsd ? 1 : 0);
        h.TierName = h.Score <= 3 ? "Low" : h.Score <= 6 ? "Mid-Low" : "Mid";
        h.Headline = h.TierName switch
        {
            "Low" => "the biggest gains come from the Safe tweaks, Startup cleanup and the game profiles.",
            "Mid-Low" => "good gains are available from the Safe tweaks and per-game settings.",
            _ => "your PC is in decent shape, so smaller tweaks and stability fixes help most."
        };

        var f = h.Findings; f.Clear();
        if (h.IsIntegrated) f.Add("Integrated graphics are your main limit. Software tweaks mostly improve stability and frame pacing here. The biggest FPS gains come from lower in-game settings or a lower render resolution.");
        if (h.IsIntegrated && h.RamSticks == 1) f.Add("You have one RAM stick, so memory likely runs single-channel. In Tom's Hardware tests a Ryzen APU was up to 46% slower in one game with single-channel RAM. Adding a second matching stick (if you have a free slot) is usually the best-value upgrade.");
        if (!h.IsIntegrated && h.RamSticks == 1) f.Add("You have one RAM stick, so memory likely runs single-channel. PC Gamer's tests on a Ryzen 5 5600X lost about 3 to 16% average FPS and up to about 26% in 1% lows, with more microstutter. A second matching stick helps most on CPUs with small caches. Ignore this if your RAM is soldered.");
        if (h.RamRated > 0 && h.RamSpeed > 0 && h.RamRated >= h.RamSpeed + 200)
            f.Add($"Your RAM is rated for {h.RamRated} MHz but runs at {h.RamSpeed} MHz. Turning on XMP, EXPO or DOCP in the BIOS may unlock it. RAM speed gave about 15 to 37% in Tom's Hardware tests on integrated graphics, and less on a dedicated GPU. Windows reports this loosely, so skip it if you already enabled it.");
        if (h.Build > 0 && h.Build < 22000)
            f.Add("You are on Windows 10, which stopped getting free security updates in October 2025. A Hardware Unboxed test reported Windows 11 about 5% faster in games since version 24H2, mostly on AMD CPUs, and that is a secondhand report. Some tweaks here are Windows 11 only and are hidden on your PC.");
        if (h.IsIntegrated || h.TierName == "Low")
            f.Add("Turn on the game's own upscaler (FSR, XeSS or DLSS) at Quality or Balanced. It usually adds more FPS than any Windows tweak. Lossless Scaling is a paid third-party option for games without one, but it has no independent benchmarks yet and adds latency.");
        if (h.RamGb > 0 && h.RamGb < 8) f.Add($"Only {h.RamGb:0} GB of RAM. Close browsers and launchers before gaming and use the Startup tab.");
        if (h.HasHdd && !h.HasSsd) f.Add("Games on a hard drive cause stutter and long loading. An SSD fixes this better than any software tweak.");
        if (h.HasHybridGpu) f.Add("This PC has two GPUs. The Games tab sets your games to use the dedicated one.");
        if (h.Net == "Wi-Fi") f.Add("You are on Wi-Fi. The Wi-Fi performance tweak helps with ping spikes, but a LAN cable is the real fix.");
        if (h.IsLaptop) f.Add("Laptop detected. Keep it plugged in while gaming and keep the vents clear, because overheating causes FPS drops that software cannot fix.");
        if (h.GpuDriverDate is DateTime d && (DateTime.Now - d).TotalDays > 540)
            f.Add($"Your graphics driver is from {d:MMM yyyy}. Updating it from the GPU maker's website can fix stutter and crashes.");
        var hv = Reg.Get(@"HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled");
        if (hv != null && Convert.ToInt32(hv.Value.val) == 1)
            f.Add("Memory Integrity (core isolation) is on. Tests show it costs up to about 5% FPS, mostly on fast GPUs at 1080p, because of virtualization overhead. It is a real security feature, so only turn it off in Boost > Advanced if you accept that trade.");
        if (h.RamGb > 0 && h.RamGb <= 8) f.Add("The Memory tab shows which apps are using your RAM. Closing a browser or launcher before a game frees hundreds of MB and helps most on 8 GB or less.");
        if (f.Count == 0) f.Add("No obvious bottlenecks found.");
    }
}
