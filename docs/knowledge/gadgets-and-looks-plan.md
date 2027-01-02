---
title: Plan for gadgets, looks and names
summary: What en already chose for the second and third part of loadouts, what is still open, and where each part touches the code. Read it before building either one.
tags: [plan, combat, multiplayer, loadouts, design]
status: draft
updated: 2027-01-01
paths: [Assets/_Project/Core/Loadout.cs, Assets/_Project/Gameplay/LoadoutRules.cs, Assets/_Project/Modes/LoadoutForm.cs]
---

# Plan for gadgets, looks and names

Nothing on this page is built. Weapons and perks are: [how loadouts work](loadouts.md). Why there are three parts: [decision 0009](../decisions/0009-loadouts.md). Each part is one pull request that can be played on its own. When a part is done, move its facts to `loadouts.md` and delete it here.

## Part 2: gadgets

**`en` chose:** a loadout gets a third slot with one gadget, on a button of its own, with a cooldown. All four come in the first version, are open from the start, and work in Free Roam and online. A new choice applies at the next respawn, as for weapons.

| Gadget | What it does |
|---|---|
| Smoke pot | A cloud that creatures cannot see into, so they lose whoever is inside. It also hides players from each other |
| Snare | Holds a creature in place for a few seconds, and opens it up for everyone |
| Mending kit | Gives some health back to you and to players close by |
| Burst charge | Launches you in the direction you move, to escape or to strike faster |

**Ask `en` first:**

- **Which button?** The first idea, `Q` and the left shoulder button, now belongs to the dash. `en` is fine with others. The game does not read `C`, `G` and the middle mouse button, or the north and east buttons of a gamepad. The old template actions `Interact` and `Crouch` still claim some of these in `InputSystem_Actions.inputactions`.
- **Is the burst charge still different enough from the dash?** The dash came later. It shifts the player 7 m to the side and never changes their speed. The charge would add speed, and so strike damage.
- **What does the snare do to the other kinds of creatures?** "Opens it up" fits the lanternback. The Kilnhorn only opens after a charge, and the Wickstrider after its knees burst.
- **All numbers:** cooldowns, sizes, times and healing. Propose some, and let `en` playtest them.

**Where it touches the code:**

- **Choosing:** a `Gadget` enum and field in `Loadout`, a limit in `Allowed`, a row in `LoadoutForm`, and the field in every place that sends a `Loadout`.
- **The button:** `PlayerCommand`, `LocalPlayerInput` and `NetworkedCommand`. A press must survive when commands are merged: see `WithPressesOf`. The cooldown belongs in `PlayerState`, so that clients can predict it.
- **Burst charge:** part of `PlayerMotor`, next to the dash. It is pure movement, so prediction already covers it, but it needs the most testing online.
- **Snare and smoke pot:** they change creatures, so only the server may decide them. It decides the herd 0.2 s ahead (`OnlineHerd.LeadTicks`), so both start that much later online. Placed things need a network object or a field in a state. No message carries an event in this game.
- **Smoke pot:** creatures look for players in `CreatureBrain` and `CreatureCombat.CanReach`. Smoke between players is only drawn, so it must look the same for everyone.
- **Mending kit:** a player may only be changed in their own step, as with hits from others: `OnlineDuels.Suffer` shows how.
- **Visible effect:** show the real size of anything with a reach, as `WeaponMarks` does, and keep it subtle. `en` found a full grid around the player too much.

**It has to fit the world:** every tool was somebody's before it became a weapon. Give each gadget its trade in [people, trades and gear](world/people.md#gear), and check [the world in one page](world/overview.md). Think twice about a mending kit that rewards standing still.

## Part 3: looks and names

**`en` chose** all of these, visible to everyone online:

- **Outfit colours:** main, accent and leather, from a palette. The courier is one mesh coloured per vertex, so this is the cheapest.
- **Outfit parts:** hoods, hats, scarves and capes, built in code like the weapons. This is the most work.
- **Weapon and line colours:** blades, strike trails and grapple lines. Blue and gold already mean "missed" and "hit" in `WeaponMarks`.
- **Player names** above each player. Players type them, so they need a length limit and safe characters, checked on the server too. Matches call players by their number until then.

Choices are stored on the player's own computer. Looks cannot change in a fight either, because they apply at a respawn with the rest.

## Already approved

`en` approved the change of the network data for both parts on 2027-01-01: loadout, looks, name, gadget button and gadget effects. Older versions can then no longer join an updated server.
