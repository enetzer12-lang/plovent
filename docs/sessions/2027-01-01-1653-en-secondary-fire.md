---
title: Session 2027-01-01 16:53 en secondary-fire
summary: A secondary ranged weapon that damages creatures from a distance, while the strike stays the main source of damage
tags: [session]
status: done
updated: 2027-01-01
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/, Assets/_Project/Presentation/, Assets/_Project/Networking/, Assets/_Project/Autoplay/]
---

# secondary-fire

Branch: `feat/en/secondary-fire`

## Goal

A secondary ranged weapon that damages creatures from a distance, while the strike stays the main source of damage

## What changed

- `Q`, or the right shoulder button, fires a [dart](../screenshots/creature-dart.jpg): 12 of them, 6 damage each, an instant hit up to 60 m away. Only a strike that hits an ember refills them. Rules and traps: [how creatures and combat work](../knowledge/creatures-and-combat.md).
- A creature that hunts nobody turns on whoever hurts it with a dart.
- The courier turns and points at the target for a moment. The HUD shows the darts left above the health bar.
- `autoplay` has a new route, `darts`, for scenes with creatures.
- The button, the aim of a shot and the darts used travel over the network, but do nothing there until creatures are online (#16).

## Evidence

- Unity 6000.7.1f1: EditMode 57/57 and the creature PlayMode tests 9/9. The full suite is the `local/unity-verify` status on #17.
- Creature routes in Borgo and `body-turn`: 35/35. The six older creature routes gave the same numbers as the build of fae056d, whose Assets match main: a hunt without darts still takes 16.6 s, 5 passes and 1 hit.
- `darts`, from 35 m with the real camera: aiming 1 m below the middle of the throat ember does no damage, aiming 0.5 m below it hits every time, and a 13th press does nothing.
- Not tested: a gamepad, a real server with the new network data, the Linux server build, frame rate, and shooting while swinging. No person has played it.

## Decisions

`en` chose: grapples stay on the mouse and darts go on `Q`, instant hit, 6 damage, 12 darts with one per press, refilled by strikes, no aim help, a wrist-mounted launcher, and the change to the network data.

The agent chose, and nobody has confirmed: 60 m range, 0.15 s between darts, a complete refill after any strike that hits, and that a hurt creature hunts the shooter.

## Failed approaches

- Without input the courier kept facing the camera, and pointing behind put the hand in the face. The body now turns towards the shot.
- A test aimed at the tail from the front and expected the body to stop the dart. The line goes through the throat ember, so that was a hit.

## Open problems

- Respawning with `R`, or being knocked out, hands out a full launcher, because both start from a fresh `PlayerState`.
- Borgo.unity does not store the dart values yet, so it uses the defaults in `CreatureTuning`. The next save of the scene writes them. It was left alone because #16 works on the same objects.
- Builds from here cannot join a server without this change.
- #15 redesigns the HUD and has to keep the dart counter. #16 has to run `Fire` on the server.

## Next step

Play the Borgo playtest build, shoot while swinging, and change the "Player darts" values in `CreatureTuning` according to what felt wrong.
