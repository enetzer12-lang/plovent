---
title: Session 2027-01-01 14:03 en roaming-creatures
summary: Giant creatures roam the Borgo streets, hunt the player, and die when every weak point is destroyed
tags: [session]
status: in-progress
updated: 2027-01-01
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/, Assets/_Project/Presentation/, Assets/_Project/Autoplay/, Assets/_Project/Prototypes/]
---

# roaming-creatures

Branch: `feat/en/roaming-creatures`

## Goal

Giant creatures roam the Borgo streets, hunt the player, and die when every weak point is destroyed

## What changed

- Five [lanternbacks](../screenshots/creature-strike.jpg) walk the Borgo streets, notice players within 45 m, and hunt them. Parts, rules and tuning: [how creatures and combat work](../knowledge/creatures-and-combat.md).
- Players have health, which recovers after 5 s without a hit, and a strike on `F`.
- The [stomp](../screenshots/creature-stomp.jpg) shows its reach on the ground during its wind-up.
- `autoplay` has three new routes for scenes with creatures: `patrol`, `stomp` and `hunt`.
- `PlayerSimulation.cs` is unchanged, because #6 edits it.

## Evidence

- Unity 6000.7.1f1: EditMode 38/38 and PlayMode 21/21, nine and four of them new.
- The new tests check that a body fits along all 113 street links, that the herd walks for 90 s without getting stuck or leaving its streets, that a line moves with a creature, and that a third hit knocks a player out.
- Creature routes in Borgo: 7/7. The wind-up leaves 0.9 s to react. The autopilot killed a creature in 17.1 s and 7 passes, using only simulated keys and mouse.
- Greybox routes: 31/31. Run speed is still 12 m/s and jump height 2.4 m.

## Decisions

The creature is an original design. The user asked for enemies that walk around the map and have to be killed. The agent chose the number, health, damage and ranges, and nobody has confirmed them yet.

## Failed approaches

- At 75 degrees per second a creature always faced the player, so the back and tail were out of reach. It now turns at 55.
- The first autopilot struck from 4.5 m, beyond the reach of 3.75 m, and stayed below the body. It left one ember after 60 s.
- Two Borgo tests of the city's geometry hit creatures standing in the way. They now switch the herd off first, with unchanged assertions.

## Open problems

- No person has played it, so difficulty and fun are unknown. Frame rate was not measured.
- The lash is covered by rule tests, but no autoplay route checks it.
- The neck's collider does not follow the lash animation.
- Creatures never leave the streets, so players on roofs are safe.

## Next step

Play the Borgo playtest build, kill one creature, and change `CreatureTuning` on the "Lanternbacks" object according to what felt wrong.
