# plovent

`plovent` is a temporary, meaningless name for an original third-person action game: fast grapple-and-swing movement, and fights against giant creatures whose weak points you have to reach. A single-player story mode and an open-world multiplayer mode are planned.

**Play it:** download [Plovent.exe](https://github.com/enetzer12-lang/plovent/releases/latest/download/Plovent.exe) for 64-bit Windows 10 or 11. It updates itself.

**State:** a single-player movement prototype in one city. See [docs/STATUS.md](docs/STATUS.md).

## Quick start

On a new computer, follow [the onboarding guide](docs/guides/onboarding.md). If you already have Git, Git LFS, GitHub CLI, Python and the right Unity version:

```sh
python tools/dev.py setup --developer <en|lm>
python tools/dev.py doctor
```

Then open this folder in Unity Hub and load `Assets/_Project/Scenes/Bootstrap.unity`.

## Where things are

| Path | Content |
|---|---|
| [AGENTS.md](AGENTS.md) | The rules, for humans, Claude Code and Codex alike |
| [docs/INDEX.md](docs/INDEX.md) | Every guide, decision, fact and session note |
| `Assets/_Project/` | The game |
| `tools/dev.py` | One entry point for setup, checks, tests and builds |
| `.agents/skills/` | Shared agent workflows |
