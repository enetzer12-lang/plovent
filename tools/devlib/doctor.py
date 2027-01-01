"""Diagnoses a machine and clone. Every problem says what is wrong, why it matters and how to fix it."""
import re
import shutil
import sys

from . import setup_clone, skills, unity
from .common import CONFIG, ROOT, DevError, developer, git, git_z, has_remote, run as run_command

LFS_HEADER = b"version https://git-lfs.github.com/spec/v1"


class Doctor:
    def __init__(self):
        self.failed = 0

    def ok(self, text):
        print(f"OK    {text}")

    def problem(self, text, why, fix, warning=False):
        self.failed += 0 if warning else 1
        print(f"{'WARN' if warning else 'FAIL'}  {text}\n        Why: {why}\n        Fix: {fix}")

    def version(self, name, command, minimum, why, fix, warning=False):
        """Check that a tool is installed and at least a minimum version."""
        wanted = ".".join(map(str, minimum))
        try:
            result = run_command(command, check=False, timeout=20)
            match = re.search(r"(\d+)\.(\d+)", result.stdout + result.stderr) if result.returncode == 0 else None
        except DevError:
            match = None
        if not match:
            self.problem(f"{name} was not found", why, fix, warning)
        elif tuple(map(int, match.groups())) < minimum:
            self.problem(f"{name} {match.group()} is older than {wanted}", why, fix, warning)
        else:
            self.ok(f"{name} {match.group()}")
            return True
        return False


def check_tools(doc):
    doc.ok(f"Python {sys.version.split()[0]}")
    doc.version("Git", ["git", "--version"], (2, 36), "all work goes through Git", "https://git-scm.com/downloads")
    doc.version("Git LFS", ["git", "lfs", "version"], (3, 0), "without it, art files are small text pointers",
                "install from https://git-lfs.com, then run setup again")
    if doc.version("GitHub CLI", ["gh", "--version"], (2, 40), "scripts use it for pull requests and the merge status",
                   "install from https://cli.github.com"):
        if run_command(["gh", "auth", "status"], check=False, timeout=30).returncode == 0:
            doc.ok("GitHub CLI is signed in")
        else:
            doc.problem("GitHub CLI is not signed in", "you cannot open pull requests or publish verify results",
                        "run `gh auth login` yourself; never paste a token into an agent chat")
    doc.version("Unity CLI", ["unity", "--version"], (1, 0), "agents use it to work with an open Unity Editor",
                "on Windows: winget install Unity.CLI", warning=True)
    for name, command in (("Claude Code", "claude"), ("Codex", "codex")):
        if shutil.which(command):
            doc.ok(f"{name} is installed")
        else:
            doc.problem(f"{name} was not found", "both agents are supported, and you need at least one",
                        "see docs/guides/onboarding.md", warning=True)


def check_unity(doc):
    version = unity.pinned_version()
    try:
        doc.ok(f"Unity {version} at {unity.find_editor()}")
    except DevError as error:
        doc.problem(f"Unity {version} is missing", "another version would rewrite project files for everyone", str(error))
    if sys.platform == "win32" and shutil.disk_usage(ROOT).free < 20 * 1024 ** 3:
        doc.problem("Less than 20 GB of disk space is free", "each worktree needs its own Library folder",
                    "free some space or remove old worktrees", warning=True)


def check_clone(doc):
    if developer() in CONFIG["developers"]:
        doc.ok(f"Developer name is '{developer()}'")
    else:
        doc.problem("This clone has no developer name", "branch names and session notes use it",
                    f"python tools/dev.py setup --developer <{'|'.join(CONFIG['developers'])}>")

    wrong = [key for key, value in setup_clone.expected_config().items()
             if git("config", "--local", "--get", key, check=False) != value]
    if wrong:
        doc.problem(f"Git settings are missing or different: {', '.join(wrong)}",
                    "without them, nothing stops a commit to main and scene merges are unsafe", "python tools/dev.py setup")
    else:
        doc.ok("Git hooks, Smart Merge and clone settings")
    if "git-lfs" in git("config", "--get", "filter.lfs.process", check=False):
        doc.ok("Git LFS filters")
    else:
        doc.problem("Git LFS filters are not set up", "art files would be committed straight into Git",
                    "python tools/dev.py setup")

    pointers = [path for path in git_z("ls-files", "-z", ":(attr:filter=lfs)")
                if (ROOT / path).is_file() and (ROOT / path).stat().st_size < 1024
                and (ROOT / path).read_bytes().startswith(LFS_HEADER)]
    if pointers:
        doc.problem(f"{len(pointers)} LFS files are not downloaded, such as {pointers[0]}",
                    "Unity cannot import a pointer file", "git lfs pull")
    if has_remote():
        doc.ok("Remote 'origin' is set")
    else:
        doc.problem("There is no 'origin' remote", "work cannot be shared or backed up",
                    "git remote add origin <repository URL>", warning=True)
    if skills.drift():
        doc.problem("The Claude Code skills differ from the shared ones", "the two agents would follow different steps",
                    "python tools/dev.py sync-skills")
    else:
        doc.ok("Skills are in sync")


def run():
    doc = Doctor()
    for check in (check_tools, check_unity, check_clone):
        try:
            check(doc)
        except DevError as error:
            doc.problem(str(error), "a required check could not run", "fix the problem above and run doctor again")
    print(f"\n{doc.failed} problem(s) to fix." if doc.failed else "\nReady to work.")
    return 1 if doc.failed else 0
