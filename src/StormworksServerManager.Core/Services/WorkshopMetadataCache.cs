using System.Text.Json;

namespace StormworksServerManager.Core.Services;

public sealed record CachedWorkshopEntry(string? Title, string? PreviewImageUrl, IReadOnlyList<string> Tags, DateTime FetchedAtUtc);

/// <summary>
/// Disk-backed cache of Steam Workshop item metadata (title/thumbnail/tags), keyed by workshop
/// item id. Names, thumbnails, and tags essentially never change once a mod is published, so
/// there is no reason to re-hit Steam's (rate-limited) API for an item this app has already
/// seen - this is what lets repeat visits to the Workshop tab skip straight to "found N items"
/// instead of re-fetching thousands of ids every time.
/// </summary>
public sealed class WorkshopMetadataCache
{
    /// <summary>How long a cached entry is trusted before it's considered worth re-fetching.
    /// Generous on purpose - Workshop metadata is effectively static, so this exists mainly to
    /// eventually pick up a rare title/thumbnail edit, not to keep things "fresh" hour to hour.</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private readonly string _filePath;
    private Dictionary<string, CachedWorkshopEntry> _entries = new();
    private bool _loaded;
    private bool _dirty;

    public WorkshopMetadataCache(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(PathResolver.ManagerAppDataDirectory(), "workshop_cache.json");
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        if (!File.Exists(_filePath)) return;
        try
        {
            var json = File.ReadAllText(_filePath);
            _entries = JsonSerializer.Deserialize<Dictionary<string, CachedWorkshopEntry>>(json) ?? new();
        }
        catch (JsonException)
        {
            _entries = new(); // corrupt cache file - start clean rather than failing the whole app
        }
    }

    /// <summary>Returns the cached entry for this item id, or null if there isn't one or it's stale.</summary>
    public CachedWorkshopEntry? TryGet(string id)
    {
        EnsureLoaded();
        if (!_entries.TryGetValue(id, out var entry)) return null;
        return DateTime.UtcNow - entry.FetchedAtUtc > MaxAge ? null : entry;
    }

    public void Set(string id, SteamWorkshopItemInfo info)
    {
        EnsureLoaded();
        _entries[id] = new CachedWorkshopEntry(info.Title, info.PreviewImageUrl, info.Tags, DateTime.UtcNow);
        _dirty = true;
    }

    /// <summary>Writes the cache to disk if anything changed since the last save. Cheap to call
    /// after every fetch - a no-op when nothing new came in.</summary>
    public void SaveIfDirty()
    {
        if (!_dirty) return;
        EnsureLoaded();

        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(_entries);
        File.WriteAllText(_filePath, json);
        _dirty = false;
    }
}
