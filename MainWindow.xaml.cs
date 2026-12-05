using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FpsBoostPro.Core;
using Microsoft.Win32;
using Ellipse = System.Windows.Shapes.Ellipse;
using Polyline = System.Windows.Shapes.Polyline;

namespace FpsBoostPro;

public partial class MainWindow : Window
{
    HardwareInfo hw = new();
    readonly UndoLog log = UndoLog.Load();
    readonly List<Tweak> catalog = TweakCatalog.All().Where(t => t.Supported).ToList();   // tweaks that do not fit this Windows build are hidden
    readonly int hiddenTweaks = TweakCatalog.All().Count(t => !t.Supported);
    readonly ObservableCollection<TweakVM> tweaks = new();
    readonly ObservableCollection<GameVM> games = new();
    readonly ObservableCollection<StartupVM> startups = new();
    readonly ObservableCollection<MemVM> mems = new();
    bool lite, restoreDone;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    public MainWindow()
    {
        InitializeComponent();
        TweakList.ItemsSource = tweaks; GameList.ItemsSource = games; StartupList.ItemsSource = startups; MemList.ItemsSource = mems;
        int order = 0;
        foreach (var t in catalog) tweaks.Add(new TweakVM(t, order++));
        foreach (var g in Games.All) games.Add(new GameVM(g));
        var view = CollectionViewSource.GetDefaultView(tweaks);
        view.SortDescriptions.Add(new SortDescription("TierOrder", ListSortDirection.Ascending));
        view.SortDescriptions.Add(new SortDescription("Order", ListSortDirection.Ascending));
        view.GroupDescriptions.Add(new PropertyGroupDescription("TierHeader"));
        StateChanged += (_, _) => Root.Margin = WindowState == WindowState.Maximized ? new Thickness(8) : new Thickness(0);
        RefreshStatus();
        Loaded += async (_, _) =>
        {
            try { var h = new WindowInteropHelper(this).Handle; int round = 2; DwmSetWindowAttribute(h, 33, ref round, 4); } catch { }
            NavDash.IsChecked = true;
            await ScanAsync();
        };
    }

    // ---------- helpers ----------
    void UI(Action a) => Dispatcher.BeginInvoke(a);
    void Log(string s) => UI(() => { LogBox.AppendText(s + "\n"); LogBox.ScrollToEnd(); });
    void Busy(bool b) { Root.IsEnabled = !b; Mouse.OverrideCursor = b ? Cursors.Wait : null; }

