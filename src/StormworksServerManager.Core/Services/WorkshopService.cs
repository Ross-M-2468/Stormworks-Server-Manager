using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Services;

/// <summary>
/// Discovers locally installed Stormworks Workshop items (mods) by scanning the Steam
/// workshop content folder next to the game install, and can add them to a profile's
/// server_config.xml &lt;mods&gt; list.
/// </summary>
public sealed class WorkshopService
{
    public const int StormworksAppId = 573090;

    public List<WorkshopItem> ListInstalledItems(string stormworksExecutablePath)
    {
        var contentDir = PathResolver.WorkshopContentDirectory(stormworksExecutablePath, StormworksAppId);
        if (contentDir is null || !Directory.Exists(contentDir)) return [];

        var items = new List<WorkshopItem>();
        foreach (var dir in Directory.GetDirectories(contentDir))
        {
            var id = Path.GetFileName(dir);
            var di = new DirectoryInfo(dir);
            long size = 0;
            try { size = di.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            items.Add(new WorkshopItem
            {
                Id = id,
                FolderPath = dir,
                DisplayName = TryReadDisplayName(dir) ?? id,
                LastUpdatedUtc = di.LastWriteTimeUtc,
                SizeBytes = size,
            });
        }
        return items.OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? TryReadDisplayName(string itemDir)
    {
        // Many workshop mods ship a top-level "playlist.xml" or "vehicle.xml"-like descriptor
        // with a human-readable name; fall back silently to the numeric id if none is found.
        foreach (var candidate in new[] { "script.xml", "playlist.xml", "description.xml" })
        {
            var path = Path.Combine(itemDir, candidate);
            if (!File.Exists(path)) continue;
            try
            {
                var doc = System.Xml.Linq.XDocument.Load(path);
                var name = doc.Root?.Attribute("name")?.Value;
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
            catch (System.Xml.XmlException) { }
        }
        return null;
    }

    /// <summary>
    /// Builds the "steamapps/workshop/content/573090/&lt;id&gt;" path for a workshop item id,
    /// suitable for adding directly to a server_config.xml &lt;mods&gt; section.
    /// </summary>
    public string? BuildModPath(string stormworksExecutablePath, string workshopItemId)
    {
        var contentDir = PathResolver.WorkshopContentDirectory(stormworksExecutablePath, StormworksAppId);
        return contentDir is null ? null : Path.Combine(contentDir, workshopItemId);
    }
}
