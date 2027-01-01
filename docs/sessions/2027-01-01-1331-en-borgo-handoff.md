---
title: Session 2027-01-01 13:31 en borgo-handoff
summary: Record Borgo playtest results and the remaining onboarding step
tags: [session]
status: done
updated: 2027-01-01
paths: []
---

# borgo-handoff

Branch: `docs/en/borgo-handoff`

## Goal

Record Borgo playtest results and the remaining onboarding step

## What changed

Confirmed that [Borgo valley](2027-01-01-1301-en-borgo-valley.md) reached main in #7. Updated the project status so onboarding starts with local setup.

## Evidence

- GitHub reported write access for the invited collaborator and no outstanding invitation.
- The map commit f3390a2 passed 29 EditMode and 17 PlayMode tests before merging as 048a0c5.
- The Windows playtest built with zero errors. Running `python tools/dev.py autoplay --scene Assets/_Project/Sandbox/en/Graphics/Borgo.unity --route run-and-jump` and repeating with `--route tuning-keys` passed all eight checks in that build. Run speed was 12 m/s and jump height was 2.4 m.

## Decisions

None.

## Failed approaches

The generic smoke test failed because it waits for a message from Bootstrap. The standalone Borgo build loads only Borgo. The two autoplay routes above exercised the player directly.

## Open problems

Local setup for the second developer and human feedback on the new routes remain unverified.

## Next step

Follow [the onboarding guide](../guides/onboarding.md#2-install-the-tools) on the second machine, starting with tool installation.
