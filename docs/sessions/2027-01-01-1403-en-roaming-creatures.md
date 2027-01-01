---
title: Session 2027-01-01 14:03 en roaming-creatures
summary: Giant creatures roam the Borgo streets, hunt the player, and die when every weak point is destroyed
tags: [session]
status: done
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
- After #6 was merged, the strike button joined `NetworkedCommand`, and a test fails when a field of `PlayerCommand` is missing there. `en` approved this protocol change. The health, strike and line fields of `PlayerState` also travel now.
- `OnlineMode` switches the creatures, their colliders and the combat HUD off on the server and on joined clients, and back on when a player leaves.
- The join menu stays closed for the autopilot. It took the free mouse for an open menu and switched the controls off, so `autoplay` was broken on `main` since #6.

## Evidence

- Unity 6000.7.1f1: EditMode 53/53 and PlayMode 31/31, without `CourierFilm.Film`, which only runs by name.
- The tests check that a body fits along all 113 street links, that the herd walks for 90 s without getting stuck or leaving its streets, that a line moves with a creature, and that hanging on gets a player thrown off.
- Creature routes in Borgo: 20/20. Flying straight at the head gets the autopilot hit 0.4 s after the first sign, with its line cut and no damage done. Going in without waiting costs 6 hits. Waiting for openings kills a creature in 16.6 s with 1 hit taken.
- Bolts: someone standing still or running straight gets hit. Of 15 bolts at a weaving player, 2 hit.
- Greybox routes: 31/31.
- The creature routes gave the same results before and after merging #6.
- Online, one server and 8 bots on one PC, with 100 ms of delay, 5 ms of jitter and 2% loss. Corrections over 1 mm in about 60,000 replayed ticks per run: in six runs each, `main` had 9 (2 of 48 bots, 36 mm at most) and this branch 30 (4 of 48 bots, 9 mm at most). Each time it was one short event for one bot, so it looks like the same rare event, but six runs cannot exclude a small difference.
- A control build whose server kept its creatures had 287 corrections, up to 4.3 m. So the measurement notices creatures.
- All 8 clients had 0 creatures online, and 5 again after the server stopped. Screenshots of one client showed the combat HUD gone and back.
- A client without these protocol changes is refused by a server with them, and the other way round, with the message about another version.
- The Linux server builds. It was not started.
- Not tested: a person pressing Leave. It ends the session through the same code as a lost server.

## Decisions

- The creature is an original design. `en` asked for enemies that walk around the map and have to be killed, and then for a quick attack that disrupts movement and demands strategy, and for a ranged attack.
- The agent chose the number, health, damage, ranges and timings. Nobody has confirmed the new ones yet.
- Creatures on the server are separate work, at the request of `en`.
- The herd waits while its player is online and keeps its injuries, so leaving does not bring a new herd.
- Hits never chain: 0.7 s of mercy follows each one. Otherwise a volley could hold a player in the air.

## Failed approaches

- At 75 degrees per second a creature always faced the player, so the back and tail were out of reach. It now turns at 55.
- The first autopilot struck from 4.5 m, beyond the reach of 3.75 m, and stayed below the body. It left one ember after 60 s.
- The first `bolts` route started 50 m away, beyond the 45 m at which a creature notices players. Another creature did the shooting. It now starts at 40 m and checks who hunts.
- Tests of the city's geometry hit creatures standing in the way. They now switch the herd off first, with unchanged assertions. Tests of one behaviour switch off the attacks that would interrupt it.

## Open problems

- The version number is still 0.2.0, but builds from here cannot join a server without these changes, such as `aot-server` today. It needs a new release or `dev.py server push`.
- No person has played the new attacks, so difficulty and fun are unknown. Frame rate was not measured.
- No route measures how often bolts hit someone who swings normally.
- Two creatures can shoot at the same player at once.
- The neck's collider does not follow the snap animation.

## Next step

Play the Borgo playtest build, fight one creature, and change `CreatureTuning` on the "Lanternbacks" object according to what felt wrong.
