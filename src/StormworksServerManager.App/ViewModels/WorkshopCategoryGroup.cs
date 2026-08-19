using StormworksServerManager.Core.Models;

namespace StormworksServerManager.App.ViewModels;

/// <summary>
/// All installed Workshop items carrying a given tag (e.g. "Vehicle", "Microcontroller"), shown
/// as one collapsible section. An item with several qualifying tags appears in several groups -
/// matching how Steam's own tag filters work - so Items is a plain snapshot list rather than
/// something each item owns exclusively.
/// </summary>
public sealed class WorkshopCategoryGroup(string name, IReadOnlyList<WorkshopItem> items)
{
    public string Name { get; } = name;
    public IReadOnlyList<WorkshopItem> Items { get; } = items;
    public int Count => Items.Count;
}
