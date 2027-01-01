---
name: session-start
description: Start or resume work in this repository. Applies to every new session by default, without anyone asking.
---

<!-- GENERATED from .agents/skills/session-start/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Session start

Nobody has to ask for this. If the first message is only a question, answer it and stop after step 4.

1. A startup hook normally runs `python tools/dev.py session start` and puts the output in your context. If you do not see that output, run the command yourself. Add `--touching <paths>` when you know what you will edit.
2. If it prints `STOP`, or doctor reports a `FAIL`, fix that or ask the human. Do not edit files yet.
3. Read every file listed under "Read next". `docs/INDEX.md` shows what else exists.
4. Tell the human the current status, the exact next step from the newest session note, and the goal as you understand it. Wait for them to confirm the goal unless they already stated it clearly.
5. Create or resume a branch:
   - New work: `python tools/dev.py session start --type <type> --slug <slug> --goal "<goal>" --touching <paths>`
   - Existing work: `git switch <branch>`, then `git merge origin/main`.
6. For new work, run the commands the script prints to open a draft pull request.
7. Lock shared scenes and binary files before editing them: `git lfs lock <path>`.

If another agent is already working in this folder, use a separate worktree: `docs/guides/git.md`.
