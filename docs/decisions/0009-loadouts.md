---
title: 0009: Loadouts
summary: Players choose two weapons, two perks, a gadget and their looks. Everything is open from the start, and every perk has a cost.
tags: [architecture, combat, multiplayer, design]
status: accepted
updated: 2027-01-01
paths: [Assets/_Project/Core/Loadout.cs, Assets/_Project/Core/LoadoutTuning.cs, Assets/_Project/Gameplay/LoadoutRules.cs]
---

# 0009: Loadouts

**Context.** Every player had the same twin blades and darts. `en` wants weapons, perks and looks to choose from, mainly for multiplayer, where players can also fight one another. `en` answered these questions on 2027-01-01.

**Options and choices**

| Question | Chosen | Not chosen |
|---|---|---|
| What a loadout holds | A weapon to strike with, a weapon to fire, two perks and a gadget | Fixed classes |
| Perks | Trade-offs: each gives something and costs something | Pure bonuses, and effects that add new moves |
| Unlocking | Everything is open. Choices are stored on the player's computer | Earning looks or gear, which needs accounts and storage on the server |
| When to change it | In a menu at any time. It applies at the next respawn | At once, which would refill darts during a fight. Only before joining |
| Where it works | Online and in Free Roam | Online only |
| Looks | Outfit colours, outfit parts, weapon and line colours, and player names | |
| Network data | `en` approved changing it for all of this | |

**How it is built.** `LoadoutRules` copies the shared `CreatureTuning` and `MovementTuning`, and writes a player's weapon and perk numbers into the copies. The combat rules take a tuning as before and know nothing about weapons.

**Delivery.** Three pull requests, each playable: weapons and perks, then gadgets (smoke pot, snare, mending kit, burst charge), then looks and names. What each gadget does and what is still open: [the plan](../knowledge/gadgets-and-looks-plan.md).

**Consequences**

- A new weapon or perk with only other numbers needs no change to the combat rules.
- When two players meet, the attacker's numbers decide the damage and the victim's decide the health. Passing one tuning for both is a bug.
- The choice is part of every command. That costs a few bytes, and a server needs no extra message or storage for it.
- A client can send anything, so `LoadoutRules.Arm` reduces every loadout to what the rules allow.
- Earning things later needs player accounts and storage on the server, and a new decision.
