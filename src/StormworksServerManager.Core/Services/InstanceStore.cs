using System.Text.Json;
using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Services;

/// <summary>Persists the list of configured server instance profiles to disk as JSON.</summary>
public sealed class InstanceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _filePath;

    public InstanceStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(PathResolver.ManagerAppDataDirectory(), "instances.json");
    }

    public List<ServerInstanceProfile> Load()
    {
        if (!File.Exists(_filePath)) return [];
        var json = File.ReadAllText(_filePath);
        return JsonSerializer.Deserialize<List<ServerInstanceProfile>>(json, JsonOptions) ?? [];
    }

    public void Save(IEnumerable<ServerInstanceProfile> profiles)
    {
        var json = JsonSerializer.Serialize(profiles.ToList(), JsonOptions);
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_filePath, json);
    }
}
