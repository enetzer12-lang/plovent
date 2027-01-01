---
title: Multiplayer server guide
summary: How to install, update, test and repair the dedicated multiplayer server.
tags: [multiplayer, server, release, linux]
status: current
updated: 2027-01-01
paths: [tools/server/, tools/devlib/server.py, Assets/_Project/Modes/ServerStatus.cs]
---

# Multiplayer server guide

The server is a Linux build of the game without a screen. It follows the releases by itself: [0008](../decisions/0008-server-updates.md).

```sh
python tools/dev.py server install --host <ssh name>   # once, and again after changing tools/server/
python tools/dev.py build --server                     # build it from this folder
python tools/dev.py server push --host <ssh name>      # try that build there now; ends running games
```

It needs 64-bit Linux with systemd and Python 3.12 or newer, root access with an SSH key, working DNS, 2 GB of memory, and UDP port 7979 open to the players. Building it needs the modules **Linux Build Support (Mono)** and **Linux Dedicated Server Build Support** in the pinned Editor.

**Anyone who can reach the port can join.** Keep it in a private network.

## How an update happens

1. `dev.py release` publishes `PloventServer.tar.gz` and `server-update.txt` next to the game.
2. Every 3 minutes, `plovent-update.timer` starts `/opt/plovent/update.py`. It compares versions, downloads, and checks the SHA-256.
3. If people are playing, they see a notice. The switch happens when the last one leaves, or after 15 minutes.
4. The new server has 90 seconds to report its version in `/var/lib/plovent/server.txt`. Otherwise the previous version comes back, and the failed one is listed in `/opt/plovent/failed.txt` and never tried again.

A pushed test build runs until the updater finds a release that contains a server, which then replaces it. Players need a game build with the same version and the same networking code.

## Looking after it

| On the server | Use |
|---|---|
| `systemctl status plovent-server` | Is it running? |
| `journalctl -u plovent-server -f` | Who joins and leaves |
| `journalctl -u plovent-update` | What the updater did |
| `cat /var/lib/plovent/server.txt` | Version and number of players |
| `systemctl status unattended-upgrades` | Debian security updates, if you installed that package |
| `systemctl stop plovent-update.timer` | Pause updates until the next restart of the machine |

Versions are in `/opt/plovent/versions/`, and `/opt/plovent/current` points to the running one. Nothing is saved for players yet. When that changes, the updater has to copy it before each switch.
