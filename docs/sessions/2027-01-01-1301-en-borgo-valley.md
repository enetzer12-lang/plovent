---
title: Session 2027-01-01 13:01 en borgo-valley
summary: Expand Borgo to 500 m square with winding streets, varied density and surrounding countryside
tags: [session]
status: done
updated: 2027-01-01
paths: [Assets/_Project/Sandbox/en/Graphics/]
---

# borgo-valley

Branch: `feat/en/borgo-valley`

## Goal

Expand Borgo to 500 m square with winding streets, varied density and surrounding countryside

## What changed

The [500 m valley](../screenshots/borgo-valley-plan.jpg) keeps the original market, clock swing and ridge jump. Facing the clock from spawn, turn right for the [harbour](../screenshots/borgo-valley-water.jpg) and three bridges. Turn left for a winding avenue, ruins and the west gate. Follow the avenue north to the [cathedral court](../screenshots/borgo-valley-spire.jpg), or south to the garden, parade ground and hillside vineyards. The forest trunks take lines.

Build this sandbox with `python tools/dev.py playtest --scene Assets/_Project/Sandbox/en/Graphics/Borgo.unity`. The regular playtest still opens the greybox. The city mesh and its simplified collider are generated together when the scene loads. BorgoDistricts sets the streets, roof walks and landmarks. BorgoLandscape sets the river, terrain and planting.

## Evidence

- Unity 6000.7.1f1 PlayMode passed 17/17 locally including ten Borgo tests. Checked the four corners, 3-5 m alley, 24 m clear plaza radius, tower launch, running all three bridges, climbing the bank, crossing on a line, finding a forest anchor and clearance along the avenue.
- Before and after, `python tools/dev.py autoplay` passed 31/31 in the greybox. Street covered 190.6 m in 7.8 s at 55 m/s peak. Jump height stayed 2.4 m.
- Reviewed Unity renders including the fog-free overhead view. The valley generated 590,010 visual vertices and 53,348 collider vertices.

## Decisions

The 500 m square includes the countryside. The 40/35/20/5 split describes approximate district widths across town, before landmarks and plazas. Target gaps are 25-40 m, 12-25 m, 5-10 m and 3-5 m. Bends and varying house widths change individual clearances. Keep the existing movement and 80 m line range. The shallow river is traversable on foot.

## Failed approaches

Vineyard strips inherited the last quay building's rotation. Reset the placement frame before laying them out. A stationary reel alone reached x=108.9 after 1.04 seconds from the west bank. Steering during the reel and releasing at midstream carried the player past x=130.

## Open problems

Human movement feel, multiplayer and frame rate on other machines remain untested. The city still uses one visible mesh. The distant hills beyond the playable square are scenery. Lines can still pass through buildings after attachment.

## Next step

From the launch roof, swing to the clock, turn right through the alleys and try releasing over the middle bridge to reach the far bank without touching down.
