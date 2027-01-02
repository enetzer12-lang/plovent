---
title: 0002: Assembly boundaries
summary: Which code assemblies exist and which ones may depend on which.
tags: [architecture, assemblies]
status: accepted
updated: 2026-12-31
paths: [Assets/_Project/]
---

# 0002: Assembly boundaries

**Context.** Rules in a document erode, above all when several agents write code. Unity assemblies let the compiler enforce them, and they shorten recompiles.

**Options.** One assembly for everything; one per feature; or one per layer.

**Choice.** One per layer, because the boundaries that matter here are between rules, visuals and modes.

| Assembly | Contains | May reference |
|---|---|---|
| `Game.Core` | Rules, state, commands | No other game assembly |
| `Game.Gameplay` | Shared movement, combat, creatures | Core |
| `Game.Story` | Story mode only | Core, Gameplay |
| `Game.Networking` | Multiplayer mode only | Core, Gameplay |
| `Game.Presentation` | Input, cameras, UI, effects, scene entry points | Core, Gameplay |
| `Game.Modes` | The main menu, online play from a scene, and the dedicated server | Everything above |
| `Game.Autoplay` | Autopilot for playtest builds; left out of all others | Core, Gameplay, Presentation |
| `Game.Editor` | Build and Editor tools | Core; grows as tools need it |
| `Game.Tests.*` | Tests | Whatever they test |

Core may use engine types such as `Vector3`, because grapple physics needs them.

**Consequences**

- An EditMode test fails if an assembly gains a reference this table does not allow. To change a boundary, update this record and the test together.
- Only `Game.Modes` may reference both modes. It connects them to input and visuals, holds no game rules, and no shipped assembly references it.
