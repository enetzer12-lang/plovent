---
title: Session 2027-01-01 11:30 en automatic-session-start
summary: Every new agent session starts with the session-start protocol, without anyone asking for it
tags: [session]
status: done
updated: 2027-01-01
paths: []
---

# automatic-session-start

Branch: `chore/en/automatic-session-start`

## Goal

Every new agent session starts with the session-start protocol, without anyone asking for it

## What changed

- Claude Code and Codex each have a startup hook that runs `dev.py session start` and shows the agent the result.
- `AGENTS.md` and the `session-start` skill now say that the protocol applies to every new session by default.
- The onboarding guide explains how to allow the hook once.

## Evidence

- A new Claude Code session that was given only "hi, what should we work on next?" named the open pull requests, the newest build and the next step. It said the startup hook had worked.
- A new Codex session given the same message followed the rule in `AGENTS.md` and read the project status without being asked. It could not run the command, because its sandbox did not find Python.
- With an invalid GitHub sign-in, the hook still ended with code 0 and printed the failure for the agent to read.
- Not tested: the Codex hook after approval, and macOS or Linux.

## Decisions

- `en` asked for the protocol to run by default.
- The hook only shows the project state. It never creates a branch, because that needs a goal.

## Failed approaches

- Piping `dev.py session start --type ...` into `head`: the command stops as soon as `head` closes, before it creates the branch.

## Open problems

- `en` and `lm` each need to trust the Codex hook with `/hooks` once.
- Codex's sandbox did not find Python. Updating Codex may help, since the installed version is old.

## Next step

`en` plays the newest build in `Builds/Playtest/` and says what feels wrong. Then run `git switch feat/en/grapple-prototype` and tune the movement in pull request 2.
