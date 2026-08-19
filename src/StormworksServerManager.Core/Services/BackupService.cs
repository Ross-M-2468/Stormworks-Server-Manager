using System.IO.Compression;
using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Services;

/// <summary>Zips up an instance's active save + server_config.xml on demand or on a timer.</summary>
public sealed class BackupService : IDisposable
{
    private readonly Dictionary<string, System.Timers.Timer> _timers = new();

    public event EventHandler<string>? BackupCreated; // instanceId
    public event EventHandler<(string InstanceId, Exception Error)>? BackupFailed;

    public string ResolveBackupDirectory(ServerInstanceProfile profile) =>
        string.IsNullOrWhiteSpace(profile.BackupDirectory)
            ? Path.Combine(PathResolver.ManagerAppDataDirectory(), "backups", profile.Id)
            : profile.BackupDirectory;

    public string CreateBackup(ServerInstanceProfile profile)
    {
        var configPath = PathResolver.ConfigFilePath(profile);
        var savesDir = PathResolver.SavesDirectory(profile);

        var backupDir = ResolveBackupDirectory(profile);
        Directory.CreateDirectory(backupDir);

        var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        var zipPath = Path.Combine(backupDir, $"{SanitizeFileName(profile.Name)}_{stamp}.zip");

        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            if (File.Exists(configPath))
                zip.CreateEntryFromFile(configPath, "server_config.xml");

            if (Directory.Exists(savesDir))
            {
                foreach (var file in Directory.EnumerateFiles(savesDir, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(savesDir, file);
                    zip.CreateEntryFromFile(file, Path.Combine("missions", relative));
                }
            }
        }

        ApplyRetention(profile);
        return zipPath;
    }

    public List<BackupInfo> ListBackups(ServerInstanceProfile profile)
    {
        var dir = ResolveBackupDirectory(profile);
        if (!Directory.Exists(dir)) return [];

        return Directory.GetFiles(dir, "*.zip")
            .Select(f => new FileInfo(f))
            .Select(fi => new BackupInfo { FilePath = fi.FullName, CreatedUtc = fi.CreationTimeUtc, SizeBytes = fi.Length })
            .OrderByDescending(b => b.CreatedUtc)
            .ToList();
    }

    public void RestoreBackup(ServerInstanceProfile profile, BackupInfo backup)
    {
        var dataDir = profile.ResolveDataDirectory();
        Directory.CreateDirectory(dataDir);
        ZipFile.ExtractToDirectory(backup.FilePath, dataDir, overwriteFiles: true);
    }

    private void ApplyRetention(ServerInstanceProfile profile)
    {
        if (profile.BackupRetentionCount <= 0) return;
        var backups = ListBackups(profile);
        foreach (var stale in backups.Skip(profile.BackupRetentionCount))
        {
            try { File.Delete(stale.FilePath); } catch (IOException) { }
        }
    }

    public void EnableSchedule(ServerInstanceProfile profile)
    {
        DisableSchedule(profile.Id);
        if (!profile.BackupsEnabled || profile.BackupIntervalMinutes <= 0) return;

        var timer = new System.Timers.Timer(TimeSpan.FromMinutes(profile.BackupIntervalMinutes).TotalMilliseconds)
        {
            AutoReset = true,
        };
        timer.Elapsed += (_, _) =>
        {
            try
            {
                CreateBackup(profile);
                BackupCreated?.Invoke(this, profile.Id);
            }
            catch (Exception ex)
            {
                BackupFailed?.Invoke(this, (profile.Id, ex));
            }
        };
        timer.Start();
        _timers[profile.Id] = timer;
    }

    public void DisableSchedule(string instanceId)
    {
        if (_timers.Remove(instanceId, out var timer))
        {
            timer.Stop();
            timer.Dispose();
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    public void Dispose()
    {
        foreach (var timer in _timers.Values)
        {
            timer.Stop();
            timer.Dispose();
        }
        _timers.Clear();
    }
}
