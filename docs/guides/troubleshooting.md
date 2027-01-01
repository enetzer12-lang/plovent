---
title: Troubleshooting
summary: Symptoms, causes and fixes for common problems.
tags: [help, errors]
status: current
updated: 2026-12-31
paths: []
---

# Troubleshooting

Run `python tools/dev.py doctor` first. It finds most setup problems and prints the fix.

| Symptom | Cause | Fix |
|---|---|---|
| `python3` opens the Microsoft Store or is "not found" on Windows | Windows ships a fake `python3` | Use `python` |
| Unity cannot save a scene, or a texture is read-only | The file type is lockable and you hold no lock | `git lfs lock <path>` |
| Textures are pink or missing, and the files are about 130 bytes | LFS content was not downloaded | `git lfs pull` |
| "This project is open in a Unity Editor" | Unity allows one instance per project | Save and close that Editor, or use a worktree |
| `verify` refuses to start | The tree has uncommitted files | Commit, stash or delete them |
| `verify` says Unity changed files | Unity created `.meta` files or updated settings | Review and commit them, then run it again |
| `verify` reports "no tests ran" | Usually a compile error or a licence problem | Read the log it names; sign in to Unity Hub if it mentions a licence |
| A pull request waits for `local/unity-verify` | The latest commit has no result | `python tools/dev.py verify --publish` |
| A scene is conflicted but has no conflict markers | Smart Merge keeps our side and leaves the decision to you | Use the `resolve-unity-conflict` skill |
| `docs/INDEX.md` conflicts | Two branches added docs | `python tools/dev.py index`, then `git add docs/INDEX.md` |
| `check` says a skill differs | Someone edited the generated copy | Edit `.agents/skills/`, then `python tools/dev.py sync-skills` |
| Git says a file name is too long | Windows path limit | Run `setup`, and keep the repository close to the drive root |
