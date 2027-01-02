---
title: Session 2027-01-01 21:52 en creature-kinds
summary: Three new kinds of creatures from the lanternbacks' world, each killed in its own way and with its own attacks, two of each kind in the city
tags: [session]
status: done
updated: 2027-01-01
paths: []
---

# creature-kinds

Branch: `feat/en/creature-kinds`

## Goal

Three new kinds of creatures from the lanternbacks' world, each killed in its own way and with its own attacks, two of each kind in the city

## What changed

- Three new kinds of creatures, two of each, and two lanternbacks instead of five: [how they fight and die](../knowledge/creature-kinds.md).
- `CreatureBody` holds the measurements of every kind, and each kind has its own view. Colliders, rules, HUD and network read them from there.
- The HUD shows the name of a creature above its health bars, which `en` asked for. In online matches, the mark sits beside the name of the marked creature while you face it, and above its highest part otherwise. The bars stay below the score. `-quick-match` weakens every kind by the same share.
- Autoplay has the routes `kilnhorn`, `wickstrider` and `gloamdrift`. The test `CreaturePortraits.Shoot` takes pictures of every kind.

## Evidence

- **EditMode:** 116 of 116 passed after merging `main`.
- **PlayMode:** 49 of 50 passed, and 3 more only run by name. The failure was the "stuck" Kilnhorn described below. It passes since the test was corrected.
- **Autoplay,** each creature killed the intended way, without a knockout:

| Route | Time to kill | Hits taken | Also |
|---|---|---|---|
| `kilnhorn` | 57.7 s | 5 | 9 charges, no damage while shut |
| `wickstrider` | 38.9 s | 2 | 2 falls |
| `gloamdrift` | 15.7 s | 4 | Never lit up again |
| `hunt` (lanternback) | 16.6 s | 1 | 5 passes |

- `patrol`, `reckless` and `controls` passed too. There are no numbers from before this change for comparison.
- **Online,** development builds on one PC, fighting bots, 100 ms of added delay, 5 ms jitter and 2% loss. Two runs of 75 s with six bots killed 6 and 7 of the 8 creatures, among them one and two Wickstriders. Creatures were at most 18 mm apart between server and clients. Clients guessed 10 and 23 of about 20,000 steps of the herd. They were corrected in 33 and 43 of about 150,000 steps. No exceptions.
- Looked at pictures of the name above all four kinds, and in a quick match with two bots.
- **Not tested:** people, the internet, the real server, more than six players, a whole match with the new kinds, the mark in a real match while facing the marked creature (only its drawing was checked), and a gamepad.

## Decisions

By `en` on 2027-01-01:

- All three ideas get built, and there are two of each kind, so eight creatures in total.
- The network protocol may change. Game and server need the same version. The server was not updated.
- This work did not wait for #23 and #24. #23 is merged in here. #24 changes the same combat files, so whichever merges later resolves that.

By the agent, for a playtest to confirm: the names, all numbers, and the looks.

## Failed approaches

- The first route for the Wickstrider got knocked out, or passed the knees too far away at 30 m/s. It now starts where the line to the body leads past the knee. The stab also became easier: 25 damage instead of 30, it stops aiming 0.4 s before it lands instead of 0.35 s, and it pauses 1.6 s instead of 1.1 s.
- A Kilnhorn seemed stuck for 75 s in a test. It had noticed a player on a roof and waited at the nearest corner. The test now only counts time without prey.
- Unity removed the emission keyword from `Ember.mat` during a test run, and it was committed once. Look at `git status` after tests in the city.
- Two Unity runs at once on a busy PC: one got stuck while exiting.

## Open problems

- Two earlier online runs with six bots had 7% and 16% guessed steps and 2% to 4% corrected ones. Three runs afterwards, with the same build, had 0.3% guessed or less. [The decision](../decisions/0005-networking.md) describes the same effect on a busy PC, but nobody recorded the load during those two runs, so the cause is not proven.
- The autopilot needs 9 charges for a Kilnhorn, because it gets one or two slow strikes per opening. Three fast ones are enough. Only people can tell whether 3.2 s is fair.
- Lines do not hold on to a Wickstrider's legs, only to its body. Players may expect otherwise.

## Next step

Play the three kinds in the newest playtest build, and tune `Core/CreatureKindTuning.cs` by what feels unfair or dull. Start with the Kilnhorn: is it open for long enough after a charge?
