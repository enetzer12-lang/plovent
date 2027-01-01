---
title: Session 2027-01-01 10:58 en playtest-tools
summary: Add repeatable playtest and autoplay commands, so people can play while agents work and agents can measure changes
tags: [session]
status: done
updated: 2027-01-01
paths: []
---

# playtest-tools

Branch: `chore/en/playtest-tools`

## Goal

Add repeatable playtest and autoplay commands, so people can play while agents work and agents can measure changes

## What changed

- `dev.py playtest` makes a playable build of one scene in its own folder. `dev.py autoplay` plays eight routes and checks 31 measurements.
- New assembly `Game.Autoplay`, left out of development and release builds.
- The grapple level moved from `Sandbox/en` to `Assets/_Project/Prototypes/Grapple`, because shared tools may not depend on a Sandbox folder.
- New skill `change-gameplay` and a playtesting guide.

## Evidence

- Tooling tests: 28/28 passed.
- `autoplay` passed all 31 checks with the tuned movement. An earlier version with 13 checks ran twice: two runs of one build gave identical reports and samples, in about 5 seconds each.
- Halving gravity in the scene failed the jump height and air time checks. An unknown route failed with "Nothing was measured".
- A development build passed its smoke test and did not contain `Game.Autoplay.dll`.
- Not tested: a release build, which needs a tag on `main`, and `playtest --play`.

## Decisions

- `en` approved adding both commands.
- `autoplay` is not a merge check. It needs a window and a graphics card, and its targets are still young.

## Failed approaches

- Starting the game without taking the focus (`SW_SHOWNOACTIVATE`): Unity activates its window anyway.

## Open problems

- Swinging reaches the 55 m/s limit. Whether that is too fast is for `en` to say.

## Next step

None for this branch once it is merged. Measure the next gameplay change with the `change-gameplay` skill.
