---
title: Packaging guide
summary: How to make builds, and how players get one self-updating file from GitHub Releases.
tags: [build, release]
status: current
updated: 2027-01-01
paths: [tools/devlib/build.py, tools/devlib/launcher.py, tools/devlib/release.py, tools/launcher/, Assets/_Project/Editor/BuildCommand.cs]
---

# Packaging guide

```sh
python tools/dev.py build                      # development build
python tools/dev.py build --single-file        # the same, also wrapped in one .exe
python tools/dev.py build --server             # the multiplayer server for Linux instead
python tools/dev.py release                    # build the tagged version and publish it
```

To try a prototype scene that does not ship, use `playtest` instead: [playtesting guide](playtesting.md).

Close the project in Unity first. Output goes to `Builds/Windows64/<version>-<shortsha>/`, which Git ignores. Never commit a build.

| | Development | Release |
|---|---|---|
| Use | Checking the packaged game, and debugging | Giving the game to others |
| Version | `0.1.0-dev` | `0.1.0` |
| Uncommitted changes | Allowed, recorded in the manifest | Refused |
| Commit | Any | On `main`, with the tag `v<version>` |
| Tests | Not run | EditMode and PlayMode run first |

Release builds run the tests themselves, because squash-merging creates a commit on `main` that was never tested under that SHA.

Every build is **smoke-tested**: the script launches the game, waits until the first playable scene reports that it is ready, and expects a clean exit. `build-manifest.json` then records the version, commit, Unity version, profile, time, and a SHA-256 checksum for every file. If anything fails, the command returns a non-zero exit code and names the log it kept in `.dev/logs/`.

## Adding a scene to the game

Add it to `BuildCommand.Scenes` and to the scene list in Unity's Build Profiles window. An EditMode test fails if the two differ. `Bootstrap` stays first, and it opens the second scene in the list. That is the one players see: the Borgo city for now.

## The one file players download

Unity makes a folder with about 200 files. `tools/devlib/launcher.py` packs it into a single `Plovent.exe` and puts that in `Builds/SingleFile/<version>/`. This link always gives the newest one:

<https://github.com/enetzer12-lang/plovent/releases/latest/download/Plovent.exe>

The file is a small launcher, `tools/launcher/Launcher.cs`, with the game inside. It is compiled by the C# compiler that is part of Windows, so it needs no extra tools, but it must stay within C# 5. When it starts, it:

1. Reads `update.txt` from the newest release. If that version is higher, it downloads the new file, checks its SHA-256, replaces itself and starts again. A "Play now" button skips this.
2. Unpacks the game to `%LOCALAPPDATA%\Plovent\versions\`, unless it is already there and complete.
3. Starts the game with the same arguments, and removes older versions.

Without internet, or if anything about the update fails, it plays the version it has. `%LOCALAPPDATA%\Plovent\launcher.log` says what happened; ask for that file when a friend reports a problem.

- **Whoever can publish a release can run code on every player's computer.** Protect both GitHub accounts with two-factor authentication.
- **The address in `releases_url` in `tools/config.json` is built into every copy.** If the repository becomes private, or its name is given to another project, installed copies stop updating.
- **The file is not signed,** because a certificate costs money. Windows SmartScreen warns on the first start: **More info**, then **Run anyway**. Where Smart App Control is on, Windows can block the game completely, with no button to allow it.

## Release steps

Only when a human asks for a release. A release also updates the [multiplayer server](server.md), so choose a time when nobody is playing. The computer needs Unity's two Linux modules.

1. On a `chore/` branch, set the new version in Unity under **Project Settings > Player > Version**, and move the "Unreleased" entries in `CHANGELOG.md` under `## [<version>]`. Players read them on the release page.
2. Merge the pull request, then run `git switch main` and `git pull`.
3. Run `git tag -a v0.1.0 -m "v0.1.0"` and `git push origin v0.1.0`.
4. Run `python tools/dev.py release`. It tests, builds the server and the game, smoke-tests the game and publishes both, and then downloads the result through the public links to check it. The server cannot be smoke-tested on Windows, so try it first with `dev.py server push`.

A published version never changes, because players already have it. Fix a bad release by publishing a higher version: installed copies never go back to a lower one.

Use [SemVer](https://semver.org/). Before `1.0.0`, raise the minor version for new features and the patch version for fixes.

## Platform

Only 64-bit Windows 10 and 11 with the Mono scripting backend is set up. IL2CPP would need an extra Unity module and Microsoft's C++ build tools on both machines.

## Moving builds to CI later

A workflow can run the same commands. It needs a Windows runner with the pinned Unity version, Git LFS downloads, and a Unity licence provided through repository secrets. Check Unity's current terms for using a Personal licence in CI first. Never put a licence file in the repository.
