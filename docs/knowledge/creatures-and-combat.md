---
title: How creatures and combat work
summary: The lanternback's parts, the rules of a fight, where to tune them, and traps found while building it.
tags: [creatures, combat, ai, tuning, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/, Assets/_Project/Presentation/, Assets/_Project/Prototypes/Creatures/]
---

# How creatures and combat work

**Try it:** open `Assets/_Project/Prototypes/Borgo/Borgo.unity` and press Play, or run `python tools/dev.py playtest --scene Assets/_Project/Prototypes/Borgo/Borgo.unity --play`. `F` strikes, or the west button on a gamepad. The left mouse button fires a dart, or the left trigger.

**The fight.** A lanternback carries three embers, and bursting all three kills it. A strike does 25 to 100 damage, depending on flying speed, and an ember has 100 health. Every attack has a wind-up in which the embers turn red, and a pause after it. That pause, and the 2.2 s after an ember bursts, are the openings. After the last creature dies, a new herd arrives.

**Darts** are the second weapon, for range. One press fires one of 12, which hits at once for 6 damage, up to 60 m away. Only a strike that hits an ember refills them, and they refill completely. A full launcher does 72 damage, so it never bursts a fresh ember alone: the strike stays the main weapon. Darts do nothing to the body, and there is no aim help. A creature that hunts nobody turns on whoever hurts it with a dart.

| Attack | When | Evade it by | Ends with |
|---|---|---|---|
| Snap, 0.35 s wind-up, 20 damage | You will be in front of it or behind it, above 2 m and within 9.5 m | Coming from the side, or turning late | Tail ember, for the back only |
| Pulse, 0.5 s, 10 damage | A line has held on to it, or someone stood on it, for 0.7 s | Letting go in time | Back ember |
| Bolts, 0.7 s, 3 shots of 12 damage | You are 13 to 60 m away and in its sight | Changing direction, or a building in between | Throat ember |
| Stomp, 0.9 s, 40 damage | You are near the ground within 10 m | Leaving the ring, or the ground | Never |

Every hit cuts both lines and replaces the player's velocity. Nothing can hit the same player again for 0.7 s, so hits never chain.

**Tune it:** every number is in `CreatureTuning`, on the "Lanternbacks" object in the Borgo scene. As with movement, the scene stores its own values, and the tests use the defaults in `Core/CreatureTuning.cs`. Keep both in step.

| Part | Job |
|---|---|
| `CreatureBrain` | Chooses a street, a player to hunt and an attack, and returns a `CreatureCommand` |
| `CreatureMotor.Step` | Pure function: state and command in, next state out |
| `CreatureCombat` | Pure rules: who hits whom, and how hard |
| `CreatureSimulation` | Steps the herd after `PlayerSimulation`, moves colliders and lines, reports `CombatEvent`s |
| `CreatureShape` | Body measurements shared by colliders, rules and visuals |
| `HerdView`, `CreatureView`, `CombatHud` | Read the state and draw |

- **Creatures only walk on a graph of streets,** stored as points and links on the same object. They cannot reach players away from it, but their bolts reach roofs. After changing the city, run `BorgoCreatureTests`: it checks that a body fits everywhere on the graph.
- **A line on a creature moves with it.** `CreatureSimulation` notices that a new anchor lies on a body, and carries it along every step. Players standing on the back are carried too.
- **The legs have no collider,** so players can run between them.
- **Creature colliders are part of the world** for lines, movement and the camera. Tests that measure the city switch the herd off first.
- **Snaps and bolts aim at the future.** `CreatureCombat.Predict` continues the player's last step, including how their path bends. A player who changes nothing gets hit, and one who changes direction does not.
- **Bolts are state, not objects.** `CreatureSimulation.Bolts` holds them, and `HerdView` draws them.
- **A strike checks the whole way flown in a step.** At 55 m/s a player moves 1.1 m per step.
- **Embers have no collider, so a plain raycast goes through them.** Anything that measures what is under the crosshair needs `CreatureSimulation.TryFindEmberAhead` as well. Otherwise it measures to the wall behind, and a dart, which starts at the chest and not at the camera, flies past the ember. Grapple lines ignore embers on purpose, so `PlayerCommand` has both `Aim` and `FireAim`.
- **Darts fly before the creatures take their step,** and from where the player stood before theirs, because that is what the player aimed from. At 55 m/s one step is 1.1 m.
- **Buildings protect players from attacks,** because every attack needs a clear line to the body.
- **The feet do not slide,** because the legs are drawn from the distance walked, not from time.

- **Creatures exist only in single player.** `OnlineMode` switches off the "Lanternbacks" and "Herd view" objects on the server and on every joined client, and back on when the player leaves. Otherwise each computer would run its own herd, with colliders that disagree with the server's. The herd waits while it is off, so its injuries stay. The strike and dart buttons are already sent to the server, but do nothing there.

**Not built yet:** creatures on the server, sound, a strike animation for the courier, and other kinds of creatures.
