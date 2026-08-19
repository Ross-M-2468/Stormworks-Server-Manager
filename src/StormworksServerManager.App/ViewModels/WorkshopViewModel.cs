using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StormworksServerManager.Core.Models;
using StormworksServerManager.Core.Services;

namespace StormworksServerManager.App.ViewModels;

public sealed partial class WorkshopViewModel : ObservableObject
{
    private const string UncategorizedLabel = "Other";

    // Steam Workshop tags are free text chosen by the uploader and include version markers
    // like "v0.1.20" alongside real category tags like "Vehicle" or "Microcontroller" - these
    // aren't useful as a browsing category, so they're filtered out when grouping.
    private static readonly Regex VersionTagPattern = new(@"^v?\d+(\.\d+)*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly WorkshopService _workshopService;
    private readonly SteamWorkshopMetadataService _metadataService;
    private readonly WorkshopMetadataCache _cache;
    private readonly ConfigViewModel _config;
    private readonly Dispatcher _dispatcher;

    private int _refreshToken;
    private readonly Dictionary<string, WorkshopItem> _installedById = new();

    [ObservableProperty] private ServerInstanceProfile? activeInstance;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private WorkshopItem? selectedInstalledItem;
    [ObservableProperty] private EnabledModRow? selectedEnabledMod;

    public ObservableCollection<WorkshopItem> InstalledItems { get; } = [];
    public ObservableCollection<WorkshopCategoryGroup> Categories { get; } = [];
    public ObservableCollection<ModPathEntry> EnabledMods { get; } = [];
    public ObservableCollection<EnabledModRow> EnabledModRows { get; } = [];

    public WorkshopViewModel(
        WorkshopService workshopService,
        SteamWorkshopMetadataService metadataService,
        WorkshopMetadataCache cache,
        ConfigViewModel config,
        Dispatcher dispatcher)
    {
        _workshopService = workshopService;
        _metadataService = metadataService;
        _cache = cache;
        _config = config;
        _dispatcher = dispatcher;
    }

    public void SetActiveInstance(ServerInstanceProfile? profile)
    {
        ActiveInstance = profile;
        Refresh();
    }

    [RelayCommand]
    private void Refresh()
    {
        var token = ++_refreshToken;

        InstalledItems.Clear();
        EnabledMods.Clear();
        _installedById.Clear();

        if (ActiveInstance is null || string.IsNullOrWhiteSpace(ActiveInstance.ExecutablePath))
        {
            StatusMessage = "Set the server executable path on the Instances tab first.";
            RebuildEnabledModRows();
            RebuildCategories();
            return;
        }

        var localItems = _workshopService.ListInstalledItems(ActiveInstance.ExecutablePath);
        foreach (var item in localItems)
        {
            InstalledItems.Add(item);
            _installedById[item.Id] = item;
        }

        foreach (var mod in _config.GetPaths("mods"))
            EnabledMods.Add(mod);
        RebuildEnabledModRows();

        // Apply whatever's already cached from a previous run immediately - no network round
        // trip needed - so repeat visits show real names/thumbnails/categories right away
        // instead of the id-only placeholder every time.
        var needsFetch = ApplyCachedMetadata(localItems);
        RebuildCategories();

        if (InstalledItems.Count == 0)
        {
            StatusMessage = "No installed Workshop items found. Subscribe to items in the Steam Workshop, then refresh.";
            return;
        }

        var fromCache = localItems.Count - needsFetch.Count;
        StatusMessage = fromCache > 0
            ? $"Found {InstalledItems.Count} installed Workshop item(s) - {fromCache} from cache. {(needsFetch.Count > 0 ? $"Fetching {needsFetch.Count} new item(s) from Steam..." : "")}"
            : $"Found {InstalledItems.Count} installed Workshop item(s). Fetching names, thumbnails, and categories from Steam...";

        if (needsFetch.Count > 0)
            _ = FetchMetadataAsync(needsFetch, token);
    }

    /// <summary>Fills in whatever's already cached for these items, synchronously. Returns the
    /// items that weren't in the cache (or whose entry had aged out) and so still need a Steam
    /// lookup.</summary>
    private List<WorkshopItem> ApplyCachedMetadata(List<WorkshopItem> items)
    {
        var needsFetch = new List<WorkshopItem>();
        foreach (var item in items)
        {
            var cached = _cache.TryGet(item.Id);
            if (cached is null)
            {
                needsFetch.Add(item);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(cached.Title)) item.DisplayName = cached.Title;
            if (!string.IsNullOrWhiteSpace(cached.PreviewImageUrl)) item.PreviewImageUrl = cached.PreviewImageUrl;
            item.Tags = cached.Tags;
        }
        return needsFetch;
    }

    /// <summary>
    /// Fills in real titles/thumbnails/tags from Steam's Workshop API for items the cache didn't
    /// already cover. Runs after the local list is already showing, so a slow or offline lookup
    /// never blocks the UI - items just keep their id/local-guess name and stay uncategorized
    /// until this completes. Anything Steam does return is written to the on-disk cache so the
    /// next Refresh (or the next time the app opens) doesn't need to ask Steam for it again.
    /// </summary>
    private async Task FetchMetadataAsync(List<WorkshopItem> items, int token)
    {
        SteamWorkshopFetchResult fetchResult;
        try
        {
            fetchResult = await _metadataService.GetItemDetailsAsync(items.Select(i => i.Id).ToList());
        }
        catch (Exception)
        {
            if (token == _refreshToken)
                _ = _dispatcher.BeginInvoke(() => StatusMessage = $"Found {InstalledItems.Count} installed Workshop item(s). Couldn't reach Steam for the rest (offline?).");
            return;
        }

        if (token != _refreshToken) return; // superseded by a later Refresh()

        _ = _dispatcher.BeginInvoke(() =>
        {
            foreach (var item in items)
            {
                if (!fetchResult.Items.TryGetValue(item.Id, out var info)) continue;
                if (!string.IsNullOrWhiteSpace(info.Title)) item.DisplayName = info.Title;
                if (!string.IsNullOrWhiteSpace(info.PreviewImageUrl)) item.PreviewImageUrl = info.PreviewImageUrl;
                item.Tags = info.Tags;
                _cache.Set(item.Id, info);
            }
            _cache.SaveIfDirty();
            RebuildCategories();

            StatusMessage = $"Found {InstalledItems.Count} installed Workshop item(s) in {Categories.Count} categor{(Categories.Count == 1 ? "y" : "ies")}.";
            if (fetchResult.FailedBatchCount > 0)
                StatusMessage += $" Steam wouldn't return names/thumbnails for ~{fetchResult.FailedBatchCount * SteamWorkshopMetadataService.BatchSize} item(s) after retrying (rate limited) - they'll keep showing local/id-based names until the next refresh.";
        });
    }

    private void RebuildCategories()
    {
        Categories.Clear();

        var byCategory = new Dictionary<string, List<WorkshopItem>>();
        foreach (var item in InstalledItems)
        {
            var categories = item.Tags.Where(t => !VersionTagPattern.IsMatch(t)).Distinct().ToList();
            if (categories.Count == 0) categories = [UncategorizedLabel];

            foreach (var category in categories)
            {
                if (!byCategory.TryGetValue(category, out var list))
                    byCategory[category] = list = [];
                list.Add(item);
            }
        }

        foreach (var category in byCategory.Keys.OrderBy(c => c == UncategorizedLabel).ThenBy(c => c, StringComparer.OrdinalIgnoreCase))
            Categories.Add(new WorkshopCategoryGroup(category, byCategory[category]));
    }

    private void RebuildEnabledModRows()
    {
        EnabledModRows.Clear();
        foreach (var mod in EnabledMods)
        {
            WorkshopItem? source = null;
            if (mod.WorkshopId is { } id) _installedById.TryGetValue(id, out source);
            EnabledModRows.Add(new EnabledModRow(mod, source));
        }
    }

    [RelayCommand]
    private void EnableSelected()
    {
        if (SelectedInstalledItem is null) return;
        EnableItems([SelectedInstalledItem]);
    }

    [RelayCommand]
    private void DisableSelected()
    {
        if (SelectedEnabledMod is null) return;
        EnabledMods.Remove(SelectedEnabledMod.Path);
        RebuildEnabledModRows();
        Commit();
    }

    /// <summary>Enables every installed item in this category that isn't already enabled.</summary>
    [RelayCommand]
    private void EnableAllInCategory(WorkshopCategoryGroup? group)
    {
        if (group is null) return;
        EnableItems(group.Items);
    }

    private void EnableItems(IReadOnlyCollection<WorkshopItem> items)
    {
        var added = 0;
        foreach (var item in items)
        {
            if (EnabledMods.Any(m => m.Path.Equals(item.FolderPath, StringComparison.OrdinalIgnoreCase)))
                continue;
            EnabledMods.Add(new ModPathEntry(item.FolderPath));
            added++;
        }

        if (added == 0) return;

        RebuildEnabledModRows();
        Commit();
        StatusMessage = $"Enabled {added} item(s). {_config.StatusMessage}";
    }

    private void Commit()
    {
        _config.SetPaths("mods", EnabledMods);
        _config.SaveCommand.Execute(null);
        StatusMessage = _config.StatusMessage;
    }
}
