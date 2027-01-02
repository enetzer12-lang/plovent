---
title: How the courier is animated
summary: The courier's poses are calculated from the movement, without clips. Where to tune them, how to film them, and traps.
tags: [animation, courier, visuals, tuning, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Prototypes/Borgo/Courier/, Assets/_Project/Presentation/IBodyPose.cs, Assets/_Project/Presentation/PlayerView.cs]
---

# How the courier is animated

There are no animation clips. `CourierMotion` reads the simulated player every frame and calculates all 17 joints. [Before and after](../screenshots/courier-animation.jpg).

| Part | Job |
|---|---|
| `PlayerView` | Places the body, calls the pose, then draws the lines from the wrists |
| `IBodyPose` | What `PlayerView` calls. A body without one, such as the greybox capsule, leans as a whole instead |
| `CourierMotion` | Mixes the poses and writes the joints |
| `CourierBlades` | Moves the hands from the belt through a two-blade cut and back, and trails each tip |
| `CourierLongWeapon` | Carries a lance or a maul on the back, and swings it with both hands |
| `CourierWeapon` | Picks one of the two for the player's loadout. `StrikePose` is the timing they share |
| `BladeMeshes` | Builds every weapon in the courier's material |
| `Stride` | Path of one foot in a walk or run |
| `Limb` | Bends an arm or leg so that its end reaches a point |
| `Spring` | Carries weight from one pose to the next |

**Look at it:** run the PlayMode test `CourierFilm.Film` by name. It films scripted moves from the side and from behind into `.dev/courier-film/`, with a CSV of foot slip and joint speed. `COURIER_TAKES=run,jump` films only those, and `COURIER_SMOOTH=1` makes enough pictures for a video. `CourierMotionTests` holds the rules that must stay true.

**Tune it:** pose angles are in `GroundFoot`, `AirFoot` and `Arm`, in degrees. `leanAmount` and `landingAmount` on the Courier object scale the two strongest effects.

- **A planted foot moves back exactly as fast as the body moves forward.** `Stride` takes its length from the real speed. Changing its frequency is safe; moving the foot by time alone makes it slide.
- **A sprint has moments with both feet in the air.** At 12 m/s one leg can only stay down for about 0.07 s.
- **Poses are mixed by foot position, not by joint angle,** and the knees are solved last. Mixed angles would push planted feet into the ground.
- **The lean is stored in world space,** because the body turns to new input almost at once. Everything the eyes should follow at once, such as the head, is stored in body space.
- **The stride has to wind down after a stop.** Speed falls from 12 m/s to 0 in 0.07 s. Using it directly made a shin jump 70 degrees in one frame.
- **The phase is reset on landing,** so the leading foot touches down first. That is only invisible while the run has no influence on the pose.
- **Feet find the ground with a ray each.** If `PlayerView.Bind` gets no simulation, they use the plane from `GroundNormal`.
- **It supports any number of players.** Nothing looks for the local one.

## Twin blades

Press F to draw and slash once. [Two views of the cut](../screenshots/twin-blades.jpg). Set `COURIER_TAKES=strike` and `COURIER_SMOOTH=1` for a closer look. The blades follow the courier's facing. The right hand sweeps above the left. The arm pose briefly takes priority over aiming and grappling, while line tension and dart simulation continue.

`CourierBlades.Step` reads the remaining strike time and the active window. The hands reach, draw and cut during the first 0.25 s, then return by 0.45 s. The steel is hidden inside each sheath at rest. The short trails are separate from the wide arc in `WeaponMarks`. The meshes have no colliders. Combat still measures hits from the player's chest.

## Lance and maul

[The lance thrusts and the maul comes down over the head](../screenshots/long-weapons.jpg). `Middle` and `Turn` in `CourierLongWeapon` describe where the weapon is, seen from the hips. The arms reach for it, and the weapon is then placed between the real hands, so it never leaves them when an arm is too short. A slow weapon takes longer to return, not to hit. Film them with `COURIER_TAKES=strike-lance,strike-maul`.

The launchers look the same. Only [what their shots look like](loadouts.md#seeing-what-a-weapon-hits) differs.

Future poses include being hit, hands on ledges, and feet that turn on the spot.
