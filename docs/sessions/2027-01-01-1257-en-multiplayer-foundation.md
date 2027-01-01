---
title: Session 2027-01-01 12:57 en multiplayer-foundation
summary: Set up the multiplayer foundation for up to 8 players per session
tags: [session]
status: in-progress
updated: 2027-01-01
paths: [Assets/_Project/Networking/, Assets/_Project/Gameplay/PlayerSimulation.cs]
---

# multiplayer-foundation

Branch: `feat/en/multiplayer-foundation`

## Goal

Set up the multiplayer foundation for up to 8 players per session

## What changed

- `SessionRoster` in `Game.Networking` holds at most 8 players, gives each a fixed slot, refuses a ninth and reuses freed slots.
- `PlayerSimulation.RemovePlayer` takes a player out. Ids now come from a counter, because ids from the list length repeated after someone left.
- `en` accepted Unity Netcode 7.3.0, so it is installed with the Linux build packages and the settings tested in the spike. [0008](../decisions/0008-server-updates.md) proposes how the server gets updates.
- The networking decision records the limit of 8, and no longer says that GhostObjects belong to Netcode for GameObjects.

## Evidence

- Unity 6000.7.1f1, run through `verify.run_tests`: EditMode 33/33 and PlayMode 18/18 passed with Netcode installed and `main` merged.
- `python tools/dev.py check` passed.
- Not tested: anything over a network on this branch. Nothing uses Netcode or the roster yet.

## Decisions

At most 8 players per session, on a dedicated server that `en` hosts on Proxmox. Unity Netcode 7.3.0 is accepted: [0005](../decisions/0005-networking.md).

## Failed approaches

None.

## Open problems

- Smart App Control in Windows blocks the unsigned DLLs that Unity's Burst compiler generates, and Netcode's source generator. `en` turned it off; `lm` may have to as well.
- Building or testing for a Linux server needs the Linux build modules in the pinned Editor.

## Next step

Build the dedicated server and the join screen on `SessionRoster`, with Borgo as the map. Load one saved collision mesh on both sides.
