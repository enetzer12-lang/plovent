---
title: 0004: Separate saves
summary: Single-player saves and multiplayer persistence never share a format or storage.
tags: [architecture, saves]
status: accepted
updated: 2026-12-31
paths: []
---

# 0004: Separate saves

**Context.** Story saves are files on the player's computer, so players can edit them. Multiplayer progress has to be trustworthy, and its storage is not chosen yet.

**Options.** One shared save format, or two independent ones.

**Choice.** Two independent ones. Story saves belong to `Game.Story`, and multiplayer persistence to `Game.Networking`.

**Consequences**

- Editing a story save can never affect multiplayer.
- Each format can change without breaking the other. Each needs its own version number from its first release.
- Progress does not carry over between modes. Allowing that later would need a new decision.
- Save-format changes need a human's yes, because they can destroy players' progress.
