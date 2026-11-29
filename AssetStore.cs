using System.IO;
using System.Text.Json;

namespace TrackDeck;

internal sealed record Asset(string Tag, string Name, string Category, string Location,
    string AssignedTo = "", string RepairNote = "", Dictionary<string, string>? Labels = null)
{
    public string Status => RepairNote.Length > 0 ? "Under maintenance"
        : AssignedTo.Length > 0 ? "Assigned" : "Available";
}

internal sealed class AssetStore
{
    private readonly string _path;

    public AssetStore(string path) => _path = path;

    public IReadOnlyList<Asset> Assets => Load();

    private Asset[] Load()
    {
        if (!File.Exists(_path))
            return
            [
                new("AST-0017", "Dell Latitude 5420", "Computer", "Workshop", RepairNote: "Battery replacement"),
                new("AST-0042", "Epson EB-X06", "Projector", "Lab B", "Media Team"),
                new("AST-0009", "Office Router", "Network equipment", "Storage"),
                new("AST-0115", "Logitech C920", "Peripheral", "Lab A"),
            ];

        var assets = JsonSerializer.Deserialize<Asset[]>(File.ReadAllText(_path));
        if (assets is null || assets.Any(a => a is null || string.IsNullOrWhiteSpace(a.Tag)
            || a.Name is null || a.Category is null || a.Location is null
            || a.AssignedTo is null || a.RepairNote is null
            || a.Labels?.Any(label => string.IsNullOrWhiteSpace(label.Key) || label.Value is null) == true)
            || assets.Select(a => a.Tag).Distinct(StringComparer.OrdinalIgnoreCase).Count() != assets.Length)
            throw new JsonException("Invalid asset data.");
        return assets;
    }

    public void Add(string tag, string name, string category, string location,
        IReadOnlyDictionary<string, string>? labels = null)
    {
        using var writeLock = LockForWrite();
        var assets = Assets;
        var type = Required(category, "Asset type", 60);
        type = assets.Select(a => a.Category).FirstOrDefault(c => c.Equals(type, StringComparison.OrdinalIgnoreCase)) ?? type;
        var asset = new Asset(Required(tag, "Asset tag", 40).ToUpperInvariant(), Required(name, "Name", 100),
            type, Required(location, "Location", 80), Labels: labels is { Count: > 0 } ? new(labels) : null);
        if (assets.Any(a => string.Equals(a.Tag, asset.Tag, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("That asset tag already exists.");
        Save([.. assets, asset]);
    }

    public void Move(string tag, string location) =>
        Change(tag, a => a with { Location = Required(location, "Location", 80) });

    public void Assign(string tag, string name) => Change(tag, a =>
    {
        if (a.RepairNote.Length > 0)
            throw new InvalidOperationException("Close the repair before assigning this asset.");
        return a with { AssignedTo = Required(name, "Assignee", 100) };
    });

    public void Return(string tag) => Change(tag, a => a with { AssignedTo = "" });
    public void StartRepair(string tag, string note) => Change(tag, a =>
    {
        if (a.RepairNote.Length > 0)
            throw new InvalidOperationException("This asset already has an open repair.");
        return a with { RepairNote = Required(note, "Repair note", 300) };
    });
    public void CloseRepair(string tag) => Change(tag, a => a with { RepairNote = "" });

    private void Change(string tag, Func<Asset, Asset> update)
    {
        using var writeLock = LockForWrite();
        var assets = Assets.ToArray();
        int index = Array.FindIndex(assets, a => a.Tag == tag);
        if (index < 0) throw new InvalidOperationException("Select an asset first.");
        assets[index] = update(assets[index]);
        Save(assets);
    }

    private FileStream LockForWrite()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        return File.Open(_path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private void Save(Asset[] assets)
    {
        string temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(assets, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static string Required(string value, string label, int limit)
    {
        value = value.Trim();
        if (value.Length == 0) throw new InvalidOperationException(label + " is required.");
        if (value.Length > limit) throw new InvalidOperationException($"{label} can be up to {limit} characters.");
        return value;
    }
}
