"""Packages the game, writes a manifest and smoke-tests the result."""
import datetime
import json
import os
import shutil
import subprocess
import sys
import tarfile
import tempfile
import time

from . import launcher, unity, verify
from .common import MAIN, ROOT, STATE_DIR, DevError, checksum, dirty_files, git, git_ok, rev, write_text

PLATFORM = "Windows64"
MANIFEST = "build-manifest.json"
READY_MARKER = "[SmokeTest] first scene ready"  # Game.Core.SmokeTest.ReadyMarker
SMOKE_TIMEOUT = 90
SINGLE_FILE_FOLDER = ROOT / "Builds" / "SingleFile"
SERVER_PLATFORM = "Linux64Server"
SERVER_FOLDER = ROOT / "Builds" / "Server"
SERVER_UPDATE_FILE = "server-update.txt"  # also in tools/server/update.py
AUTOPLAY_ASSEMBLY = "Game.Autoplay.dll"
# Unity writes these next to the game for debugging and says not to ship them.
NOT_SHIPPED = ("_BurstDebugInformation_DoNotShip", "_BackUpThisFolder_ButDontShipItWithYourGame")


def require_release_commit(version):
    """A release must be reproducible: clean, tagged, on main, and verified."""
    verify.require_clean_tree("A release build needs a clean tree. Commit or remove these files first:")
    tag = f"v{version}"
    if tag not in git("tag", "--points-at", "HEAD").split():
        raise DevError(f"A release build needs the tag {tag} on this commit. "
                       "Tags are created only when a human asks: docs/guides/packaging.md")
    main = f"origin/{MAIN}"
    if not rev(main) or not git_ok("merge-base", "--is-ancestor", "HEAD", main):
        raise DevError(f"A release build must come from a commit on {main}.")
    # Squash-merging creates a commit that no branch ever tested, so test it here.
    for platform in ("EditMode", "PlayMode"):
        ok, summary = verify.run_tests(platform)
        print(f"{'PASS' if ok else 'FAIL'}  {summary}")
        if not ok:
            raise DevError("verify failed, so no release was built.")


def prepare_output(output):
    """Empty the output folder, but only if this tool created it."""
    if output.exists() and any(output.iterdir()):
        if not (output / MANIFEST).exists() and not (output / ".building").exists():
            raise DevError(f"{output} has files this tool did not create. Move them away first.")
        shutil.rmtree(output)
    output.mkdir(parents=True, exist_ok=True)
    (output / ".building").touch()


def write_manifest(output, details):
    files = [{"path": path.relative_to(output).as_posix(), "bytes": path.stat().st_size, "sha256": checksum(path)}
             for path in sorted(output.rglob("*")) if path.is_file() and path.name not in (MANIFEST, ".building")]
    manifest = {**details, "files": files}
    (output / MANIFEST).write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    return len(files)


def smoke_test(executable, env=None):
    """Launch the build and expect it to reach its first playable scene and exit cleanly."""
    log = STATE_DIR / "logs" / f"{time.strftime('%Y%m%d-%H%M%S')}-smoke.log"
    command = [str(executable), "-smokeTest", "-screen-fullscreen", "0", "-screen-width", "640",
               "-screen-height", "360", "-logFile", str(log)]
    print(f"Smoke test: launching {executable.name}. Log: {log.relative_to(ROOT).as_posix()}")
    try:
        code = subprocess.run(command, cwd=executable.parent, timeout=SMOKE_TIMEOUT, env=env).returncode
    except subprocess.TimeoutExpired:
        raise DevError(f"Smoke test failed: the game did not exit within {SMOKE_TIMEOUT}s. See {log}")
    text = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
    if READY_MARKER not in text:
        raise DevError(f"Smoke test failed: the first scene was never ready (exit code {code}). See {log}")
    if code != 0:
        raise DevError(f"Smoke test failed: the game exited with code {code}. See {log}")
    print("PASS  Smoke test: the first scene loaded and the game exited cleanly.")


def require_no_autoplay(output):
    """The autopilot belongs in playtest builds only."""
    if any(output.rglob(AUTOPLAY_ASSEMBLY)):
        raise DevError(f"{AUTOPLAY_ASSEMBLY} ended up in this build. Check the define constraint in Game.Autoplay.asmdef.")


