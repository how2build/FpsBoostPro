using Microsoft.Win32;
namespace FpsBoostPro.Core;

public static class Reg
{
    static RegistryKey Root(string h) => h switch
    {
        "HKCU" => Registry.CurrentUser,
        "HKLM" => Registry.LocalMachine,
        _ => throw new ArgumentException("Unsupported hive " + h)
    };

    static (string hive, string sub) Split(string full)
    {
        int i = full.IndexOf('\\');
        return (full[..i], full[(i + 1)..]);
    }

    public static (object val, RegistryValueKind kind)? Get(string full, string name)
    {
        try
        {
            var (h, s) = Split(full);
            using var k = Root(h).OpenSubKey(s);
            var v = k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (v == null) return null;
            return (v, k.GetValueKind(name));
        }
        catch { return null; }
    }

    public static string[] Names(string full)
    {
        try
        {
            var (h, s) = Split(full);
            using var k = Root(h).OpenSubKey(s);
            return k?.GetValueNames() ?? Array.Empty<string>();
        }
        catch { return Array.Empty<string>(); }
    }

    public static void Set(string full, string name, object value, RegistryValueKind kind)
    {
        var (h, s) = Split(full);
        using var k = Root(h).CreateSubKey(s);
        k.SetValue(name, value, kind);
    }

    public static void Delete(string full, string name)
    {
        var (h, s) = Split(full);
        using var k = Root(h).OpenSubKey(s, true);
        k?.DeleteValue(name, false);
    }

    // Removes an empty PerfOptions key (and its empty parent) that this app created.
    public static void PrunePerf(string full)
    {
        try
        {
            var (h, s) = Split(full);
            bool empty;
            using (var k = Root(h).OpenSubKey(s)) empty = k != null && k.ValueCount == 0 && k.SubKeyCount == 0;
            if (!empty) return;
            Root(h).DeleteSubKey(s, false);
            var parent = s[..s.LastIndexOf('\\')];
            bool pEmpty;
            using (var p = Root(h).OpenSubKey(parent)) pEmpty = p != null && p.ValueCount == 0 && p.SubKeyCount == 0;
            if (pEmpty) Root(h).DeleteSubKey(parent, false);
        }
        catch { }
    }
}
