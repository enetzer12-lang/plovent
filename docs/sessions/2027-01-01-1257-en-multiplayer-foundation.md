---
title: Session 2027-01-01 12:57 en multiplayer-foundation
summary: Set up the multiplayer foundation for up to 8 players per session
tags: [session]
status: done
updated: 2027-01-01
paths: [Assets/_Project/Networking/, Assets/_Project/Modes/, tools/server/, tools/devlib/server.py]
---

# multiplayer-foundation

Branch: `feat/en/multiplayer-foundation`

## Goal

Set up the multiplayer foundation for up to 8 players per session

## What changed

- Online play works in Borgo. `NetworkSession` runs the dedicated server or joins one, `NetworkedPlayer` steps the shared movement rules, and `OnlineMode` in the new `Game.Modes` adds the join panel (Esc) and shows the players. Online, the scene's own courier, camera and controls stay; only the network steps the player.
- Players need a shared password, which `en` chose over a list of approved players. `SessionPassword` proves it without sending it, in Netcode's approval step, so nobody gets a player or sees others before that.
- The server refuses a ninth player and other game versions, and drops players who vanish after 10 seconds.
- `dev.py build --server` builds the Linux server, `dev.py server install|push` puts it on a machine, and `dev.py release` now publishes it with the game: [server guide](../guides/server.md).
- The updater on the server installs releases by itself, warns players, and goes back if a version does not start. `ServerStatus` and `RestartNotice` are the game's side of it.
- The new courier animation from `main` also shows online. It gets the last two steps of each player.
- `aot-server` runs it as the systemd service `plovent-server`, as the user `plovent`, from `/opt/plovent/current`. It starts after a reboot. `unattended-upgrades` installs Debian's security updates there, and only those.
- In development builds, `-join <address>`, `-serve`, `-port`, `-bot` and `-pretend-version` start tests without clicking.
- `SessionRoster` in `Game.Networking` holds at most 8 players, gives each a fixed slot, refuses a ninth and reuses freed slots.
- `PlayerSimulation.RemovePlayer` takes a player out. Ids now come from a counter, because ids from the list length repeated after someone left.
- `en` accepted Unity Netcode 7.3.0, so it is installed with the Linux build packages and the settings tested in the spike. [0008](../decisions/0008-server-updates.md) says how the server gets updates.
- The networking decision records the limit of 8, and no longer says that GhostObjects belong to Netcode for GameObjects.

## Evidence

- Unity 6000.7.1f1, run through `verify.run_tests`: EditMode 37/37 passed, and PlayMode 24/25. The one not run is `CourierFilm.Film`, which only runs by name.
- `python tools/dev.py check` passed.
- 8 bots against the server on `aot-server`, with 100 ms of added delay and 2% loss: all joined at the first attempt, no corrections over 1 mm in about 20,000 replayed ticks each. The same on one PC: one bot had 16 corrections, 5 mm at most.
- In the same runs, a ninth player, a wrong password, a missing password and a client with another version were refused with the right message, and a killed client was removed and its slot used again.
- The server used 344 MB of memory at most.
- The 9 updater tests passed on `aot-server`. They are skipped on Windows.
- Practice updates on `aot-server`, with releases that existed only there: with a bot online, 0.2.0 waited the full grace time of 20 seconds and then started. A 0.2.1 that never reported itself was replaced by 0.2.0 after 20 seconds.
- The server came back by itself after a reboot.
- Not tested: a person playing this version online, the password box on screen, the internet, a real release with a server in it, and the real 15 minutes of grace time.

## Decisions

At most 8 players per session, on a dedicated server that `en` hosts on Proxmox. Unity Netcode 7.3.0 is accepted: [0005](../decisions/0005-networking.md).

## Failed approaches

- After building the Linux server, the Editor itself defines `UNITY_SERVER`. Borgo then started as a server in the tests, with no local player. `OnlineMode` checks `!UNITY_EDITOR` too.
- `ClientServerBootstrap.CreateClientWorld` connects by itself to port 7979, and `CreateServerWorld` listens there, so the real connection failed. `NetworkSession` sets `AutoConnectPort` to 0.
- Netcode reports a wrong game version as `InvalidRpc`, or as `ClosedByRemote` if the server notices first, and not as `BadProtocolVersion`.

## Open problems

- One shared password cannot shut out a single person, and the traffic is not encrypted. Keep the server in a private network.
- Creatures from pull request 11 only run on each player's own computer. Online, the server has to run them.
- Borgo still builds its collision mesh separately on both sides, with slightly different values.
- Smart App Control in Windows blocks the unsigned DLLs that Unity's Burst compiler generates, and Netcode's source generator. `en` turned it off; `lm` may have to as well.
- A release now needs the Linux build modules in the pinned Editor. `lm` does not have them yet.
- A player who loses the connection keeps the slot for 10 seconds, so a quick return to a full server is refused.

## Next step

Have `en` start the newest build in `Builds/Windows64/`, press Esc, join with a second player, and judge the join panel and how both couriers look when running, swinging and landing.
