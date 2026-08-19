namespace StormworksServerManager.Core.Services;

using StormworksServerManager.Core.Models;

/// <summary>
/// Resolves filesystem locations for a server instance. Stormworks has been documented
/// (inconsistently, across community guides) storing server_config.xml at either
/// "%appdata%\Stormworks\server_config.xml" or "%appdata%\Stormworks\data\server_config.xml",
/// so both are probed rather than assumed.
/// </summary>
public static class PathResolver
{
    public static string ConfigFilePath(ServerInstanceProfile profile)
    {
        var dataDir = profile.ResolveDataDirectory();
        var direct = Path.Combine(dataDir, "server_config.xml");
        var nested = Path.Combine(dataDir, "data", "server_config.xml");

        if (File.Exists(direct)) return direct;
        if (File.Exists(nested)) return nested;

        // Neither exists yet (server never launched from this directory) - default to the
        // documented primary location; ConfigService will create it here on first save.
        return direct;
    }

    public static string SavesDirectory(ServerInstanceProfile profile) =>
        Path.Combine(profile.ResolveDataDirectory(), "data", "missions");

    public static string? FindSteamworksLibraryRoot(string stormworksExecutablePath)
    {
        // .../steamapps/common/Stormworks/server64.exe -> .../steamapps
        var dir = new DirectoryInfo(Path.GetDirectoryName(stormworksExecutablePath) ?? ".");
        var current = dir;
        while (current is not null)
        {
            if (string.Equals(current.Name, "common", StringComparison.OrdinalIgnoreCase) &&
                current.Parent is { Name: "steamapps" } steamapps)
            {
                return steamapps.FullName;
            }
            current = current.Parent;
        }
        return null;
    }

    public static string? WorkshopContentDirectory(string stormworksExecutablePath, int appId = 573090)
    {
        var steamapps = FindSteamworksLibraryRoot(stormworksExecutablePath);
        if (steamapps is null) return null;
        var path = Path.Combine(steamapps, "workshop", "content", appId.ToString());
        return Directory.Exists(path) ? path : path; // return expected path even if not yet created
    }

    public static string ManagerAppDataDirectory()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "StormworksServerManager");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
