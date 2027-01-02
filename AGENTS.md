# Project rules for every agent and human

`plovent` is the temporary name of an original third-person action game: fast grapple-and-swing traversal, and fights against giant creatures with weak points. It has a single-player story mode and a separate open-world multiplayer mode. Two developers (`en`, `lm`) work on it with Claude Code and Codex.

This file is the only source of shared rules. Claude Code reads it through `CLAUDE.md`. Detail lives in the linked docs, and `docs/INDEX.md` lists them all.

## Commands

Run from the repository root. On macOS or Linux, use `python3`.

| Command | Use |
|---|---|
| `python tools/dev.py setup --developer <en\|lm>` | Configure a new clone |
| `python tools/dev.py doctor` | Find out what is wrong with this machine or clone |
| `python tools/dev.py session start` | Show the project state; runs automatically in new sessions |
| `python tools/dev.py check` | Run the fast policy checks |
| `python tools/dev.py verify` | Compile and run the Unity tests (`--publish` posts the merge status) |
| `python tools/dev.py build` | Package the game and smoke-test it |
| `python tools/dev.py release` | Publish the tagged version for players, only when a human asks |
| `python tools/dev.py server push --host <name>` | Try a server build: `docs/guides/server.md` |
| `python tools/dev.py playtest` | Make a playable build of the current prototype |
| `python tools/dev.py autoplay` | Play set routes automatically and check the measurements |
| `python tools/dev.py index` | Regenerate `docs/INDEX.md` |
| `python tools/dev.py sync-skills` | Copy `.agents/skills` to `.claude/skills` |
| `python tools/dev.py session wrapup` | End every session that changed files |

## Every new session

Follow the `session-start` skill before you answer the first message. Do it without being asked. A startup hook normally runs its first command for you; if you do not see that output, run `python tools/dev.py session start` yourself.

## Skills

Use the matching skill instead of improvising. Edit only `.agents/skills/`; `.claude/skills/` is generated.

- `session-start`: at the start of every session, by default
- `session-wrapup`: before ending a session that changed files
- `open-pr`: to open, update or merge a pull request
- `resolve-unity-conflict`: for conflicts in scenes, prefabs, assets or `.meta` files
- `change-gameplay`: to change how the game plays or feels
- `build-game`: to produce a packaged build
- `record-decision`: when a project decision is made or changed

## Hard rules

**Originality**
- Everything is original. Never use names, designs, logos, story beats or audio from an existing franchise, including in placeholders, commits, branch names and asset names.
- Before you invent or name anything that players see or read, check it against `docs/knowledge/world/overview.md`. If it does not fit, change the world docs in the same pull request, or drop the idea.

**Git** (reasons: `docs/guides/git.md`)
- Never commit or push to `main`. Work on `<type>/<developer>/<slug>` and merge through a pull request.
- One agent, one branch, one worktree. Never share a working folder with another running agent.
- Open a draft pull request as soon as work starts.
- Update a branch by merging `main` into it. Never force-push a branch someone else has used.
- Use Conventional Commits. Agent-assisted commits end with a trailer naming the agent, such as `Co-Authored-By: Codex <noreply@openai.com>`.
- Never skip hooks with `--no-verify`, and never weaken a check to make it pass.

**Unity** (reasons: `docs/guides/unity.md`)
- Use exactly the version in `ProjectSettings/ProjectVersion.txt`.
- Never write or edit a GUID or a `.meta` file by hand. Create, move, rename and delete assets in the Editor or with an Editor script.
- Commit every asset together with its `.meta` file.
- Run `git lfs lock <path>` before editing a shared scene or a binary asset.
- Put experiments in `Assets/_Project/Sandbox/<developer>/`. Nothing else may reference that folder.
- Never close or kill a human's Unity Editor.

**Architecture** (reasons: `docs/decisions/`)
- `Game.Core` holds rules and state. It never depends on Presentation, Story or Networking.
- Player input becomes commands, the simulation consumes commands, and visuals read state.
- Never assume there is exactly one local player.
- Story-only logic stays in `Game.Story`, and multiplayer-only logic in `Game.Networking`.
- Unity Netcode is the only networking package: `docs/decisions/0005-networking.md`. Nothing outside `Game.Networking` may depend on it.

**Knowledge**
- Project facts go in this repository, never only in an agent's private memory.
- Update or replace outdated docs. Do not append contradictions.
- Never write secrets or personal data anywhere in the repository, or ask anyone to paste them into a chat.

**Honesty**
- Never claim a check passed unless you ran it and saw the output. Say what you did not test.

## Merging

You may merge your own pull request once `policy` and `local/unity-verify` are both green. `local/unity-verify` belongs to one exact commit, so publish it last. Details and limits: `docs/guides/merging.md`.

## Ask a human first

These need an explicit yes, even when every check is green:

- Unity upgrades, and new or updated packages
- render pipeline or project settings changes
- save-format or network-protocol changes
- bulk asset moves or deletes
- changes to the checks themselves: `tools/`, `.githooks/`, `.github/`, `.gitattributes`
- release tags, repository settings, invitations, and anything that costs money
