---
title: Session 2027-01-01 13:05 en unity-netcode
summary: Measure Unity Netcode with the grapple movement at 100 and 200 ms of delay, using a dedicated server
tags: [session]
status: in-progress
updated: 2027-01-01
paths: [Packages/manifest.json, Assets/NetcodeConfig.asset, Assets/_Project/Sandbox/en/LagSpike/]
---

# unity-netcode

Branch: `spike/en/unity-netcode`

## Goal

Measure Unity Netcode with the grapple movement at 100 and 200 ms of delay, using a dedicated server

## What changed

- Installed Unity Netcode 7.3.0, which brings Entities 6.7.0 and Transport 6.7.0. In `NetcodeConfig`, the automatic bootstrap is off, `PhysicsRunMode` is `UserControlled`, the tick rate is 50 like our fixed step, and `MaxConnectAttempts` is 10.
- `Assets/_Project/Sandbox/en/LagSpike/` runs the real `PlayerMotor.Step` from `PredictionUpdate`, with scripted players in a block city and a server that only simulates.
- `SpikeBuild.Windows` and `SpikeBuild.LinuxServer` build it. `measure.py 8x100` runs 8 players at 100 ms through a UDP proxy that adds delay, 5 ms of jitter and 2% loss each way.

## Evidence

All numbers come from separate processes on one Windows PC, 20 s per run after 5 s of warm-up.

| Run | Measured ping | Corrections over 1 mm | Largest | Per player down / up |
|---|---|---|---|---|
| 2 players, no delay | 17-28 ms | 0 | 0 | 6.8 / 8.2 KiB/s |
| 2 players, 100 ms | 111-116 ms | 0 | 0 | 7.3 / 8.0 KiB/s |
| 2 players, 200 ms | 201-215 ms | 0 | 0 | 7.6 / 7.9 KiB/s |
| 8 players, 100 ms | 113-121 ms | 2 of 6932 reconciles | 2 mm | 20.2 / 8.1 KiB/s |
| 8 players, 200 ms | 215-221 ms | 0 | 0 | 21.6 / 8.1 KiB/s |

- Control: with gravity 26 instead of 24 on the server only, 570 corrections over 1 mm appeared. So the measurement does notice errors.
- An earlier 2-player run at 100 ms had one correction of 6 mm.
- Replaying costs 9 to 11 movement steps per frame at 200 ms, about 5 microseconds each. The server spends about 7 microseconds per step.
- Joining: 32 of 32 joins worked at the first attempt with packets in order, 16 of them with 2% loss. With packets out of order, 2 of 16 needed a retry and 1 never joined.
- The Linux dedicated server builds without errors. Existing tests pass: EditMode 29/29, PlayMode 12/12.
- Not tested: a human playing, how other players look on screen, the Linux server running, a real network, players touching each other or moving creatures, and cheating.

## Decisions

None. The package is approved for this spike only.

## Failed approaches

- Smart App Control blocked Netcode's source generator. `en` turned it off.
- Package defaults: the bootstrap starts network worlds whenever Play starts, and netcode then steps physics itself. Newly created colliders did not register, so players fell through floors and walls. Both settings were changed together.
- `--loadNetworkSimulatorJsonFile` had no effect in the development build: ping stayed at 17 ms. The cause is unknown, so the proxy adds the delay instead.
- The first proxy shuffled packets, which broke handshakes. A client gives up for good after that, so the game has to connect again by itself.

## Open problems

- One join without delay or loss failed with `MaxConnectionAttempts` and did not happen again. The cause is unknown.
- Builds change `UniversalRenderPipelineGlobalSettings.asset`; `SpikeBuild` does not clean it up, so restore it with Git.
- The other options in decision 0005 have not been measured.

## Next step

Add a client that a person can play in this scene, start the Linux server on Proxmox, and play against it with 100 ms of delay.
