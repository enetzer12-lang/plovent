---
title: How loadouts work
summary: The weapons and perks players choose from, how a choice reaches the fight, where to tune it, and how to add one.
tags: [combat, multiplayer, tuning, loadouts, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Core/Loadout.cs, Assets/_Project/Core/LoadoutTuning.cs, Assets/_Project/Gameplay/LoadoutRules.cs, Assets/_Project/Modes/LoadoutForm.cs]
---

# How loadouts work

Players choose a weapon to strike with, one to fire and up to two perks, under [Loadout](../screenshots/loadout-menu.jpg) in the main menu or the Esc menu. It works in Free Roam and online. Why it is like this: [decision 0009](../decisions/0009-loadouts.md). Gadgets, looks and names are [planned](gadgets-and-looks-plan.md).

| Strike with | Damage to an ember | To a player | Reach | Every |
|---|---|---|---|---|
| Twin blades | 25 to 100, full at 28 m/s | 20 to 50 | 3 m | 0.45 s |
| Lance | 10 to 120, full at 32 m/s | 10 to 60 | 4.5 m | 0.8 s |
| Maul | 55 to 90, full at 28 m/s | 35 to 50 | 2.5 m | 1.1 s |

| Shoot with | Shots | Damage of one | Range | Every |
|---|---|---|---|---|
| Darts | 12 | 6 | 60 m | 0.15 s |
| Heavy bolt | 2 | 36 | 60 m | 0.9 s |
| Scatter | 4 | 6 projectiles of 3. All of them hit an ember up to about 8 m away | 18 m | 0.6 s |

| Perk | Gives | Costs |
|---|---|---|
| Quick reel | 20% faster reeling | 20 health |
| Thick coat | 30 health | 10% slower reeling |
| Deep pouch | Half as many shots again | A strike refills only half of them |
| Keen edge | Full strike damage at 6/7 of the speed | 40% less damage when slow |

- **Every full launcher does 72 damage without perks,** so it never bursts a fresh ember alone. With Deep pouch it does 108.
- **Two hits of a maul burst an ember in 1.1 s,** just before a pulse throws off a player who hangs there.
- **Everyone survives one fast strike of every weapon.** `LoadoutTests` checks this and the two rules above.

**Tune it:** `LoadoutTuning`, on the `PlayerSimulation` of a scene. The twin blades and the darts are the values in `CreatureTuning`.

## From the menu to the fight

1. `LoadoutForm` shows the choice and stores it on this computer.
2. `LocalPlayerInput` puts it into every `PlayerCommand`. So it reaches a server like any other input.
3. `LoadoutRules.Arm` gives it to a player whose state is not `Armed`, which is every fresh `PlayerState`. So a choice applies after a knockout, `R`, or joining, and never during a fight. Nothing that respawns a player has to think of loadouts.
4. `PlayerSimulation.TuningOf` and `CreatureSimulation.TuningOf` return the numbers of one player. They keep one copy per loadout.

- **Use `TuningOf(state)` for anything that depends on a player,** such as health, strikes, shots and reeling. `Tuning` is what everyone shares.
- **When two players meet, there are two tunings.** The attacker's decides the damage, and the victim's the health.
- **After changing shared numbers while the game runs, call `RefreshTuning`.** Otherwise the copies keep the old ones.
- **Bots and autoplay do not use the stored choice,** and neither do tests in batch mode. Otherwise results would depend on the computer.

## Seeing what a weapon hits

[What it looks like](../screenshots/weapon-marks.jpg). `WeaponMarks` draws it for every player, from the same numbers as the rules. Blue has hit nothing, and gold has.

- **A strike hits in all directions.** Everything within its reach of the chest counts, not only what the blade sweeps over. So the faint outline of a ball, with a thin line at chest height, shows the reach for as long as the strike can hit. The arc on it is only decoration. `en` found a clearly visible ball with a grid too much.
- **A shot leaves its way for 0.4 s and a mark where it ended for 0.8 s,** one for each projectile. A mark in the air is the end of the weapon's range. Both get wider with distance, so that they stay visible.
- **Only the far side of the ball is drawn.** The lance reaches almost to the camera, and its near side would tint the whole screen.
- **Do not read the depth texture in Borgo.** The city's own shader does not write to it, so walls and ground are missing there.
- **A strike can hit in its first step.** Then `StrikeSpent` never looks false in between, and only a higher `StrikeTimer` tells that a new one began.

`WeaponMarkTests` and the autoplay route `reach` check that the drawn size is the real one.

**Add a weapon or perk:** extend the enum in `Loadout.cs` at its end and the limit in `Allowed`, add the numbers to `LoadoutTuning`, apply them in `LoadoutRules`, and describe it in `LoadoutForm`. A new melee weapon also needs a body in `CourierWeapon.Create`.

**Test it online:** like [the herd](creatures-and-combat.md#online), with `-loadout Lance,Scatter,KeenEdge,DeepPouch` for each bot.
