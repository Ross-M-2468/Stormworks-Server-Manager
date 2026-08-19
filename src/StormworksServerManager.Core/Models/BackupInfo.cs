namespace StormworksServerManager.Core.Models;

public sealed class BackupInfo
{
    public required string FilePath { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public long SizeBytes { get; init; }
    public string? SaveName { get; init; }
}
