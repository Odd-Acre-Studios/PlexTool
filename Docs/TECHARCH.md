# PlexTool - Technical Architecture

## Stack

- **Language**: C# on .NET 10
- **UI**: Avalonia 12 (pinned to the 12.x family; no stable 13 yet)
- **MVVM**: CommunityToolkit.Mvvm (`[ObservableProperty]`, `[RelayCommand]` source generators)
- **Remote I/O**: SSH.NET - SFTP for file transfer with byte progress, SSH for remote shell
  commands (mkdir -p, rename, rmdir, chown) against the Ubuntu server
- **Secrets at rest**: System.Security.Cryptography.ProtectedData (Windows DPAPI)
- **Updates / packaging**: Velopack (`VelopackApp` bootstrap in-process; `vpk` CLI in CI)
- **Serialization**: System.Text.Json (settings + secrets)
- **Tests**: xunit.v3 on Microsoft.Testing.Platform, AwesomeAssertions, headless Avalonia
- **Shared parts**: the window, look, settings, updates and logs come from `avalonia-template`; `parts.txt` says which versions

## Project structure

```
PlexTool/
  Src/
    PlexTool.Core/                 # Pure logic, no UI/IO/platform deps
      MediaEntry.cs / MediaKind.cs / IMediaFileSystem.cs
      Paths/PosixPath.cs           # Normalize / Combine / TranslatePrefix / IsSafeSegment / ContainsTraversal
      Naming/                      # NamingScheme, NameSanitizer, EpisodeParser, PlexNamer, SubtitleName
      Planning/                    # RenamePlanner, ImportPlanner
      Cleanup/EmptyFolderScanner.cs
    PlexTool.Platform/             # Windows, disk and network: LocalMediaFileSystem, SftpMediaFileSystem, SshService,
                                   #   PlexClient, AppPaths, SettingsFile, ProtectedFile, EarlierData, VelopackUpdater
    PlexTool.App/                  # Avalonia: AppHost, one view model and view per page, the pretend server, the theme
  Tests/
    PlexTool.Core.Tests/           # InMemoryMediaFileSystem fake
    PlexTool.Platform.Tests/       # Real files in folders of their own
    PlexTool.App.Tests/            # The whole window, headless, with real clicks and keys
    RepoTools.Tests/               # The program the scripts use
    Data/                          # A settings file the released 0.1.3 wrote
```

Execution lives in the view model of each page (each connects via `IMediaServer.ConnectAsync` or
`LocalMediaFileSystem`, runs the Core planner off the UI thread, then applies the plan), rather than
in separate "runner" classes - the plan objects are the seam, so no extra layer was needed.

## The core abstraction: IMediaFileSystem

`PlexTool.Core` never performs I/O. It defines one interface that both a local and a remote
backend satisfy:

```csharp
public interface IMediaFileSystem
{
    string Description { get; }
    char DirectorySeparator { get; }
    string Combine(string basePath, string child);
    bool DirectoryExists(string path);
    bool FileExists(string path);
    IReadOnlyList<MediaEntry> List(string path);        // entries carry name/kind/size/mtime/IsSymbolicLink
    void CreateDirectory(string path);                  // creates parents; idempotent
    void Move(string source, string destination);       // in-place; never copy+delete, never overwrite (throws)
    void Delete(string path);
    Stream OpenRead(string path);
    Stream OpenWrite(string path);
}
```

- `LocalMediaFileSystem` wraps `System.IO`.
- `SftpMediaFileSystem` wraps an SSH.NET `SftpClient`; `Move` uses `RenameFile`, uploads report
  progress via the `UploadFile` callback.
- `InMemoryMediaFileSystem` (test project) lets every planner and the cleanup scanner be unit
  tested with no disk and no server.

Planners (`RenamePlan`, `FolderStructurePlan`, `EmptyFolderScanner`) take an `IMediaFileSystem`,
read through it, and return a list of proposed operations. The App shows that list, then asks the
same backend to execute the confirmed subset. This keeps parsing/planning logic 100% testable and
identical whether the target is local staging or the remote library.

## Data flow (Import, the representative case)

```
User picks a staged item + classifies it
  -> PlexNamer computes remote folder + standardized file name
    -> ImportPlan built (create dirs, upload files, delete-source-after, scan path)
      -> UI shows the plan; user confirms
        -> ImportRunner (off UI thread):
             SftpMediaFileSystem.CreateDirectory(remote season/movie dir)
             SftpClient.UploadFile(local -> remote, progress -> Dispatcher.UIThread.Post)
             verify size
             LocalMediaFileSystem.Delete(source)         # move semantics
             PlexClient.RefreshPath(sectionId, remotePath)
          -> progress + result marshaled back to the ViewModel
```

## Threading

- **UI thread**: Avalonia; owns Views and ViewModels.
- **Work**: SFTP connect, transfers, remote commands, and scans run on background tasks. Progress
  (`IProgress<T>`) and completion are marshaled with `Dispatcher.UIThread.Post(...)` before any
  `PropertyChanged`.
- SSH.NET clients are **not thread-safe**; each operation connects, works, and disposes, so no
  session is shared across threads.

