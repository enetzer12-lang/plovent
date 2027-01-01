---
name: change-gameplay
description: Change how the game plays or feels, then prove it with measurements before a person playtests it.
---

<!-- GENERATED from .agents/skills/change-gameplay/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Change gameplay

1. **Turn the request into numbers.** "Too fast" might become "top speed under 40 m/s, and the gap takes 4 to 6 seconds". Tell the human your targets before you build. If the request could mean two different things, ask.
2. **Measure first.** Run `python tools/dev.py autoplay` and keep the results, so you can compare.
3. **Write the targets down as checks.** Put rules that always hold in EditMode or PlayMode tests. Put pace, height and reach in a route in `Assets/_Project/Autoplay/`.
4. **Make the change.** For movement, read `docs/knowledge/grapple-movement.md` first.
5. **Measure again.** Run `autoplay`, and look at the screenshots yourself. Change a target only when the human wants different behaviour, never to get a pass.
6. **Hand it over.** Commit, run `python tools/dev.py playtest`, and give the human the full path, the before and after numbers, and what to pay attention to.
7. **Say what you cannot judge.** Measurements show that the game does what was asked. Only a person can say whether it is fun.
