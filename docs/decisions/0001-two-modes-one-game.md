---
title: 0001: Two modes share one game
summary: Story and multiplayer are separate modes built on shared movement, combat and creatures.
tags: [architecture, modes]
status: accepted
updated: 2026-12-31
paths: [Assets/_Project/Story/, Assets/_Project/Networking/]
---

# 0001: Two modes share one game

**Context.** The game has a single-player story mode and a separate open-world multiplayer mode. Both need the same movement, combat and creatures, and there are only two developers.

**Options**

- Two separate projects: simple at first, but every improvement has to be made twice.
- One mode that is always online: one code path, but the story would depend on servers and network timing.
- Two modes over shared systems: one implementation of the hard parts, at the cost of discipline about what is shared.

**Choice.** Two modes over shared systems. Movement, combat and creatures live in `Game.Gameplay`. Quests, cutscenes and other story logic live in `Game.Story`. Sessions, replication and other network logic live in `Game.Networking`.

**Consequences**

- A shared system never asks which mode is running. Each mode configures it from the outside.
- Shared systems must work with any number of players, even while only the story mode exists.
- The multiplayer requirements shape the movement system early: [0005](0005-networking.md).
