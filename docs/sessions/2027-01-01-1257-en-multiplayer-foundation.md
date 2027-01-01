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

- Online play works in Borgo. `NetworkSession` runs the dedicated server or joins one, `NetworkedPlayer` steps the shared movement rules, and `OnlineMode` in the new `Game.Modes` adds the join panel (Esc) and shows the players. Online, the scene's own courier, camera and controls stay; only the network steps the player.
- The server refuses a ninth player and other game versions, and drops players who vanish after 10 seconds.
- `BuildCommand` has a `server` profile for Linux. `tools/` cannot build or publish it yet.
- `aot-server` runs it as the systemd service `plovent-server`, as the user `plovent`, from `/opt/plovent/current`. It starts after a reboot.
- In development builds, `-join <address>`, `-serve`, `-port`, `-bot` and `-pretend-version` start tests without clicking.
- `SessionRoster` in `Game.Networking` holds at most 8 players, gives each a fixed slot, refuses a ninth and reuses freed slots.
- `PlayerSimulation.RemovePlayer` takes a player out. Ids now come from a counter, because ids from the list length repeated after someone left.
- `en` accepted Unity Netcode 7.3.0, so it is installed with the Linux build packages and the settings tested in the spike. [0008](../decisions/0008-server-updates.md) proposes how the server gets updates.
- The networking decision records the limit of 8, and no longer says that GhostObjects belong to Netcode for GameObjects.

## Evidence

- Unity 6000.7.1f1, run through `verify.run_tests`: EditMode 33/33 and PlayMode 19/19 passed.
- `python tools/dev.py check` passed.
- 8 bots against the server on `aot-server`, with 100 ms of added delay and 2% loss: all joined at the first attempt, no corrections over 1 mm in about 20,000 replayed ticks each. The same on one PC: one bot had 16 corrections, 5 mm at most.
- In the same runs, a ninth player and a client with another version were refused with the right message, and a killed client was removed and its slot used again.
- The server used 295 MB of memory at most.
- Not tested: a person playing online, the join panel by hand, the internet, and a reboot of the server.

## Decisions

At most 8 players per session, on a dedicated server that `en` hosts on Proxmox. Unity Netcode 7.3.0 is accepted: [0005](../decisions/0005-networking.md).

## Failed approaches

- After building the Linux server, the Editor itself defines `UNITY_SERVER`. Borgo then started as a server in the tests, with no local player. `OnlineMode` checks `!UNITY_EDITOR` too.
- Netcode reports a wrong game version as `InvalidRpc`, or as `ClosedByRemote` if the server notices first, and not as `BadProtocolVersion`.

## Open problems

- `aot-server` cannot look up internet names: it inherits the DNS of a Tailscale host without being on Tailscale. Security updates and the updater need this fixed first.
- Anyone who can reach the server can join. Do not open it to the internet before there is a check.
- Borgo still builds its collision mesh separately on both sides, with slightly different values.
- Smart App Control in Windows blocks the unsigned DLLs that Unity's Burst compiler generates, and Netcode's source generator. `en` turned it off; `lm` may have to as well.
- Building or testing for a Linux server needs the Linux build modules in the pinned Editor.

## Next step

Have `en` play online and judge the join panel, the courier and other players. Then build the updater from [0008](../decisions/0008-server-updates.md).
