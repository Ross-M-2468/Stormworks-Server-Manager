using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using StormworksServerManager.Core.Models;
using StormworksServerManager.Core.Services;

namespace StormworksServerManager.App.ViewModels;

/// <summary>Manages the list of configured server instance profiles (add/edit/remove/persist).</summary>
public sealed partial class InstancesViewModel : ObservableObject
{
    private readonly InstanceStore _store;

    public ObservableCollection<ServerInstanceProfile> Instances { get; } = [];

    [ObservableProperty] private ServerInstanceProfile? selectedInstance;
    [ObservableProperty] private string statusMessage = string.Empty;

    public event EventHandler? InstancesChanged;

    public InstancesViewModel(InstanceStore store)
    {
        _store = store;
        foreach (var profile in _store.Load())
            Instances.Add(profile);
        SelectedInstance = Instances.FirstOrDefault();
    }

    [RelayCommand]
    private void AddInstance()
    {
        var profile = new ServerInstanceProfile { Name = $"Server {Instances.Count + 1}" };
        Instances.Add(profile);
        SelectedInstance = profile;
        Persist();
    }

    [RelayCommand]
    private void RemoveInstance(ServerInstanceProfile? profile)
    {
        profile ??= SelectedInstance;
        if (profile is null) return;
        Instances.Remove(profile);
        SelectedInstance = Instances.FirstOrDefault();
        Persist();
    }

    [RelayCommand]
    private void BrowseExecutable(ServerInstanceProfile? profile)
    {
        profile ??= SelectedInstance;
        if (profile is null) return;

        var dialog = new OpenFileDialog
        {
            Title = "Select server.exe or server64.exe",
            Filter = "Stormworks server executable|server*.exe|All executables|*.exe",
            InitialDirectory = File.Exists(profile.ExecutablePath)
                ? Path.GetDirectoryName(profile.ExecutablePath)
                : @"C:\Program Files (x86)\Steam\steamapps\common\Stormworks",
        };
        if (dialog.ShowDialog() == true)
        {
            profile.ExecutablePath = dialog.FileName;
            Persist();
        }
    }

    [RelayCommand]
    private void BrowseServerDirectory(ServerInstanceProfile? profile)
    {
        profile ??= SelectedInstance;
        if (profile is null) return;

        var dialog = new OpenFolderDialog
        {
            Title = "Select a custom server directory (leave blank to use the default %appdata%\\Stormworks)",
        };
        if (dialog.ShowDialog() == true)
        {
            profile.ServerDirectory = dialog.FolderName;
            Persist();
        }
    }

    [RelayCommand]
    private void BrowseBackupDirectory(ServerInstanceProfile? profile)
    {
        profile ??= SelectedInstance;
        if (profile is null) return;

        var dialog = new OpenFolderDialog { Title = "Select a backup destination folder" };
        if (dialog.ShowDialog() == true)
        {
            profile.BackupDirectory = dialog.FolderName;
            Persist();
        }
    }

    [RelayCommand]
    public void Persist()
    {
        _store.Save(Instances);
        StatusMessage = $"Saved {Instances.Count} instance profile(s) at {DateTime.Now:T}.";
        InstancesChanged?.Invoke(this, EventArgs.Empty);
    }
}
