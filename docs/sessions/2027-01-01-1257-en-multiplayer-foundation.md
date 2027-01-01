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
- The networking decision records the limit of 8, and no longer says that GhostObjects belong to Netcode for GameObjects.

## Evidence

- Unity 6000.7.1f1, run through `verify.run_tests`: EditMode 33/33 and PlayMode 13/13 passed.
- `python tools/dev.py check` passed.
- Not tested: anything over a network. No networking package is installed, and nothing uses the roster yet.

## Decisions

At most 8 players per session, on a dedicated server that `en` hosts on Proxmox. Unity Netcode 7.3.0 is approved for the spike only; the final choice is still open: [0005](../decisions/0005-networking.md).

## Failed approaches

None.

## Open problems

- Smart App Control in Windows blocks the unsigned DLLs that Unity's Burst compiler generates, in the Editor and in builds.
- The pinned Editor has no Linux build support installed here, which a Linux server needs.

## Next step

Create a `spike/` branch, install `com.unity.netcode` 7.3.0 there and run `PlayerMotor.Step` from `PredictionUpdate` with two players.
