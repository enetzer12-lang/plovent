---
name: open-pr
description: Open, update or merge a pull request. Use for a draft when work starts, and again when it is ready.
---

<!-- GENERATED from .agents/skills/open-pr/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Open, update or merge a pull request

**Draft, as soon as work starts**

1. Push the branch, then run `gh pr create --draft --title "<title>" --body-file <file>`, where the file is a filled-in copy of `.github/pull_request_template.md` outside the repository.
2. Use a Conventional Commits title, such as `feat(grapple): add aim assist`. It becomes the commit on `main`.
3. In the description, list the scenes and systems you will touch, because other sessions read this to avoid conflicts.

**Ready**

1. Complete the `session-wrapup` skill first.
2. If `main` has moved, run `git fetch` and `git merge origin/main`, then push.
3. Run `python tools/dev.py verify --publish`.
4. Update the description with real test evidence, and screenshots for visual changes.
5. Run `gh pr ready`, then `gh pr checks --watch`.

**Merge**

1. Check whether the change needs a human's explicit yes: `AGENTS.md`, "Ask a human first". If it does, ask and wait.
2. When `policy` and `local/unity-verify` are both green, run `gh pr merge --squash --delete-branch`.
3. Never bypass a failing check or weaken one to get a merge.
