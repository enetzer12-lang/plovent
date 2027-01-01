---
title: Project status
summary: Current milestone, priorities and known breakage.
tags: [status]
status: current
updated: 2027-01-01
paths: []
---

# Project status

**Milestone:** foundation. The repository, Unity project, tooling, docs and GitHub merge rules are in place. The first gameplay is a grapple movement prototype, tuned with `en` over several playtests: [how it works](knowledge/grapple-movement.md), [how to play and measure it](guides/playtesting.md). The [Borgo city](sessions/2027-01-01-1301-en-borgo-valley.md), in `Assets/_Project/Prototypes/Borgo/`, uses the same controls for rooftop traversal with a [courier animated from the movement](knowledge/courier-animation.md) across a 500 m square city and countryside. It is what the packaged game opens, and players get it as [one self-updating file](guides/packaging.md#the-one-file-players-download). The newest version is on the [release page](https://github.com/enetzer12-lang/plovent/releases/latest); nobody has tried one on a second computer yet.

**Priorities**

1. `lm` has write access. Continue with [local setup](guides/onboarding.md#2-install-the-tools).
2. Build multiplayer with Unity Netcode: at most 8 players on a dedicated server that `en` hosts, which [updates itself](decisions/0008-server-updates.md) from releases. The [spike](decisions/0005-networking.md#result-of-the-spike) is done.

**Known breakage:** none.

**Open decisions:** the game's real name.
