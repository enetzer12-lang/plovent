---
title: How online matches work
summary: The rules of a match, its objectives and points, which parts run where, how to test one quickly, and traps found while building it.
tags: [multiplayer, networking, match, objectives, tuning, gotchas]
status: current
updated: 2027-01-01
paths: [Assets/_Project/Networking/, Assets/_Project/Modes/MatchView.cs]
---

# How online matches work

With two or more players online, a match runs by itself. The first player to 1500 points wins, or whoever has the most after 10 minutes. Of two players with the same points, the one who had them first wins. The result shows for 15 s, then everyone returns to their spawn point and the next match starts from zero. [What it looks like](../screenshots/online-match.jpg): a held tower, a contested one, a marked creature, and a result.

| What you do | Points |
|---|---|
| Be the only one on the lit tower | 5 per second, at most 300 |
| Land the last hit on the marked creature, with a strike or a dart | 300 |
| Land the last hit on any other creature | 150 |
| Knock out another player | 100 |

- **The tower and the marked creature take turns:** 60 s each, with 15 s between them. The same tower is never lit twice in a row. While a new herd is on its way there is nothing to mark, so another tower is lit.
- **With several players on the tower, nobody scores.** Hanging on a line beside it, or from the edge of its floor, counts as being there.
- **Being knocked out costs no points.** Someone who leaves loses theirs, also if they come back.
- **If only one player is left, the match is called off.** They can roam and fight until someone joins.
- Hold Tab, or up on the gamepad's directional pad, to see everyone's points.

**Tune it:** every number and every tower is on the "Match arena" object in the Borgo scene. A scene without a `MatchArena` has no matches. After changing the city or a tower, run `BorgoOnlineTests`: it checks that players can stand on each one. The pointed spires cannot be towers, because their roofs are steeper than players can stand on.

| Part | Job |
|---|---|
| `MatchRules` | The rules, as plain code: when a match starts and ends, what is lit, who gets points. Only the server runs them |
| `MatchState` | What everyone needs to know about the match, apart from points |
| `NetworkedMatch` | Sends the state. Each `NetworkedPlayer` carries its own points |
| `OnlineMatch` | Connects the rules to the session, its players and the herd |
| `MatchView` | Draws the scores, the beam of light, the marker and the results |

- **The start is announced as a network step, seconds ahead.** Clients predict their own return to the spawn point in that exact step, so nobody gets corrected. Anything else that moves every player at once should work the same way.
- **The start gives everyone the truce of a knockout,** because they all start in one place. `OnlineDuels.Show` must not take that for a knockout, so it asks `HasJustStarted`.
- **Times are network steps, not seconds,** so a client needs no clock of its own.
- **Points for a kill are given where the server damages the creature** (`OnlineHerd.Wound`), because only the server knows whose hit was the last.
- **Do not copy a `GhostObject` from another prefab with `EditorUtility.CopySerialized`.** It also copies the other prefab's identity.

**Test it:** start a development build with `-serve -port 7991 -quick-match`, and others with `-join 127.0.0.1:7991 -quick-match` and `-bot hold`, `-bot fight` or `-bot duel`. Such a match takes 50 s, lights only the bell tower, and starts with weak creatures. The server and the clients log a `[Match]` line for every change, and these must agree.

**Not built yet:** names. Until then, players are called by their number.
