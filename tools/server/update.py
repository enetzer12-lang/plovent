#!/usr/bin/env python3
"""Keeps the multiplayer server on the newest release. Runs on the server, every few minutes.

It needs nothing but Python. How it fits together: docs/guides/server.md
"""
import argparse
import hashlib
import os
import re
import shutil
import subprocess
import tarfile
import time
import urllib.error
import urllib.request
from pathlib import Path

ARCHIVE = "PloventServer.tar.gz"
UPDATE_FILE = "server-update.txt"
EXECUTABLE = "Plovent.x86_64"
SERVICE = "plovent-server"
GRACE_SECONDS = 15 * 60
START_SECONDS = 90
MAX_BYTES = 2 * 1024 ** 3


def say(text):
    print(text, flush=True)


def read_fields(text):
    """Parse lines of key=value."""
    return dict(line.split("=", 1) for line in text.splitlines() if "=" in line)


def parse_version(text):
    """Return (major, minor, patch), or None for anything else, such as a test build."""
    match = re.fullmatch(r"(\d{1,6})\.(\d{1,6})\.(\d{1,6})", text or "")
    return tuple(map(int, match.groups())) if match else None


class Updater:
    def __init__(self, home, state, releases, grace=GRACE_SECONDS, start=START_SECONDS, poll=5):
        self.home, self.state = Path(home), Path(state)
        self.releases, self.grace, self.start, self.poll = releases, grace, start, poll
        self.versions = self.home / "versions"
        self.current = self.home / "current"
        self.notice = self.home / "notice.txt"
        self.failed = self.home / "failed.txt"

    # --- What is there? ---

    def installed(self):
        return os.path.basename(os.readlink(self.current)) if self.current.is_symlink() else None

    def newest(self):
        """Return (version, sha256, bytes) of the newest release, or None if it has no server."""
        try:
            with urllib.request.urlopen(f"{self.releases}/latest/download/{UPDATE_FILE}", timeout=30) as response:
                fields = read_fields(response.read(4096).decode("utf-8", "replace"))
        except urllib.error.HTTPError as error:
            if error.code == 404:
                return None
            raise
        version, sha, size = fields.get("version"), fields.get("sha256", ""), fields.get("bytes", "")
        if not parse_version(version) or not re.fullmatch(r"[0-9a-f]{64}", sha) or not size.isdigit():
            raise ValueError(f"{UPDATE_FILE} of the newest release makes no sense.")
        return version, sha, int(size)

    def is_wanted(self, version):
        if self.failed.exists() and version in self.failed.read_text().split():
            return False
        installed = parse_version(self.installed())
        return installed is None or parse_version(version) > installed

    def status(self):
        """What the running game server says about itself. Empty if it says nothing."""
        try:
            with open(os.open(self.state / "server.txt", os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0))) as handle:
                return read_fields(handle.read(4096))
        except (OSError, UnicodeDecodeError):
            return {}

    def players(self):
        count = self.status().get("players", "0")
        return int(count) if count.isdigit() and self.is_active() else 0

    # --- Steps ---

    def fetch(self, version, sha, size):
        """Download and unpack one version, unless it is already there."""
        target = self.versions / version
        if target.exists():
            return
        if size > MAX_BYTES:
            raise ValueError(f"{ARCHIVE} would be {size} bytes, which cannot be right.")
        self.versions.mkdir(parents=True, exist_ok=True)
        partial, archive = self.versions / ".partial", self.versions / ".download"
        shutil.rmtree(partial, ignore_errors=True)
        try:
            digest, received = hashlib.sha256(), 0
            with urllib.request.urlopen(f"{self.releases}/download/v{version}/{ARCHIVE}", timeout=60) as response, \
                    open(archive, "wb") as handle:
                while block := response.read(1 << 20):
                    received += len(block)
                    if received > size:
                        break
                    digest.update(block)
                    handle.write(block)
            if received != size or digest.hexdigest() != sha:
                raise ValueError(f"The download of {version} is damaged.")
            with tarfile.open(archive) as bundle:
                bundle.extractall(partial, filter="data")
            (partial / EXECUTABLE).chmod(0o755)
            partial.rename(target)
        finally:
            archive.unlink(missing_ok=True)
            shutil.rmtree(partial, ignore_errors=True)
        say(f"Downloaded {version}.")

    def wait_for_players(self, version):
        """Wait until nobody plays, but not longer than the grace time. The game server shows the notice."""
        if not self.players():
            return
        deadline = time.time() + self.grace
        say(f"{self.players()} players are online. {version} starts when they leave, or in {self.grace // 60} minutes.")
        self.notice.write_text(f"version={version}\nrestart_at={int(deadline)}\n")
        while time.time() < deadline and self.players():
            time.sleep(self.poll)

    def switch(self, version):
        link = self.home / ".current"
        link.unlink(missing_ok=True)
        link.symlink_to(Path("versions") / version)
        link.replace(self.current)
        (self.state / "server.txt").unlink(missing_ok=True)
        self.restart()

    def is_running(self, version):
        """A started server writes its version once it accepts players."""
        deadline = time.time() + self.start
        while time.time() < deadline:
            if self.is_active() and self.status().get("version") == version:
                return True
            time.sleep(min(self.poll, 1))
        return False

    def clean(self, keep):
        for folder in self.versions.iterdir():
            if folder.name not in keep:
                shutil.rmtree(folder, ignore_errors=True)

    def run(self):
        """Returns True unless something went wrong."""
        newest = self.newest()
        if newest is None or not self.is_wanted(newest[0]):
            return True
        version, before = newest[0], self.installed()
        self.fetch(*newest)
        try:
            self.wait_for_players(version)
            self.switch(version)
        finally:
            self.notice.unlink(missing_ok=True)
        if self.is_running(version):
            say(f"Now running {version}. Before: {before}.")
            self.clean({version, before})
            return True
        with open(self.failed, "a") as handle:
            handle.write(version + "\n")
        say(f"{version} did not start. It will not be tried again. Going back to {before}.")
        if before:
            self.switch(before)
            self.clean({before})
        return False

    # --- systemd ---

    def is_active(self):
        return subprocess.run(["systemctl", "is-active", "--quiet", SERVICE]).returncode == 0

    def restart(self):
        subprocess.run(["systemctl", "restart", SERVICE], check=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--home", default="/opt/plovent")
    parser.add_argument("--state", default="/var/lib/plovent")
    parser.add_argument("--releases", required=True, help="address of the GitHub releases page")
    args = parser.parse_args()
    try:
        return 0 if Updater(args.home, args.state, args.releases).run() else 1
    except (urllib.error.URLError, TimeoutError, ConnectionError) as error:
        say(f"The releases page cannot be reached, so nothing changes: {error}")
        return 0


if __name__ == "__main__":
    raise SystemExit(main())