def package(profile, version, output, scene=None, smoke=True, server=False):
    """Build into a folder, check the result and write its manifest. Returns the executable."""
    unity.find_editor()
    unity.require_closed_project()
    sha = rev("HEAD")
    dirty = bool(dirty_files())
    if dirty:
        print("WARN  The tree has uncommitted changes, so this build does not match its commit exactly.")

    prepare_output(output)
    target = ["Linux64", "-standaloneBuildSubtarget", "Server", "-gameBuildServer"] if server else ["Win64"]
    arguments = ["-quit", "-buildTarget", *target, "-executeMethod", "Game.Editor.BuildCommand.Run",
                 "-gameBuildProfile", profile, "-gameBuildOutput", output]
    if scene:
        arguments += ["-gameBuildScene", scene]
    code, log = unity.batch(f"build-{profile}{'-server' if server else ''}", arguments)
    executable = output / f"{unity.project_setting('productName')}{'.x86_64' if server else '.exe'}"
    if code != 0 or not executable.exists():
        for line in unity.log_errors(log):
            print(f"  {line}")
        raise DevError(f"The build failed with exit code {code}. Full log: {log}")

    for folder in output.iterdir():
        if folder.is_dir() and folder.name.endswith(NOT_SHIPPED):
            shutil.rmtree(folder)
    if profile != "playtest":
        require_no_autoplay(output)
    if smoke:
        smoke_test(executable)
    count = write_manifest(output, {
        "product": unity.project_setting("productName"),
        "version": version,
        "commit": sha,
        "uncommittedChanges": dirty,
        "unityVersion": unity.pinned_version(),
        "platform": SERVER_PLATFORM if server else PLATFORM,
        "profile": profile,
        "scene": scene,
        "builtAtUtc": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "smokeTest": "passed" if smoke else "skipped",
    })
    (output / ".building").unlink()
    if not dirty and dirty_files():
        print("WARN  Unity changed project files while building. Review them, and commit them if they belong:\n  "
              + "\n  ".join(dirty_files()[:20]))
    print(f"PASS  {output.relative_to(ROOT).as_posix()} ({count} files, {MANIFEST} written)")
    return executable


def package_single_file(executable, version, smoke=True):
    """Wrap a finished build in the one .exe that players download. Returns its path."""
    output = SINGLE_FILE_FOLDER / version
    launcher.prepare_output(output)
    print("Packing everything into one file...")
    single = launcher.create(executable.parent, output, executable.stem, unity.project_setting("companyName"), version)
    if smoke:
        # Unpack into a throwaway folder, so this never touches a game installed on this computer.
        with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as home:
            smoke_test(single, env={**os.environ, launcher.HOME_VARIABLE: home})
    print(f"PASS  {single.relative_to(ROOT).as_posix()} ({single.stat().st_size / 1048576:.0f} MB)")
    return single


def server_archive_name():
    return f"{unity.project_setting('productName')}Server.tar.gz"  # also in tools/server/update.py


def for_linux(entry):
    """Windows knows no Linux permissions, and would let everyone on the server change the files."""
    entry.mode, entry.uid, entry.gid, entry.uname, entry.gname = 0o644, 0, 0, "root", "root"
    return entry


def package_server(profile, version, sha):
    """Build the dedicated Linux server and pack it for a release. It cannot start here, so nothing tests it yet."""
    executable = package(profile, version, ROOT / "Builds" / SERVER_PLATFORM / f"{version}-{sha[:7]}", smoke=False, server=True)
    output = SERVER_FOLDER / version
    output.mkdir(parents=True, exist_ok=True)
    archive = output / server_archive_name()
    with tarfile.open(archive, "w:gz") as bundle:
        for path in sorted(executable.parent.rglob("*")):
            if path.is_file() and path.suffix != ".debug":
                bundle.add(path, path.relative_to(executable.parent).as_posix(), filter=for_linux)
    write_text(output / SERVER_UPDATE_FILE, f"version={version}\nsha256={checksum(archive)}\nbytes={archive.stat().st_size}\n")
    print(f"PASS  {archive.relative_to(ROOT).as_posix()} ({archive.stat().st_size / 1048576:.0f} MB)")
    return archive


def run(profile, smoke=True, single_file=False, server=False):
    if sys.platform != "win32":
        raise DevError("Only Windows 64-bit builds on Windows are set up. See docs/guides/packaging.md.")
    sha = rev("HEAD")
    if sha is None:
        raise DevError("There is no commit to build yet.")
    version = unity.project_setting("bundleVersion")
    unity.find_editor()
    unity.require_closed_project()
    if profile == "release":
        require_release_commit(version)
    else:
        version += "-dev"
    if server or profile == "release":
        # First, because the Editor stays on the platform it built last.
        package_server(profile, version, sha)
        if profile != "release":
            return 0
    executable = package(profile, version, ROOT / "Builds" / PLATFORM / f"{version}-{sha[:7]}", smoke=smoke)
    if single_file or profile == "release":
        package_single_file(executable, version, smoke)
    return 0
