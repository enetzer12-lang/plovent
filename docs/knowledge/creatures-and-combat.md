---
title: How creatures and combat work
summary: The lanternback's parts, the rules of a fight, how the herd and fights between players work online, where to tune them, and traps found while building them.
tags: [creatures, combat, pvp, ai, networking, tuning, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/, Assets/_Project/Networking/, Assets/_Project/Presentation/, Assets/_Project/Prototypes/Creatures/]
---

# How creatures and combat work

**Try it:** open `Assets/_Project/Prototypes/Borgo/Borgo.unity` and press Play, or run `python tools/dev.py playtest --scene Assets/_Project/Prototypes/Borgo/Borgo.unity --play`. `F` strikes, or the west button on a gamepad. The left mouse button fires a dart, or the left trigger.

The numbers below are for the twin blades and the darts. Players can [choose other weapons and perks](loadouts.md).

**Reading the HUD.** [Player health](../screenshots/borgo-hud.png) stays at the bottom left during play, including at full health, with one tick per shot below it. The bars above the active creature show its name and its weak points. For a lanternback these are throat, back and tail, from left to right. A destroyed ember leaves an empty slot, and a grey bar is behind armour. The HUD prioritizes a grappled creature, then one near your aim. Edge chevrons warn of off-screen wind-ups.

The herd has four kinds, two creatures of each. This page explains the lanternback and everything they share. The others die and attack in different ways: [the kinds of creatures](creature-kinds.md).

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
| `CreatureContact` | What one step of the herd does to one player, and the other way round. Single player and the network share it |
| `CreatureSimulation` | Steps the herd after `PlayerSimulation`, moves colliders and lines, reports `CombatEvent`s |
| `PlayerCombat` | Pure rules: what one player does to another |
| `LoadoutRules` | Turns a player's loadout into their own numbers |
| `CreatureBody` | Body measurements of every kind, shared by colliders, rules and visuals. `CreatureShape` has those of the lanternback |
| `HerdView`, `CreatureView` and one view per kind, `CombatHud` | Read the state and draw |
| `WeaponMarks` | Shows [what weapons really hit](loadouts.md#seeing-what-a-weapon-hits) |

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

## Online

One herd lives on the server. Everyone sees it in the same place, and strikes, darts, damage and kills count for all players. There are always eight creatures, and the herd waits while nobody is online. A player's own herd waits too while they are online, and keeps its injuries.

- **The server decides every step 0.2 s early** (`OnlineHerd.LeadTicks`) and sends it ahead. A client predicts its own player a little into the future, so without this it would not know yet where the creatures are. The price: online, creatures react 0.2 s later than in single player, and an ember that bursts stops its creature 0.2 s later.
- **That covers a ping of about 100 ms.** Above it, clients continue each creature's walk as a guess, and get more corrections.
- **`HerdTimeline` is the shared memory.** It keeps every creature's last 256 steps, fills in steps whose message got lost, and finds the bolts that were fired. Nobody sends events: clients derive landings, bolts, bursts and kills from the states.
- **Each player's fight is part of their own predicted step** (`OnlineHerd.Meet`), on the server and on the client. So your own strikes and the hits you take show at once. Only the server changes a creature.
- **Darts hit at once, so nobody sends them.** A client draws another player's dart when their number of used darts goes up.
- **Bolts differ from single player:** they fly through other creatures. A client ends a bolt at the first player it reaches on that screen, and the server decides whom it hit.
- **Other players are drawn a little in the past, and creatures are not.** `OnlineHerd.KeepOnCreature` moves players who hang or stand on a creature along with it.
- **Never deactivate the "Lanternbacks" object on a server.** It holds the creatures' colliders. Without them, lines go through the creatures on the server only, and every grapple gets corrected.

**Test it:** start a development build with `-serve -port 7990`, and others with `-join 127.0.0.1:7990 -bot fight`. `-bot` alone only travels. Every half second, each of them logs a `[Herd]` line for the same step: position, heading, mode, health and herd of every creature, then each player's id, strikes and darts that hit, and hits taken. The lines of the server and the clients must agree. `[Online]` lines count the corrections.

## Player against player

Online, every player can hurt every other player, always and everywhere. There are no teams. Single player has nobody to hit.

| | Against a player |
|---|---|
| Strike | 20 to 50 damage, depending on the attacker's flying speed, within 3 m. Cuts the lines, throws the victim away from the attacker, and refills the attacker's darts. A wall in between protects |
| Dart | 6 damage. Does not stop the victim or cut a line |
| After a strike | Nothing hits the victim again for 0.7 s, except darts |
| After a knockout by anyone | 2 s of truce at the spawn point: no player can hurt them, and they can hurt nobody |

A swing that reaches both a weak point and a player hits the weak point, so that friends at the same creature get in each other's way less. A hurt player in sight has a [health bar above the head](../screenshots/borgo-pvp.png).

- **Only the server decides.** `OnlineDuels.Strike` and `Shoot` find the victim, and `Suffer` hurts them in their own step. Nothing else may change a player, or Netcode would replay something different.
- **The server judges by what the attacker saw.** Clients see the others a little in the past. Every command tells the server how far (`NetworkedPlayer.ViewDelay`), and `PlayerTrail` remembers where everyone was. It looks back 0.5 s at most, so with a worse connection you have to aim ahead.
- **The attacker's client only shows sparks,** at once. Health, knockouts and refilled darts arrive from the server. So sparks without a change of health mean that the server disagreed, or that the victim was protected.
- **Being hit is always a correction,** because a victim's client cannot predict it. So `[Online]` lines count many more corrections in a duel.
- **No message carries a hit.** `OnlineDuels.Show` reads hits and knockouts from the states. A `RecoverTimer` above `RecoverDelay` is the truce.
- **Anything that aims darts must ask `PlayerCombat.IsAhead` too,** because players have no collider either.

**Test it:** like above, with `-bot duel`. The server logs each hit as `[Duel]`, and each client what its player saw. Use a UDP proxy for a slow connection: our builds ignore Netcode's `--loadNetworkSimulatorJsonFile`.

**Not built yet:** sound, and names or teams for players.
