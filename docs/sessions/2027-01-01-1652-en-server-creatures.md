---
title: Session 2027-01-01 16:52 en server-creatures
summary: One herd of creatures, run by the multiplayer server, that everyone sees in the same place, with strikes, damage and kills that count for all players
tags: [session]
status: done
updated: 2027-01-01
paths: []
---

# server-creatures

Branch: `feat/en/server-creatures`

## Goal

One herd of creatures, run by the multiplayer server, that everyone sees in the same place, with strikes, damage and kills that count for all players

## What changed

- The server runs one herd for everyone and decides it 0.2 s ahead: [how it works](../knowledge/creatures-and-combat.md#online).
- Strikes, darts, hits taken and bolts are part of each player's predicted step. Damage, bursts, kills and new herds come from the server.
- The rules between one creature and one player moved to `CreatureContact`, which single player shares.
- `-bot fight` hunts creatures, and `[Herd]` log lines let the server and clients be compared.

## Evidence

- Online measurements: [0005](../decisions/0005-networking.md#result-with-creatures).
- Single player is unchanged: the six creature routes gave reports identical to those from before the change, and `dev.py autoplay` passed all 31 measurements.
- After merging darts (#17) and blades (#18): all seven creature routes identical to `main` at 351aeba.
- EditMode 69 of 69, PlayMode 38 of 39. The remaining one, `CourierFilm.Film`, runs only by name.
- A window client with three bots showed creatures, bolts, hits and kills.

## Decisions

- `en` approved the 0.2 s head start and the protocol change that comes with it. Five creatures whatever the number of players, and the herd waits while nobody is online.

## Failed approaches

- Switching off the combat display's whole object on the server also switched off the creatures' colliders. It looked like bad prediction: 1,084 corrections, then 79 after the fix.
- Measuring while another build runs on the PC. The results are useless.

## Open problems

- No person has played it online yet.
- Nobody has looked at another player hanging on a creature, which is drawn with an extra shift.
- After a lost message, a client can be one step early or late with a hit's damage. It heals in the next step.

## Next step

Play 0.3.0 online with a second person, and fix what feels wrong.
