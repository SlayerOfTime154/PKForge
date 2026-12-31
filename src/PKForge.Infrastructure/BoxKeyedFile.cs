using System.Text.Json;
using PKForge.Domain;

namespace PKForge.Infrastructure;

/// <summary>
/// A small box index → value map kept as JSON beside the bank index (box names, wallpapers).
/// Decoration, never data: written atomically, and a missing or damaged file reads as empty.
/// One that can't be read for now is tried again at the next use, and not written before.
/// </summary>
internal sealed class BoxKeyedFile
{
    private readonly string _path;
    private readonly Lock _gate = new();
    private Dictionary<int, string> _values = [];

    /// <summary>What was done while the file could not be read, in order; null once it was.</summary>
    private List<Action>? _waiting = [];

    public BoxKeyedFile(string bankRootDirectory, string fileName)
    {
        Directory.CreateDirectory(bankRootDirectory);
        _path = Path.Combine(bankRootDirectory, fileName);
        TryLoad();
    }

    public string? Get(int box)
    {
        lock (_gate)
        {
            TryLoad();
            return _values.TryGetValue(box, out var value) ? value : null;
        }
    }

    /// <summary>Sets several values in one write; a blank value clears that box.</summary>
    public void SetMany(IEnumerable<(int Box, string? Value)> values)
    {
        var changes = values.ToArray();
        Change(() =>
        {
            foreach (var (box, value) in changes)
            {
                if (string.IsNullOrWhiteSpace(value)) _values.Remove(box);
                else _values[box] = value.Trim();
            }
        });
    }

    /// <summary>Follows <see cref="IBankService.RemapBoxes"/>: values move with their box; a deleted box's is dropped.</summary>
    public void Remap(BankBoxRemap remap)
    {
        ArgumentNullException.ThrowIfNull(remap);
        Change(() => _values = _values
            .Where(v => remap.Map(v.Key) is not null)
            .ToDictionary(v => remap.Map(v.Key)!.Value, v => v.Value));
    }

    private void Change(Action change)
    {
        lock (_gate)
        {
            TryLoad();
            change();
            if (_waiting is null) Write();
            else _waiting.Add(change);
        }
    }

    /// <summary>Reads the file unless that is done, and does again on it what was done without it.</summary>
    private void TryLoad()
    {
        if (_waiting is not { } waiting || Load(_path) is not { } stored) return;
        _waiting = null;
        _values = stored;
        foreach (var change in waiting) change();
        if (waiting.Count == 0) return;
        try { Write(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { } // written with the next change
    }

    private void Write()
    {
        AtomicFile.WriteText(_path, JsonSerializer.Serialize(_values));
    }

    /// <summary>The file's values, or null when it is there but can't be read for now.</summary>
    private static Dictionary<int, string>? Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return (JsonSerializer.Deserialize<Dictionary<int, string>>(File.ReadAllText(path)) ?? [])
                    .Where(pair => !string.IsNullOrWhiteSpace(pair.Value)).ToDictionary();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            if (error is JsonException) AtomicFile.KeepDamaged(path);
            // Decoration: a damaged file means no values, not a broken bank.
        }
        return [];
    }
}
