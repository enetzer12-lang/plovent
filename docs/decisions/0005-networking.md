---
title: 0005: Networking solution
summary: Open. Compares networking options for fast grapple physics, and defines the spike that decides.
tags: [networking, multiplayer, grapple]
status: open
updated: 2027-01-01
paths: [Assets/_Project/Networking/, Packages/manifest.json]
---

# 0005: Networking solution

**Status: open.** Do not install a networking package outside a `spike/` branch until this is accepted. On 2027-01-01 `en` approved Unity Netcode 7.3.0, with the Entities and Transport packages it needs, for the spike.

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

Current leaning, not a decision: test Unity Netcode with GhostObjects first, because it keeps normal GameObjects and comes from the engine vendor. Checked on 2027-01-01 in the documentation of version 7.3.0: `PredictionUpdate` runs once per tick and again for each replayed tick, which suits `PlayerMotor.Step`, and a player can host only in "single world" mode. Nothing has been run yet. Test Photon Fusion 2 or FishNet second. Mirror looks unsuitable while its prediction is experimental.

## How we decide

Run a small `spike/` branch **before the movement system counts as finished**. It is never merged.

1. Two clients and one server, in one grey-box scene. Repeat the bandwidth and CPU measurements with 8 players.
2. Each player swings with a minimal grapple driven by commands ([0003](0003-input-as-commands.md)).
3. Simulate 100 ms and 200 ms of round-trip delay with 2% packet loss.
4. For each option, record: how the local swing feels, the size and frequency of visible corrections, how the other player looks, CPU time spent replaying, bandwidth per player, and how much code it needed.
5. Write the results here, then have a human accept one option.

**Consequences while open.** Movement work may start in single player, but it must use fixed steps, commands and explicit state, so any option above can still drive it.

**Sources.** [GhostObjects announcement](https://discussions.unity.com/t/prediction-in-gameobject-netcode-ghostobjects-released/1741239), [Netcode for Entities: prediction](https://docs.unity3d.com/Packages/com.unity.netcode@6.5/manual/intro-to-prediction.html), [Photon pricing](https://blog.photonengine.com/multiplayer-pricing-made-simple/), [Fusion 2.1](https://gamedev.net/news/4301-photon-fusion-21-for-unity-is-now-stable/), [FishNet features](https://fish-networking.gitbook.io/docs/overview/readme/features), [Mirror: prediction](https://mirror-networking.gitbook.io/docs/manual/general/client-side-prediction)
