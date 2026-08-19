using System.Collections.Concurrent;
using System.Diagnostics;
using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Services;

public sealed class ServerOutputEventArgs(string instanceId, string line, bool isError) : EventArgs
{
    public string InstanceId { get; } = instanceId;
    public string Line { get; } = line;
    public bool IsError { get; } = isError;
}

public sealed class ServerStateChangedEventArgs(string instanceId, ServerProcessState state) : EventArgs
{
    public string InstanceId { get; } = instanceId;
    public ServerProcessState State { get; } = state;
}

/// <summary>
/// Owns the lifecycle of running Stormworks dedicated server processes: launching them with
/// the right "-server_dir" argument, streaming their console output, and optionally
/// auto-restarting them if they exit unexpectedly.
/// </summary>
public sealed class ServerProcessService : IDisposable
{
    private sealed class RunningServer
    {
        public required Process Process { get; init; }
        public required ServerInstanceProfile Profile { get; init; }
        public bool StopRequested;
        public ServerProcessState State;
    }

    private readonly ConcurrentDictionary<string, RunningServer> _running = new();

    public event EventHandler<ServerOutputEventArgs>? OutputReceived;
    public event EventHandler<ServerStateChangedEventArgs>? StateChanged;

    public bool IsRunning(string instanceId) =>
        _running.TryGetValue(instanceId, out var rs) && !rs.Process.HasExited;

    public ServerProcessState GetState(string instanceId) =>
        _running.TryGetValue(instanceId, out var rs) ? rs.State : ServerProcessState.Stopped;

    public void Start(ServerInstanceProfile profile)
    {
        if (IsRunning(profile.Id))
            return;

        if (string.IsNullOrWhiteSpace(profile.ExecutablePath) || !File.Exists(profile.ExecutablePath))
            throw new FileNotFoundException("Server executable not found.", profile.ExecutablePath);

        var args = BuildArguments(profile);

        var psi = new ProcessStartInfo
        {
            FileName = profile.ExecutablePath,
            WorkingDirectory = Path.GetDirectoryName(profile.ExecutablePath),
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var runningServer = new RunningServer { Process = process, Profile = profile, State = ServerProcessState.Starting };
        _running[profile.Id] = runningServer;

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            OutputReceived?.Invoke(this, new ServerOutputEventArgs(profile.Id, e.Data, false));
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            OutputReceived?.Invoke(this, new ServerOutputEventArgs(profile.Id, e.Data, true));
        };
        process.Exited += (_, _) => OnProcessExited(runningServer);

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        SetState(runningServer, ServerProcessState.Running);
    }

    private static string BuildArguments(ServerInstanceProfile profile)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(profile.ServerDirectory))
        {
            parts.Add("-server_dir");
            parts.Add(Quote(profile.ServerDirectory));
        }
        if (!string.IsNullOrWhiteSpace(profile.ExtraArguments))
        {
            parts.Add(profile.ExtraArguments);
        }
        return string.Join(' ', parts);
    }

    private static string Quote(string value) => value.Contains(' ') ? $"\"{value}\"" : value;

    /// <summary>
    /// Writes a line to the server process's standard input. Stormworks does not publicly
    /// document an interactive console command set, so this is best-effort - harmless if the
    /// running server ignores stdin, useful if a future build (or a modded build) reads it.
    /// </summary>
    public bool SendCommand(string instanceId, string command)
    {
        if (!_running.TryGetValue(instanceId, out var rs) || rs.Process.HasExited) return false;
        try
        {
            rs.Process.StandardInput.WriteLine(command);
            rs.Process.StandardInput.Flush();
            return true;
        }
        catch (IOException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    public void Stop(string instanceId, int gracefulTimeoutMs = 8000)
    {
        if (!_running.TryGetValue(instanceId, out var rs)) return;
        rs.StopRequested = true;
        SetState(rs, ServerProcessState.Stopping);

        try
        {
            if (rs.Process.HasExited) return;

            SendCommand(instanceId, "stop");
            rs.Process.CloseMainWindow();

            if (rs.Process.WaitForExit(gracefulTimeoutMs))
                return;

            if (!rs.Process.HasExited)
                rs.Process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Process already exited between the HasExited check and the call.
        }
    }

    public void Restart(ServerInstanceProfile profile)
    {
        Stop(profile.Id);
        Start(profile);
    }

    private void OnProcessExited(RunningServer rs)
    {
        _running.TryRemove(rs.Profile.Id, out _);

        var crashed = !rs.StopRequested;
        SetState(rs, crashed ? ServerProcessState.Crashed : ServerProcessState.Stopped);

        if (crashed && rs.Profile.AutoRestartOnCrash)
        {
            var delay = TimeSpan.FromSeconds(Math.Max(1, rs.Profile.RestartDelaySeconds));
            _ = Task.Delay(delay).ContinueWith(_ =>
            {
                try { Start(rs.Profile); }
                catch { /* surfaced via next StateChanged/OutputReceived attempt from the UI */ }
            });
        }
    }

    private void SetState(RunningServer rs, ServerProcessState state)
    {
        rs.State = state;
        StateChanged?.Invoke(this, new ServerStateChangedEventArgs(rs.Profile.Id, state));
    }

    public void Dispose()
    {
        foreach (var id in _running.Keys.ToList())
        {
            if (_running.TryGetValue(id, out var rs))
                rs.Profile.AutoRestartOnCrash = false;
            Stop(id, gracefulTimeoutMs: 3000);
        }
    }
}
