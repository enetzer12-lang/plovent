---
title: 0005: Networking solution
summary: Unity Netcode with GhostObjects on a dedicated server, chosen after a spike with the grapple movement.
tags: [networking, multiplayer, grapple]
status: accepted
updated: 2027-01-01
paths: [Assets/_Project/Networking/, Packages/manifest.json]
---

# 0005: Networking solution

**Choice.** Unity Netcode 7.3.0 (`com.unity.netcode`) with GhostObjects, and the Linux build packages the server needs. `en` accepted it on 2027-01-01 after playing the spike. Photon Fusion 2, FishNet and the others were not tested, so this says that Netcode does what we need, not that it beat them.

**Context.** Grapple movement is fast, driven by physics, and depends on exact anchor points. Waiting for a server makes it feel slow, so each client must predict its own movement and correct small errors without visible jumps. This is the hardest technical risk in the project, and it shapes the movement system.

**What matters**

1. Grapple physics that feels immediate at 100 ms or more of delay.
2. Prediction and correction for swinging players, including near other players and moving creatures.
3. Authority: **a dedicated server decides the truth**, chosen by `en` on 2027-01-01. Players never host.
4. Hosting cost for a two-person team: `en` hosts the server on their own Proxmox machine, so the server has to build and run without a screen.
5. Player count per session: **at most 8**, set by `en` on 2027-01-01. `SessionRoster.MaxPlayers` holds the number.

## Options

Researched on 2026-12-31 from public sources. Check versions, licences and prices again before choosing.

| Option | Prediction and physics | Authority | Hosting |
|---|---|---|---|
| **Unity Netcode** (`com.unity.netcode`) with GhostObjects | Prediction with rollback and replay for normal GameObjects, for Unity 6000.7 and later. It is new, so there is little experience with it. Installs the Entities and Transport packages too | Server, or host | Your own servers or a player as host; relay services cost extra |
| **Unity Netcode** with entities only (formerly Netcode for Entities) | The same package and replication, including predicted physics, without the GameObject layer. Requires entities (ECS), which is a large change in how we write gameplay | Server | Same as above |
| **Photon Fusion 2** | Made for fast action games. Version 2.1 adds "Forecast Physics" | Server, host or shared | Photon's cloud: free up to 100 concurrent users, then paid. Dedicated servers cost extra |
| **FishNet** | Free built-in prediction, including rigidbodies | Server, or host | Your own servers, or a player as host |
| **Mirror** | Its documentation calls prediction experimental and advises against using it yet | Server, or host | Your own servers, or a player as host |
| **Own protocol on Unity Transport** | Exactly what the grapple needs, but we would write and debug all of it | Our choice | Our choice |

**Netcode for GameObjects** (`com.unity.netcode.gameobjects`) is a different package. Its objects have no rollback and replay, so it cannot meet the first two points above without building them ourselves.

Netcode went first because it keeps normal GameObjects and comes from the engine vendor.

## Result of the spike

Measured on 2027-01-01 on the branch `spike/en/unity-netcode`, which is never merged. Each client sent and received through a proxy that adds delay, 5 ms of jitter and 2% packet loss. The real `PlayerMotor.Step` ran in the prediction loop.

| | 8 scripted players in Borgo, 100 ms and 200 ms |
|---|---|
| Corrections over 1 mm | None, in one run of each |
| Bandwidth per player | 20 to 21 KiB/s down, 8 KiB/s up |
| Server, in a container with 2 cores | Under 10% of one core, 274 MB of memory |
| Replaying on the client | 7 to 11 movement steps per frame, under 10 microseconds each |
| Joining | All 8 at the first attempt |

- `en` played at 0, 100 and 200 ms and found the movement good at all three.
- With different gravity on the server only, 570 corrections appeared. So the measurement does notice errors.
- With packets out of order, 2 of 16 joins needed a second attempt and 1 never worked. The game has to try again by itself.
- Not tested: the internet, players touching each other, and cheating. Moving creatures came later: below.

## Result with creatures

Measured on 2027-01-01 with development builds on one PC, through the same kind of proxy. Eight bots at a time, for 45 to 130 s. The goal was the same creature within 1 cm for everyone at 100 ms.

| Delay, 2% loss | Bots | Largest difference in a creature's position | Corrected steps | Hits given and taken |
|---|---|---|---|---|
| 100 ms | Travelling | 5 mm | 14 of 102,000; 7 to 19 without creatures | None |
| 100 ms | Fighting, one joins late | 5 mm | 194 of 142,000 | Same on the server and every client |
| 60 ms | Fighting, two herds killed | 5 mm | 218 of 237,000 | Same |
| 100 ms | Fighting, with darts | 3 mm | 69 of 118,000 | Same |
| 200 ms | Fighting | 14 cm, always a guess | 451 of 175,000 | Two bots counted three hits that the server had not counted |

- Bandwidth per player was 24 to 29 KiB/s down and 8 KiB/s up. The server used 0.1 to 0.2 of a core on a desktop PC.
- The most common correction left is 7 cm, when a message gets lost while a bot reels in straight at a creature. Some come from commands that reached the server too late.
- In one run on a busy PC, corrections rose more than a hundredfold. The server combines steps when it falls behind, which is the likely cause. So give it a free core.
- Not tested: people, the internet, and the server's own machine.

## Consequences

- Keep the bootstrap of Netcode off and its `PhysicsRunMode` on `UserControlled`. With the defaults, players fell through floors, also in single player.
- Movement keeps its fixed steps, commands and explicit state, because Netcode replays them.
- Anything the server and the clients both simulate must be identical on both. Borgo builds its collision mesh while loading, and Linux and Windows get different values. Save one mesh and load it on both sides.
- In `LateUpdate`, draw the local player from the entity's `LocalToWorld`. `transform.position` still holds the last tick then, which looks choppy.
- Creatures are predicted objects, and the server decides them 0.2 s ahead, so clients know them before they need them: [how it works](../knowledge/creatures-and-combat.md#online).
- The server and the game must be the same version: [0008](0008-server-updates.md).

**Sources.** [GhostObjects announcement](https://discussions.unity.com/t/prediction-in-gameobject-netcode-ghostobjects-released/1741239), [Netcode for Entities: prediction](https://docs.unity3d.com/Packages/com.unity.netcode@6.5/manual/intro-to-prediction.html), [Photon pricing](https://blog.photonengine.com/multiplayer-pricing-made-simple/), [Fusion 2.1](https://gamedev.net/news/4301-photon-fusion-21-for-unity-is-now-stable/), [FishNet features](https://fish-networking.gitbook.io/docs/overview/readme/features), [Mirror: prediction](https://mirror-networking.gitbook.io/docs/manual/general/client-side-prediction)
