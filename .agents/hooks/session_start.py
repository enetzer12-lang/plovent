"""Runs when Claude Code or Codex opens a new session, and gives the agent the project's state.

Registered in .claude/settings.json and .codex/hooks.json. Agents see whatever this prints.
It always exits with 0: a broken setup must reach the agent as text, not vanish as a hook error.
"""
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
print("`python tools/dev.py session start` ran automatically for this new session. Its output:\n")
try:
    result = subprocess.run([sys.executable, "tools/dev.py", "session", "start"], cwd=ROOT, stdin=subprocess.DEVNULL,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding="utf-8", errors="replace", timeout=45)
    print(result.stdout)
    print(f"Exit code: {result.returncode}")
except subprocess.TimeoutExpired:
    print("It did not finish within 45 seconds. Run it yourself.")
print("\nNow follow the session-start skill from step 2, before you edit anything.")
