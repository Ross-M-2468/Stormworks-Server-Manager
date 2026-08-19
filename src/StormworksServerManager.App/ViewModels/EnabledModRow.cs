using StormworksServerManager.Core.Models;

namespace StormworksServerManager.App.ViewModels;

/// <summary>
/// Pairs a &lt;mods&gt; path entry (what actually gets saved to server_config.xml) with the
/// matching installed WorkshopItem, if any, so the "Enabled for This Server" list can show the
/// same name/thumbnail as the "Installed" list instead of a raw filesystem path. Source is a
/// live reference into WorkshopViewModel.InstalledItems - since WorkshopItem is observable, its
/// name/thumbnail updating after the async Steam lookup completes is reflected here for free.
/// </summary>
public sealed class EnabledModRow(ModPathEntry path, WorkshopItem? source)
{
    public ModPathEntry Path { get; } = path;
    public WorkshopItem? Source { get; } = source;

    /// <summary>Manually-added or no-longer-installed mod paths have no matched WorkshopItem.</summary>
    public string FallbackLabel => Path.WorkshopId is { } id ? $"Unknown item (id {id})" : Path.Path;
}
