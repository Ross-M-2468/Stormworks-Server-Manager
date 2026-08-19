using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StormworksServerManager.Core.Models;
using StormworksServerManager.Core.Services;

namespace StormworksServerManager.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    private const int MaxConsoleLines = 2000;

    private readonly ServerProcessService _processService;
    private readonly BackupService _backupService;
    private readonly Dispatcher _dispatcher;

    [ObservableProperty] private ServerInstanceProfile? activeInstance;
    [ObservableProperty] private ServerProcessState state = ServerProcessState.Stopped;
    [ObservableProperty] private string commandText = string.Empty;

    public ObservableCollection<string> ConsoleLines { get; } = [];

    public bool CanStart => ActiveInstance is not null && State is ServerProcessState.Stopped or ServerProcessState.Crashed;
    public bool CanStop => State is ServerProcessState.Running or ServerProcessState.Starting;

    public DashboardViewModel(ServerProcessService processService, BackupService backupService, Dispatcher dispatcher)
    {
        _processService = processService;
        _backupService = backupService;
        _dispatcher = dispatcher;

        _processService.OutputReceived += OnOutputReceived;
        _processService.StateChanged += OnStateChanged;
    }

    public void SetActiveInstance(ServerInstanceProfile? profile)
    {
        ActiveInstance = profile;
        State = profile is null ? ServerProcessState.Stopped : _processService.GetState(profile.Id);
        ConsoleLines.Clear();
        RaiseCanExecuteChanged();
    }

    private void OnOutputReceived(object? sender, ServerOutputEventArgs e)
    {
        if (ActiveInstance is null || e.InstanceId != ActiveInstance.Id) return;
        _dispatcher.BeginInvoke(() =>
        {
            ConsoleLines.Add(e.IsError ? $"[stderr] {e.Line}" : e.Line);
            while (ConsoleLines.Count > MaxConsoleLines)
                ConsoleLines.RemoveAt(0);
        });
    }

    private void OnStateChanged(object? sender, ServerStateChangedEventArgs e)
    {
        if (ActiveInstance is null || e.InstanceId != ActiveInstance.Id) return;
        _dispatcher.BeginInvoke(() =>
        {
            State = e.State;
            RaiseCanExecuteChanged();
        });
    }

    private void RaiseCanExecuteChanged()
    {
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanStop));
        StartCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
        RestartCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        if (ActiveInstance is null) return;
        try
        {
            _processService.Start(ActiveInstance);
        }
        catch (Exception ex)
        {
            ConsoleLines.Add($"[manager] Failed to start: {ex.Message}");
        }
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        if (ActiveInstance is null) return;
        ConsoleLines.Add("[manager] Stop requested...");
        _processService.Stop(ActiveInstance.Id);
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Restart()
    {
        if (ActiveInstance is null) return;
        ConsoleLines.Add("[manager] Restart requested...");
        _processService.Restart(ActiveInstance);
    }

    [RelayCommand]
    private void SendCommand()
    {
        if (ActiveInstance is null || string.IsNullOrWhiteSpace(CommandText)) return;
        var sent = _processService.SendCommand(ActiveInstance.Id, CommandText);
        ConsoleLines.Add(sent ? $"> {CommandText}" : $"[manager] Could not send command (server not running).");
        CommandText = string.Empty;
    }

    [RelayCommand]
    private void BackupNow()
    {
        if (ActiveInstance is null) return;
        try
        {
            var path = _backupService.CreateBackup(ActiveInstance);
            ConsoleLines.Add($"[manager] Backup created: {path}");
        }
        catch (Exception ex)
        {
            ConsoleLines.Add($"[manager] Backup failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private void ClearConsole() => ConsoleLines.Clear();
}
