# Handoff

Written 2027-01-01 (UTC). Released: 0.1.3. This repository is public, so nothing about the owner's machines or server belongs in here.

## Where the work stands

The list is in `Docs/workplan.md` under "To do". Done since 0.1.3, not released:

| What | How it was proved |
|---|---|
| The release check stops on any answer but "released" or "release not found" | The old and the new step run against a pretend `gh`: offline and rate-limited were "not released yet" before, and stop the job now |
| The update address is `Odd-Acre-Studios/PlexTool` | Velopack's own update check, as 0.1.0 and 0.1.2, at the old and at the new address: all find 0.1.3, and the package file answers at both |
| Builds wait for each other instead of stopping one another | actionlint. Not yet seen on GitHub |
| Secrets are looked for before each commit and over the whole history | The hook stops a planted made-up token; the history is clean |
| A damaged `settings.json` or `secrets.dat` is kept and the window says so | `DamagedFileTests`, which failed on the released code: the file was gone. Also with the file held open by something else: it is not written over |
| MIT license and notices | Every package in the published build is named, and its license is in the folder `licenses` |

## Decisions

Older ones are in `Docs/workplan.md` under "Decisions log".

- **The first two commits keep an example address from a home network**, `.gitleaks.toml` names them. There is no name, password or token in them,
  and rewriting the history of a public repo isn't worth it.

## Tried and failed

- **xunit.v3 4 with Avalonia.Headless.XUnit**: no tests are found. `avalonia-template` runs the headless session itself (`UiHarness`) instead.

## Used outside this folder

- `%APPDATA%\PlexTool`: `settings.json`, and `secrets.dat`, which only the same Windows user on the same PC can read.
- `%LOCALAPPDATA%\PlexTool`: the installed app.
- The user's storage server over SSH, and Plex over HTTP. Tests use neither.
- The .NET 10 SDK. `Scripts/setup.sh` gets the small programs for the checks into `.tools/` and turns on the commit hook.
