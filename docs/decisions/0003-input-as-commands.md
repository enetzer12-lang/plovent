---
title: 0003: Input becomes commands
summary: Players, AI and the network all drive the simulation through the same commands.
tags: [architecture, input, simulation]
status: accepted
updated: 2026-12-31
paths: [Assets/_Project/Core/, Assets/_Project/Gameplay/]
---

# 0003: Input becomes commands

**Context.** Multiplayer prediction has to replay recent input. Tests need input without a keyboard. Both are very hard to add to code that reads input devices directly.

**Options**

- Read input inside gameplay code: fastest to write, but tied to one local player and impossible to replay.
- Turn input into commands that the simulation consumes: slightly more code, but replayable and testable.

**Choice.** Commands, in one direction:

```text
input device, AI or network  ->  command  ->  simulation changes state  ->  visuals read state
```

- A command is small, plain data for one player and one simulation step, such as "move (0.4, 1), fire left grapple at this direction".
- The simulation runs in fixed steps and never reads input devices or UI.
- Visuals never change simulation state.
- Code handles a list of players. It never looks for "the" player.

**Consequences.** Tests can drive movement with scripted commands. Moving the camera and smoothing visuals between simulation steps becomes the Presentation layer's job.
