# Stormworks Server Manager

A Windows desktop app (.NET 10 / WPF) for running and administering one or more
Stormworks: Build and Rescue dedicated servers (`server.exe` / `server64.exe`).

> **AI usage disclaimer:** This project was built with substantial assistance from
> an AI coding agent (Claude), including design, implementation, debugging, and
> documentation. It has been tested against a real Stormworks dedicated server
> install and real Steam Workshop data, but you should still review the code
> yourself before relying on it, especially anywhere it touches your save data,
> server configuration, or file system. Issues and PRs are welcome.

## Features

- **Start/stop/restart** any configured server, with live console output and
  auto-restart on crash.
- **server_config.xml editor** — a friendly form for the common fields (name, port,
  save, password, seed, day/night length, physics timestep, etc.) plus a raw-XML
  tab for anything not exposed in the form. Editing is round-trip safe: unknown
  attributes/elements in your existing file are preserved.
- **Players & access control** — manage the admins, whitelist, and blacklist
  Steam64 ID lists.
- **Saves & backups** — browse world saves, switch/rename/duplicate/delete them,
  and take manual or scheduled zip backups (config + save data) with retention.
- **Workshop content** — lists Workshop items installed via Steam next to the
  game, and lets you enable/disable them for a given server (writes their
  content paths into `<mods>` in `server_config.xml`).
- **Multiple instances** — each instance profile can point at its own
  `-server_dir`, so you can run several independent servers from one manager.

## Project layout

```
src/
  StormworksServerManager.Core/   Plain .NET library: models, XML config, process/backup/save/workshop services
  StormworksServerManager.App/    WPF UI (MVVM, CommunityToolkit.Mvvm)
```

## Building & running

Requires the .NET SDK (10.0+):

```bash
dotnet build StormworksServerManager.slnx
dotnet run --project src/StormworksServerManager.App/StormworksServerManager.App.csproj
```

## First-time setup

1. Open the **Instances** tab and add a server instance: point it at your
   `server64.exe` (recommended over the 32-bit `server.exe`), and optionally set
   a custom server directory if you want to run more than one server.
2. Open **Config**, fill in the fields you care about, and click **Save**. If no
   `server_config.xml` exists yet, you can either save the manager's defaults or
   start the server once from the **Dashboard** to let Stormworks generate its own.
3. Use **Players** to add admin/whitelist/blacklist Steam64 IDs, **Workshop** to
   enable installed mods, and **Saves & Backups** to manage world saves and backup
   schedules.

## Notes on Stormworks' own behavior

Community documentation of the dedicated server is incomplete and occasionally
inconsistent, so this app is deliberately defensive about a few things:

- `server_config.xml` has been documented at both `%appdata%\Stormworks\` and
  `%appdata%\Stormworks\data\`; the manager checks both and uses whichever
  actually exists.
- There's no publicly documented graceful-shutdown command, so **Stop** sends a
  `stop` line to the server's stdin (harmless if ignored) and then waits before
  force-killing the process.
- A custom server directory is passed via the `-server_dir <path>` argument,
  which is how the game itself supports running multiple server instances.

## Releases

Tagged pushes (`v*`, e.g. `v1.0.0`) automatically build a self-contained,
single-file Windows release via GitHub Actions and attach it to a GitHub Release
- see the [Releases](../../releases) page for ready-to-run builds that don't
require the .NET runtime to be installed separately.

## License

[GPL-3.0](LICENSE).
