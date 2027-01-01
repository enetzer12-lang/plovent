---
title: How creatures and combat work
summary: The lanternback's parts, the rules of a fight, where to tune them, and traps found while building it.
tags: [creatures, combat, ai, tuning, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/, Assets/_Project/Presentation/, Assets/_Project/Prototypes/Creatures/]
---

# How creatures and combat work

**Try it:** open `Assets/_Project/Prototypes/Borgo/Borgo.unity` and press Play, or run `python tools/dev.py playtest --scene Assets/_Project/Prototypes/Borgo/Borgo.unity --play`. `F` strikes, or the west button on a gamepad.

**The fight.** A lanternback carries three embers: below the throat, on the back and above the tail. Bursting all three kills it. A strike does 25 to 100 damage, depending on flying speed, and an ember has 100 health. It stomps at players near the ground and lashes its neck at players in front of it in the air. Both have a wind-up in which its embers turn from blue to red. Three hits knock a player out. After the last creature dies, a new herd arrives.

**Tune it:** every number is in `CreatureTuning`, on the "Lanternbacks" object in the Borgo scene. As with movement, the scene stores its own values, and the tests use the defaults in `Core/CreatureTuning.cs`. Keep both in step.

| Part | Job |
|---|---|
| `CreatureBrain` | Chooses a street, a player to hunt and an attack, and returns a `CreatureCommand` |
| `CreatureMotor.Step` | Pure function: state and command in, next state out |
| `CreatureCombat` | Pure rules: who hits whom, and how hard |
| `CreatureSimulation` | Steps the herd after `PlayerSimulation`, moves colliders and lines, reports `CombatEvent`s |
| `CreatureShape` | Body measurements shared by colliders, rules and visuals |
| `HerdView`, `CreatureView`, `CombatHud` | Read the state and draw |

- **Creatures only walk on a graph of streets,** stored as points and links on the same object. They cannot reach players away from it, so roofs and alleys are safe. After changing the city, run `BorgoCreatureTests`: it checks that a body fits everywhere on the graph.
- **A line on a creature moves with it.** `CreatureSimulation` notices that a new anchor lies on a body, and carries it along every step. Players standing on the back are carried too.
- **The legs have no collider,** so players can run between them.
- **Creature colliders are part of the world** for lines, movement and the camera. Tests that measure the city switch the herd off first.
- **A strike checks the whole way flown in a step.** At 55 m/s a player moves 1.1 m per step.
- **Buildings protect players from attacks,** because both attacks need a clear line to the body.
- **The feet do not slide,** because the legs are drawn from the distance walked, not from time.

**Not built yet:** sound, a strike animation for the courier, other kinds of creatures, and anything over a network.
