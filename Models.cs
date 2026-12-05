using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using FpsBoostPro.Core;
namespace FpsBoostPro;

public record InfoCard(string Title, string Value, string Note);

public class Obs : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged;
    protected void On([CallerMemberName] string n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

static class Pal
{
    static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    public static readonly Brush Green = B(0x4F, 0xD1, 0xA1), Amber = B(0xFF, 0xB4, 0x54), Red = B(0xFF, 0x6B, 0x7A);
}

public class TweakVM : Obs
{
    public Tweak T { get; }
    bool sel; string st = "";
    public TweakVM(Tweak t, int order = 0) { T = t; Order = order; }
    public int Order { get; }
    public int TierOrder => (int)T.Tier;
    public string TierHeader => T.Tier == Tier.Safe ? "SAFE  ·  no real downside"
        : T.Tier == Tier.Moderate ? "TEST IT  ·  helps some PCs, check your games"
        : "ADVANCED  ·  experts only, read the warning";
    public bool Selected { get => sel; set { sel = value; On(); } }
    public string Status { get => st; set { st = value; On(); } }
    public string Name => T.Name;
    public string Description => T.Description;
    public string Gain => "Gain: " + T.Gain;
    public string TierText => T.Tier == Tier.Safe ? "Safe" : T.Tier == Tier.Moderate ? "Test it" : "Advanced";
    public Brush TierBrush => T.Tier == Tier.Safe ? Pal.Green : T.Tier == Tier.Moderate ? Pal.Amber : Pal.Red;
}

public class GameVM : Obs
{
    public GameProfile G { get; }
    bool sel, det; string st = "";
    public GameVM(GameProfile g) { G = g; }
    public string Name => G.Name;
    public bool Selected { get => sel; set { sel = value; On(); } }
    public bool Detected { get => det; set { det = value; On(); On(nameof(Sub)); } }
    public string Status { get => st; set { st = value; On(); } }
    public string Sub => (Detected ? "Found on this PC. " : "") + (G.Anticheat == "" ? "No anti-cheat." : "Anti-cheat: " + G.Anticheat + ".");
}

public class MemVM : Obs
{
    public MemItem I { get; }
    bool sel;
    public MemVM(MemItem i) { I = i; }
    public bool Selected { get => sel; set { sel = value; On(); } }
    public string Name => I.Name + (I.Count > 1 ? $"  ({I.Count} processes)" : "");
    public string Size => $"{I.Mb:#,0} MB";
    public string Kind => I.HasWindow ? "Open app" : "Background";
    public Brush KindBrush => I.HasWindow ? Pal.Amber : Pal.Green;
}

public class StartupVM : Obs
{
    public StartupItem I { get; }
    bool sel; string st = "";
    public StartupVM(StartupItem i) { I = i; }
    public string Name => I.Name;
    public string Command => I.Command;
    public bool CanSelect => !I.Keep && I.Enabled;
    public bool Selected { get => sel; set { sel = value; On(); } }
    public string Status { get => st; set { st = value; On(); } }
    public string Label => I.Keep ? "Keep" : "Can disable";
    public Brush LabelBrush => I.Keep ? Pal.Green : Pal.Amber;
}
