using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Services;

public sealed class SaveGameInfo
{
    public required string Name { get; init; }
    public required string FolderPath { get; init; }
    public DateTime LastModifiedUtc { get; init; }
    public long SizeBytes { get; init; }
}

public sealed class SaveService
{
    public List<SaveGameInfo> ListSaves(ServerInstanceProfile profile)
    {
        var dir = PathResolver.SavesDirectory(profile);
        if (!Directory.Exists(dir)) return [];

        return Directory.GetDirectories(dir)
            .Select(d => new DirectoryInfo(d))
            .Select(di => new SaveGameInfo
            {
                Name = di.Name,
                FolderPath = di.FullName,
                LastModifiedUtc = di.LastWriteTimeUtc,
                SizeBytes = DirectorySize(di),
            })
            .OrderByDescending(s => s.LastModifiedUtc)
            .ToList();
    }

    public void DeleteSave(SaveGameInfo save) => Directory.Delete(save.FolderPath, recursive: true);

    public void RenameSave(SaveGameInfo save, string newName)
    {
        var parent = Directory.GetParent(save.FolderPath)!.FullName;
        var target = Path.Combine(parent, newName);
        if (Directory.Exists(target))
            throw new IOException($"A save named '{newName}' already exists.");
        Directory.Move(save.FolderPath, target);
    }

    public void DuplicateSave(SaveGameInfo save, string newName)
    {
        var parent = Directory.GetParent(save.FolderPath)!.FullName;
        var target = Path.Combine(parent, newName);
        if (Directory.Exists(target))
            throw new IOException($"A save named '{newName}' already exists.");
        CopyDirectory(save.FolderPath, target);
    }

    private static long DirectorySize(DirectoryInfo dir)
    {
        try
        {
            return dir.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        }
        catch (UnauthorizedAccessException) { return 0; }
        catch (IOException) { return 0; }
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)));
        foreach (var subDir in Directory.GetDirectories(sourceDir))
            CopyDirectory(subDir, Path.Combine(destDir, Path.GetFileName(subDir)));
    }
}
