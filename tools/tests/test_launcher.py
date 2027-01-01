"""Runs the real launcher with a tiny stand-in game and a local copy of the releases page.

Needs Windows, because the launcher and its compiler do. Elsewhere, such as in the policy workflow, it is skipped.
"""
import http.server
import json
import os
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))

from devlib import common, launcher  # noqa: E402

NAME = "LauncherTest"
GAME = """
using System; using System.IO;
internal static class Game
{
    private static int Main(string[] args)
    {
        string result = Environment.GetEnvironmentVariable("LAUNCHER_TEST_RESULT");
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        File.WriteAllText(result + ".part", File.ReadAllText(Path.Combine(folder, "Data", "version.txt")) + "\\n" + string.Join("\\n", args));
        File.Move(result + ".part", result);
        return 7;
    }
}
"""


@unittest.skipUnless(sys.platform == "win32", "the launcher only runs on Windows")
class LauncherTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.shared = Path(tempfile.mkdtemp())
        cls.addClassCleanup(shutil.rmtree, cls.shared, True)
        cls.site = cls.shared / "site"
        cls.delay = 0

        class Handler(http.server.SimpleHTTPRequestHandler):
            def __init__(self, *args):
                super().__init__(*args, directory=str(cls.site))

            def do_GET(self):
                time.sleep(cls.delay)
                try:
                    super().do_GET()
                except OSError:
                    pass  # the launcher gave up waiting, which one test wants

            def log_message(self, *args):
                pass

        cls.server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        cls.server.daemon_threads = True
        threading.Thread(target=cls.server.serve_forever, daemon=True).start()
        cls.addClassCleanup(cls.server.server_close)
        cls.addClassCleanup(cls.server.shutdown)

        source = cls.shared / "Game.cs"
        source.write_text(GAME, encoding="utf-8")
        cls.game = cls.shared / f"{NAME}.exe"
        subprocess.run([str(launcher.find_compiler()), "-nologo", "-target:winexe", f"-out:{cls.game}", str(source)],
                       check=True, capture_output=True)
        cls.built = {version: cls.make(version) for version in ("1.0.0", "1.1.0")}

    @classmethod
    def make(cls, version):
        folder = cls.shared / f"game-{version}"
        (folder / "Data").mkdir(parents=True)
        shutil.copy(cls.game, folder)
        (folder / "Data" / "version.txt").write_text(version, encoding="utf-8")
        return launcher.create(folder, cls.shared / f"release-{version}", NAME, "Test", version,
                               f"http://127.0.0.1:{cls.server.server_port}/releases")

    def setUp(self):
        self.folder = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.folder, True)
        shutil.rmtree(self.site, ignore_errors=True)
        self.site.mkdir()
        type(self).delay = 0
        self.home = self.folder / "home"
        self.result = self.folder / "result.txt"
        (self.folder / "My Downloads").mkdir()
        self.exe = self.folder / "My Downloads" / f"{NAME} (1).exe"  # what a browser names a second download
        shutil.copy(self.built["1.0.0"], self.exe)
        self.env = {**os.environ, launcher.HOME_VARIABLE: str(self.home), "LAUNCHER_TEST_RESULT": str(self.result)}

    def publish(self, version, **changes):
        """Put a release on the local server the way GitHub lays it out."""
        built = self.built[version]
        latest, download = self.site / "releases/latest/download", self.site / f"releases/download/v{version}"
        latest.mkdir(parents=True)
        download.mkdir(parents=True)
        shutil.copy(built, download)
        fields = dict(line.split("=") for line in (built.parent / "update.txt").read_text("utf-8").splitlines())
        fields.update(changes)
        (latest / "update.txt").write_text("".join(f"{key}={value}\n" for key, value in fields.items()), "utf-8")

    def play(self, *args):
        """Start the launcher and return [version, *arguments] as the game saw them."""
        self.result.unlink(missing_ok=True)
        code = subprocess.run([str(self.exe), *args], env=self.env, timeout=40).returncode
        deadline = time.time() + 20
        while not self.result.exists():
            self.assertLess(time.time(), deadline, f"the game never started. {self.log()}")
            time.sleep(0.05)
        self.code = code
        return self.result.read_text(encoding="utf-8").strip("\n").split("\n")

    def log(self):
        path = self.home / "launcher.log"
        return path.read_text(encoding="utf-8") if path.exists() else "no launcher.log"

    def installed(self):
        return sorted(path.name.rsplit("-", 1)[0] for path in (self.home / "versions").iterdir())

    def wait_until(self, condition, message):
        deadline = time.time() + 10
        while not condition():
            self.assertLess(time.time(), deadline, f"{message}. {self.log()}")
            time.sleep(0.05)

    def assert_unchanged(self):
        self.assertEqual(common.checksum(self.built["1.0.0"]), common.checksum(self.exe))
        self.assertEqual([self.exe.name], [path.name for path in self.exe.parent.iterdir()])

    def test_plays_without_a_releases_page_and_passes_arguments_on(self):
        arguments = ["-screen-width", "two words", 'say "hi"', "C:\\folder name\\"]
        self.assertEqual(["1.0.0", *arguments], self.play(*arguments))
        self.assertEqual(0, self.code)
        self.assertEqual(["1.0.0"], self.installed())
        self.assert_unchanged()

    def test_second_start_reuses_the_files_and_repairs_damage(self):
        self.play()
        version = next((self.home / "versions").iterdir())
        executable = version / f"{NAME}.exe"
        created = executable.stat().st_mtime_ns, executable.stat().st_ino
        self.play()
        self.assertEqual(created, (executable.stat().st_mtime_ns, executable.stat().st_ino), "it was unpacked again")
        (version / "Data" / "version.txt").unlink()
        self.assertEqual(["1.0.0"], self.play())

    def test_updates_itself_and_cleans_up(self):
        self.play()
        self.publish("1.1.0")
        self.assertEqual(["1.1.0", "two words"], self.play("two words"))
        self.assertEqual(common.checksum(self.built["1.1.0"]), common.checksum(self.exe))
        self.wait_until(lambda: self.installed() == ["1.1.0"], "the old version is still installed")
        self.wait_until(lambda: [path.name for path in self.exe.parent.iterdir()] == [self.exe.name], "files are left over")
        self.assertEqual([], list((self.home / "downloads").iterdir()))
        self.assertEqual(["1.1.0"], self.play(), "the next start is a normal one")

    def test_an_exe_that_cannot_be_replaced_still_gets_the_update(self):
        self.publish("1.1.0")
        # An open handle without delete sharing has the same effect as a write-protected folder.
        with open(self.exe, "rb"):
            self.assertEqual(["1.1.0"], self.play())
        self.assert_unchanged()

    def test_a_damaged_download_is_never_started(self):
        for changes in ({"sha256": "0" * 64}, {"bytes": "10"}):
            with self.subTest(changes):
                shutil.rmtree(self.site)
                self.publish("1.1.0", **changes)
                self.assertEqual(["1.0.0"], self.play())
                self.assert_unchanged()

    def test_ignores_the_same_version_and_nonsense(self):
        self.publish("1.0.0")
        self.assertEqual(["1.0.0"], self.play())
        self.assertNotIn("Handed over", self.log())
        for text in ("<html>not found</html>", "version=9.9.9\n", ""):
            (self.site / "releases/latest/download/update.txt").write_text(text, encoding="utf-8")
            self.assertEqual(["1.0.0"], self.play())
        self.assert_unchanged()

    def test_a_silent_server_does_not_block_the_game(self):
        self.publish("1.1.0")
        type(self).delay = 12
        started = time.time()
        self.assertEqual(["1.0.0"], self.play())
        self.assertLess(time.time() - started, 11)

    def test_smoke_test_waits_for_the_game_and_ignores_updates(self):
        self.publish("1.1.0")
        self.assertEqual(["1.0.0", "-smokeTest"], self.play("-smokeTest"))
        self.assertEqual(7, self.code, "the game's own exit code must come back")


class BuildClassTests(unittest.TestCase):
    def test_values_are_escaped(self):
        text = launcher.build_class('A "quoted" name', "C", "1.2.0-dev", "id", "https://example.invalid/releases")
        self.assertIn(json.dumps('A "quoted" name'), text)
        self.assertIn('AssemblyVersion("1.2.0")', text)
        self.assertIn('Version = "1.2.0-dev"', text)


if __name__ == "__main__":
    unittest.main()
