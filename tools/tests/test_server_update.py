"""Runs the server's updater against a local copy of the releases page, with systemd replaced by a stand-in.

Needs symbolic links, so it runs on Linux, such as in the policy workflow, and is skipped on Windows.
"""
import hashlib
import http.server
import importlib.util
import io
import sys
import tarfile
import tempfile
import threading
import unittest
from pathlib import Path

SOURCE = Path(__file__).resolve().parents[1] / "server" / "update.py"
spec = importlib.util.spec_from_file_location("server_update", SOURCE)
update = importlib.util.module_from_spec(spec)
spec.loader.exec_module(update)


class VersionTests(unittest.TestCase):
    def test_only_plain_versions_count(self):
        self.assertEqual((0, 10, 2), update.parse_version("0.10.2"))
        for text in (None, "", "test-20270101-150000", "0.2.0-dev", "../0.2.0", "1.2", "1.2.3\n4"):
            self.assertIsNone(update.parse_version(text), text)


class FakeUpdater(update.Updater):
    """Plays systemd and the game server: a healthy version reports itself after a restart."""
    broken = ()
    online = 0
    restarts = 0

    def is_active(self):
        return True

    def restart(self):
        self.restarts += 1
        if self.installed() not in self.broken:
            self.report()

    def report(self):
        (self.state / "server.txt").write_text(f"version={self.installed()}\nplayers={self.online}\n")


@unittest.skipUnless(sys.platform.startswith("linux"), "the updater only runs on Linux")
class UpdaterTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.pages, self.home, self.state = (Path(folder.name) / name for name in ("pages", "home", "state"))
        for path in (self.pages, self.home, self.state):
            path.mkdir()
        handler = type("Quiet", (http.server.SimpleHTTPRequestHandler,), {"log_message": lambda *_: None})
        web = http.server.ThreadingHTTPServer(("127.0.0.1", 0), lambda *args: handler(*args, directory=self.pages))
        threading.Thread(target=web.serve_forever, daemon=True).start()
        self.addCleanup(web.server_close)
        self.addCleanup(web.shutdown)
        self.updater = FakeUpdater(self.home, self.state, f"http://127.0.0.1:{web.server_port}", grace=1, start=1, poll=0.05)

    def publish(self, version, damage=b"", member="Plovent.x86_64"):
        buffer = io.BytesIO()
        with tarfile.open(fileobj=buffer, mode="w:gz") as bundle:
            entry = tarfile.TarInfo(member)
            entry.size = len(version)
            bundle.addfile(entry, io.BytesIO(version.encode()))
        data = buffer.getvalue()
        folder = self.pages / "download" / f"v{version}"
        folder.mkdir(parents=True)
        (folder / update.ARCHIVE).write_bytes(data + damage)
        latest = self.pages / "latest" / "download"
        latest.mkdir(parents=True, exist_ok=True)
        (latest / update.UPDATE_FILE).write_text(
            f"version={version}\nsha256={hashlib.sha256(data).hexdigest()}\nbytes={len(data)}\n")

    def installed_folders(self):
        return sorted(path.name for path in (self.home / "versions").iterdir())

    def test_installs_updates_and_keeps_one_version_back(self):
        for version in ("0.1.0", "0.9.0", "0.10.0"):
            self.publish(version)
            self.assertTrue(self.updater.run())
            self.assertEqual(version, self.updater.installed())
        self.assertEqual(["0.10.0", "0.9.0"], self.installed_folders())
        self.assertTrue(self.updater.run())
        self.assertEqual(3, self.updater.restarts, "The same version must not restart the server again.")

    def test_never_goes_back_to_an_older_release(self):
        self.publish("0.3.0")
        self.updater.run()
        self.publish("0.2.0")
        self.updater.run()
        self.assertEqual("0.3.0", self.updater.installed())

    def test_a_release_replaces_a_test_build(self):
        (self.home / "versions" / "test-1").mkdir(parents=True)
        (self.home / "current").symlink_to("versions/test-1")
        self.publish("0.2.0")
        self.assertTrue(self.updater.run())
        self.assertEqual("0.2.0", self.updater.installed())

    def test_a_release_without_a_server_changes_nothing(self):
        self.assertTrue(self.updater.run())
        self.assertIsNone(self.updater.installed())

    def test_a_damaged_download_is_never_started(self):
        self.publish("0.1.0")
        self.updater.run()
        self.publish("0.2.0", damage=b"x")
        with self.assertRaises(ValueError):
            self.updater.run()
        self.assertEqual("0.1.0", self.updater.installed())
        self.assertEqual(["0.1.0"], self.installed_folders())

    def test_files_cannot_leave_their_folder(self):
        self.publish("0.2.0", member="../../escaped")
        with self.assertRaises(tarfile.FilterError):
            self.updater.run()
        self.assertFalse((self.home / "escaped").exists())
        self.assertIsNone(self.updater.installed())

    def test_goes_back_if_the_new_version_does_not_start(self):
        self.publish("0.1.0")
        self.updater.run()
        self.updater.broken = ("0.2.0",)
        self.publish("0.2.0")
        self.assertFalse(self.updater.run())
        self.assertEqual("0.1.0", self.updater.installed())
        self.assertEqual(["0.1.0"], self.installed_folders())
        restarts = self.updater.restarts
        self.assertTrue(self.updater.run())
        self.assertEqual(restarts, self.updater.restarts, "A broken version must not be tried again.")
        self.publish("0.2.1")
        self.assertTrue(self.updater.run())
        self.assertEqual("0.2.1", self.updater.installed())

    def test_waits_for_players_but_not_forever(self):
        self.publish("0.1.0")
        self.updater.run()
        self.updater.online = 2
        self.updater.report()
        self.publish("0.2.0")
        seen = []
        threading.Timer(0.4, lambda: seen.append((self.updater.installed(), self.updater.notice.read_text()))).start()
        self.assertTrue(self.updater.run())
        self.assertEqual("0.1.0", seen[0][0])
        self.assertIn("restart_at=", seen[0][1])
        self.assertEqual("0.2.0", self.updater.installed())
        self.assertFalse(self.updater.notice.exists())


if __name__ == "__main__":
    unittest.main()
