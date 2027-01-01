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
- **The Editor keeps the platform it built last.** After a Linux server build it defines `UNITY_SERVER` itself, so runtime code must check `UNITY_SERVER && !UNITY_EDITOR`.
- **Windows may block Unity's own DLLs.** Smart App Control stops the unsigned files that Burst and Netcode generate. Unity then reports missing or blocked DLLs.
- **One build-only list must stay empty.** URP fills `m_RuntimeSettings` in `UniversalRenderPipelineGlobalSettings.asset` during a build, and the next Editor save empties it. If the filled list is committed, every fresh clone has changes after its first import. `BuildCommand.cs` empties it after each build, and an EditMode test guards it.
- **GitHub adds a rule we did not write.** The live ruleset also shows `require_extra_approval_for_unattributed_changes`. [GitHub says](https://docs.github.com/en/rest/repos/rules) it only affects pull requests opened by Copilot, and only when approvals are required. We require none.
- **Claude Code ignores `AGENTS.md` when a `CLAUDE.md` exists**, unless `CLAUDE.md` imports it. `check` guards the import line.
- **Codex 0.176 and later hide skill descriptions by default.** Skill names must therefore explain themselves, and `AGENTS.md` lists when to use each one.
- **An Editor that stays on `starting` may be waiting for a person.** The first time an Editor window opens, Unity can show its Software Terms, and the CLI then only reports `starting`. Agents must not accept them. Batch mode, which `dev.py` uses, still works.
- **`python3` is fake on many Windows machines.** The hooks test each candidate before using it.
- **Startup hooks need approval on each machine.** `.claude/settings.json` and `.codex/hooks.json` run `.agents/hooks/session_start.py` in every new session. Claude Code skips it until the folder is trusted, and Codex until the hook is trusted with `/hooks`, again after every change to it. `AGENTS.md` contains the same rule as a fallback.
- **Codex's sandbox may not find Python.** On Windows, a read-only Codex session reported that Python was not on its PATH, although it works in a normal terminal. Codex can then still read `docs/STATUS.md` and the newest session note.
