using System.IO;
using System.Globalization;
using System.Text.Json;
using Microsoft.Win32;
namespace FpsBoostPro.Core;

public class RegBackup
{
    public string Id { get; set; } = "";
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Existed { get; set; }
    public string Kind { get; set; } = "";
    public string Value { get; set; } = "";
}

public class NoteBackup
{
    public string Id { get; set; } = "";
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

/// Every change the app makes is backed up here first (saved to disk BEFORE the change),
/// so "Undo" can put the exact original values back, even after a restart.
public class UndoLog
{
    public List<RegBackup> Regs { get; set; } = new();
    public List<NoteBackup> Notes { get; set; } = new();
    public List<string> Applied { get; set; } = new();

    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FpsBoostPro", "undo.json");

    public static UndoLog Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<UndoLog>(File.ReadAllText(FilePath)) ?? new UndoLog(); }
        catch { }
        return new UndoLog();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public void MarkApplied(string id) { if (!Applied.Contains(id)) Applied.Add(id); Save(); }

    static string Encode(object v, RegistryValueKind k) =>
        k == RegistryValueKind.Binary ? Convert.ToBase64String((byte[])v) : Convert.ToString(v, CultureInfo.InvariantCulture);

    public void SetReg(string id, string key, string name, object val, RegistryValueKind kind)
    {
        if (!Regs.Any(r => r.Id == id && r.Key == key && r.Name == name))
        {
            var cur = Reg.Get(key, name);
            var b = new RegBackup { Id = id, Key = key, Name = name, Existed = cur != null };
            if (cur != null) { b.Kind = cur.Value.kind.ToString(); b.Value = Encode(cur.Value.val, cur.Value.kind); }
            Regs.Add(b);
            Save();   // backup is on disk before anything changes
        }
        Reg.Set(key, name, val, kind);
    }

    public void RestoreReg(string id)
    {
        foreach (var r in Regs.Where(x => x.Id == id).ToList())
        {
            try
            {
                if (r.Existed)
                {
                    object v = r.Kind switch
                    {
                        "DWord" => (object)int.Parse(r.Value, CultureInfo.InvariantCulture),
                        "QWord" => long.Parse(r.Value, CultureInfo.InvariantCulture),
                        "Binary" => Convert.FromBase64String(r.Value),
                        _ => r.Value
                    };
                    Reg.Set(r.Key, r.Name, v, Enum.Parse<RegistryValueKind>(r.Kind));
                }
                else
                {
                    Reg.Delete(r.Key, r.Name);
                    if (r.Key.EndsWith("PerfOptions")) Reg.PrunePerf(r.Key);
                }
            }
            catch { }
            Regs.Remove(r);
        }
        Save();
    }

    public void SetNote(string id, string key, string value)
    {
        if (Notes.Any(n => n.Id == id && n.Key == key)) return;   // first (original) value wins
        Notes.Add(new NoteBackup { Id = id, Key = key, Value = value });
        Save();
    }

    public string GetNote(string id, string key) => Notes.FirstOrDefault(n => n.Id == id && n.Key == key)?.Value ?? "";
    public void ClearNotes(string id) { Notes.RemoveAll(n => n.Id == id); Save(); }
}
