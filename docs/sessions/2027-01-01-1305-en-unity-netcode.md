---
title: Session 2027-01-01 13:05 en unity-netcode
summary: Measure Unity Netcode with the grapple movement at 100 and 200 ms of delay, using a dedicated server
tags: [session]
status: in-progress
updated: 2027-01-01
paths: [Packages/manifest.json, Assets/NetcodeConfig.asset]
---

# unity-netcode

Branch: `spike/en/unity-netcode`

## Goal

Measure Unity Netcode with the grapple movement at 100 and 200 ms of delay, using a dedicated server

## What changed

Installed Unity Netcode 7.3.0, which brings Entities 6.7.0 and Transport 6.7.0. Unity generated `Assets/NetcodeConfig.asset` and project settings files. In `NetcodeConfig`, the automatic bootstrap is off and `PhysicsRunMode` is `UserControlled`. No spike code exists yet.

## Evidence

- Unity 6000.7.1f1 imported the packages and exited with 0 after 99 s.
- The import log says that an Application Control policy blocked `NetCodeSourceGenerator.dll` (0x800711C7), and that Smart App Control blocked several DLLs in `Library/BurstCache/JIT`.
- With the package defaults, PlayMode fell to 9/12. With the two settings above: EditMode 29/29 and PlayMode 12/12 passed.
- Not tested: anything over a network.

## Decisions

None. The package is approved for this spike only.

## Failed approaches

Working with Smart App Control on. Without its source generator, Unity Netcode cannot generate the code that synchronizes ghosts.

Package defaults. The bootstrap starts network worlds whenever Play starts, and netcode then steps physics itself. Newly created colliders did not register, so players fell through floors and walls. Both settings were changed together, so which one is enough alone is not tested.

## Open problems

- Smart App Control has no exceptions for single files or folders. A human has to decide whether to turn it off on this machine.
- The pinned Editor has no Linux build support here, which the Proxmox server needs.

## Next step

Once Smart App Control is off, reimport the project, confirm that the log has no 0x800711C7, and run `PlayerMotor.Step` from `PredictionUpdate` with a server and two clients.
