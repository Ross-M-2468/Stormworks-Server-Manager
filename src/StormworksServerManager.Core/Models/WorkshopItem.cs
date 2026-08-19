using CommunityToolkit.Mvvm.ComponentModel;

namespace StormworksServerManager.Core.Models;

/// <summary>
/// A Stormworks Workshop item found installed under a Steam library's workshop content folder.
/// DisplayName/PreviewImageUrl start out as local best-effort guesses (or just the numeric id)
/// and are filled in with the real Steam Workshop title/thumbnail once fetched, hence
/// ObservableObject - the UI is already showing this item by the time that fetch completes.
/// </summary>
public sealed partial class WorkshopItem : ObservableObject
{
    public required string Id { get; init; }
    public required string FolderPath { get; init; }

    [ObservableProperty] private string? displayName;
    [ObservableProperty] private string? previewImageUrl;
    [ObservableProperty] private IReadOnlyList<string> tags = [];

    public DateTime? LastUpdatedUtc { get; set; }
    public long SizeBytes { get; set; }
}
