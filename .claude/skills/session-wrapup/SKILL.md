---
name: session-wrapup
description: Finish or pause work in this repository. Use before ending any session that changed files.
---

<!-- GENERATED from .agents/skills/session-wrapup/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Session wrapup

1. Read the full diff: `git diff origin/main...HEAD` and `git diff`. Remove debug leftovers and unrelated changes.
2. Run `python tools/dev.py session wrapup`. Use `--wip` if the work is unfinished.
3. Fill in every section of the session note it names:
   - **Evidence:** commands you ran and what they printed. Say "not tested" where that is true.
   - **Failed approaches:** what you tried and why it did not work, so nobody repeats it.
   - **Next step:** one exact action the next session can start without asking anything.
4. Update what this work made outdated: `docs/STATUS.md`, `docs/knowledge/`, `docs/decisions/`. Replace old facts; do not append contradictions. Use the `record-decision` skill for new decisions.
5. Run `python tools/dev.py session wrapup` again until it passes.
6. Commit and push.
7. For finished work, run `python tools/dev.py verify --publish` last. Any later commit needs a new run.
8. Update the pull request with the `open-pr` skill.
9. Release locks you no longer need: `git lfs unlock <path>`.
10. Tell the human plainly what is done, what is unfinished, and what was not tested.
