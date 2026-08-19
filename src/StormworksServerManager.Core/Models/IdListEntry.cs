namespace StormworksServerManager.Core.Models;

/// <summary>A single Steam64 ID entry used in the admins/whitelist/blacklist/auth lists.</summary>
public sealed class IdListEntry(string steamId)
{
    public string SteamId { get; set; } = steamId;
    public string? Note { get; set; }
}
