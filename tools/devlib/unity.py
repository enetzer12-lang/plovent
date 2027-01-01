"""Finds the pinned Unity Editor and runs it in batch mode."""
import json
import os
import re
import subprocess
import sys
import time
from pathlib import Path

from .common import ROOT, STATE_DIR, DevError

OVERRIDE = "UNITY_EDITOR_PATH"


def pinned_version():
    text = (ROOT / "ProjectSettings" / "ProjectVersion.txt").read_text(encoding="utf-8")
    match = re.search(r"^m_EditorVersion: (\S+)", text, re.M)
    if not match:
        raise DevError("ProjectSettings/ProjectVersion.txt has no m_EditorVersion line.")
    return match.group(1)


def project_setting(name):
    text = (ROOT / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
    match = re.search(rf"^  {re.escape(name)}: (.+)$", text, re.M)
    if not match:
        raise DevError(f"ProjectSettings.asset has no {name}.")
    return match.group(1).strip()


def editor_roots():
    """Folders where Unity Hub may keep installed editors."""
    home = Path.home()
    if sys.platform == "win32":
        roots = [Path(os.environ.get("ProgramFiles", r"C:\Program Files")) / "Unity" / "Hub" / "Editor"]
        hub = Path(os.environ.get("APPDATA", home)) / "UnityHub"
    elif sys.platform == "darwin":
        roots = [Path("/Applications/Unity/Hub/Editor")]
        hub = home / "Library" / "Application Support" / "UnityHub"
    else:
        roots = [home / "Unity" / "Hub" / "Editor"]
        hub = home / ".config" / "UnityHub"
    try:
        custom = json.loads((hub / "secondaryInstallPath.json").read_text(encoding="utf-8"))
        if custom:
            roots.insert(0, Path(custom))
    except (OSError, ValueError):
        pass
    return roots


def find_editor():
    """Return the pinned editor's executable, or raise with install instructions."""
    version = pinned_version()
    override = os.environ.get(OVERRIDE)
    if override:
        path = Path(override)
        if not path.is_file():
            raise DevError(f"{OVERRIDE} points to a missing file: {override}")
        if version not in path.as_posix():
            raise DevError(f"{OVERRIDE} must point to Unity {version}, and its path must contain that version: {override}")
        return path
    inside = {"win32": "Editor/Unity.exe", "darwin": "Unity.app/Contents/MacOS/Unity"}.get(sys.platform, "Editor/Unity")
    for root in editor_roots():
        candidate = root / version / inside
        if candidate.is_file():
            return candidate
    raise DevError(f"Unity {version} is not installed. Install exactly that version in Unity Hub "
                   f"(or: unity install {version}), or set {OVERRIDE} to its executable.")


def find_merge_tool():
    """Return UnityYAMLMerge from the pinned editor, or None."""
    try:
        editor = find_editor()
    except DevError:
        return None
    for candidate in (editor.parent / "Data" / "Tools" / "UnityYAMLMerge.exe",
                      editor.parent / "Data" / "Tools" / "UnityYAMLMerge",
                      editor.parent.parent / "Tools" / "UnityYAMLMerge"):
        if candidate.is_file():
            return candidate
    return None


def project_is_open():
    """True while an Editor has this project open.

    Unity holds Temp/UnityLockfile locked while it runs. After a crash the file can remain
    without a lock, so the file's existence alone proves nothing.
    """
    lock = ROOT / "Temp" / "UnityLockfile"
    if not lock.exists():
        return False
    try:
        with open(lock, "r+b") as handle:
            if sys.platform != "win32":
                import fcntl
                fcntl.lockf(handle, fcntl.LOCK_EX | fcntl.LOCK_NB)
        return False
    except OSError:
        return True


def require_closed_project():
    if project_is_open():
        raise DevError("This project is open in a Unity Editor, and Unity allows only one instance per project.\n"
                       "Save your work and close that Editor, or run this command from another Git worktree.\n"
                       "For a quick check in the open Editor, use the Unity CLI (`unity command`); "
                       "only this command can post the merge status.")


def log_errors(log, limit=15):
    """Return the distinct compiler errors and exceptions in a Unity log."""
    if not log.exists():
        return []
    found = []
    for line in log.read_text(encoding="utf-8", errors="replace").splitlines():
        if re.search(r"error CS\d+|^\w*Exception: |No valid Unity Editor license|Build Finished, Result: Failure", line):
            if line.strip() not in found:
                found.append(line.strip())
    return found[:limit]


def batch(name, arguments, timeout=3600):
    """Run the pinned Editor in batch mode. Returns (exit code, log path)."""
    editor = find_editor()
    require_closed_project()
    log = STATE_DIR / "logs" / f"{time.strftime('%Y%m%d-%H%M%S')}-{name}.log"
    log.parent.mkdir(parents=True, exist_ok=True)
    command = [str(editor), "-batchmode", "-projectPath", str(ROOT), "-logFile", str(log), *map(str, arguments)]
    print(f"Running Unity ({name}). Log: {log.relative_to(ROOT).as_posix()}")
    started = time.time()
    try:
        code = subprocess.run(command, cwd=ROOT, timeout=timeout, stdout=subprocess.DEVNULL,
                              stderr=subprocess.DEVNULL).returncode
    except subprocess.TimeoutExpired:
        raise DevError(f"Unity did not finish within {timeout}s. See {log}")
    print(f"Unity ({name}) exited with {code} after {time.time() - started:.0f}s.")
    return code, log
