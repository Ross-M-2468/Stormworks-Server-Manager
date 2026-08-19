using CommunityToolkit.Mvvm.ComponentModel;

namespace StormworksServerManager.Core.Models;

/// <summary>
/// A saved profile describing one Stormworks dedicated server the manager can launch.
/// Multiple profiles can point at the same install with different -server_dir values,
/// which is how Stormworks itself supports running several independent server instances.
/// Implements INotifyPropertyChanged (via ObservableObject) so that changes made from code -
/// e.g. a file/folder picker setting ExecutablePath - are reflected immediately by any bound
/// UI, not just changes typed directly into a bound TextBox.
/// </summary>
public sealed partial class ServerInstanceProfile : ObservableObject
{
    [ObservableProperty] private string id = Guid.NewGuid().ToString("N");
    [ObservableProperty] private string name = "New Server";

    /// <summary>Full path to server.exe or server64.exe.</summary>
    [ObservableProperty] private string executablePath = string.Empty;

    /// <summary>
    /// Optional custom server directory passed as "-server_dir &lt;path&gt;".
    /// When empty, Stormworks uses %appdata%\Stormworks for config/save data.
    /// </summary>
    [ObservableProperty] private string serverDirectory = string.Empty;

    /// <summary>Extra raw command-line arguments appended after -server_dir.</summary>
    [ObservableProperty] private string extraArguments = string.Empty;

    [ObservableProperty] private bool autoStartWithManager;
    [ObservableProperty] private bool autoRestartOnCrash = true;
    [ObservableProperty] private int restartDelaySeconds = 10;

    [ObservableProperty] private bool backupsEnabled;
    [ObservableProperty] private int backupIntervalMinutes = 60;
    [ObservableProperty] private int backupRetentionCount = 10;
    [ObservableProperty] private string backupDirectory = string.Empty;

    /// <summary>Resolves the effective config/data directory for this instance.</summary>
    public string ResolveDataDirectory()
    {
        if (!string.IsNullOrWhiteSpace(ServerDirectory))
            return ServerDirectory;

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Stormworks");
    }

    public string ResolveSavesDirectory() => Path.Combine(ResolveDataDirectory(), "data", "missions");
}
