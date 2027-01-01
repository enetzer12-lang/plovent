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
- `Assets/_Project/Sandbox/en/LagSpike/` runs the real `PlayerMotor.Step` from `PredictionUpdate`, with scripted players and a server that only simulates.
- The map is the Borgo valley. `SpikeBuild` copies `Borgo.unity` at every build, without its single-player session. The first runs used a generated block city instead.
- `SpikeBuild.Windows` and `SpikeBuild.LinuxServer` build it. `measure.py 8x100` runs 8 players at 100 ms through a UDP proxy that adds delay, 5 ms of jitter and 2% loss each way.

- `python Assets/_Project/Sandbox/en/LagSpike/play.py 100 3` opens a client to play at 100 ms with 3 bots. It connects to the SSH host `aot-server`, where the systemd unit `aot-spike` runs the server as the user `aot`. The unit is transient: it is gone after a reboot.
- `PlayerSimulation.Present` and `CourierMotion.Bind` exist for this spike only.
- Building for Linux made Unity add `com.unity.toolchain.win-x86_64-linux`, two Linux SDK packages and their base package. `en` approved keeping them on this spike branch.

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
- On the Proxmox container (Debian 13, 2 cores, 2 GB), 8 players at 118-120 ms: no corrections over 1 mm, every join at the first attempt, 2.1 s of CPU time in 30 s, 182 MB of memory at most.
- On Borgo with the server in the container, 8 players at 100 and at 200 ms, one run each: no corrections over 1 mm, every join at the first attempt, 20 to 21 KiB/s down and 8 KiB/s up per player. The server used 2.4 s of CPU time per run and 274 MB of memory at most.
- The Borgo collision mesh is not bit-identical: both sides have 53,348 vertices, but the Linux server's hash differs from the Windows clients'. The size of the difference was not measured. It caused no corrections in these runs.
- The playable client connected to that server with 3 bots at 117 ms and drew Borgo and the other couriers on their lines.
- The Linux dedicated server builds without errors. Existing tests pass: EditMode 29/29, PlayMode 17/17 after merging `main`, including the Borgo tests.
- `en` played on Borgo at 0, 100 and 200 ms: the movement feels good at all three, but the courier looked choppy.
- The choppy courier came from the spike. `SpikeTrace` recorded 240 frames per second with a bot as the local player: the drawn body stood still in 79% of frames, then jumped. After the fix, 0%. Other players were already even. `en` has not tried the fix yet.
- Not tested: play over the internet, players touching each other or moving creatures, and cheating.

## Decisions

None. The package is approved for this spike only.

## Failed approaches

- Smart App Control blocked Netcode's source generator. `en` turned it off.
- Package defaults: the bootstrap starts network worlds whenever Play starts, and netcode then steps physics itself. Newly created colliders did not register, so players fell through floors and walls. Both settings were changed together.
- `--loadNetworkSimulatorJsonFile` had no effect in the development build: ping stayed at 17 ms. The cause is unknown, so the proxy adds the delay instead.
- The first proxy shuffled packets, which broke handshakes. A client gives up for good after that, so the game has to connect again by itself.

- Reading the local player's `transform.position` in `LateUpdate` gives the last tick, not the smoothed position. Netcode smooths the entity's `LocalToWorld` before `LateUpdate`, but copies it to the transform only in `PresentationSystemGroup`, afterwards. Read `LocalToWorld` there, as `SpikePlayer.DrawnPosition` does.

## Open problems

- A client that disappears without disconnecting stays in the world for up to 30 seconds and keeps repeating its last input.
- Nothing stops a client with an older map or older movement rules from joining. The real version needs a version check.
- One join without delay or loss failed with `MaxConnectionAttempts` and did not happen again. The cause is unknown.
- Builds change `UniversalRenderPipelineGlobalSettings.asset`; `SpikeBuild` does not clean it up, so restore it with Git.
- Borgo generates its collision mesh at load, and the result depends on the platform. The real version should load one saved mesh on both sides.
- The other options in decision 0005 have not been measured.

## Next step

Have `en` check the courier again with `play.py`, and decide on decision 0005. Then write the result there.
