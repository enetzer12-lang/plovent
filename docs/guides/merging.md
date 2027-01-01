---
title: Merging guide
summary: The two required checks, what they do and do not prove, and GitHub plan limits.
tags: [github, checks, merging]
status: current
updated: 2026-12-31
paths: [.github/, tools/devlib/policy.py, tools/devlib/verify.py]
---

# Merging guide

Nobody has to approve a pull request, so the checks are the only gate. Both must pass on the latest commit, and the branch must be up to date with `main`.

| Check | Runs where | Proves |
|---|---|---|
| `policy` | GitHub Actions, without Unity | Names, `.meta` files, GUIDs, LFS use, secrets, skills, docs index and session note are in order |
| `local/unity-verify` | A developer's machine | The project compiles in the Editor and the EditMode and PlayMode tests pass |

Run `python tools/dev.py verify --publish` last. The status belongs to one commit SHA, so any new commit needs a new run, including a docs commit or a merge of `main`. If a branch changes nothing under `Assets/`, `Packages/` or `ProjectSettings/`, the command passes in seconds without starting Unity, and the status text says so.

When `main` moves, other open pull requests must merge it and verify again. This costs a few minutes, but it catches two changes that only break together.

A pull request marked ready needs a session note with `status: done`. Drafts may have an unfinished note.

## Limits you should know

- **`local/unity-verify` is self-reported.** Anyone with write access can set any status. It guards against mistakes, not dishonesty. Running the same command in CI would close that gap.
- **A pull request can change the checks that judge it.** That is why changes to the checks need a human's yes. `policy` prints a note when a pull request touches them.
- **`verify` compiles for the Editor only.** Code inside `#if !UNITY_EDITOR` is first compiled by `dev.py build`, so build after changing platform-specific code.
- **The secret scan knows common formats only.** If a secret was ever pushed, revoke it. Deleting the file is not enough.
- **Hooks are not enforcement.** Anyone can skip them with one flag.

## GitHub plan

GitHub enforces rulesets on public repositories for free. On **private** repositories it needs a paid plan: Pro for a personal account or Team for an organization ([GitHub docs](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets)).

| Option | Merge rules enforced | Trade-off |
|---|---|---|
| Private with Pro or Team | Yes | Costs money |
| Public on Free | Yes | Everyone can see the code, art and history. Most Asset Store content may not be published |
| Private on Free | **No** | Only the hooks remain, and they can be skipped |

We use the second option for now: [decision 0007](../decisions/0007-public-repository.md).

The ruleset is stored in `.github/rulesets/main.json`. GitHub does not read that file by itself; an owner has to apply it, and apply it again after any change.

## Moving `local/unity-verify` to CI later

Run `python tools/dev.py verify` in a workflow on a runner with the pinned Unity version and a Unity licence stored as a secret. Then replace `local/unity-verify` with that job in the ruleset and in `tools/config.json`. Nothing else has to change.
