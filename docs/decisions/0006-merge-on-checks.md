---
title: 0006: Merge on passing checks
summary: Pull requests merge without human approval when two checks pass.
tags: [github, workflow]
status: accepted
updated: 2026-12-31
paths: [.github/, tools/devlib/verify.py]
---

# 0006: Merge on passing checks

**Context.** Two developers in different places work with agents that produce changes quickly. Waiting for approval would stall them, but unchecked changes would break `main`.

**Options**

- Require a human approval: safest, but each developer waits for the other.
- Require Unity tests in CI: trustworthy, but needs a runner and a Unity licence there, which costs time and perhaps money.
- Require a light CI check plus a result reported from a developer's machine: works today and costs nothing, but the result rests on trust.

**Choice.** The third, with scripts that CI can call unchanged later. Some changes still need a human's yes, and [AGENTS.md](../../AGENTS.md) lists them.

**Consequences.** How it works and where its limits are: [merging guide](../guides/merging.md). Three details were settled during setup:

- `verify --publish` runs last in a session, because committing the session note creates a new SHA.
- Branches without Unity changes pass `verify` without running Unity.
- Release builds run the tests themselves, because a squash merge creates a commit that was never tested.
