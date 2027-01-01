---
name: resolve-unity-conflict
description: Resolve merge conflicts in Unity scenes, prefabs, assets, .meta files or the docs index.
---

<!-- GENERATED from .agents/skills/resolve-unity-conflict/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Resolve a Unity conflict

1. Run `git status` and list the conflicted files. Work on one at a time.
2. Choose by file type:
   - **Scene, prefab or other Unity YAML:** Smart Merge has already run, so what remains is a real conflict. The file has **no conflict markers**; it silently contains our side. Never just `git add` it. Compare both sides with `git show :2:<path>` (ours) and `git show :3:<path>` (theirs). If you cannot tell which value is right, ask.
   - **Binary file:** it cannot be merged. Ask which version to keep, then use `git checkout --ours <path>` or `--theirs <path>`.
   - **`.meta` file:** keep the GUID that is already on `main`, or references to the asset will break. Never invent a GUID.
   - **`ProjectSettings/` or `Packages/`:** keep `main`'s version, then make your change again in Unity. This needs a human's yes.
   - **`docs/INDEX.md`:** run `python tools/dev.py index`. Never merge it by hand.
   - **`.claude/skills/`:** resolve `.agents/skills/`, then run `python tools/dev.py sync-skills`.
3. Make sure no conflict markers remain: `python tools/dev.py check`.
4. Open each merged scene or prefab in Unity. Look for missing scripts, missing references, duplicated objects and lost changes from either side.
5. Commit the merge, then run `python tools/dev.py verify`.
6. Record in the session note what conflicted and how you chose.

To give up and start over, run `git merge --abort`. Never force-push to escape a conflict.
