---
title: How grapple movement works
summary: The movement prototype's parts, where to tune it, and traps found while building it.
tags: [movement, grapple, physics, tuning, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/, Assets/_Project/Presentation/]
---

# How grapple movement works

**Try it:** open `Assets/_Project/Prototypes/Grapple/GrapplePrototype.unity` and press Play, or run `python tools/dev.py playtest --play`. Press `Esc` to see the [controls](../screenshots/borgo-controls.png) or choose **Play online**. Press `Esc` again to return. The reticle brightens when you can grapple and gains a second chevron on each side while a line is attached.

**Tune it:** every number that shapes the feel is in `MovementTuning`, on the scene's "Prototype session" object. The scene stores its own values, so editing the defaults in `Core/MovementTuning.cs` does not change it. Keep both in step, because the tests use the defaults and `autoplay` uses the scene. Changes made in Play mode are lost when you stop.

| Part | Job |
|---|---|
| `LocalPlayerInput` | Turns devices into one `PlayerCommand` per step |
| `PlayerMotor.Step` | Pure function: state and command in, next state out |
| `PhysicsWorldQuery` | The only code that asks Unity's physics anything |
| `PlayerSimulation` | Steps every player at the fixed rate |
| `PlayerView`, `FollowCamera`, `PrototypeHud` | Read the state and draw. The [courier's joints](courier-animation.md) are posed by `CourierMotion` |

- **Players have one line, on the right mouse button.** The simulation, the network data and the bots still support a second, left one, but no button fires it. `en` found that both did the same. Swinging is as fast with one, but a take-off from standing is weaker: 32 m/s and 9 m high, where two lines gave 37 m/s and 11 m.
- **A line is a maximum distance.** Each step, the motor bends the velocity so the player ends inside that distance. Reeling in only shortens it.
- **Input turns the flight itself,** at a fixed rate in degrees per second, on a line and off it. Acceleration alone felt weak, because it turns less the faster the player flies.
- **Steering away from an anchor lets the line out.** A taut line cancels every push away from it, so the input cuts the reeling and pays line out. This costs speed, and `SteerMomentumKept` gives it back, never above what the player would have without a line.
- **Steering never adds speed.** Above `AirControlSpeed`, sideways acceleration is capped. Without the cap, flying in circles would speed the player up without end.
- **A dash is a shift, not a push.** `Q` and `E`, or the shoulder buttons on a gamepad, move the player 7 m to the side of the view in 0.25 s, once a second. [What it looks like](../screenshots/side-dash.jpg). It corrects a near miss. `PlayerMotor.Shift` moves the body without touching `Velocity`, so a dash costs no momentum, adds none, and cannot make a strike hit harder. A line lets out as much as it needs. The numbers are `DashDistance`, `DashTime` and `DashInterval`. The bar under the reticle empties with a dash and is full when the next one is ready. `en` wanted it faint: `DashOpacity` in `PrototypeHud`.
- **A dash has to show on the screen.** At first the camera followed it exactly, so the player stood still in the picture and 4 m felt weak to `en`. Now `FollowCamera` stays behind by up to `dashLag` and tilts by `dashTilt`. With a `dashLag` of 1.6 m, a dash to the right put the body in front of the reticle.
- **The dash is calculated from the time left, not added up per step,** because a server that falls behind combines steps. Both ways have to end in the same place.
- **Find the right feel while playing:** `[` and `]` change `SteerStrength` (on a line), `-` and `=` change `MoveResponse` (ground, and air without a line). The tuning readouts are hidden during play. They are not saved; write the values into `MovementTuning`.
- **Opposite keys overlap when a player alternates them quickly.** The input action then reports nothing, which felt like a stall. `OpposingKeys` lets the newest key win.
- **Apart from a dash, the camera trails only along the view direction.** Trailing sideways threw the player across the screen at every change of direction. For the same reason the body leans around its middle, not its feet.
- **The body faces the input,** not the velocity, or it would turn only after the movement has. Without input it faces the flight direction. For 0.35 s after a dart it faces the shot instead.
- **No Rigidbody.** The motor moves the body itself, because steps must be repeatable for tests and later for multiplayer.
- **Sweeps ignore anything they start inside.** Tiny gaps to a wall wear away over thousands of steps until the body overlaps it, and then it passes straight through. `PushOut` restores the gap before every move. A PlayMode test with random input guards this.
- **Air steering must not beat running.** If `AirControlSpeed` is above `RunSpeed`, hopping is faster than running.
- **Small ledges make a running player hop.** There is no step-up yet, so give painted details no collider.

**Not built yet:** lines pass through obstacles after attaching, players do not collide with each other, and there is no sound. The camera is a small script; Unity's Cinemachine is the usual replacement, but it is a new package and needs approval.
