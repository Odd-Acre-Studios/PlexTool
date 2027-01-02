# Handoff

Written 2027-01-02 (UTC). Released: 0.1.3. This repository is public, so nothing about the owner's machines or server belongs in here.

## Where the work stands

The list is in `Docs/workplan.md` under "To do". Done since 0.1.3, not released:

| What | How it was proved |
|---|---|
| The release check stops on any answer but "released" or "release not found" | The old and the new step run against a pretend `gh`: offline and rate-limited were "not released yet" before, and stop the job now |
| The update address is `Odd-Acre-Studios/PlexTool` | Velopack's own update check, as 0.1.0 and 0.1.2, at the old and at the new address: all find 0.1.3, and the package file answers at both |
| Builds wait for each other instead of stopping one another | actionlint. Not yet seen on GitHub |
| Secrets are looked for before each commit and over the whole history | The hook stops a planted made-up token; the history is clean |
| A damaged `settings.json` or `secrets.dat` is kept and the window says so | It failed on the released code: the file was gone. Now `EarlierVersionTests.DamagedFilesAreKeptAndToldAbout`; neither the message nor the log tells what was in them |
| All five pages in the look of `avalonia-template`, with the "This app" card, "Skip this version", Start with Windows and the tray scans | A test class for each page: real clicks and keys in a headless window, against a pretend server and folders of their own on the disk. 61 pictures, by the debug build |
| Everything 0.1.3 saved is still there after the update | `EarlierVersionTests` reads a settings file the released code wrote, and secrets encrypted the way it did. The originals stay. When they can't be copied, nothing is saved and the next start tries again |
| A second launch no longer installs a waiting update | `SetAutoApplyOnStartup(false)`; the update installs on quit. Tested against a stand-in, not yet in an installed copy |
| The template's `ci.yml`, scripts and repository tests | Its tests, here too, and `pack.sh` run on this PC: installer, update package and portable zip. Its checks, tests and release check passed on GitHub (`daa5579`, 2027-01-02). Packing and releasing there only happen with a new version |
| MIT license and notices | Every package in the published build is named, and its license is in the folder `licenses` |

## Next

Only an installed copy can prove: the update from 0.1.3 itself, installing on quit, the tray icon, Start with Windows, and the pages against the real server.
Try Rename and Cleanup on a small folder first.

## Decisions

Older ones are in `Docs/workplan.md` under "Decisions log".

- **The first two commits keep an example address from a home network**, `.gitleaks.toml` names them. There is no name, password or token in them,
  and rewriting the history of a public repo isn't worth it.

- **The program stays `PlexTool.App.exe`**: the installed copies and CI know it by that name.
- **Settings save at once.** There is no Save button anymore; a change is on the disk within a second, and when the app quits.
- **Cleanup deletes only what the preview listed and is still empty.** In 0.1.3 Delete looked again and took whatever it found then. The whole server ("/") is refused.
- **What came of something is told in the bar at the top**, on every page. A scan from the tray shows the window, so that the answer is seen.
- **Changed on the Import page**: a changed choice clears the old preview, each file says "Moved" or "Failed" afterward, an item that is gone from staging leaves the
  list, and no empty movie folder is made when nothing will move.

## Tried and failed

- **xunit.v3 4 with Avalonia.Headless.XUnit**: no tests are found. `avalonia-template` runs the headless session itself (`UiHarness`) instead.

## Used outside this folder

- `%APPDATA%\PlexTool\App`: `settings.json`, `logs`, and `secrets.dat`, which only the same Windows user on the same PC can read. `Dev` beside it is for other copies.
  0.1.3 had both files in `%APPDATA%\PlexTool`; they stay there.
- `%LOCALAPPDATA%\PlexTool`: the installed app.
- The user's storage server over SSH, and Plex over HTTP. Tests use neither.
- The .NET 10 SDK. `Scripts/setup.sh` gets the small programs for the checks into `.tools/` and turns on the commit hook.