    void Fade(UIElement e)
    {
        if (lite) { e.Opacity = 1; e.RenderTransform = Transform.Identity; return; }
        e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        var tt = new TranslateTransform(0, 10);
        e.RenderTransform = tt;
        tt.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    void RefreshStatus()
    {
        foreach (var v in tweaks) v.Status = log.Applied.Contains(v.T.Id) ? "Applied" : (v.T.OneShot && v.Status == "Done" ? "Done" : "");
        foreach (var g in games) g.Status = log.Applied.Contains("game:" + g.Name) ? "Boosted" : "";
        foreach (var s in startups) s.Status = log.Applied.Contains(s.I.Id) ? "Disabled by app" : (s.I.Enabled ? "" : "Already off");

        var rec = catalog.Where(t => t.DefaultOn && !t.OneShot).ToList();
        int done = rec.Count(t => log.Applied.Contains(t.Id));
        HeroBar.Value = rec.Count == 0 ? 0 : 100.0 * done / rec.Count;
        HeroTitle.Text = done >= rec.Count ? "All recommended boosts are on" : $"{done} of {rec.Count} recommended boosts applied";
        HeroSub.Text = "Software tweaks usually add 0 to 10% FPS and smoother frame times. Bigger jumps come from in-game settings, dual-channel RAM, an SSD and a current graphics driver.";
        HeroBtn.Visibility = done >= rec.Count ? Visibility.Collapsed : Visibility.Visible;
    }

    void Hero_Click(object s, RoutedEventArgs e) => Apply_Click(s, e);

    void ResetRec_Click(object s, RoutedEventArgs e)
    {
        foreach (var v in tweaks) v.Selected = v.T.DefaultOn && !log.Applied.Contains(v.T.Id);
    }

    void RevertId(string id)
    {
        try { catalog.FirstOrDefault(t => t.Id == id)?.Revert?.Invoke(log); }
        catch (Exception ex) { Log("Undo problem for " + id + ": " + ex.Message); }
        log.RestoreReg(id); log.ClearNotes(id); log.Applied.Remove(id); log.Save();
    }

    void EnsureRestorePoint()
    {
        if (restoreDone) return;
        restoreDone = true;
        Log("Creating a Windows restore point...");
        var r = Shell.PowerShell("$ErrorActionPreference='Stop'; Checkpoint-Computer -Description 'FPS Boost Pro' -RestorePointType MODIFY_SETTINGS");
        Log(r.code == 0 ? "Restore point created."
            : "Restore point skipped (System Protection may be off, or one was made in the last 24 hours). Every change is still backed up and can be undone.");
    }

    // ---------- window / nav ----------
    void Min_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Close_Click(object s, RoutedEventArgs e) => Close();

    void Nav_Checked(object s, RoutedEventArgs e)
    {
        var tag = (string)((RadioButton)s).Tag;
        foreach (var p in new[] { PageDash, PageBoost, PageMem, PageGames, PageStartup, PageNet })
            p.Visibility = p.Name == tag ? Visibility.Visible : Visibility.Collapsed;
        Fade((UIElement)FindName(tag));
        if (tag == "PageMem") _ = MemScanAsync();
    }

    // ---------- memory ----------
    async Task MemScanAsync()
    {
        var items = await Task.Run(MemoryTool.Scan);
        mems.Clear();
        foreach (var i in items) mems.Add(new MemVM(i));
        var u = MemoryTool.Usage();
        MemText.Text = $"RAM in use: {u.usedGb:0.0} of {u.totalGb:0.0} GB ({u.percent}%)";
        MemBar.Value = u.percent;
    }

    async void MemRefresh_Click(object s, RoutedEventArgs e) => await MemScanAsync();

    async void MemClose_Click(object s, RoutedEventArgs e)
    {
        var sel = mems.Where(m => m.Selected).Select(m => m.I).ToList();
        if (sel.Count == 0) { Log("Tick the apps to close first."); return; }
        if (MessageBox.Show("Save your work first. Open apps are asked to close and may ask about unsaved changes. Background processes are ended. This cannot be undone. Continue?",
                "Close apps", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        Busy(true);
        var r = await Task.Run(() => MemoryTool.Close(sel));
        Busy(false);
        Log($"Closed {r.closed} app(s) and freed about {r.freedMb} MB. {r.refused} would not close (they may have unsaved work).");
        await MemScanAsync();
    }

    // ---------- scan ----------
    async void Scan_Click(object s, RoutedEventArgs e) => await ScanAsync();

    async Task ScanAsync()
    {
        ScanBtn.IsEnabled = false;
        TierText.Text = "Scanning your hardware...";
        hw = await Task.Run(HardwareScanner.Scan);
        Advisor.Evaluate(hw);
        lite = hw.IsIntegrated || hw.RamGb < 6;   // weak PCs get the animation-free UI automatically

        CardList.ItemsSource = new List<InfoCard>
        {
            new("Processor", hw.Cpu, $"{hw.Cores} cores, {hw.Threads} threads"),
            new("Graphics", hw.Gpu, (hw.IsIntegrated ? "Integrated, shares system RAM" : hw.VramMb > 0 ? $"{hw.VramMb / 1024.0:0.#} GB video memory" : "Dedicated card") + (hw.HasHybridGpu ? ". Dual-GPU system" : "")),
            new("Memory", $"{hw.RamGb:0} GB", hw.RamSticks == 0 ? "" : $"{hw.RamSticks} stick(s)" + (hw.RamSpeed > 0 ? $" at {hw.RamSpeed} MHz" : "") + (hw.RamSticks == 1 ? ", single-channel" : "")),
            new("Storage", hw.Storage, hw.HasHdd && !hw.HasSsd ? "Hard drive only" : ""),
            new("Display", hw.Display, ""),
            new("Connection", hw.Net, hw.Net == "Wi-Fi" ? "A LAN cable is steadier for gaming" : ""),
            new("Windows", hw.Os, hw.IsLaptop ? "Laptop" : "Desktop"),
            new("Graphics driver", hw.GpuDriver == "" ? "Unknown" : hw.GpuDriver, hw.GpuDriverDate is DateTime d ? "Dated " + d.ToString("MMM yyyy") : ""),
        };
        FindingList.ItemsSource = hw.Findings.ToList();
        TierText.Text = $"{hw.TierName} tier PC. For you, {hw.Headline}";
        TierBadge.Text = $"{hw.TierName} tier PC";

        foreach (var v in tweaks) v.Selected = v.T.DefaultOn && !log.Applied.Contains(v.T.Id);

        var names = await Task.Run(Games.InstalledNames);
        foreach (var g in games)
        {
            g.Detected = Games.IsInstalled(g.G, names);
            g.Selected = g.Detected && !log.Applied.Contains("game:" + g.Name);
        }
        if (GameList.SelectedIndex < 0) GameList.SelectedIndex = 0;

        var items = await Task.Run(Startup.Scan);
        startups.Clear();
        foreach (var i in items) startups.Add(new StartupVM(i) { Selected = i.Bloat && i.Enabled && !log.Applied.Contains(i.Id) });

        RefreshStatus();
        ScanBtn.IsEnabled = true;
        Log($"Scan complete: {hw.TierName} tier on {hw.Os}. Open the Boost tab to apply."
            + (hiddenTweaks > 0 ? $" {hiddenTweaks} tweak(s) hidden because they do not apply to this Windows version." : ""));
    }

    // ---------- boost ----------
    async void Apply_Click(object s, RoutedEventArgs e)
    {
        var sel = tweaks.Where(v => v.Selected && !log.Applied.Contains(v.T.Id)).ToList();
        if (sel.Count == 0) { Log("Nothing new to apply. Tick some boosts first."); return; }
        var warns = sel.Where(v => v.T.Tier == Tier.Advanced)
            .Select(v => v.Name + ": " + (v.T.Warning ?? "Changes network settings and needs a restart.")).ToList();
        if (warns.Count > 0 &&
            MessageBox.Show("You ticked advanced options:\n\n" + string.Join("\n\n", warns) + "\n\nContinue?",
                "FPS Boost Pro", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        Busy(true);
        await Task.Run(() =>
        {
            EnsureRestorePoint();
            foreach (var v in sel)
            {
                try
                {
                    var msg = v.T.Apply(log);
                    if (!v.T.OneShot) log.MarkApplied(v.T.Id);
                    Log("Done: " + v.T.Name + ". " + msg);
                    UI(() => v.Status = v.T.OneShot ? "Done" : "Applied");
                }
                catch (Exception ex) { RevertId(v.T.Id); Log("Failed: " + v.T.Name + ". " + ex.Message); }
            }
            log.Save();
        });
        Busy(false);
        RefreshStatus();
        Log("Finished. Some changes (GPU scheduling, Memory Integrity) need a restart.");
    }

    async void UndoSelected_Click(object s, RoutedEventArgs e)
    {
        var sel = tweaks.Where(v => v.Selected && log.Applied.Contains(v.T.Id)).ToList();
        if (sel.Count == 0) { Log("Tick applied boosts to undo them."); return; }
        Busy(true);
        await Task.Run(() => { foreach (var v in sel) { RevertId(v.T.Id); Log("Undone: " + v.T.Name); } });
        RefreshStatus();
        Busy(false);
    }

    async void UndoAll_Click(object s, RoutedEventArgs e)
    {
        if (MessageBox.Show("Revert every change this app made?", "Undo all", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Busy(true);
        await Task.Run(() =>
        {
            foreach (var id in log.Applied.AsEnumerable().Reverse().ToList()) RevertId(id);
            log.Notes.Clear(); log.Save();
        });
        RefreshStatus();
        Busy(false);
        Log("All changes reverted. Restart if you used GPU scheduling.");
    }

    // ---------- games ----------
    void GameList_SelectionChanged(object s, SelectionChangedEventArgs e)
    {
        if (GameList.SelectedItem is not GameVM v) return;
        bool mid = hw.TierName == "Mid";
        TipTitle.Text = v.Name;
        TipSub.Text = mid ? "Suggested in-game settings for a mid-range PC" : "Suggested in-game settings for a low or mid-low PC";
        TipText.Text = mid ? v.G.Mid : v.G.Low;
        TipNote.Text = v.G.Note;
    }

    async void BoostGames_Click(object s, RoutedEventArgs e)
    {
        var sel = games.Where(g => g.Selected && !log.Applied.Contains("game:" + g.Name)).ToList();
        if (sel.Count == 0) { Log("Tick the games you play first."); return; }
        Busy(true);
        Log("Setting up game boosts. Finding game files can take a moment on dual-GPU PCs.");
        await Task.Run(() =>
        {
            EnsureRestorePoint();
            foreach (var g in sel)
            {
                try { Log("Done: " + Games.Apply(g.G, hw, log)); UI(() => g.Status = "Boosted"); }
                catch (Exception ex) { RevertId("game:" + g.Name); Log("Failed: " + g.Name + ". " + ex.Message); }
            }
        });
        Busy(false);
    }

    async void UnboostGames_Click(object s, RoutedEventArgs e)
    {
        var sel = games.Where(g => g.Selected && log.Applied.Contains("game:" + g.Name)).ToList();
        if (sel.Count == 0) { Log("Tick boosted games to remove their boost."); return; }
        Busy(true);
        await Task.Run(() => { foreach (var g in sel) { RevertId("game:" + g.Name); Log("Boost removed: " + g.Name); } });
        RefreshStatus();
        Busy(false);
    }

    // ---------- startup ----------
    async void DisableStartup_Click(object s, RoutedEventArgs e)
    {
        var sel = startups.Where(v => v.Selected && v.CanSelect && !log.Applied.Contains(v.I.Id)).ToList();
        if (sel.Count == 0) { Log("Tick startup apps to disable first."); return; }
        Busy(true);
        await Task.Run(() =>
        {
            EnsureRestorePoint();
            foreach (var v in sel)
            {
                try
                {
                    log.SetReg(v.I.Id, v.I.Approval, v.I.Name, new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                    log.MarkApplied(v.I.Id);
                    Log("Startup disabled: " + v.Name);
                }
                catch (Exception ex) { Log("Failed: " + v.Name + ". " + ex.Message); }
            }
        });
        RefreshStatus();
        Busy(false);
    }

    async void ReenableStartup_Click(object s, RoutedEventArgs e)
    {
        var ids = startups.Where(v => log.Applied.Contains(v.I.Id)).Select(v => v.I.Id).ToList();
        if (ids.Count == 0) { Log("No startup apps were disabled by this app."); return; }
        Busy(true);
        await Task.Run(() => { foreach (var id in ids) RevertId(id); Log("Startup apps re-enabled."); });
        RefreshStatus();
        Busy(false);
    }

    // ---------- network ----------
    void Router_Click(object s, RoutedEventArgs e)
    {
        var gw = NetUtil.Gateway(NetUtil.Active());
        if (gw != null) HostBox.Text = gw; else Log("Could not find your router address.");
    }

    async void Ping_Click(object s, RoutedEventArgs e)
    {
        var host = HostBox.Text.Trim();
        if (host == "") return;
        PingBtn.IsEnabled = false; Graph.Children.Clear(); PingStats.Text = "Testing " + host + "...";
        var rtts = new List<long>();
        using var ping = new Ping();
        for (int i = 0; i < 30; i++)
        {
            try { var r = await ping.SendPingAsync(host, 1000); rtts.Add(r.Status == IPStatus.Success ? r.RoundtripTime : -1); }
            catch { rtts.Add(-1); }
            DrawGraph(rtts);
            await Task.Delay(150);
        }
        var ok = rtts.Where(x => x >= 0).ToList();
        if (ok.Count == 0) { PingStats.Text = "No replies. Check the address and your connection."; PingBtn.IsEnabled = true; return; }
        double jitter = ok.Zip(ok.Skip(1), (a, b) => Math.Abs(b - a)).DefaultIfEmpty(0L).Average();
        double loss = 100.0 * (rtts.Count - ok.Count) / rtts.Count;
        string verdict = loss > 2 || jitter > 30 ? "Spiky. If this is your router, Wi-Fi is the cause: use the Wi-Fi tweak, move closer, or use a LAN cable."
            : jitter > 10 ? "Slightly uneven but playable." : "Smooth and stable.";
        PingStats.Text = $"Best {ok.Min()} ms, average {ok.Average():0} ms, worst {ok.Max()} ms. Jitter {jitter:0.#} ms. Lost {loss:0}%.\n{verdict}";
        PingBtn.IsEnabled = true;
    }

    void DrawGraph(List<long> r)
    {
        Graph.Children.Clear();
        double w = Graph.ActualWidth > 0 ? Graph.ActualWidth : 700, h = Graph.Height;
        double max = Math.Max(50L, r.Where(x => x >= 0).DefaultIfEmpty(0L).Max()) * 1.15;
        double step = w / 29.0;
        var pts = new PointCollection();
        for (int i = 0; i < r.Count; i++)
        {
            if (r[i] < 0)
            {
                var d = new Ellipse { Width = 8, Height = 8, Fill = (Brush)FindResource("Red") };
                Canvas.SetLeft(d, i * step - 4); Canvas.SetTop(d, 2); Graph.Children.Add(d);
                continue;
            }
            pts.Add(new Point(i * step, h - 6 - r[i] / max * (h - 16)));
        }
        Graph.Children.Add(new Polyline { Points = pts, Stroke = (Brush)FindResource("Green"), StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round });
    }
}
