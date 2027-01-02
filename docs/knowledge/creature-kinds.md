---
title: The kinds of creatures
summary: How the Kilnhorn, the Wickstrider and the Gloamdrift fight and die, where to tune them, and how to add another kind.
tags: [creatures, combat, ai, tuning, design]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Core/CreatureBody.cs, Assets/_Project/Core/CreatureKindTuning.cs, Assets/_Project/Gameplay/CreatureBrainKinds.cs, Assets/_Project/Presentation/]
---

# The kinds of creatures

Eight creatures roam Borgo, two of each kind. They share a world: slate armour, bone and glowing embers that keep them alive. Blue embers mean calm, red ones a wind-up, and dim ones sit behind armour. What they do not share is how they die. The rules for the lanternback and for every fight are in [how creatures and combat work](creatures-and-combat.md).

What they are in the game's world, and why each one fights as it does: [the cressets](world/cressets.md). The HUD shows the name from `CreatureKind`, so renaming a kind there is enough.

## Kilnhorn

![Its core is open](../screenshots/kilnhorn.jpg)

A low, heavy charger with one core on its back, behind two shutters.

- **Kill it:** the core has 220 health and is only open for 3.2 s after a charge. Make it charge, get out of the lane, and strike before the shutters rattle and close. Strikes and darts do nothing while it is shut.
- **Charge,** 1 s wind-up, 35 damage: it runs along the street at 24 m/s, through everyone in the way, and 12 m past the player. Red lines on the street show the lane. Leave it to the side or upwards. It also charges at players on roofs, if it sees them roughly along its street, so they can bait it.
- **Flare,** 0.6 s, 15 damage: hits everyone within 3.5 m of its body after they stayed there for 1.2 s. It usually follows when the shutters close.
- A player who stands on its back during a charge is safe, and is in the right place when it opens.

## Wickstrider

![It has fallen](../screenshots/wickstrider.jpg)

A hooded figure on three stilts, taller than most roofs.

- **Kill it:** burst the embers on both knees, 100 health each. It falls, the hood opens, and the crown with its 200 health can be reached from the ground. After 7 s it stands up with new knees. Damage to the crown stays.
- **Stab,** 0.8 s, 25 damage: a leg comes down where the player will be, within 15 m. A red ring marks the place. It stops aiming 0.4 s before, so turn late. For players below 10.5 m.
- **Sweep,** 0.7 s, 25 damage: the long arm swings from its left to its right, 16 m far, between 10.5 and 23 m above the street. Go below it, or behind its back.
- So low players get stabbed and high players get swept, and the knees are in between.

## Gloamdrift

![It floats above the street](../screenshots/gloamdrift.jpg)

A bell that floats above the streets, with three lanterns on tethers, 10 to 12 m high.

- **Kill it:** the lanterns have 100 health each. When the first one bursts, a clock of 12 s starts. If all three are not out by then, the burst ones light up again. Their red bars fill up until that happens.
- **Spiral,** 0.9 s, then 30 bolts of 10 damage: slow bolts to every side. The first of each turn flies straight at the player, so standing still gets you hit, and a small step does not.
- **Pulse,** 0.6 s, 10 damage: shakes off whoever has held on for 1.6 s.

## Tuning

The numbers are in `KilnhornTuning`, `WickstriderTuning` and `GloamdriftTuning`, which are part of `CreatureTuning`. The Borgo scene does not store its own values for them yet, so the defaults in `Core/CreatureKindTuning.cs` count. That changes as soon as somebody saves the scene. The same is true for the list of kinds in `CreatureSimulation`. Creatures beyond the scene's five starting points begin as far from the others as possible.

## Traps

- **`CreatureMotor.Damage` ignores armour on purpose.** Online, a strike reaches the server's creature 0.2 s late, when the shutters may have closed. Only `CreatureState.IsOpen` decides what can be hit.
- **`CreatureState.Drop` lowers the whole body,** including colliders, lines and weak points. `Position` stays on the street.
- **A Kilnhorn cannot reach players on roofs beside its street.** It walks to the nearest corner and waits there until they move. That is hunting, not a bug.
- **A charge follows the street,** because the brain picks the next point while it runs. It never turns more than 25 degrees between two points, and stops where the street does.
- **A spiral has no events online either.** Everyone works out the same bolts from the time spent in the mode and the target, which must not change after the wind-up.

## Adding a kind

1. Add it to `CreatureKind`, and its body to `CreatureBody`. `BorgoCreatureTests` checks that it fits into every street.
2. Give it numbers in `CreatureKindTuning.cs`, and connect them in `GaitOf` and `EmberHealthOf`.
3. New attacks need a `CreatureMode`, a wind-up, duration and cooldown in `CreatureMotor`, a hit rule in `CreatureCombat`, and a case in `CreatureContact.Touches`. Single player and online then both have them.
4. Let `CreatureBrain` choose them.
5. Draw it in its own `CreatureView`.
6. Add a route to `CreatureRoutes` that kills it the intended way.

To look at every kind without playing, run the test `CreaturePortraits.Shoot` by name. It puts pictures into `.dev/portraits/`. Check afterwards that Unity did not change `Ember.mat`: without its emission keyword, no ember glows.
