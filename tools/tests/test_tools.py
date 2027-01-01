"""Tests for the project tooling. Run: python -m unittest discover -s tools/tests -t tools

Git tests build a small throwaway repository, so they never touch the real one.
"""
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))

from devlib import build, common, docs, hooks, playtest, policy, release, session, skills, unity, verify  # noqa: E402

GUID_A, GUID_B = "a" * 32, "b" * 32
DOC = "---\ntitle: T\nsummary: S\ntags: [x]\nstatus: {status}\nupdated: 2026-01-01\npaths: [{paths}]\n---\n\nText\n"


class NameTests(unittest.TestCase):
    def test_branch_names(self):
        for name in ("feat/en/grapple-aim", "chore/lm/x1", "revert-12-feat/en/grapple-aim"):
            self.assertIsNone(policy.branch_problem(name), name)
        for name in ("feat/alex/aim", "feature/en/aim", "feat/en/Aim", "feat/en/", "feat/en/a--b", "aim"):
            self.assertIsNotNone(policy.branch_problem(name), name)

    def test_titles(self):
        for title in ("feat: add aim", "fix(core)!: stop drift", 'Revert "feat: add aim"'):
            self.assertIsNone(policy.title_problem(title), title)
        for title in ("add aim", "feat:", "Feat: aim", "feat(Core): aim", ""):
            self.assertIsNotNone(policy.title_problem(title), title)


class MetaTests(unittest.TestCase):
    def test_complete_assets_pass(self):
        self.assertEqual([], policy.meta_problems(["Assets/A.meta", "Assets/A/b.cs", "Assets/A/b.cs.meta", "README.md"]))

    def test_missing_and_orphaned(self):
        self.assertEqual(["Assets/a.cs has no committed .meta file"], policy.meta_problems(["Assets/a.cs"]))
        self.assertEqual(["Assets/a.cs.meta has no committed asset"], policy.meta_problems(["Assets/a.cs.meta"]))

    def test_folder_needs_meta(self):
        self.assertEqual(["Assets/A has no committed .meta file"],
                         policy.meta_problems(["Assets/A/b.cs", "Assets/A/b.cs.meta"]))

    def test_ignored_and_embedded_packages(self):
        self.assertEqual([], policy.meta_problems(["Assets/.hidden/x", "Assets/Docs~/x.md", "Packages/manifest.json"]))
        self.assertEqual(["Packages/mine/a.cs has no committed .meta file"], policy.meta_problems(["Packages/mine/a.cs"]))


class DocsTests(unittest.TestCase):
    def test_frontmatter(self):
        data = docs.parse_frontmatter(DOC.format(status="current", paths="Assets/A, tools/"))
        self.assertEqual(["Assets/A", "tools/"], data["paths"])
        for broken in ("no frontmatter", "---\ntitle: T\n", "---\ntags: x\n---\n"):
            with self.assertRaises(ValueError):
                docs.parse_frontmatter(broken)

    def test_note_sections(self):
        complete = "".join(f"## {section}\n\nText\n\n" for section in session.SECTIONS)
        self.assertEqual([], session.note_problems(complete))
        self.assertEqual(1, len(session.note_problems(complete.replace("## Next step\n\nText", "## Next step\n"))))
        self.assertEqual(1, len(session.note_problems(complete.replace("## Evidence\n\nText", f"## Evidence\n\n{session.PLACEHOLDER}"))))


class SkillTests(unittest.TestCase):
    def test_marker_follows_frontmatter(self):
        text = skills.mark_generated("---\nname: a\ndescription: d\n---\n\n# A\n", "a", "SKILL.md")
        self.assertTrue(text.startswith("---\nname: a\n"))
        self.assertIn("GENERATED", text)

    def test_wrong_name_is_rejected(self):
        with self.assertRaises(common.DevError):
            skills.mark_generated("---\nname: b\ndescription: d\n---\n", "a", "SKILL.md")


