namespace StormworksServerManager.Core.Models;

/// <summary>A mod/addon or playlist filesystem path referenced from server_config.xml.</summary>
public sealed class ModPathEntry(string path)
{
    public string Path { get; set; } = path;

    /// <summary>Best-effort Steam Workshop item id parsed out of a workshop content path, if any.</summary>
    public string? WorkshopId
    {
        get
        {
            var normalized = Path.Replace('\\', '/');
            var marker = "workshop/content/573090/";
            var idx = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            var rest = normalized[(idx + marker.Length)..];
            var slash = rest.IndexOf('/');
            return slash >= 0 ? rest[..slash] : rest;
        }
    }
}
