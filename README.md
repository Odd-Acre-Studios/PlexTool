# PlexTool

A Windows desktop app for prepping media and importing it onto a home Plex server. It builds the
correct folder structure, renames files to Plex's naming convention, moves them into the library,
sweeps up empty folders, and triggers a Plex scan - with a preview of the changes before they
happen, and no plaintext credentials on disk.

The Plex library lives on a Linux server (in a split rack: a file server holds the media, a
separate Plex box mounts it). PlexTool talks to the storage box directly over SSH/SFTP, so there
is no drive mapping, no elevation, and no UAC prompt. It replaces a set of PowerShell scripts
(folder creation, renaming, moving, empty-folder cleanup) with a single GUI.

## Status

All five pages are built: Import, Rename, Cleanup, Tools, Settings. See
`Docs/workplan.md` for the phase log and what is deferred.

## The pages

- **Import** - move a staged item from the storage box's staging folder into the library: it builds
  the target folders, renames each file to Plex form, moves them as an instant server-side rename
  (same filesystem, no upload), optionally removes the emptied source folder, and triggers a Plex
  scan of just that path. Preview, which is optional, shows every move first.
- **Rename** - scan a Movies or Shows library and rename media in place toward Plex form
  (`Movie (Year).ext`, `Show - S01E01.ext`). Per-row checkboxes, All and None. In-place renames
  keep Plex watched state. This is the bulk "normalize my existing library" pass.
- **Cleanup** - sweep a folder (Staging, Movies, Shows, any other on the server, or one on this PC) for empty directories:
  deepest-first, with a min-age gate, name exclusions (wildcards), symlinks skipped, and optional
  prune-empty-parents. Empty folders only - never files. Preview first.
- **Tools** - quick one-off actions: manual Plex scans (Ctrl+M Movies, Ctrl+T Shows), test the SSH
  and Plex connections, and open the settings folder. The scans are in the tray menu too.
- **Settings** - the SSH connection (key or password, host-key trust-on-first-use), split/unified
  topology with the storage->mount path mapping, remote library + staging paths, the Plex URL +
  token with library mapping, naming scheme, and cleanup defaults. Every change is saved at once. The "This app" card has the
  version, updates, the log folder, and Start with Windows (off until you turn it on).

Rename and Cleanup always preview first; on Import the preview is optional. Nothing overwrites:
collisions are shown and skipped rather than clobbered.

## Your data stays yours

- Non-secret settings live in `%APPDATA%\PlexTool\App\settings.json` - per-user, on your machine, never
  in the repo.
- Credentials (SSH password or key passphrase, Plex token) are stored in a **DPAPI-encrypted** file
  (`secrets.dat`) that only your Windows account on this machine can decrypt. Secrets are never
  written in plain text, never logged, and never committed. Key-based SSH auth is recommended so
  ideally no password is stored at all.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Windows
- An SSH-reachable Linux storage box, and (optionally) a Plex token for scan triggers

## Server setup (one-time)

PlexTool acts entirely as your SSH user, so that user needs **read + write + traverse** on the media
tree - it creates folders, renames/moves files, and removes empty folders. Media libraries are
usually owned by a service account (e.g. `plex:plex`) with group-writable permissions, so the
standard setup is to **join that group** rather than change ownership:

```bash
# 1. Let your user write everywhere the media group can
sudo usermod -aG <media-group> "$USER"

# 2. Make new folders inherit the media group (setgid on the library roots).
#    Combined with a umask of 0002 this yields 0775 dirs / 0664 files - group-writable.
sudo chmod g+s /path/to/media /path/to/media/movies /path/to/media/shows /path/to/media/downloads
```

Group membership applies at next login; PlexTool opens a fresh SSH session per action, so it picks
it up immediately. Verify with a quick `mkdir`/`rmdir` in a library folder as your user.

Two things worth knowing:

- **Files created over SFTP are owned by your SSH user**, not the service account - Linux assigns a
  new file the creating uid, and only root can `chown` to another user. That is fine: the *group*
  (plus group-write) is what grants the service account access, which is why the setgid step matters.
- If the same tree is also exported over Samba with `force user`, the setgid step keeps
  SFTP-created and SMB-created files consistent (same group, same masks).

## Build & run

```bash
./Scripts/setup.sh           # once per clone: the secret scan before each commit, and its tools
./Scripts/build.sh
./Scripts/test.sh           # every test; no window opens
./Scripts/run.sh            # build and start a dev copy with its own settings; -- --demo for pretend data
```

## Project layout

```
Src/PlexTool.Core/     Pure logic - naming, planning, cleanup, path helpers, the IMediaFileSystem
                       abstraction. No UI or platform code. Fully unit-tested.
Src/PlexTool.Platform/ Everything that touches Windows, the disk or the network: files, SFTP, Plex, updates.
Src/PlexTool.App/      Avalonia UI: the window, its pages, and the pretend server the tests and pictures use.
Tests/PlexTool.Core.Tests/   xUnit tests for Core (against an in-memory IMediaFileSystem fake).
Tests/PlexTool.Platform.Tests/   Files, secrets and updates, in folders of their own.
Tests/PlexTool.App.Tests/    The whole window, headless, with real clicks and keys against a pretend server.
Docs/                  DESIGN.md, TECHARCH.md, workplan.md, HANDOFF.md.
Tests/RepoTools.Tests/       The program the scripts use.
Scripts/               Bash helpers: setup, build, test, run, check-repo, pack, release-check, bump-version. Each says at its top what it does.
tools/RepoTools/       What the scripts parse and decide, in C#.
.github/workflows/     CI - tests every push and PR, ships new versions to Releases.
```

## Releasing (maintainer notes)

The version lives in `Directory.Build.props` (a single `<VersionPrefix>`). Bump it, push to
`main`, and CI runs the tests, reads the version, skips if that release already exists, otherwise
publishes a self-contained win-x64 build, packs it with Velopack, and creates the GitHub release. `./Scripts/pack.sh` makes the same files on your PC.

```bash
./Scripts/bump-version.sh           # patch (default); pass Minor or Major
```

The repo must be public for the in-app update check to work.

## License

MIT, see [LICENSE](LICENSE). What the app ships from others is in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
