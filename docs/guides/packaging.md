---
title: Packaging guide
summary: How to make development and release builds, and how this moves to CI later.
tags: [build, release]
status: current
updated: 2026-12-31
paths: [tools/devlib/build.py, Assets/_Project/Editor/BuildCommand.cs]
---

# Packaging guide

```sh
python tools/dev.py build                      # development build
python tools/dev.py build --profile release    # release build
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

Every build is **smoke-tested**: the script launches the game, waits until the first scene reports that it is ready, and expects a clean exit. `build-manifest.json` then records the version, commit, Unity version, profile, time, and a SHA-256 checksum for every file. If anything fails, the command returns a non-zero exit code and names the log it kept in `.dev/logs/`.

## Adding a scene to the game

Add it to `BuildCommand.Scenes` and to the scene list in Unity's Build Profiles window. An EditMode test fails if the two differ. `Bootstrap` stays first.

## Release steps

Only when a human asks for a release:

1. On a `chore/` branch, set the new version in Unity under **Project Settings > Player > Version**, and move the "Unreleased" entries in `CHANGELOG.md` under that version.
2. Merge the pull request, then run `git switch main` and `git pull`.
3. Run `git tag -a v0.1.0 -m "v0.1.0"` and `git push origin v0.1.0`.
4. Run `python tools/dev.py build --profile release`.

Use [SemVer](https://semver.org/). Before `1.0.0`, raise the minor version for new features and the patch version for fixes.

## Platform

Only 64-bit Windows with the Mono scripting backend is set up. IL2CPP would need an extra Unity module and Microsoft's C++ build tools on both machines.

## Moving builds to CI later

A workflow can run the same commands. It needs a Windows runner with the pinned Unity version, Git LFS downloads, and a Unity licence provided through repository secrets. Check Unity's current terms for using a Personal licence in CI first. Never put a licence file in the repository.
