---
title: Session 2026-12-31 23:52 en fresh-clone-clean
summary: Keep a fresh clone clean after Unity's first import, and prove the GitHub workflow with this pull request
tags: [session]
status: done
updated: 2027-01-01
paths: [Assets/_Project/Editor/BuildCommand.cs]
---

# fresh-clone-clean

Branch: `fix/en/fresh-clone-clean`

## Goal

Keep a fresh clone clean after Unity's first import, and prove the GitHub workflow with this pull request

## What changed

- `UniversalRenderPipelineGlobalSettings.asset` is committed with an empty runtime list, and `BuildCommand.cs` empties it again after every build.
- A new EditMode test, `RenderPipelineGlobalSettings_HaveNoBuildOnlyData`, guards this.
- `docs/STATUS.md` and `docs/knowledge/tooling-gotchas.md` are up to date with the live GitHub repository.

## Evidence

On GitHub, before this pull request:

- The public repository and the ruleset exist. The `policy` workflow passed on the bootstrap commit.
- `git lfs lock` and `git lfs unlock` worked on `Bootstrap.unity`.
- An LFS image uploaded from one clone and downloaded into another with the same SHA-256. The trial branch is deleted.

The bug and the fix:

- In a fresh clone of `412265d`, all tests passed but `verify` failed, because Unity had changed the asset.
- On `d902c31`, with the new test and without the fix, `verify --publish` reported `EditMode: 8/9 passed` and posted a failure for that commit.
- GitHub then refused to merge the pull request (HTTP 405) and refused to move `main` to that commit (HTTP 422).
- In a fresh clone of the fix, `e39c847`: EditMode 9/9, PlayMode 1/1, and a development build with its smoke test passed. The tree was clean after each step.
- A development build in the original clone also left no changes.

Agents:

- A new Claude Code session listed the six skills, the hard rules, the merge checks and the project status from the repository alone.
- A new Codex session listed the same skills, rules and merge checks from its loaded instructions. It needed another model (`-m`), because the configured one was refused for this account. Its read-only file command failed with `code-mode host closed its stdout`, so Codex reading `docs/` was not proven.

## Decisions

None.

## Failed approaches

- Committing everything the first build changed. That is right for the shader prefiltering values, but not for the runtime list, which only exists during a build.

## Open problems

- A release build was not repeated after this fix. It uses the same build command as the development build.
- Not tested: macOS and Linux.

## Next step

`lm` follows `docs/guides/onboarding.md`. Meanwhile, `en` can start the first gameplay branch, a single-player grapple movement prototype in a grey-box scene:
`python tools/dev.py session start --type feat --slug grapple-prototype --goal "Prototype single-player grapple movement in a grey-box scene"`
