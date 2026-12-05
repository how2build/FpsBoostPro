using System.IO;
using System.Diagnostics;
using Microsoft.Win32;
namespace FpsBoostPro.Core;

public class GameProfile
{
    public string Name { get; set; }
    public string[] Exes { get; set; }
    public string[] Keywords { get; set; }
    public string Anticheat { get; set; } = "";
    public string Low { get; set; }
    public string Mid { get; set; }
    public string Note { get; set; } = "";
}

public static class Games
{
    static readonly string[] IfeoRoots =
    {
        @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\",
        @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\"
    };

    public static readonly List<GameProfile> All = new()
    {
        new GameProfile { Name = "Valorant", Exes = new[] { "VALORANT-Win64-Shipping.exe" }, Keywords = new[] { "VALORANT" }, Anticheat = "Riot Vanguard",
            Low = "Fullscreen. Material, Texture and Detail Quality: Low. Vignette, VSync, Bloom, Distortion, Cast Shadows: off. Anti-aliasing: None. Anisotropic: 1x. Multithreaded Rendering: on.",
            Mid = "Material and Texture: Medium. Detail Quality: Low or Medium. VSync off. Multithreaded Rendering on. Cap FPS just above your refresh rate.",
            Note = "Valorant leans on the CPU, so close Chrome and launchers first." },
        new GameProfile { Name = "Fortnite", Exes = new[] { "FortniteClient-Win64-Shipping.exe" }, Keywords = new[] { "Fortnite" }, Anticheat = "Easy Anti-Cheat",
            Low = "Rendering mode: Performance. 3D resolution 75 to 100%. Every quality setting Low. Shadows, Global Illumination and Reflections off. View distance Medium. VSync off.",
            Mid = "DirectX 11 or 12. Textures and Meshes Medium. Shadows off or Low. Effects Low. Anti-aliasing Low. Cap FPS to your refresh rate.",
            Note = "Performance mode gives the biggest gain but looks simpler." },
        new GameProfile { Name = "Minecraft", Exes = new[] { "javaw.exe", "Minecraft.Windows.exe" }, Keywords = new[] { "Minecraft", ".minecraft" },
            Low = "Render distance 6 to 8. Simulation distance 5. Graphics Fast. Smooth lighting off. Clouds off. Particles Minimal. Entity shadows off. Java Edition: install Sodium and Lithium (Fabric) and give Java 2 to 4 GB of RAM, not more.",
            Mid = "Render distance 10 to 12. Graphics Fast or Fancy. Sodium for a big FPS gain. Give Java about 4 GB. Max FPS unlimited, VSync off.",
            Note = "javaw.exe is shared by every Java app, so the priority change applies to them too." },
        new GameProfile { Name = "Roblox", Exes = new[] { "RobloxPlayerBeta.exe" }, Keywords = new[] { "Roblox" }, Anticheat = "Hyperion",
            Low = "Graphics Mode: Manual. Quality level 1 to 3. Turn shadows off where the experience allows it. Lower the in-game render distance. Pick experiences with simpler graphics.",
            Mid = "Graphics Mode: Manual with quality level 5 to 7, to avoid automatic quality dips.",
            Note = "This app does not edit Roblox files or fast flags, to keep your account safe." },
        new GameProfile { Name = "Counter-Strike 2", Exes = new[] { "cs2.exe" }, Keywords = new[] { "Counter-Strike" }, Anticheat = "VAC",
            Low = "Fullscreen. Shadow Quality Low. Model and Texture Detail Low. Shader Detail Low. Particle Low. Ambient Occlusion off. HDR: Performance. Anti-aliasing off or CMAA2. FSR if offered. VSync off. Launch option: -novid",
            Mid = "Medium models and textures. Shadows Medium. CMAA2 or MSAA 2x. VSync off." },
        new GameProfile { Name = "Apex Legends", Exes = new[] { "r5apex.exe", "r5apex_dx12.exe" }, Keywords = new[] { "Apex Legends" }, Anticheat = "Easy Anti-Cheat",
            Low = "Texture Streaming Budget matched to your VRAM. Texture Filtering Bilinear. Ambient Occlusion Disabled. Volumetric Lighting Disabled. Dynamic Spot Shadows off. Model Detail and Effects Low. Adaptive Resolution FPS Target 60.",
            Mid = "Medium model detail and effects. Ambient Occlusion Disabled. Adaptive Resolution FPS Target 60 to stop dips." },
        new GameProfile { Name = "League of Legends", Exes = new[] { "League of Legends.exe" }, Keywords = new[] { "League of Legends" }, Anticheat = "Riot Vanguard",
            Low = "Character Quality Very Low. Environment and Effects Low. Shadows off. Anti-aliasing off. Frame rate cap at your refresh rate. Wait for VSync off. Hide Eye Candy on.",
            Mid = "Environment and Effects Medium. Shadows Low. Cap at your refresh rate." },
        new GameProfile { Name = "GTA V", Exes = new[] { "GTA5.exe" }, Keywords = new[] { "Grand Theft Auto V" }, Anticheat = "BattlEye (online)",
            Low = "DirectX 11. Texture, Shader and Shadow Quality Normal. Reflections off or Normal. MSAA off (FXAA on). Grass Normal. Extended Distance Scaling 0. Resolution scale 1x or lower.",
            Mid = "Texture High if you have 4 GB of VRAM. Shadows Normal to High. MSAA off. Grass Normal." },
        new GameProfile { Name = "Genshin Impact", Exes = new[] { "GenshinImpact.exe" }, Keywords = new[] { "Genshin" }, Anticheat = "Built-in",
            Low = "Graphics Lowest. Render Resolution 0.8 to 1.0. Shadow Quality, Visual Effects and SFX Low. Motion Blur and Bloom off. Pick 30 or 45 FPS if you cannot hold 60, since steady beats spiky.",
            Mid = "Graphics Medium. FPS 60. Render Resolution 1.0." },
        new GameProfile { Name = "Rocket League", Exes = new[] { "RocketLeague.exe" }, Keywords = new[] { "Rocket League" }, Anticheat = "Easy Anti-Cheat",
            Low = "Render Quality: High Performance. Render, Texture, World and Particle Detail: Performance. Anti-aliasing off. Ambient Occlusion, Depth of Field, Bloom, Light Shafts, Lens Flares, Dynamic Shadows and Motion Blur off. Cap FPS at your refresh rate.",
            Mid = "Quality presets on Quality. Anti-aliasing FXAA. Ambient Occlusion off. Cap FPS." },
        new GameProfile { Name = "Overwatch 2", Exes = new[] { "Overwatch.exe" }, Keywords = new[] { "Overwatch" }, Anticheat = "Blizzard anti-cheat",
            Low = "Render Scale 75%. Texture, Shadow, Model and Effects Low. Local Fog and Dynamic Reflections off. Ambient Occlusion off. Reduce Buffering on. Limit FPS to your refresh rate.",
            Mid = "Render Scale 100%. Medium textures. Reduce Buffering on." },
        new GameProfile { Name = "Dota 2", Exes = new[] { "dota2.exe" }, Keywords = new[] { "Dota 2" }, Anticheat = "VAC",
            Low = "Game Screen Render Quality 70 to 80%. Texture, Effect and Shadow Low. Water Quality Low. Ambient Occlusion off. Anti-aliasing off. Cap FPS at your refresh rate.",
            Mid = "Render Quality 100%. Medium textures and effects." },
        new GameProfile { Name = "PUBG", Exes = new[] { "TslGame.exe" }, Keywords = new[] { "PUBG" }, Anticheat = "BattlEye",
            Low = "Overall Very Low. Anti-aliasing Low. Post-processing, Shadows, Effects and Foliage Very Low. Texture Low. View Distance Low. Motion Blur and VSync off. Render Scale 100%.",
            Mid = "Medium textures. Shadows, Foliage Low. View Distance Medium." },
        new GameProfile { Name = "Call of Duty: Warzone", Exes = new[] { "cod.exe" }, Keywords = new[] { "Call of Duty" }, Anticheat = "RICOCHET",
            Low = "Texture Resolution, Shadow Map Resolution and Particle Quality Low. Ambient Occlusion off. Streaming Quality Low. VRAM Usage Target 70%. FSR or DLSS on if offered. Resolution scale 75 to 85%. Cap FPS at 60.",
            Mid = "Medium textures. Shadows Low. Ambient Occlusion off. FSR Quality.",
            Note = "Warzone is very heavy. Low-end PCs may not hold a steady FPS, and that is a hardware limit." },
    };

