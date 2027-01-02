---
title: 0007: Public repository
summary: The repository is public for now, because GitHub then enforces the merge rules for free.
tags: [github, workflow, privacy]
status: accepted
updated: 2027-01-01
paths: [.github/rulesets/]
---

# 0007: Public repository

**Context.** Merging without human approval ([0006](0006-merge-on-checks.md)) is only safe if GitHub enforces the two checks. On a Free plan, it enforces rulesets only on public repositories.

**Options**

- Public on Free: rules are enforced and it costs nothing, but everyone can see everything.
- Private with a paid plan: rules are enforced and the work stays private, but it costs money.
- Private on Free: nothing enforces the rules.

**Choice.** Public, for now. `en` chose this on 2026-12-31, and on 2027-01-01 that the [story](../knowledge/world/story.md) is public too, including its ending. Look at it again before adding art that should stay secret, or anything whose licence forbids publishing it.

**Consequences**

- Everything pushed is public, on every branch: code, art, story notes, session notes and commit emails. Making the repository private later does not remove copies that others already made.
- Never commit content whose licence forbids redistribution. That includes most Asset Store content, even free assets.
- Both developers commit with GitHub's private `noreply` address: [onboarding guide](../guides/onboarding.md).
- There is no licence file, so nobody else has been given permission to reuse the work.
