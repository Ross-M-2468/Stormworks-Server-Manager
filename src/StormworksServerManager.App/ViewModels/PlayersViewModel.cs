using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StormworksServerManager.Core.Models;

namespace StormworksServerManager.App.ViewModels;

/// <summary>
/// Edits the admins/whitelist/blacklist Steam64 ID lists that live inside server_config.xml.
/// Shares the loaded document with <see cref="ConfigViewModel"/> so a single Save persists both.
/// </summary>
public sealed partial class PlayersViewModel : ObservableObject
{
    private readonly ConfigViewModel _config;

    public ObservableCollection<IdListEntry> Admins { get; } = [];
    public ObservableCollection<IdListEntry> Whitelist { get; } = [];
    public ObservableCollection<IdListEntry> Blacklist { get; } = [];

    [ObservableProperty] private string newAdminId = string.Empty;
    [ObservableProperty] private string newWhitelistId = string.Empty;
    [ObservableProperty] private string newBlacklistId = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;

    public PlayersViewModel(ConfigViewModel config)
    {
        _config = config;
    }

    public void Refresh()
    {
        Admins.Clear();
        Whitelist.Clear();
        Blacklist.Clear();
        foreach (var id in _config.GetIds("admins")) Admins.Add(id);
        foreach (var id in _config.GetIds("whitelist")) Whitelist.Add(id);
        foreach (var id in _config.GetIds("blacklist")) Blacklist.Add(id);
    }

    private static bool IsPlausibleSteamId(string id) =>
        id.Length is >= 15 and <= 20 && id.All(char.IsDigit);

    [RelayCommand]
    private void AddAdmin()
    {
        if (!TryAdd(Admins, NewAdminId)) return;
        NewAdminId = string.Empty;
        Commit();
    }

    [RelayCommand]
    private void AddWhitelist()
    {
        if (!TryAdd(Whitelist, NewWhitelistId)) return;
        NewWhitelistId = string.Empty;
        Commit();
    }

    [RelayCommand]
    private void AddBlacklist()
    {
        if (!TryAdd(Blacklist, NewBlacklistId)) return;
        NewBlacklistId = string.Empty;
        Commit();
    }

    private bool TryAdd(ObservableCollection<IdListEntry> list, string id)
    {
        id = id.Trim();
        if (!IsPlausibleSteamId(id))
        {
            StatusMessage = "Steam64 IDs are 17-digit numbers, e.g. 76561198080294966.";
            return false;
        }
        if (list.Any(e => e.SteamId == id))
        {
            StatusMessage = "That ID is already in the list.";
            return false;
        }
        list.Add(new IdListEntry(id));
        return true;
    }

    [RelayCommand]
    private void RemoveAdmin(IdListEntry? entry) => RemoveAndCommit(Admins, entry);

    [RelayCommand]
    private void RemoveWhitelist(IdListEntry? entry) => RemoveAndCommit(Whitelist, entry);

    [RelayCommand]
    private void RemoveBlacklist(IdListEntry? entry) => RemoveAndCommit(Blacklist, entry);

    private void RemoveAndCommit(ObservableCollection<IdListEntry> list, IdListEntry? entry)
    {
        if (entry is null) return;
        list.Remove(entry);
        Commit();
    }

    private void Commit()
    {
        _config.SetIds("admins", Admins);
        _config.SetIds("whitelist", Whitelist);
        _config.SetIds("blacklist", Blacklist);
    }

    [RelayCommand]
    private void SaveToDisk()
    {
        _config.SaveCommand.Execute(null);
        StatusMessage = _config.StatusMessage;
    }
}
