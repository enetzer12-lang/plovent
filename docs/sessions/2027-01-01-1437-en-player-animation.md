---
title: Session 2027-01-01 14:37 en player-animation
summary: Make the courier's body follow the real movement: planted feet, and distinct poses for running, jumping, falling, swinging, sliding and landing
tags: [session]
status: done
updated: 2027-01-01
paths: [Assets/_Project/Prototypes/Borgo/Courier/, Assets/_Project/Presentation/]
---

# player-animation

Branch: `feat/en/player-animation`

## Goal

Make the courier's body follow the real movement: planted feet, and distinct poses for running, jumping, falling, swinging, sliding and landing

## What changed

- `CourierMotion` calculates separate poses for standing, running, sliding, jumping, falling, landing, swinging, reeling and bracing on a wall: [how it works](../knowledge/courier-animation.md), [before and after](../screenshots/courier-animation.jpg).
- `PlayerView` calls the pose through the new `IBodyPose`, between placing the body and drawing the lines. `PlayerView.Bind` takes the simulation as an optional second argument.
- The movement itself did not change: `PlayerMotor`, `PlayerState` and `MovementTuning` are untouched. `Borgo.unity` is untouched too, because it is locked for the creatures branch.

## Evidence

- Before: at 12 m/s the lower foot moved across the ground at 7 to 9 m/s (median per film), and in the run, turn and roof films no sole came within 1.5 cm of the ground.
- After: a planted foot moves at a median of about 0.1 m/s. The single frame in which it touches down still moves at up to 10 m/s.
- The five `CourierMotionTests` pass. Run against the old animation, three of them fail: planted feet, landing and hanging from a line. The other two also pass with the old animation, so they only guard against future breakage.
- `python tools/dev.py verify` on 4f62ef0: EditMode 29/29, PlayMode 22/23. The one not run is `CourierFilm.Film`, which only runs by name.
- A Windows playtest build of Borgo made from the same code passed the autoplay routes `run-and-jump`, `body-turn` and `tuning-keys`: 12.0 m/s run speed, 2.4 m jump height, and 0.12 to 0.14 s for the body to turn from left to right.
- `en` approved the animations and asked to merge them.
- Not tested: frame rate, other computers, and the body without a simulation (`Bind` with one argument).

## Decisions

None. Poses stay calculated: clips would need an animation package or outside assets, and would not fit speeds from 0 to 55 m/s without the same corrections.

## Failed approaches

- Taking the stride directly from the current speed made a shin jump 70 degrees in one frame after a stop.
- Making the foot meet the ground at a higher backward speed did not reduce touchdown slip.
- Smoothing the head direction in world space made it look backwards after quick turns.

## Open problems

- The networking spike has its own `CourierMotion.Bind`. When it merges this, it should call `PlayerView.Bind(player, simulation)` and drop that method.
- The creatures branch adds strikes, and the courier has no strike animation.

## Next step

After the creatures branch merges, add a strike pose to `CourierMotion` that reads `PlayerState.StrikeTimer`, and add a strike take to `CourierFilm`.