class VerifyTests(unittest.TestCase):
    def results(self, text):
        folder = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, folder)
        path = Path(folder) / "results.xml"
        path.write_text(text, encoding="utf-8")
        return path

    def run_with(self, xml, code):
        """Run one test platform against a fake Unity that writes the given report."""
        source = self.results(xml)

        def fake_batch(_name, arguments):
            if xml:
                shutil.copy(source, arguments[-1])
            return code, Path("missing.log")

        with mock.patch.object(unity, "batch", fake_batch), mock.patch.object(verify, "STATE_DIR", source.parent), \
                mock.patch("builtins.print"):
            return verify.run_tests("EditMode")[0]

    def test_outcomes(self):
        passed = '<test-run total="1" passed="1"><test-case fullname="A" result="Passed"/></test-run>'
        failed = '<test-run total="1" passed="0"><test-case fullname="A" result="Failed"/></test-run>'
        empty = '<test-run total="0" passed="0"/>'
        self.assertTrue(self.run_with(passed, 0))
        self.assertFalse(self.run_with(passed, 1), "a non-zero exit code must fail")
        self.assertFalse(self.run_with(failed, 2))
        self.assertFalse(self.run_with(empty, 0), "an empty suite must not pass")
        self.assertFalse(self.run_with("", 1), "a compile error leaves no report and must fail")


class PlaytestTests(unittest.TestCase):
    CHECK = {"route": "gap", "name": "time", "value": 4.0, "min": 3.0, "max": 10.0, "unit": "s", "passed": True}

    def test_all_targets_met(self):
        ok, lines = playtest.judge({"checks": [self.CHECK], "errors": []})
        self.assertTrue(ok)
        self.assertEqual(lines, ["PASS  gap: time 4.0 s (target 3 to 10)"])

    def test_failures(self):
        missed = {**self.CHECK, "value": 12.0, "passed": False}
        for report in ({"checks": [self.CHECK, missed]}, {"checks": [self.CHECK], "errors": ["NullReference"]},
                       {"checks": [], "errors": []}, {}):
            self.assertFalse(playtest.judge(report)[0], report)

    def test_changed_files_never_reuse_a_folder(self):
        sha = "0123456789abcdef"
        self.assertEqual(playtest.version_folder(sha, False), "0123456")
        self.assertEqual(playtest.version_folder(sha, True, now="20270101-120000"), "0123456-changed-20270101-120000")


class ReleaseTests(unittest.TestCase):
    TEXT = "# Changelog\n\n## [Unreleased]\n\n## [0.2.0] - 2027-01-02\n\n- New\n\n## [0.1.0]\n\n- Old\n"

    def test_notes_come_from_one_version(self):
        self.assertEqual("- New", release.changes(self.TEXT, "0.2.0"))
        self.assertEqual("- Old", release.changes(self.TEXT, "0.1.0"))
        for version in ("0.3.0", "Unreleased", "0x1.0"):
            with self.assertRaises(common.DevError):
                release.changes(self.TEXT, version)

    def test_a_published_version_is_never_replaced(self):
        found = subprocess.CompletedProcess([], 0)
        with mock.patch.object(release, "run_command", return_value=found):
            with self.assertRaisesRegex(common.DevError, "already published"):
                release.require_new("v0.1.0")


class ContractTests(unittest.TestCase):
    def test_smoke_marker_matches_the_game(self):
        source = (common.ROOT / "Assets/_Project/Core/SmokeTest.cs").read_text(encoding="utf-8")
        self.assertIn(f'"{build.READY_MARKER}"', source)

    def test_every_hook_calls_git_lfs(self):
        for name in ("pre-push", "post-checkout", "post-commit", "post-merge"):
            self.assertIn(f"git lfs {name}", (common.ROOT / ".githooks" / name).read_text(encoding="utf-8"))


