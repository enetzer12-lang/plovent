---
title: Git guide
summary: Branches, commits, worktrees, file locks and how to recover from mistakes.
tags: [git, lfs, worktrees]
status: current
updated: 2026-12-31
paths: [.githooks/, tools/devlib/hooks.py]
---

# Git guide

The rules are in [AGENTS.md](../../AGENTS.md). This guide explains why they exist and how to follow them.

## Branches

Names look like `<type>/<developer>/<slug>`, for example `feat/en/grapple-aim`. The name shows what the work is and who to ask about it.

- **Keep branches short-lived.** Aim to merge within about three days. Unity scenes are hard to merge, and the difficulty grows with time.
- **One purpose per branch.** A branch that does two things cannot be reverted cleanly.
- **Open a draft pull request at once.** It is the only place the other developer and their agents can see which files are in use. `session start` reads it and stops on an overlap.
- **Merge `main` into your branch; do not rebase shared work.** Rewriting commits someone else has pulled duplicates or loses work.
- **Squash-merge.** `main` then has one commit per pull request, which makes history readable and reverts simple.
- **Undo a bad merge with GitHub's Revert button.** It opens a revert pull request and keeps history intact.

## Commits

Use [Conventional Commits](https://www.conventionalcommits.org/): `feat(grapple): add aim assist`. Allowed types are in `tools/config.json`. Agent-assisted commits name the agent in a trailer, so a strange change can be traced to how it was made:

```text
Co-Authored-By: Codex <noreply@openai.com>
```

## Hooks

`setup` points Git at `.githooks/`. The hooks block commits and pushes to `main`, check messages, run `dev.py check`, and refuse to push Unity changes without a session note. They also call Git LFS, because a custom hooks path disables the hooks LFS would install.

Hooks run on your machine and can be bypassed. They catch mistakes early, but they are not protection: [merging guide](merging.md).

## Worktrees for parallel agents

Two agents in one folder overwrite each other's files and share one Unity project lock. Give each its own worktree next to the main folder:

```sh
git fetch origin
git worktree add ../plovent-aim -b feat/en/grapple-aim origin/main
git worktree remove ../plovent-aim    # after merging
```

Each worktree needs its own Unity `Library/` folder. Unity rebuilds it the first time you open the project. The empty project already needs about 1 GB, and this grows with every asset. Settings from `setup` are shared by all worktrees of a clone.

## Locking files

Scenes and binary files cannot be merged reliably, so reserve them first:

```sh
git lfs lock Assets/_Project/Scenes/Bootstrap.unity
git lfs locks                 # who holds what
git lfs unlock Assets/_Project/Scenes/Bootstrap.unity
```

- File types marked `lockable` in `.gitattributes` are **read-only** on disk until you lock them. If Unity says it cannot save a scene, you probably have not locked it.
- New files become read-only after their first commit.
- Unlock after your pull request merges, not before. Otherwise the other developer starts from the old version.
- If someone forgot a lock, ask them first. `git lfs unlock --force <path>` is the last resort.
- Sandbox folders need no locks.
- Locks live on GitHub, so they need the remote repository.

## LFS storage and bandwidth

GitHub Free and Pro both include 10 GiB of LFS storage and 10 GiB of bandwidth a month for the repository owner. Team includes 250 GiB of each. Every version of a file counts towards storage, and every download counts towards bandwidth, including your friend's clones. Check usage in GitHub under **Settings > Billing and licensing**. Current numbers: [GitHub's LFS billing page](https://docs.github.com/en/billing/concepts/product-billing/git-lfs).

To save both, commit finished art instead of every iteration. The `policy` workflow never downloads LFS files.
