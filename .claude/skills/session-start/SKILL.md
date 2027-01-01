---
name: session-start
description: Start or resume work in this repository. Use at the beginning of every session, before editing anything.
---

<!-- GENERATED from .agents/skills/session-start/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Session start

1. Run `python tools/dev.py session start`, and add `--touching <paths>` if you already know what you will edit.
2. If it prints `STOP`, or doctor reports a `FAIL`, fix that or ask the human. Do not edit files yet.
3. Read every file listed under "Read next". `docs/INDEX.md` shows what else exists.
4. Tell the human the current status, the exact next step from the newest session note, and the goal as you understand it. Wait for them to confirm the goal unless they already stated it clearly.
5. Create or resume a branch:
   - New work: `python tools/dev.py session start --type <type> --slug <slug> --goal "<goal>" --touching <paths>`
   - Existing work: `git switch <branch>`, then `git merge origin/main`.
6. For new work, run the commands the script prints to open a draft pull request.
7. Lock shared scenes and binary files before editing them: `git lfs lock <path>`.

If another agent is already working in this folder, use a separate worktree: `docs/guides/git.md`.
