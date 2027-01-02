---
title: Onboarding
summary: From a blank Windows computer to a first merged pull request.
tags: [setup, onboarding]
status: current
updated: 2026-12-31
paths: [tools/devlib/setup_clone.py, tools/devlib/doctor.py]
---

# Onboarding

This takes you from a blank Windows 11 computer to your first merged pull request. Type passwords and tokens only into the official sign-in pages, never into an agent chat.

## 1. Get access to GitHub

1. Create an account at [github.com](https://github.com/signup) and turn on two-factor authentication.
2. Send your username to `en`, who invites you to the repository.
3. Accept the invitation from your email or your GitHub notifications.

## 2. Install the tools

In PowerShell:

```powershell
winget install Git.Git
winget install GitHub.GitLFS
winget install GitHub.cli
winget install Python.Python.3.12
winget install Unity.UnityHub
winget install Unity.CLI
```

The repository is public, so everyone can see the name and email on your commits. Hide your real address first: on GitHub, open **Settings > Emails** and turn on both **Keep my email addresses private** and **Block command line pushes that expose my email**.

Then close and reopen PowerShell and sign in. The last three commands set your private `noreply` address for your commits:

```powershell
gh auth login
git config --global user.name "Your name or username"
$id = gh api user --jq .id
$login = gh api user --jq .login
git config --global user.email "${id}+${login}@users.noreply.github.com"
```

Check it with `git config user.email`. It should end in `@users.noreply.github.com`.

## 3. Install an agent, or both

Both agents follow the same rules, so choose freely.

**Claude Code**

1. Run `winget install Anthropic.ClaudeCode`.
2. Run `claude` and sign in.
3. Add Unity's plugin:
   ```powershell
   claude plugin marketplace add Unity-Technologies/unity-agent-plugin
   claude plugin install unity@unity-agent-plugin
   ```

**Codex**

1. Install [Node.js](https://nodejs.org), then run `npm install -g @openai/codex`.
2. Run `codex` and sign in.
3. Add Unity's plugin:
   ```powershell
   codex plugin marketplace add Unity-Technologies/unity-agent-plugin
   codex plugin add unity@unity-agent-plugin
   ```

## 4. Clone and configure

Use a short path such as `C:\dev`, because Unity creates long file names:

```powershell
cd C:\dev
gh repo clone enetzer12-lang/plovent
cd plovent
python tools/dev.py setup --developer lm
```

## 5. Install Unity

1. Open Unity Hub and sign in. A free Personal licence is enough if you qualify for it.
2. Install the exact version named in `ProjectSettings/ProjectVersion.txt`. You can also run `unity install <version>`.
3. Run `setup` again, so Git can use Unity's merge tool:
   ```powershell
   python tools/dev.py setup
   python tools/dev.py doctor
   ```
4. Fix every `FAIL` that `doctor` reports. Each one says how.
5. In Unity Hub, add the `plovent` folder and open it. The first import takes several minutes. Load `Assets/_Project/Scenes/Bootstrap.unity`, press Play and choose **Free Roam**. The Console should show `first scene ready`.

## 6. Make your first pull request

Start your agent in the `plovent` folder. A small script then shows it the state of the project at the start of every session, but only after you allow it once:

- **Claude Code** asks whether you trust the folder. Accept.
- **Codex** skips the script until you run `/hooks` and trust it. Until then, `AGENTS.md` tells Codex to run the same command itself.

Then paste this:

```text
I'm "lm", a new developer on this project. This is my first session.

Explain in plain language what state the project is in and what the main rules are.

Then help me make a small first pull request, so I learn the workflow: add one line that I
choose to Assets/_Project/Sandbox/lm/README.md. Use the repository's skills for starting the
session, opening the pull request and wrapping up. Run each command yourself, tell me what it
does, and show me its real output. Ask me before you merge.

Never ask me to paste passwords, tokens or licence files into this chat.
```

After that, read the [Git guide](git.md) and the [Unity guide](unity.md). If something breaks, see [troubleshooting](troubleshooting.md).
