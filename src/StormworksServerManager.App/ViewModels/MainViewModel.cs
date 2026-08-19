using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StormworksServerManager.Core.Models;
using StormworksServerManager.Core.Services;

namespace StormworksServerManager.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ServerProcessService _processService;
    private readonly SteamWorkshopMetadataService _metadataService;

    public InstancesViewModel Instances { get; }
    public DashboardViewModel Dashboard { get; }
    public ConfigViewModel Config { get; }
    public PlayersViewModel Players { get; }
    public SavesBackupsViewModel SavesBackups { get; }
    public WorkshopViewModel Workshop { get; }

    [ObservableProperty] private string selectedTab = "Dashboard";

    public MainViewModel()
    {
        var instanceStore = new InstanceStore();
        var configService = new ConfigService();
        var saveService = new SaveService();
        var backupService = new BackupService();
        var workshopService = new WorkshopService();
        var workshopCache = new WorkshopMetadataCache();
        _processService = new ServerProcessService();
        _metadataService = new SteamWorkshopMetadataService();

        Instances = new InstancesViewModel(instanceStore);
        Dashboard = new DashboardViewModel(_processService, backupService, Dispatcher.CurrentDispatcher);
        Config = new ConfigViewModel(configService);
        Players = new PlayersViewModel(Config);
        SavesBackups = new SavesBackupsViewModel(saveService, backupService, Config);
        Workshop = new WorkshopViewModel(workshopService, _metadataService, workshopCache, Config, Dispatcher.CurrentDispatcher);

        Instances.InstancesChanged += (_, _) => ApplySelection();
        Instances.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(InstancesViewModel.SelectedInstance))
                ApplySelection();
        };

        ApplySelection();

        foreach (var profile in Instances.Instances.Where(p => p.AutoStartWithManager))
        {
            try { _processService.Start(profile); } catch { /* surfaced in console once selected */ }
            if (profile.BackupsEnabled) backupService.EnableSchedule(profile);
        }
    }

    private void ApplySelection()
    {
        var profile = Instances.SelectedInstance;
        Dashboard.SetActiveInstance(profile);
        Config.SetActiveInstance(profile);
        Players.Refresh();
        SavesBackups.SetActiveInstance(profile);
        Workshop.SetActiveInstance(profile);
    }

    [RelayCommand]
    private void SelectTab(string tabName) => SelectedTab = tabName;

    public void Shutdown()
    {
        _processService.Dispose();
        _metadataService.Dispose();
    }
}
