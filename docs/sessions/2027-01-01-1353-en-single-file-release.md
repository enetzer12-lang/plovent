---
title: Session 2027-01-01 13:53 en single-file-release
summary: Let friends download one self-updating Plovent.exe with the Borgo city from GitHub Releases
tags: [session]
status: done
updated: 2027-01-01
paths: [tools/launcher/, tools/devlib/launcher.py, tools/devlib/release.py, Assets/_Project/Prototypes/Borgo/]
---

# single-file-release

Branch: `feat/en/single-file-release`

## Goal

Let friends download one self-updating Plovent.exe with the Borgo city from GitHub Releases

## What changed

- `python tools/dev.py release` builds the tagged version, wraps it in one `Plovent.exe`, publishes it and checks the public download. `build --single-file` makes the file without publishing. How the file works: [packaging guide](../guides/packaging.md#the-one-file-players-download).
- `Bootstrapper` now opens the second scene of the build, which is Borgo. The smoke test therefore proves that the city loads, not only that an empty scene does.
- Unity moved Borgo from `Sandbox/en/Graphics/` to `Prototypes/Borgo/`, with the same GUIDs. Its assemblies and namespaces still say `Game.Sandbox.Borgo`.

## Evidence

- Unity 6000.7.1f1: EditMode 29/29 and PlayMode 17/17, including Bootstrap opening a playable Borgo.
- Tooling tests: 39/39. Nine of them run the real launcher on Windows against a local copy of the releases page: first start, update, damaged download, silent server, no server, missing files, and a file that cannot be replaced. The `policy` workflow runs on Linux and skips eight of these.
- A trial build with release settings: 199 files became one file of 39 MB. Both passed the smoke test. Started by hand with an empty install folder, it showed the city after 4 seconds, without errors in the log.
- [Version 0.1.0](https://github.com/enetzer12-lang/plovent/releases/tag/v0.1.0) was published from 56e352c. The public link gives the exact file that was tested. A copy labelled 0.0.1 found it on GitHub, replaced itself with the published file and opened Borgo.
- The build contains no user name or personal path. It does contain the name of the folder it was built in.

## Decisions

`en` chose Borgo as the shared content, a self-updating single file, and approved the move out of the sandbox, the changes to `tools/` and the first public release.

## Failed approaches

None. The Borgo tests used to leave through Bootstrap, which now opens the city again, so they leave through an empty scene instead.

## Open problems

- The file is unsigned, so SmartScreen warns on the first start, and Smart App Control can block it.
- Not tested on a second computer or on a slow graphics card.
- The game has no menu. Alt+F4 quits.

## Next step

Have a friend download the file, and ask what Windows showed and how the frame rate was.