## Topology: which box does what, and why

Media storage and Plex may be the same machine or two machines. PlexTool models this explicitly:

- **SSH/SFTP always targets the STORAGE box** - the machine whose filesystem actually holds the
  media. All file work (mkdir, rename, move, delete) happens there, natively.
- **The Plex API always targets the PLEX box** over **HTTP + `X-Plex-Token`**. Library scans are a
  web request, *not* an SSH command, so PlexTool never needs a shell on the Plex machine.

Two consequences worth stating, because they are easy to get wrong:

1. It is always **one SSH credential (storage) + one Plex token** - never two SSH credentials. The
   token is an HTTP header, not an SSH login.
2. **Write to the storage box directly, not through Plex's mount.** In a split setup the Plex box
   mounts the storage over SMB/NFS; writing through that mount would send every byte across the
   network twice (client -> Plex -> storage) and inherit the mount's ownership quirks. Writing
   natively on the storage box is one hop with real permissions.

In a **split** setup the same media appears at a different path on each box (e.g. `/srv/plex-media`
on storage, `/mnt/media` on Plex). `AppSettings.PlexStorageIsSeparate` plus a storage-prefix /
plex-mount-prefix pair drives `AppSettings.ToPlexPath()`, which rebases a written path into the path
Plex knows for path-scoped scans. In a **unified** setup the toggle is off and no translation occurs.
The prefix swap is segment-boundary safe via `PosixPath.TranslatePrefix` (so `/srv/plex-media` never
matches `/srv/plex-media-extra`).

## Persistence and secrets

Two files under `%APPDATA%\PlexTool\App` (per-user, ACL'd, outside the repo). A portable copy has them in `Data` beside the program, a dev copy in
`%APPDATA%\PlexTool\Dev`. Up to 0.1.3 they were in `%APPDATA%\PlexTool`; the first start copies them over and leaves the originals:

- `settings.json` - non-secret `AppSettings`, camelCase JSON, enums as strings, a file that can't
  be read is kept as `settings.json.unreadable-<time>` and the user is told. Hand-editable.
- `secrets.dat` - `Secrets` serialized to JSON, then DPAPI-encrypted (`CurrentUser` scope + fixed
  entropy) and written as bytes. Decryptable only by the same Windows user on the same machine.

A `SettingsKeeper` over `SettingsFile` or `ProtectedFile` is the only reader and writer. `AppHost` loads both at startup, holds the
decrypted secrets in memory for the app's lifetime, and the pages change them with `Settings.Change` and `Secrets.Change`. Damaged files are kept
under another name. When old files can't be copied, nothing is saved, so the next start tries again. No other layer opens these files, logs their contents, or embeds them in errors.

### SSH host-key trust
On first successful connect the server's host-key fingerprint is saved to
`AppSettings.SshHostKeyFingerprint`. Subsequent connects compare against it; a mismatch is refused
(possible MITM). This is trust-on-first-use, surfaced to the user on the first connection.

## Plex integration

`PlexClient` (an `HttpClient` wrapper) is used only for:
- `GET /library/sections` (+ token) to list libraries so the user can map Movies/Shows section ids.
- `GET /library/sections/{id}/refresh?path=<encoded remote path>` to scan just the imported folder.

The `X-Plex-Token` is a secret (in `secrets.dat`). Nothing else about Plex is stored.

## Updates

`VelopackApp.Build().Run()` is the first call in `Main` (handles install/update hooks).
`UpdateService` asks the public GitHub repo by itself, downloads a new version, and it installs when the app quits, or at once with
"Restart and install" at the foot of the rail, after everything is saved. The "This app" card can skip a version; one that was skipped in 0.1.3 stays skipped. Only installed and portable copies ask.

## Testing strategy

- Core is pure - every planner and the cleanup scanner are unit-tested against
  `InMemoryMediaFileSystem`, including: episode/movie parsing (`s01e01`, `1x01`, already-normalized),
  name sanitization, collision detection, deepest-first cleanup ordering, min-age and exclusion
  rules, and idempotent re-runs.
- The window is tested headless with real clicks and keys against `PretendServer`, and `PlexTool.App.exe --screenshot <folder>` saves a picture of every state.
- SFTP itself is validated by manual smoke tests and, in P6, a live end-to-end run against a
  throwaway structure on the real server.

## Dependencies (`Directory.Packages.props`, checked 2027-01-01)

- SDK: .NET 10 LTS, locked by `global.json` (`10.0.100`, `rollForward: latestFeature`, no
  prerelease) - any GA 10.0.x SDK, never .NET 11. CI's `setup-dotnet` reads the same file.
- `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, `Avalonia.Headless` 12.2.2
- `CommunityToolkit.Mvvm` 8.4.2
- `SSH.NET` 2026.0.1 (2025.1.0 had two high-severity advisories)
- `System.Security.Cryptography.ProtectedData` 10.0.16 (stays on the 10.0.x line with the LTS)
- `Velopack` 1.2.161 (CI's `vpk` tool pinned to the same version)
- Test: `xunit.v3` 4.0.4, `AwesomeAssertions` 9.6.0
