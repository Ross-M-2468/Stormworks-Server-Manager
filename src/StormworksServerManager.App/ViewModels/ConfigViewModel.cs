using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StormworksServerManager.Core.Config;
using StormworksServerManager.Core.Models;
using StormworksServerManager.Core.Services;

namespace StormworksServerManager.App.ViewModels;

public sealed partial class ConfigViewModel : ObservableObject
{
    // Attributes surfaced as dedicated, typed fields on the General tab - everything else on
    // the root element is shown generically on the Advanced tab via AdvancedAttributes.
    private static readonly HashSet<string> CuratedAttributeNames =
    [
        "name", "port", "seed", "save_name", "max_players", "password",
        "day_length", "night_length", "base_island", "despawn_on_leave",
        "physics_timestep", "wildlife_enabled", "starting_currency",
    ];

    private readonly ConfigService _configService;
    private ServerConfigDocument? _document;

    [ObservableProperty] private ServerInstanceProfile? activeInstance;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private bool configFileExists;
    [ObservableProperty] private string rawXml = string.Empty;

    [ObservableProperty] private string serverName = string.Empty;
    [ObservableProperty] private int port = 25564;
    [ObservableProperty] private string saveName = string.Empty;
    [ObservableProperty] private int maxPlayers = 32;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private string seed = string.Empty;
    [ObservableProperty] private int dayLengthMinutes = 30;
    [ObservableProperty] private int nightLengthMinutes = 30;
    [ObservableProperty] private bool despawnOnLeave;
    [ObservableProperty] private int physicsTimestep;
    [ObservableProperty] private string baseIsland = string.Empty;
    [ObservableProperty] private bool wildlifeEnabled = true;
    [ObservableProperty] private int startingCurrency = 20000;

    public ObservableCollection<AttributeEditRow> AdvancedAttributes { get; } = [];

    /// <summary>0 means "uncapped/engine-default" in Stormworks' own config; 60/120/180 are the documented fixed steps.</summary>
    public int[] PhysicsTimestepOptions { get; } = [0, 60, 120, 180];

    public ConfigViewModel(ConfigService configService)
    {
        _configService = configService;
    }

    public void SetActiveInstance(ServerInstanceProfile? profile)
    {
        ActiveInstance = profile;
        Load();
    }

    [RelayCommand]
    private void Load()
    {
        if (ActiveInstance is null)
        {
            _document = null;
            ConfigFileExists = false;
            AdvancedAttributes.Clear();
            return;
        }

        ConfigFileExists = _configService.ConfigExists(ActiveInstance);
        _document = _configService.Load(ActiveInstance);
        PullFromDocument();
        StatusMessage = ConfigFileExists
            ? $"Loaded {_configService.GetConfigPath(ActiveInstance)}"
            : "No server_config.xml found yet - showing defaults. Run the server once, or click Save to create it here.";
    }

    private void PullFromDocument()
    {
        if (_document is null) return;
        ServerName = _document.ServerName;
        Port = _document.Port;
        SaveName = _document.SaveName;
        MaxPlayers = _document.MaxPlayers;
        Password = _document.Password;
        Seed = _document.Seed;
        DayLengthMinutes = _document.DayLengthMinutes;
        NightLengthMinutes = _document.NightLengthMinutes;
        DespawnOnLeave = _document.DespawnOnLeave;
        PhysicsTimestep = _document.PhysicsTimestep;
        BaseIsland = _document.BaseIsland;
        WildlifeEnabled = _document.WildlifeEnabled;
        StartingCurrency = _document.StartingCurrency;

        AdvancedAttributes.Clear();
        foreach (var (name, value) in _document.GetAllAttributes())
        {
            if (CuratedAttributeNames.Contains(name)) continue;
            AdvancedAttributes.Add(new AttributeEditRow(name, value));
        }

        RawXml = _document.ToXmlString();
    }

    private void PushToDocument()
    {
        if (_document is null) return;
        _document.ServerName = ServerName;
        _document.Port = Port;
        _document.SaveName = SaveName;
        _document.MaxPlayers = MaxPlayers;
        _document.Password = Password;
        _document.Seed = Seed;
        _document.DayLengthMinutes = DayLengthMinutes;
        _document.NightLengthMinutes = NightLengthMinutes;
        _document.DespawnOnLeave = DespawnOnLeave;
        _document.PhysicsTimestep = PhysicsTimestep;
        _document.BaseIsland = BaseIsland;
        _document.WildlifeEnabled = WildlifeEnabled;
        _document.StartingCurrency = StartingCurrency;

        foreach (var row in AdvancedAttributes)
            _document.SetAttribute(row.Name, row.CurrentValue);
    }

    [RelayCommand]
    private void Save()
    {
        if (ActiveInstance is null || _document is null) return;
        try
        {
            PushToDocument();
            _configService.Save(ActiveInstance, _document);
            ConfigFileExists = true;
            RawXml = _document.ToXmlString();
            StatusMessage = $"Saved to {_configService.GetConfigPath(ActiveInstance)} at {DateTime.Now:T}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Save failed: {ex.Message}";
        }
    }

    /// <summary>Reparses the Raw XML tab's text and, if valid, applies it as the working document.</summary>
    [RelayCommand]
    private void ApplyRawXml()
    {
        try
        {
            var tempPath = Path.GetTempFileName();
            File.WriteAllText(tempPath, RawXml);
            _document = ServerConfigDocument.Load(tempPath);
            File.Delete(tempPath);
            PullFromDocument();
            StatusMessage = "Raw XML applied. Click Save to write it to disk.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Raw XML is not valid: {ex.Message}";
        }
    }

    public IReadOnlyList<IdListEntry> GetIds(string section) => _document?.GetIdList(section) ?? [];
    public void SetIds(string section, IEnumerable<IdListEntry> ids) => _document?.SetIdList(section, ids);
    public IReadOnlyList<ModPathEntry> GetPaths(string section) => _document?.GetPathList(section) ?? [];
    public void SetPaths(string section, IEnumerable<ModPathEntry> paths) => _document?.SetPathList(section, paths);
}
