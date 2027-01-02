---
title: Playtesting guide
summary: How to play while agents change the code, and how agents measure their own changes.
tags: [playtest, autoplay, testing, workflow]
status: current
updated: 2027-01-01
paths: [tools/devlib/playtest.py, Assets/_Project/Autoplay/]
---

# Playtesting guide

```sh
python tools/dev.py playtest          # make a playable build; add --play to start it
python tools/dev.py autoplay          # let the computer play it and check the results
python tools/dev.py autoplay --route gap
```

Both build the scene named by `playtest_scene` in `tools/config.json`, and both need the project to be closed in Unity.

## Playing while an agent works

- A playtest build is a separate copy in `Builds/Playtest/<commit>/`. Changing the code never affects it, and every version gets its own folder, so you can keep two open and compare them.
- Git ignores these folders. Delete old ones whenever you like.
- **With the project open in Unity,** an agent cannot build or test in the same folder. Give it its own worktree: [Git guide](git.md).
- Values you change while playing in the Editor are lost when you stop. Write down the ones you like.

## What autoplay does

It starts the real game and plays set routes through a simulated keyboard and mouse. Each route measures things like speed, height and time, and fails if one is outside its target. Results, screenshots and a CSV of every step go to `.dev/autoplay/<time>/`.

- Runs are repeatable: the same build gives the same numbers on any frame rate.
- The game window takes the focus for a few seconds while it runs.
- Routes are in `GrappleRoutes.cs` and `CreatureRoutes.cs` in `Assets/_Project/Autoplay/`. The `controls` route checks Esc and captures the menu and the resumed game. It and the creature routes `patrol`, `stomp`, `bolts`, `darts`, `heavy-bolt`, `scatter`, `reach`, `charge`, `reckless`, `hunt`, `kilnhorn`, `wickstrider` and `gloamdrift` need `--scene Assets/_Project/Prototypes/Borgo/Borgo.unity`. Run each creature route separately with `--route` so it starts with a fresh herd. Use the default grapple scene for the street, gap and launch routes. Their targets describe agreed behaviour, so changing one is a design decision.
- Only playtest builds contain the autopilot. `build` fails if it ends up anywhere else.

Autoplay does not publish a merge status. `verify` remains the required check.
