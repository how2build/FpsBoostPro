using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace FpsBoostPro.Core;

public class StartupItem
{
    public string Id, Name, Command, RunKey, Approval;
    public bool Enabled, Keep, Bloat;
}

/// Disables startup apps the same way Task Manager does (StartupApproved), so it is fully reversible.
/// Nothing is deleted. Apps matching the keep-list (school tools, drivers, security) are locked.
public static class Startup
{
    static readonly (string Run, string Approval)[] Locs =
    {
        (@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
        (@"HKLM\Software\Microsoft\Windows\CurrentVersion\Run", @"HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
        (@"HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", @"HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32"),
    };

    static readonly Regex KeepRx = new("canva|google|chrome|zoom|teams|office|onedrive|security|defender|realtek|nvidia|amd|radeon|intel|synaptics|touchpad|audio|bluetooth|wacom|logitech", RegexOptions.IgnoreCase);
    static readonly Regex BloatRx = new("spotify|skype|adobe|cortana|dropbox|steam|epic|discord|java|jusched|opera|yandex|ccleaner|edge", RegexOptions.IgnoreCase);

    public static List<StartupItem> Scan()
    {
        var list = new List<StartupItem>();
        foreach (var (run, appr) in Locs)
            foreach (var n in Reg.Names(run))
            {
                if (n == "") continue;
                var cmd = Reg.Get(run, n)?.val as string ?? "";
                var ap = Reg.Get(appr, n)?.val as byte[];
                bool on = ap == null || ap.Length == 0 || ap[0] % 2 == 0;
                bool keep = KeepRx.IsMatch(n + " " + cmd);
                list.Add(new StartupItem
                {
                    Id = $"startup:{run}|{n}", Name = n, Command = cmd, RunKey = run, Approval = appr,
                    Enabled = on, Keep = keep, Bloat = !keep && BloatRx.IsMatch(n + " " + cmd)
                });
            }
        return list.OrderBy(x => x.Name).ToList();
    }
}
