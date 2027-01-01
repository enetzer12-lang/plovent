"""Shared helpers: configuration, subprocesses and Git queries."""
import hashlib
import json
import os
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CONFIG = json.loads((ROOT / "tools" / "config.json").read_text(encoding="utf-8"))
MAIN = CONFIG["main_branch"]
STATE_DIR = ROOT / ".dev"
ZERO_SHA = "0" * 40


class DevError(Exception):
    """An expected failure whose message tells the user what to do."""


def run(command, check=True, cwd=None, timeout=None, input=None, env=None):
    """Run a command and capture its output as UTF-8 text."""
    command = [str(part) for part in command]
    executable = shutil.which(command[0])
    if executable is None:
        raise DevError(f"'{command[0]}' is not installed or not on PATH. Run: python tools/dev.py doctor")
    try:
        result = subprocess.run([executable] + command[1:], cwd=cwd or ROOT, capture_output=True, text=True,
                                encoding="utf-8", errors="replace", timeout=timeout, input=input, env=env)
    except subprocess.TimeoutExpired:
        raise DevError(f"Timed out after {timeout}s: {' '.join(command)}")
    if check and result.returncode != 0:
        detail = (result.stderr or result.stdout).strip()
        raise DevError(f"Command failed ({result.returncode}): {' '.join(command)}\n{detail}")
    return result


def git(*args, check=True, **kwargs):
    return run(["git", "-c", "core.quotepath=off", *args], check=check, **kwargs).stdout.strip()


def git_ok(*args):
    return run(["git", *args], check=False).returncode == 0


def git_z(*args):
    """Run a Git command that separates paths with NUL and return the paths."""
    return [item for item in run(["git", *args]).stdout.split("\0") if item]


def rev(name):
    """Return the commit SHA for a revision, or None if it does not exist."""
    result = run(["git", "rev-parse", "--verify", "--quiet", name + "^{commit}"], check=False)
    return result.stdout.strip() or None


def current_branch():
    """Return the branch name, or None when HEAD is detached."""
    return git("symbolic-ref", "--quiet", "--short", "HEAD", check=False) or None


def has_remote():
    return bool(git("remote", "get-url", "origin", check=False))


def dirty_files():
    return git("status", "--porcelain", "--untracked-files=all").splitlines()


def base_revision(explicit=None):
    """Return the revision a branch is compared with, or None before one exists."""
    candidates = [explicit] if explicit else [f"origin/{MAIN}", MAIN]
    for candidate in candidates:
        if rev(candidate):
            return candidate
    if explicit:
        raise DevError(f"Base revision '{explicit}' does not exist. Run: git fetch origin")
    return None


def changed_files(base, head="HEAD"):
    """Files changed on this side since it split from base."""
    return git_z("diff", "--name-only", "--no-renames", "-z", f"{base}...{head}")


def is_under(path, prefixes):
    """True if path equals a prefix or sits inside it."""
    for prefix in prefixes:
        clean = prefix.rstrip("/")
        if path == clean or path.startswith(clean + "/"):
            return True
    return False


def unity_changes(files):
    return [path for path in files if is_under(path, CONFIG["unity_paths"])]


def developer():
    """The developer short name stored by `setup`, or None."""
    return git("config", "--get", "dev.developer", check=False) or None


def write_text(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)


def checksum(path):
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for block in iter(lambda: handle.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def clean_git_env():
    """Environment without the GIT_* variables that hooks inherit."""
    return {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}
