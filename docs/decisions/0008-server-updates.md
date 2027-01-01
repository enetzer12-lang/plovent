---
title: 0008: Server updates
summary: The multiplayer server installs each release by itself, from the same commit as the game.
tags: [networking, multiplayer, release, server]
status: accepted
updated: 2027-01-01
paths: [tools/devlib/release.py, tools/devlib/server.py, tools/server/]
---

# 0008: Server updates

**Status: accepted** by `en` on 2027-01-01, including the changes to `tools/` and the software on the server. How to use it: [server guide](../guides/server.md).

**Context.** The server and every player simulate the same movement and the same map, so both must run the same version. Players already get each release [by themselves](../guides/packaging.md#the-one-file-players-download) when they start the game. The server has to follow at nearly the same time, or nobody can join.

**Options**

- **The server fetches each release itself.** It works without the PC of a developer and needs no login to the server. A release has to contain the server too.
- **A developer pushes the server over SSH.** Simpler, but it works only from a PC with access, and forgetting it locks every player out.
- **Update on every merge to `main`.** The server would be ahead of the released game, so players could not join.

**Choice.** The server fetches releases.

1. `dev.py release` builds the game and the Linux server from the same tagged commit, tests both, and publishes them together.
2. The server looks for a new release every few minutes, downloads it and checks its SHA-256. The checksum finds damaged downloads. It does not protect against someone who can publish releases.
3. It switches when nobody is playing. If people are playing, it warns them and switches after 15 minutes.
4. It keeps the previous version. If the new one does not start properly, it goes back and logs why. Players with the new version then see that the server is not ready, until a fixed release is out.
5. When joining, the game and the server compare versions. If they differ, the player reads what to do: restart the game to update it, or wait for the server.
6. Saved player data will live outside the version folders, and be copied before each update. There is none yet.

Unreleased versions run as a second server on another port, which a developer starts by hand.

**The operating system** is separate. Debian installs its security updates by itself once `unattended-upgrades` is set up. The game server starts again after a reboot.

**Consequences**

- Releasing needs the Linux build module, and takes longer.
- Every release ends running sessions after 15 minutes at most.
- Whoever can publish a release can run code on the server too, not only on the PCs of players.
