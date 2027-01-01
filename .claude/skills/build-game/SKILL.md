---
name: build-game
description: Produce a packaged Windows build of the whole game, for debugging or release. For a prototype, use change-gameplay.
---

<!-- GENERATED from .agents/skills/build-game/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Build the game

**Development build**

1. Close the project in the Unity Editor.
2. Run `python tools/dev.py build`.
3. Report the output folder and the smoke-test result.

**Release build**

Only when a human asks for a release. `python tools/dev.py release` builds and publishes it. Follow "Release steps" in `docs/guides/packaging.md`. Never create a tag on your own initiative.

**If it fails**

Read the log the script names, starting from the first error. Fix the cause. Do not use `--no-smoke` to hide a game that will not start. Never commit anything from `Builds/`.
