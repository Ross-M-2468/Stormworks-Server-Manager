using StormworksServerManager.Core.Config;
using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Services;

public sealed class ConfigService
{
    public string GetConfigPath(ServerInstanceProfile profile) => PathResolver.ConfigFilePath(profile);

    public bool ConfigExists(ServerInstanceProfile profile) => File.Exists(GetConfigPath(profile));

    public ServerConfigDocument Load(ServerInstanceProfile profile)
    {
        var path = GetConfigPath(profile);
        return File.Exists(path) ? ServerConfigDocument.Load(path) : ServerConfigDocument.CreateDefault();
    }

    public void Save(ServerInstanceProfile profile, ServerConfigDocument document)
    {
        var path = GetConfigPath(profile);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        document.Save(path);
    }
}
