---
title: Session 2027-01-01 10:28 en grapple-prototype
summary: Prototype single-player grapple movement in a grey-box scene: run, jump, two grapple lines and swinging
tags: [session]
status: in-progress
updated: 2027-01-01
paths: []
---

# grapple-prototype

Branch: `feat/en/grapple-prototype`

## Goal

Prototype single-player grapple movement in a grey-box scene: run, jump, two grapple lines and swinging

## What changed

- Movement as commands, state and a pure step function: run, jump, two independent grapple lines, swinging and reeling in.
- Input, third-person camera, body and line drawing, and a throwaway HUD.
- New input actions `GrappleLeft`, `GrappleRight` and `Respawn`. Existing actions and bindings are unchanged.
- Grey-box scene `Assets/_Project/Sandbox/en/GrapplePrototype.unity`.
- Nine EditMode and four PlayMode tests.
- After `en` first played it: WASD and arrow keys now widen or tighten a corner while on a line, and builds start fullscreen with F11 for a window.

## Evidence

- EditMode 18/18 and PlayMode 5/5 passed while developing. The official result is the `local/unity-verify` status on the last commit.
- The random-input test first failed: the player passed through a wall. After the fix, 1.2 million further random steps in a closed room had no escapes, at about 1.5 microseconds per step.
- A temporary build played the scene with simulated mouse and keyboard: it ran, swung, crossed the 90 m gap without a floor, used both lines at once and respawned, without exceptions. Screenshots looked right.
- Not tested: a person playing it, a gamepad, and the scene inside an Editor window.

- Steering, with the view following the flight, simulated for one second at 30 m/s while reeling around a corner: 121 degrees without input, 120 when steering away before the change, 53 after it, at 54 instead of 55 m/s. Two new EditMode cases guard this.

## Decisions

- `en` left the feel and the number of lines to the suggested defaults: fast and arcade-like, with one line per hand.
- No Cinemachine, because new packages need a human's yes.

## Failed approaches

- Sweeping alone for collision: overlaps of a fraction of a millimetre let the player through walls.
- Air steering faster than running (14 against 10 m/s): hopping beat running.
- Ground stripes with colliders: a 3 cm edge made the player hop.

- Steering by pushing harder sideways: the taut line cancels it completely.
- Letting the line out at 14 m/s: the player hardly turned around the corner at all.

## Open problems

- Top speed (55 m/s) is reached within two lines when reeling. Only playing will show whether that is fun.
- The gaps listed in `docs/knowledge/grapple-movement.md`.

## Next step

`en` plays the newest playtest build and says whether steering on a line is now strong enough, too strong or right. Then change the numbers on the scene's "Prototype session" object and in `Assets/_Project/Core/MovementTuning.cs`, run `python tools/dev.py verify --publish`, and mark pull request 2 ready.
