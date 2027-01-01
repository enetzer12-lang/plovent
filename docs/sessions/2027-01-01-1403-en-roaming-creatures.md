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
- After the first playtest, `en` found them no threat. They now have a quick snap to the front and back, a pulse that throws off whoever hangs on, and [bolts](../screenshots/creature-bolts.jpg) for players 13 to 60 m away. All of them cut lines. The snap replaced the slow lash.
- Each ember powers one ability, so the order of bursting them matters: throat for bolts, back for the pulse, tail for the snap to the back.
- `autoplay` has six new routes for scenes with creatures: `patrol`, `stomp`, `bolts`, `charge`, `reckless` and `hunt`.
- `PlayerSimulation.cs` is unchanged, because #6 edits it.

## Evidence

- Unity 6000.7.1f1: EditMode 43/43 and PlayMode 23/23.
- The tests check that a body fits along all 113 street links, that the herd walks for 90 s without getting stuck or leaving its streets, that a line moves with a creature, and that hanging on gets a player thrown off.
- Creature routes in Borgo: 20/20. Flying straight at the head gets the autopilot hit 0.4 s after the first sign, with its line cut and no damage done. Going in without waiting costs 6 hits. Waiting for openings kills a creature in 16.6 s with 1 hit taken.
- Bolts: someone standing still or running straight gets hit. Of 15 bolts at a weaving player, 2 hit.
- Greybox routes: 31/31.

## Decisions

- The creature is an original design. `en` asked for enemies that walk around the map and have to be killed, and then for a quick attack that disrupts movement and demands strategy, and for a ranged attack.
- The agent chose the number, health, damage, ranges and timings. Nobody has confirmed the new ones yet.
- Hits never chain: 0.7 s of mercy follows each one. Otherwise a volley could hold a player in the air.

## Failed approaches

- At 75 degrees per second a creature always faced the player, so the back and tail were out of reach. It now turns at 55.
- The first autopilot struck from 4.5 m, beyond the reach of 3.75 m, and stayed below the body. It left one ember after 60 s.
- The first `bolts` route started 50 m away, beyond the 45 m at which a creature notices players. Another creature did the shooting. It now starts at 40 m and checks who hunts.
- Tests of the city's geometry hit creatures standing in the way. They now switch the herd off first, with unchanged assertions. Tests of one behaviour switch off the attacks that would interrupt it.

## Open problems

- No person has played the new attacks, so difficulty and fun are unknown. Frame rate was not measured.
- No route measures how often bolts hit someone who swings normally.
- Two creatures can shoot at the same player at once.
- The neck's collider does not follow the snap animation.

## Next step

Play the Borgo playtest build, fight one creature, and change `CreatureTuning` on the "Lanternbacks" object according to what felt wrong.
