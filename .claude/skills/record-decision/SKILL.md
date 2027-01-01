---
name: record-decision
description: Record or change a project decision, such as architecture, tools, packages or workflow.
---

<!-- GENERATED from .agents/skills/record-decision/SKILL.md. Edit that file, then run: python tools/dev.py sync-skills -->

# Record a decision

1. Search `docs/decisions/` first. If a decision on this topic exists, update it or replace it.
2. Copy the structure of an existing file to `docs/decisions/<next number>-<slug>.md`:
   - **Context:** the problem and its constraints.
   - **Options:** what was considered, with the real trade-offs.
   - **Choice:** what was chosen and why. For an open decision, say what would settle it.
   - **Consequences:** what becomes easier, what becomes harder, and how it is enforced.
3. Set `status` to `open`, `proposed`, `accepted` or `superseded`. Only a human can accept a decision.
4. When a decision replaces an older one, mark the old file `superseded` and link the two.
5. Set `paths` to the code it governs, so `check` can warn when that code changes.
6. Run `python tools/dev.py index` and commit both files.
