---
title: Project status
summary: Current milestone, priorities and known breakage.
tags: [status]
status: current
updated: 2027-01-01
paths: []
---

# Project status

**Milestone:** foundation. The repository, Unity project, tooling, docs and GitHub merge rules are in place. The first gameplay is a grapple movement prototype, tuned with `en` over several playtests: [how it works](knowledge/grapple-movement.md), [how to play and measure it](guides/playtesting.md). The [Borgo city](sessions/2027-01-01-1301-en-borgo-valley.md), in `Assets/_Project/Prototypes/Borgo/`, uses the same controls for rooftop traversal with a [courier animated from the movement](knowledge/courier-animation.md) across a 500 m square city and countryside. The packaged game starts in a [main menu](screenshots/main-menu.jpg) with Free Roam and Multiplayer, and both open this city. There eight giant creatures of [four kinds](knowledge/creature-kinds.md) roam and [can be fought](knowledge/creatures-and-combat.md). Players get the game as [one self-updating file](guides/packaging.md#the-one-file-players-download). The newest version is on the [release page](https://github.com/enetzer12-lang/plovent/releases/latest); nobody has tried one on a second computer yet.

Borgo can also be played online by up to 8 people, with a shared password, on a [dedicated server](guides/server.md) that `en` hosts. Everyone there fights [the same creatures](knowledge/creatures-and-combat.md#online). Players can also [fight one another](knowledge/creatures-and-combat.md#player-against-player). Two or more compete in [matches](knowledge/online-matches.md) for points. Alone and online, players choose [weapons and perks](knowledge/loadouts.md). Gadgets, looks and names [come next](knowledge/gadgets-and-looks-plan.md). So far only bots have tested it.

**Priorities**

1. `lm` has write access. Continue with [local setup](guides/onboarding.md#2-install-the-tools).
2. Have people play online, with the creatures, and fix what feels wrong.

**Known breakage:** none.

**Universe and story:** [the world in one page](knowledge/world/overview.md). Nothing of the story mode is built yet.

**Open decisions:** the game's real name.
