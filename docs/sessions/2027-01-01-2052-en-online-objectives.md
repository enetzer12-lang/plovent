---
title: Session 2027-01-01 20:52 en online-objectives
summary: Online, players earn points from objectives in the world, creatures and knockouts, and the best score wins the match
tags: [session]
status: done
updated: 2027-01-01
paths: []
---

# online-objectives

Branch: `feat/en/online-objectives`

## Goal

Online, players earn points from objectives in the world, creatures and knockouts, and the best score wins the match

## What changed

- Online matches with points for a lit tower, a marked creature, other creatures and knockouts: [how it works](../knowledge/online-matches.md).
- New test tools: `-bot hold` goes to the lit tower, `-quick-match` plays a match in 50 s, and `[Match]` log lines let the server and clients be compared.
- The Borgo scene has a "Match arena" object with the rules and four towers. Saving the scene also wrote current default values of older components into it.

## Evidence

- `MatchRulesTests` plays whole matches without a network. `BorgoOnlineTests` found 12 to 22 of 24 tested places to stand on each tower.
- Online, with development builds on one PC, one server and three clients per run, no added delay or packet loss: all clients logged the same changes as the server, including the winner. Bots had no corrected steps, also when everyone was sent back to the start.
- One bot alone on a tower that was lit for 20 s got 90 points, and travelling there took about 2 s. Two bots on it got none. A marked creature paid 300 and others 150.
- After merging PvP (#22) and the main menu (#21): three duelling bots scored 700, 700 and 400 points. Player 1's 700 points match seven knockouts in the server's log, and the tie went to who got there first. Every client again logged the same match as the server. Victims of a knockout are corrected, as `creatures-and-combat.md` explains.
- Not tested: people, the internet, added delay, a full 10-minute match, more than four players, the real server, and a gamepad.

## Decisions

Chosen by `en` on 2027-01-01, before any code:

- A match ends at a target score or a time limit, whichever comes first.
- Objectives: a lit tower to hold, and a marked creature worth more than the others. They take turns, one at a time.
- The tower only pays while exactly one player is on it.
- Points for a creature go to whoever lands the last hit, and a dart counts.
- A knockout is worth about a third of an objective.
- Players type a name. The field belongs on the connection page of the main menu (#21). Knockouts come from #22.

## Failed approaches

- The area of a tower first ended half a metre below its floor. Bots that hung on the edge were then outside it, so players would have been too.
- The first `NetworkedMatch` prefab had its `GhostObject` copied from the creature's, including the creature's identity.

## Open problems

- `CourierMotionTests.NoJointJumpsWhenTheMovementChanges` failed once (50.8 degrees, limit 50) while two Unity processes ran, and passed in every run after that, with and without this branch.
- The points of other players arrive a moment after the change that caused them, because they are drawn a little in the past.
- After a knockout, a player needs only the way back to the tower. Whether 100 points against 300 for an objective feels right needs people.

## Next step

Play a full match with a second person and tune the points on "Match arena". Then add a name field to `ConnectionForm`, send the name when joining, and show it in `MatchView` instead of the number. The server needs the same version as the game.
