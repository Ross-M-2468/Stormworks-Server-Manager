using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using StormworksServerManager.Core.Models;
using StormworksServerManager.Core.Services;

namespace StormworksServerManager.App.ViewModels;

public sealed partial class SavesBackupsViewModel : ObservableObject
{
    private readonly SaveService _saveService;
    private readonly BackupService _backupService;
    private readonly ConfigViewModel _config;

    [ObservableProperty] private ServerInstanceProfile? activeInstance;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private SaveGameInfo? selectedSave;
    [ObservableProperty] private BackupInfo? selectedBackup;
    [ObservableProperty] private string renameTarget = string.Empty;

    public ObservableCollection<SaveGameInfo> Saves { get; } = [];
    public ObservableCollection<BackupInfo> Backups { get; } = [];

    public SavesBackupsViewModel(SaveService saveService, BackupService backupService, ConfigViewModel config)
    {
        _saveService = saveService;
        _backupService = backupService;
        _config = config;
    }

    public void SetActiveInstance(ServerInstanceProfile? profile)
    {
        ActiveInstance = profile;
        Refresh();
    }

    [RelayCommand]
    private void Refresh()
    {
        Saves.Clear();
        Backups.Clear();
        if (ActiveInstance is null) return;

        foreach (var save in _saveService.ListSaves(ActiveInstance))
            Saves.Add(save);
        foreach (var backup in _backupService.ListBackups(ActiveInstance))
            Backups.Add(backup);
    }

    [RelayCommand]
    private void SetActiveSave()
    {
        if (SelectedSave is null || ActiveInstance is null) return;
        _config.SaveName = SelectedSave.Name;
        _config.SaveCommand.Execute(null);
        StatusMessage = $"Active save set to '{SelectedSave.Name}'. Restart the server for it to take effect.";
    }

    [RelayCommand]
    private void RenameSave()
    {
        if (SelectedSave is null || string.IsNullOrWhiteSpace(RenameTarget)) return;
        try
        {
            _saveService.RenameSave(SelectedSave, RenameTarget);
            RenameTarget = string.Empty;
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Rename failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void DuplicateSave()
    {
        if (SelectedSave is null || string.IsNullOrWhiteSpace(RenameTarget)) return;
        try
        {
            _saveService.DuplicateSave(SelectedSave, RenameTarget);
            RenameTarget = string.Empty;
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Duplicate failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void DeleteSave()
    {
        if (SelectedSave is null) return;
        try
        {
            _saveService.DeleteSave(SelectedSave);
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Delete failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CreateBackup()
    {
        if (ActiveInstance is null) return;
        try
        {
            var path = _backupService.CreateBackup(ActiveInstance);
            StatusMessage = $"Backup created: {path}";
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Backup failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RestoreBackup()
    {
        if (SelectedBackup is null || ActiveInstance is null) return;
        try
        {
            _backupService.RestoreBackup(ActiveInstance, SelectedBackup);
            StatusMessage = $"Restored {Path.GetFileName(SelectedBackup.FilePath)}.";
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Restore failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ApplyBackupSchedule()
    {
        if (ActiveInstance is null) return;
        _backupService.EnableSchedule(ActiveInstance);
        StatusMessage = ActiveInstance.BackupsEnabled
            ? $"Automatic backups every {ActiveInstance.BackupIntervalMinutes} minute(s)."
            : "Automatic backups disabled.";
    }
}
