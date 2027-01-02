---
title: 0010: One universe for the whole game
summary: New creatures, places, people and missions come from one described world. Its tone, scope and premise, and why they were chosen.
tags: [world, story, design]
status: accepted
updated: 2027-01-01
paths: [Assets/_Project/Story/]
---

# 0010: One universe for the whole game

**Context.** Creatures, weapons, objectives and the city were invented one at a time. `en` wants a described universe and story to build from, loosely inspired by an existing show, but original.

**Choice.** The world in [these docs](../knowledge/world/overview.md). `en` answered four questions on 2027-01-01, before it was written:

| Question | Chosen | Not chosen |
|---|---|---|
| Creatures | The ones already in the game stay, and get a meaning | New creatures for the story |
| Tone | A grim tragedy | A bittersweet adventure, or light swashbuckling |
| Scope of the story mode | A journey through 4 or 5 cities | Borgo only, or Borgo and one last place |
| Secrets and ending | Public in this repository | A private page, or nothing pushed yet |

An agent then wrote the premise, names, characters and plot. `en` accepted them the same day, after reading a summary with the ending, with one change: gunpowder and firearms exist.

**Options for the premise**

- **Carriers on a blocked road** (chosen, because it gives the journey its road and the tragedy its cause): the creatures carry fire north, which holds back a deadly cold. People harvest that fire and have walled the road shut. Their jobs on that walk explain why they keep to streets, how they attack, and how they die.
- **Weapons with a hidden master:** somebody commands the herds. It has a clear villain, but less tragedy, and giants as somebody's army come close to existing stories.
- **Thieves of light:** every ember holds something that the creature took. Fighting would stay heroic all the way, which does not fit the tone.

**Consequences**

- `AGENTS.md` sends everyone to the world docs before they invent or name something that players see or read.
- The world docs can change. Change them in the same pull request as the thing that no longer fits.
- Five cities are a lot for two developers. The story can be released one city at a time, and [the cities get smaller towards the end](../knowledge/world/places.md#order-of-work).
- Multiplayer takes place before the story, so neither restricts the other.
- The story needs things that do not exist yet: calm creatures that walk in line, human opponents controlled by the computer, and a place where standing still is deadly.
- `lm` has not read it yet, and should before building on it.