    public static List<string> InstalledNames()
    {
        var l = new List<string>();
        foreach (var (root, path) in new[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall")
        })
        {
            try
            {
                using var k = root.OpenSubKey(path);
                if (k == null) continue;
                foreach (var s in k.GetSubKeyNames())
                {
                    using var sk = k.OpenSubKey(s);
                    if (sk?.GetValue("DisplayName") is string n && n != "") l.Add(n);
                }
            }
            catch { }
        }
        try
        {
            var epic = @"C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat";
            if (File.Exists(epic)) l.Add(File.ReadAllText(epic));
            if (Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft"))) l.Add(".minecraft");
            if (Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox"))) l.Add("Roblox");
        }
        catch { }
        return l;
    }

    public static bool IsInstalled(GameProfile g, List<string> names) =>
        g.Keywords.Any(k => names.Any(n => n.Contains(k, StringComparison.OrdinalIgnoreCase)));

    static string FindExe(string exe)
    {
        try
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                try { var f = p.MainModule?.FileName; if (f != null) return f; } catch { }
        }
        catch { }
        var roots = new List<string>();
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            foreach (var sub in new[] { "Program Files", "Program Files (x86)", "Riot Games", "Epic Games", "SteamLibrary", "Steam", "Games", "XboxGames" })
            {
                var r = Path.Combine(d.Name, sub);
                if (Directory.Exists(r)) roots.Add(r);
            }
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox"));
        var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6, MatchCasing = MatchCasing.CaseInsensitive };
        foreach (var r in roots)
        {
            if (!Directory.Exists(r)) continue;
            try { var f = Directory.EnumerateFiles(r, exe, opt).FirstOrDefault(); if (f != null) return f; } catch { }
        }
        return null;
    }

    /// Uses only built-in Windows settings: no game files, no game memory, no injected code.
    public static string Apply(GameProfile g, HardwareInfo hw, UndoLog log)
    {
        string id = "game:" + g.Name;
        int prio = hw.Cores <= 4 ? 6 : 3;     // 6 = Above Normal (safer on weak CPUs), 3 = High
        foreach (var exe in g.Exes)
            foreach (var root in IfeoRoots)
                log.SetReg(id, root + exe + @"\PerfOptions", "CpuPriorityClass", prio, RegistryValueKind.DWord);
        string extra = "";
        if (hw.HasHybridGpu)
            foreach (var exe in g.Exes)
            {
                var path = FindExe(exe);
                if (path == null) continue;
                log.SetReg(id, @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences", path, "GpuPreference=2;", RegistryValueKind.String);
                extra = " and dedicated GPU";
            }
        log.MarkApplied(id);
        return $"{g.Name}: CPU priority{extra} set";
    }
}
