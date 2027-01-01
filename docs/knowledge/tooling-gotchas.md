---
title: Tooling gotchas
summary: Surprising behaviour of Git LFS, Smart Merge, Unity and the agents that the scripts work around.
tags: [tooling, git, lfs, agents, gotchas]
status: current
updated: 2026-12-31
paths: [tools/, .githooks/]
---

# Tooling gotchas

- **Custom hooks disable LFS hooks.** With `core.hooksPath` set, Git ignores the hooks LFS installs. If ours did not call LFS, a push would publish pointers without their content.
- **Smart Merge needs `--force`.** Git gives a merge driver temporary file names without an extension, and UnityYAMLMerge refuses those by default.
- **Smart Merge leaves no conflict markers.** After a real conflict, the scene contains our side, and only `git status` shows the problem.
- **Unity's lock file can be stale.** `Temp/UnityLockfile` can survive a crash, so `dev.py` tests whether the file is locked, not whether it exists.
- **A test run without tests is a failure.** A compile error produces no report, so `verify` requires at least one passing test.
- **Unity writes settings while building.** URP stores shader prefiltering values in its assets. The values from the first build are committed; `build` warns if a later build changes files.
- **Claude Code ignores `AGENTS.md` when a `CLAUDE.md` exists**, unless `CLAUDE.md` imports it. `check` guards the import line.
- **Codex 0.176 and later hide skill descriptions by default.** Skill names must therefore explain themselves, and `AGENTS.md` lists when to use each one.
- **`python3` is fake on many Windows machines.** The hooks test each candidate before using it.
