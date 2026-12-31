using System.Text.Json;
using PKForge.Domain;

namespace PKForge.Infrastructure;

/// <summary>
/// <see cref="ISaveIdentityStore"/> as one small JSON file, written atomically (temp file +
/// replace) so a crash mid-write never loses every save's name. A null path keeps it in memory.
/// A file that can't be read for now is tried again at the next use, and not written before.
/// </summary>
public sealed class JsonSaveIdentityStore : ISaveIdentityStore
{
    private readonly string? _path;
    private readonly Dictionary<string, SaveIdentity> _entries = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>The saves changed while the file could not be read; null once it was.</summary>
    private HashSet<string>? _changedUnread = new(StringComparer.Ordinal);

    public JsonSaveIdentityStore(string? path)
    {
        _path = path;
        TryLoad();
    }

    public event Action<string>? Changed;

    public SaveIdentity? Get(string documentId)
    {
        lock (_gate)
        {
            TryLoad();
            return _entries.GetValueOrDefault(documentId);
        }
    }

    public void Set(SaveIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(identity.DocumentId);
        var clean = identity with
        {
            DisplayName = string.IsNullOrWhiteSpace(identity.DisplayName) ? null : identity.DisplayName.Trim(),
            ColorKey = SaveIdentityPalette.IsKnown(identity.ColorKey) ? identity.ColorKey : null,
            ArtKey = CustomGameArt.IsValidKey(identity.ArtKey) ? identity.ArtKey : null,
        };
        lock (_gate)
        {
            TryLoad();
            _changedUnread?.Add(clean.DocumentId);
            if (clean.IsEmpty) _entries.Remove(clean.DocumentId);
            else _entries[clean.DocumentId] = clean;
            Persist();
        }
        Changed?.Invoke(identity.DocumentId);
    }

    private void Persist()
    {
        if (_path is null || _changedUnread is not null) return;
        try
        {
            AtomicFile.WriteText(_path, JsonSerializer.Serialize(_entries.Values.ToList()));
        }
        catch (IOException) { } // names are a convenience; never fail a scan over them
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Reads the file unless that is done. What was changed meanwhile wins over it, and is then written.</summary>
    private void TryLoad()
    {
        if (_changedUnread is not { } changed || Load(_path) is not { } stored) return;
        foreach (var (id, entry) in stored)
            if (!changed.Contains(id)) _entries[id] = entry;
        _changedUnread = null;
        if (changed.Count > 0) Persist();
    }

    /// <summary>The file's entries, or null when it is there but can't be read for now.</summary>
    private static Dictionary<string, SaveIdentity>? Load(string? path)
    {
        var entries = new Dictionary<string, SaveIdentity>(StringComparer.Ordinal);
        if (path is null || !File.Exists(path)) return entries;
        try
        {
            // Entries written by older builds may carry only retired detection flags: drop them.
            foreach (var entry in JsonSerializer.Deserialize<List<SaveIdentity>>(File.ReadAllText(path)) ?? [])
                if (entry is not null && !string.IsNullOrWhiteSpace(entry.DocumentId) && !entry.IsEmpty) entries[entry.DocumentId] = entry;
        }
        catch (JsonException) { AtomicFile.KeepDamaged(path); }
        catch (NotSupportedException) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
        return entries;
    }
}
