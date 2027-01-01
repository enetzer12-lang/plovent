"""Publishes the tagged version on GitHub Releases, where players and installed games look for it."""
import re
import tempfile
import time
import urllib.error
import urllib.request
from pathlib import Path

from . import build, launcher, unity
from .common import CONFIG, ROOT, DevError, checksum, git
from .common import run as run_command

CHANGELOG = ROOT / "CHANGELOG.md"
HOW_TO_PLAY = """## How to play

1. Download **{name}.exe** below. It is the only file you need, and it runs on 64-bit Windows 10 and 11.
2. Start it. It unpacks the game the first time, and installs new versions by itself from then on.
3. Windows may say that it does not know this program, because the file has no paid signature. Choose **More info**, then **Run anyway**.

Press Alt+F4 to quit. To remove the game, delete `{name}.exe` and the folder `%LOCALAPPDATA%\\{name}`.
"""


def changes(text, version):
    """Return the changelog entries of one version."""
    match = re.search(rf"^## \[{re.escape(version)}\][^\n]*\n(.*?)(?=^## |\Z)", text, re.M | re.S)
    if not match or not match.group(1).strip():
        raise DevError(f"CHANGELOG.md has no entries under '## [{version}]'. See docs/guides/packaging.md.")
    return match.group(1).strip()


def require_new(tag):
    """Players already have a published version, so its files must never change."""
    if run_command(["gh", "release", "view", tag], check=False).returncode == 0:
        raise DevError(f"{tag} is already published. Raise the version for a new release.")
    if not git("ls-remote", "--tags", "origin", f"refs/tags/{tag}"):
        raise DevError(f"The tag {tag} is not on GitHub yet. Push it first: docs/guides/packaging.md")


def download(url, target):
    with urllib.request.urlopen(url, timeout=60) as response, open(target, "wb") as handle:
        while block := response.read(1 << 20):
            handle.write(block)


def check_published(files):
    """Download the release through the public links, exactly like a player and like an installed game."""
    links = f"{CONFIG['releases_url']}/latest/download"
    with tempfile.TemporaryDirectory() as temporary:
        copy = Path(temporary) / "download"
        for file in files:
            name = file.name
            for attempt in range(6):
                try:
                    download(f"{links}/{name}", copy)
                    if checksum(copy) == checksum(file):
                        break
                except (urllib.error.URLError, TimeoutError):
                    pass
                time.sleep(5)  # GitHub needs a moment to move the "latest" links
            else:
                raise DevError(f"The release is published, but {links}/{name} does not give the new file.")
    print(f"PASS  The public downloads are the files that were built: {links}/")


def run():
    version, name = unity.project_setting("bundleVersion"), unity.project_setting("productName")
    tag = f"v{version}"
    notes = f"{changes(CHANGELOG.read_text(encoding='utf-8'), version)}\n\n{HOW_TO_PLAY.format(name=name)}"
    require_new(tag)
    build.run("release")
    single = build.SINGLE_FILE_FOLDER / version / f"{name}.exe"
    server = build.SERVER_FOLDER / version / build.server_archive_name()
    files = [single, single.parent / launcher.UPDATE_FILE, server, server.parent / build.SERVER_UPDATE_FILE]
    with tempfile.TemporaryDirectory() as temporary:
        notes_file = Path(temporary) / "notes.md"
        notes_file.write_text(notes, encoding="utf-8")
        run_command(["gh", "release", "create", tag, *files, "--verify-tag",
                     "--latest", "--title", f"{name} {version}", "--notes-file", notes_file])
    check_published(files)
    return 0
