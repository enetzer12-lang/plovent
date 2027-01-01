"""Makes a playable build of one scene, and plays it automatically to measure the result."""
import json
import subprocess
import sys
import time

from . import build, unity
from .common import CONFIG, ROOT, STATE_DIR, DevError, dirty_files, rev

FOLDER = ROOT / "Builds" / "Playtest"
AUTOPLAY_TIMEOUT = 120


def version_folder(sha, dirty, now=None):
    """Every version gets its own folder, so an older build can stay open while a newer one is made."""
    return f"{sha[:7]}-changed-{now or time.strftime('%Y%m%d-%H%M%S')}" if dirty else sha[:7]


def matching_build(folder, scene):
    """Return the finished build in this folder if it contains this scene."""
    try:
        manifest = json.loads((folder / build.MANIFEST).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return None
    executable = folder / f"{manifest.get('product')}.exe"
    return executable if manifest.get("scene") == scene and executable.exists() else None


def find_or_build(scene):
    """Return the executable for exactly the current files, building it if necessary."""
    if sys.platform != "win32":
        raise DevError("Playtest builds are only set up for Windows. See docs/guides/playtesting.md.")
    if not (ROOT / scene).is_file():
        raise DevError(f"There is no scene at {scene}.")
    sha = rev("HEAD")
    if sha is None:
        raise DevError("There is no commit to build yet.")
    dirty = bool(dirty_files())
    folder = FOLDER / version_folder(sha, dirty)
    existing = None if dirty else matching_build(folder, scene)
    if existing:
        print(f"Using the existing build of {sha[:7]}.")
        return existing
    version = f"{unity.project_setting('bundleVersion')}-playtest"
    return build.package("playtest", version, folder, scene=scene, smoke=False)


def run(scene=None, play=False):
    executable = find_or_build(scene or CONFIG["playtest_scene"])
    print(f"\nPlay it by starting:\n  {executable}")
    if play:
        subprocess.Popen([str(executable)], cwd=executable.parent)
    return 0


def judge(report):
    """Return (ok, printable lines) for an autoplay report."""
    lines = []
    for check in report.get("checks", []):
        unit = f" {check['unit']}" if check["unit"] else ""
        lines.append(f"{'PASS' if check['passed'] else 'FAIL'}  {check['route']}: {check['name']} "
                     f"{check['value']:.1f}{unit} (target {check['min']:g} to {check['max']:g})")
    lines += [f"FAIL  The game logged an error: {error}" for error in report.get("errors", [])]
    if not report.get("checks"):
        # A missing route or a broken scene must never count as a pass.
        lines.append("FAIL  Nothing was measured.")
    return not any(line.startswith("FAIL") for line in lines), lines


def autoplay(scene=None, route=None):
    executable = find_or_build(scene or CONFIG["playtest_scene"])
    results = STATE_DIR / "autoplay" / time.strftime("%Y%m%d-%H%M%S")
    results.mkdir(parents=True)
    command = [str(executable), "-autoplay", str(results), "-screen-fullscreen", "0", "-screen-width", "1280",
               "-screen-height", "720", "-logFile", str(results / "player.log")]
    if route:
        command += ["-autoplayRoute", route]
    # Open the window without taking the keyboard away from whoever is working on this computer.
    window = subprocess.STARTUPINFO()
    window.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    window.wShowWindow = 4  # SW_SHOWNOACTIVATE
    print("Playing the routes...")
    try:
        code = subprocess.run(command, cwd=executable.parent, timeout=AUTOPLAY_TIMEOUT, startupinfo=window).returncode
    except subprocess.TimeoutExpired:
        raise DevError(f"Autoplay did not finish within {AUTOPLAY_TIMEOUT}s. See {results / 'player.log'}")
    try:
        report = json.loads((results / "report.json").read_text(encoding="utf-8"))
    except (OSError, ValueError):
        raise DevError(f"The game ended with code {code} and no report. See {results / 'player.log'}")
    ok, lines = judge(report)
    print("\n".join(lines))
    print(f"Screenshots, samples.csv and the log: {results}")
    print(f"{'PASS' if ok else 'FAIL'}  autoplay")
    return 0 if ok else 1