class RepositoryTests(unittest.TestCase):
    """Runs the real checks and hooks against a throwaway clone layout."""

    def setUp(self):
        self.folder = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.folder, True)
        root = self.folder / "work"
        root.mkdir()
        self.root = root
        env = mock.patch.dict("os.environ", common.clean_git_env(), clear=True)
        env.start()
        self.addCleanup(env.stop)
        for module, names in ((common, {"ROOT": root}), (policy, {"ROOT": root}), (session, {
                "ROOT": root, "SESSIONS": root / "docs/sessions", "DOCS_STATUS": root / "docs/STATUS.md"}),
                (docs, {"ROOT": root, "DOCS": root / "docs", "INDEX": root / "docs/INDEX.md"}),
                (skills, {"ROOT": root, "SOURCE": root / ".agents/skills", "TARGET": root / ".claude/skills"})):
            for name, value in names.items():
                patch = mock.patch.object(module, name, value)
                patch.start()
                self.addCleanup(patch.stop)
        self.git("init", "-q", "-b", "main")
        for key, value in (("user.name", "Test"), ("user.email", "test@example.invalid"), ("dev.developer", "en"),
                           ("commit.gpgsign", "false"), ("core.autocrlf", "false")):
            self.git("config", key, value)
        self.git("lfs", "install", "--local", "--skip-repo")
        self.write(".gitattributes", "*.png filter=lfs diff=lfs merge=lfs -text\n")
        self.write("AGENTS.md", "rules\n")
        self.write("CLAUDE.md", "@AGENTS.md\n")
        self.write(".agents/skills/a/SKILL.md", "---\nname: a\ndescription: d\n---\n\nA\n")
        self.write("docs/STATUS.md", DOC.format(status="current", paths="Assets/"))
        self.write("Assets/a.cs", "class A {}\n")
        self.write("Assets/a.cs.meta", f"fileFormatVersion: 2\nguid: {GUID_A}\n")
        with mock.patch("builtins.print"):
            skills.run()
            docs.run()
        self.commit_all()
        self.git("update-ref", "refs/remotes/origin/main", "HEAD")

    def git(self, *args):
        return subprocess.run(["git", *args], cwd=self.root, check=True, capture_output=True, text=True).stdout.strip()

    def write(self, name, text):
        common.write_text(self.root / name, text)

    def commit_all(self):
        self.git("add", "-A")
        self.git("commit", "-q", "--no-verify", "-m", "chore: test")

    def failures(self, **options):
        self.git("add", "-A")
        return " | ".join(policy.evaluate(**options).failures)

    def test_clean_repository_passes(self):
        self.assertEqual("", self.failures(branch="main"))

    def test_missing_meta(self):
        self.write("Assets/b.cs", "class B {}\n")
        self.assertIn("Assets/b.cs has no committed .meta file", self.failures())

    def test_duplicate_guid(self):
        self.write("Assets/b.cs", "class B {}\n")
        self.write("Assets/b.cs.meta", f"fileFormatVersion: 2\nguid: {GUID_A}\n")
        self.assertIn("is shared by", self.failures())

    def test_large_file_and_raw_lfs_file(self):
        (self.root / "big.dat").write_bytes(b"\0" * (common.CONFIG["max_git_file_bytes"] + 1))
        self.assertIn("big.dat is 5.0 MB", self.failures())
        (self.root / "big.dat").unlink()
        (self.root / "art.png").write_bytes(b"raw image")
        self.assertEqual("", self.failures(), "a file stored through LFS is fine")
        self.git("-c", "filter.lfs.process=", "-c", "filter.lfs.clean=cat", "-c", "filter.lfs.required=false",
                 "add", "--renormalize", "art.png")
        self.assertIn("art.png should be an LFS pointer", " ".join(policy.size_problems(["art.png"])))

    def test_conflict_marker_secret_and_forbidden_folder(self):
        self.write("notes.txt", "<" * 7 + " HEAD\n")
        self.write("key.txt", "gh" + "p_" + "A" * 36 + "\n")
        self.write("Library/cache.txt", "x\n")
        found = self.failures()
        for expected in ("notes.txt:1 has a merge conflict marker", "key.txt:1 looks like a GitHub token",
                         "Library/cache.txt is in a generated folder"):
            self.assertIn(expected, found)

    def test_skill_drift_and_stale_index(self):
        self.write(".claude/skills/a/SKILL.md", "edited\n")
        self.write("docs/STATUS.md", DOC.format(status="draft", paths="Assets/"))
        found = self.failures()
        self.assertIn(".claude/skills/a/SKILL.md differs", found)
        self.assertIn("docs/INDEX.md is stale", found)

    def test_sync_never_deletes_a_handwritten_skill(self):
        self.write(".claude/skills/mine/SKILL.md", "my own work\n")
        with self.assertRaises(common.DevError):
            skills.run()
        self.assertTrue((self.root / ".claude/skills/mine/SKILL.md").exists())

    def test_session_note_and_stale_doc(self):
        self.git("switch", "-q", "-c", "feat/en/thing")
        self.write("Assets/a.cs", "class A { int x; }\n")
        self.commit_all()
        report = policy.evaluate(branch="feat/en/thing")
        self.assertIn("no session note", " ".join(report.failures))
        self.assertIn("docs/STATUS.md describes Assets/a.cs", " ".join(report.warnings))
        with self.assertRaisesRegex(common.DevError, "no session note"):
            hooks.check_pushed_branch("feat/en/thing", self.git("rev-parse", "HEAD"))

        note = session.create_note("en", "thing", "feat/en/thing", "Do it")
        docs.write_index()
        self.commit_all()
        self.assertEqual("", self.failures(branch="feat/en/thing"))
        self.assertIn("not marked done", self.failures(branch="feat/en/thing", ready=True))
        session.set_note_status(note, "done")
        docs.write_index()
        self.commit_all()
        self.assertEqual("", self.failures(branch="feat/en/thing", ready=True))

    def test_hooks_protect_main(self):
        with self.assertRaisesRegex(common.DevError, "Nobody commits"):
            hooks.pre_commit()
        sha = self.git("rev-parse", "HEAD")
        with self.assertRaisesRegex(common.DevError, "Nobody pushes"):
            hooks.pre_push([f"refs/heads/main {sha} refs/heads/main {'1' * 40}"])
        with self.assertRaisesRegex(common.DevError, "Nobody pushes"):
            hooks.pre_push([f"(delete) {common.ZERO_SHA} refs/heads/main {sha}"])
        with mock.patch("builtins.print"):
            self.assertEqual(0, hooks.pre_push([f"refs/heads/main {sha} refs/heads/main {common.ZERO_SHA}"]),
                             "the first push creates main")

    def test_verify_refuses_dirty_tree_and_skips_docs_only_branches(self):
        self.write("new.txt", "x\n")
        with self.assertRaisesRegex(common.DevError, "new.txt"):
            verify.run()
        self.git("switch", "-q", "-c", "docs/en/readme")
        self.commit_all()
        ok, summary = verify.verify_commit()
        self.assertTrue(ok)
        self.assertIn("Unity was not run", summary)

    def test_pull_request_overlap(self):
        requests = [{"number": 1, "title": "t", "headRefName": "feat/lm/x", "files": [{"path": "Assets/Scenes/A.unity"}]}]
        self.assertEqual(1, len(session.overlaps(requests, "feat/en/y", ["Assets/Scenes"])))
        self.assertEqual([], session.overlaps(requests, "feat/en/y", ["Assets/Other"]))
        self.assertEqual([], session.overlaps(requests, "feat/lm/x", ["Assets/Scenes"]))


class ConfigTests(unittest.TestCase):
    def test_ruleset_requires_both_checks(self):
        ruleset = json.loads((common.ROOT / ".github/rulesets/main.json").read_text(encoding="utf-8"))
        rules = {rule["type"]: rule.get("parameters", {}) for rule in ruleset["rules"]}
        contexts = {check["context"] for check in rules["required_status_checks"]["required_status_checks"]}
        self.assertEqual({"policy", common.CONFIG["status_context"]}, contexts)
        self.assertTrue(rules["required_status_checks"]["strict_required_status_checks_policy"])
        self.assertEqual(0, rules["pull_request"]["required_approving_review_count"])
        self.assertEqual([], ruleset["bypass_actors"])
        self.assertTrue({"deletion", "non_fast_forward"} <= rules.keys())


if __name__ == "__main__":
    unittest.main()
