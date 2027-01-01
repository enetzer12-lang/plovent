---
title: Unity guide
summary: Editor version, assets, scenes, LFS file types, and connecting agents to Unity.
tags: [unity, assets, lfs, agents]
status: current
updated: 2026-12-31
paths: [ProjectSettings/ProjectVersion.txt, .gitattributes, Packages/manifest.json]
---

# Unity guide

## Version

`ProjectSettings/ProjectVersion.txt` pins one exact version. A different patch version can rewrite assets and settings, which shows up as noise or breakage on the other machine. `doctor` fails if the pinned version is missing.

To upgrade, get both developers' agreement, use a `chore/` branch that does nothing else, run `verify` and `build`, and switch both machines when it merges.

If Unity is installed somewhere unusual, set `UNITY_EDITOR_PATH` to the editor's executable. Never write a machine-specific path into the repository.

## Assets

- **Every asset has a `.meta` file holding its GUID.** References use the GUID, not the file name. A lost or copied `.meta` file silently breaks references or mixes up assets.
- **Move, rename and delete in the Unity Editor**, so the `.meta` file follows.
- **Serialization is Force Text**, so Git can compare and merge scenes and prefabs. An EditMode test guards this setting.
- **Git LFS stores binary files.** `.gitattributes` lists the types. If you add a new binary type, add it there before you commit the first file. Large binary `.asset` files such as terrain data are listed there one by one; all other `.asset` files stay text.

## Avoiding scene conflicts

- Build from **prefabs**. Two people can edit two prefabs without touching the same scene.
- Keep scenes **small and additive**. The open world will use one scene per region.
- Try things in `Assets/_Project/Sandbox/<developer>/`, then move the finished prefab out.
- Lock a shared scene before you edit it: [locking files](git.md#locking-files).
- Smart Merge combines scene changes that do not overlap. For real conflicts, use the `resolve-unity-conflict` skill.

## Connecting agents to Unity

Agents use the official Unity CLI to work with an open Editor: run commands, wait for compilation, and inspect the project.

| Part | Install |
|---|---|
| Unity CLI | `winget install Unity.CLI` |
| Unity plugin, Claude Code | `claude plugin marketplace add Unity-Technologies/unity-agent-plugin`, then `claude plugin install unity@unity-agent-plugin` |
| Unity plugin, Codex | `codex plugin marketplace add Unity-Technologies/unity-agent-plugin`, then `codex plugin add unity@unity-agent-plugin` |
| Pipeline package | Already in `Packages/manifest.json` |

While the Editor is open, the Pipeline package runs a local server that can execute code in it. Only run tools you trust on your machine.

Use `unity command` to work in an open Editor. Only `dev.py verify` can produce the merge status. `dev.py` starts the pinned editor directly and does not depend on the Unity CLI.

If you ever create a project with the CLI, pass `--no-cloud`. By default it creates a Unity Cloud project.

**Unity's MCP server is optional and not set up.** According to [Unity](https://unity.com/blog/unity-ai-mcp-how-to-get-started), it needs the AI Assistant package, a project connected to Unity Cloud, and a trial or subscription to Unity's AI tools. No workflow here may depend on it. Do not install other Unity MCP servers, because two tools controlling one Editor interfere with each other.
