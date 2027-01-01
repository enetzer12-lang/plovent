"""Policy checks. They need no Unity install, so GitHub Actions and the Git hooks both run them.

Most checks read the Git index, because that is what a commit or a fresh clone contains.
"""
import os
import re
import subprocess

from . import docs, skills
from .common import (CONFIG, MAIN, ROOT, base_revision, changed_files, current_branch, git_z, is_under, run,
                     unity_changes)

FORBIDDEN_FOLDERS = ("library", "temp", "obj", "build", "builds", "logs", "usersettings", "memorycaptures",
                     "recordings", ".vs", ".idea", ".dev")
FORBIDDEN_SUFFIXES = (".csproj", ".sln", ".slnx", ".unitypackage", ".orig", ".rej")
SECRET_FILES = re.compile(r"(^|/)(\.env(\.(?!example$)[^/]+)?|[^/]+\.(ulf|alf|pem|pfx|p12|keystore|jks)|id_(rsa|ed25519))$", re.I)
SECRET_PATTERNS = (
    ("private key", "-----BEGIN [A-Z ]*PRIVATE KEY-----"),
    ("GitHub token", "gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{50}"),
    ("Anthropic or OpenAI key", "sk-(ant|proj)-[A-Za-z0-9_-]{24}|sk-[A-Za-z0-9]{40}"),
    ("AWS access key", "AKIA[0-9A-Z]{16}"),
    ("Google API key", "AIza[0-9A-Za-z_-]{35}"),
    ("Slack token", "xox[abprs]-[A-Za-z0-9-]{20}"),
    ("Unity serial", "[A-Z][A-Z0-9]-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}"),
)
CONFLICT_PATTERN = r"^(<<<<<<< |>>>>>>> |\|\|\|\|\|\|\| )"
GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
LFS_HEADER = b"version https://git-lfs.github.com/spec/v1"


class Report:
    def __init__(self):
        self.failures, self.warnings, self.notices = [], [], []

    def fail(self, rule, problems, fix=None):
        for problem in problems:
            self.failures.append(f"[{rule}] {problem}")
        if problems and fix:
            self.failures.append(f"    Fix: {fix}")

    def warn(self, rule, problems):
        self.warnings.extend(f"[{rule}] {problem}" for problem in problems)

    def print(self):
        for label, items in (("NOTE", self.notices), ("WARN", self.warnings), ("FAIL", self.failures)):
            for item in items:
                print(item if item.startswith("    ") else f"{label}  {item}")
        print("Policy checks failed." if self.failures else "Policy checks passed.")
        return 1 if self.failures else 0


# --- Names -----------------------------------------------------------------------------------

def branch_problem(name):
    if re.fullmatch(r"revert-\d+-.+", name):  # created by GitHub's Revert button
        return None
    types, people = "|".join(CONFIG["branch_types"]), "|".join(CONFIG["developers"])
    if re.fullmatch(rf"({types})/({people})/[a-z0-9]+(-[a-z0-9]+)*", name):
        return None
    return f"'{name}' must look like <type>/<developer>/<slug>; types: {types}; developers: {people}"


def title_problem(title):
    """Validate a Conventional Commits subject, used for commits and PR titles."""
    if re.match(r'^Revert ".+"', title):
        return None
    if re.match(rf"^({'|'.join(CONFIG['commit_types'])})(\([a-z0-9-]+\))?!?: \S", title):
        return None
    return f"'{title}' must look like 'feat(scope): summary'; types: {', '.join(CONFIG['commit_types'])}"


# --- Repository contents ---------------------------------------------------------------------

def unity_ignores(path):
    """Unity does not import hidden files, `~` names, .tmp files or cvs folders."""
    return any(part.startswith(".") or part.endswith("~") or part.lower() == "cvs" for part in path.split("/")) \
        or path.endswith(".tmp")


def asset_root(path):
    """Return the folder whose contents need .meta files, or None if the path needs none."""
    parts = path.split("/")
    if parts[0] == "Assets" and len(parts) > 1:
        return "Assets"
    if parts[0] == "Packages" and len(parts) > 2:  # an embedded package
        return "/".join(parts[:2])
    return None


def meta_problems(files):
    assets, metas = set(), set()
    for path in files:
        root = asset_root(path)
        if root is None or unity_ignores(path):
            continue
        if path.endswith(".meta"):
            metas.add(path[:-len(".meta")])
            continue
        assets.add(path)
        parent = path.rsplit("/", 1)[0]
        while len(parent) > len(root):
            assets.add(parent)
            parent = parent.rsplit("/", 1)[0]
    missing = [f"{path} has no committed .meta file" for path in sorted(assets - metas)]
    orphaned = [f"{path}.meta has no committed asset" for path in sorted(metas - assets)]
    return missing + orphaned


def read_indexed(paths):
    """Return {path: bytes} from the Git index using a single Git process."""
    if not paths:
        return {}
    process = subprocess.run(["git", "cat-file", "--batch"], cwd=ROOT, capture_output=True,
                             input="".join(f":{path}\n" for path in paths).encode("utf-8"), check=True)
    output, position, contents = process.stdout, 0, {}
    for path in paths:
        end = output.index(b"\n", position)
        header = output[position:end].split()
        position = end + 1
        if header[-1] == b"missing":
            continue
        size = int(header[-1])
        contents[path] = output[position:position + size]
        position += size + 1
    return contents


def guid_problems(files):
    owners, problems = {}, []
    for path, content in read_indexed([path for path in files if path.endswith(".meta")]).items():
        match = GUID.search(content.decode("utf-8", "replace").replace("\r\n", "\n"))
        if match:
            owners.setdefault(match.group(1), []).append(path)
        else:
            problems.append(f"{path} has no valid GUID")
    problems += [f"GUID {guid} is shared by {', '.join(sorted(paths))}"
                 for guid, paths in sorted(owners.items()) if len(paths) > 1]
    return problems


def blob_sizes():
    """Return {path: size in bytes} for every file in the index."""
    entries = []
    for entry in git_z("ls-files", "-s", "-z"):
        info, path = entry.split("\t", 1)
        mode, sha, _stage = info.split()
        if mode != "160000":
            entries.append((path, sha))
    sizes = run(["git", "cat-file", "--batch-check=%(objectsize)"],
                input="".join(f"{sha}\n" for _path, sha in entries)).stdout.split()
    return {path: int(size) for (path, _sha), size in zip(entries, sizes)}


def lfs_paths(files):
    if not files:
        return set()
    output = run(["git", "check-attr", "-z", "--stdin", "filter"], input="\0".join(files) + "\0").stdout.split("\0")
    return {output[i] for i in range(0, len(output) - 2, 3) if output[i + 2] == "lfs"}


def size_problems(files):
    limit = CONFIG["max_git_file_bytes"]
    sizes, managed = blob_sizes(), lfs_paths(files)
    problems = [f"{path} is {size / 1048576:.1f} MB and is stored in Git, not LFS (limit {limit // 1048576} MB)"
                for path, size in sorted(sizes.items()) if size > limit and path not in managed]
    for path, content in sorted(read_indexed(sorted(managed)).items()):
        if content and not content.startswith(LFS_HEADER):
            problems.append(f"{path} should be an LFS pointer but its real content is in Git")
    return problems


def forbidden_problems(files):
    problems = []
    for path in files:
        if path.split("/", 1)[0].lower() in FORBIDDEN_FOLDERS and "/" in path:
            problems.append(f"{path} is in a generated folder")
        elif path.lower().endswith(FORBIDDEN_SUFFIXES):
            problems.append(f"{path} is a generated or leftover file")
    return problems


def grep_index(pattern):
    """Return 'path:line' for every match in tracked text files, without printing the match."""
    result = run(["git", "-c", "core.quotepath=off", "grep", "--cached", "-I", "-n", "-E", "-e", pattern], check=False)
    return [":".join(line.split(":", 2)[:2]) for line in result.stdout.splitlines()]


def secret_problems(files):
    problems = [f"{path} looks like a secret or licence file" for path in files if SECRET_FILES.search(path)]
    for label, pattern in SECRET_PATTERNS:
        problems += [f"{location} looks like a {label}" for location in grep_index(pattern)]
    return problems


def instruction_problems():
    problems = []
    agents, claude = ROOT / "AGENTS.md", ROOT / "CLAUDE.md"
    if not agents.exists():
        problems.append("AGENTS.md is missing")
    elif len(agents.read_text(encoding="utf-8").splitlines()) >= 200:
        problems.append("AGENTS.md must stay under 200 lines; move detail into docs/")
    if not claude.exists() or "@AGENTS.md" not in claude.read_text(encoding="utf-8").splitlines():
        problems.append("CLAUDE.md must contain the line @AGENTS.md, or Claude Code ignores the shared rules")
    return problems


# --- Branch contents -------------------------------------------------------------------------

def session_notes(files):
    return [path for path in files if path.startswith("docs/sessions/") and path.endswith(".md")]


def session_problem(files, read, ready=False):
    """Explain what is wrong with the branch's session note, or return None.

    `read` maps a path to its text, so hooks can read the commit being pushed.
    """
    if not unity_changes(files):
        return None
    notes = session_notes(files)
    if not notes:
        return "Unity files changed but this branch has no session note"
    if ready:
        newest = max(notes)
        try:
            status = docs.parse_frontmatter(read(newest)).get("status")
        except (ValueError, OSError):
            status = None
        if status != "done":
            return f"{newest} is not marked done, so this pull request is not ready to merge"
    return None


def stale_docs(files):
    """Docs that describe changed code but were not changed themselves."""
    changed = set(files)
    warnings = []
    for path, data in docs.load()[0].items():
        name = path.relative_to(ROOT).as_posix()
        if name in changed or name.startswith("docs/sessions/") or not data["paths"]:
            continue
        hits = [file for file in files if is_under(file, data["paths"])]
        if hits:
            warnings.append(f"{name} describes {hits[0]}{' and more' if len(hits) > 1 else ''}; check it is still right")
    return warnings


def evaluate(branch=None, base=None, pr_title=None, ready=False, need_note=True):
    """Run every check. Hooks pass need_note=False, because they handle the session note themselves."""
    report = Report()
    files = git_z("ls-files", "-z")

    if branch and branch != MAIN:
        problem = branch_problem(branch)
        report.fail("branch-name", [problem] if problem else [], "git branch -m <type>/<developer>/<slug>")
    if pr_title is not None:
        problem = title_problem(pr_title)
        report.fail("pr-title", [problem] if problem else [])

    report.fail("meta", meta_problems(files), "open the project in Unity, then commit each asset with its .meta file")
    report.fail("guid", guid_problems(files), "delete the copied .meta file and let Unity create a new one")
    report.fail("conflict-markers", [f"{place} has a merge conflict marker" for place in grep_index(CONFLICT_PATTERN)])
    report.fail("large-files", size_problems(files), "add the type to .gitattributes, then: git add --renormalize <file>")
    report.fail("forbidden", forbidden_problems(files), "git rm --cached <file>")
    report.fail("secrets", secret_problems(files), "remove it and revoke the secret; it must be treated as leaked")
    report.fail("instructions", instruction_problems())
    report.fail("skills", skills.drift(), "edit .agents/skills, then run: python tools/dev.py sync-skills")
    report.fail("docs", docs.index_problems())

    untracked = [path for path in git_z("ls-files", "--others", "--exclude-standard", "-z") if unity_changes([path])]
    report.warn("untracked", [f"{path} is not added to Git" for path in untracked[:10]])

    base = base_revision(base)
    if base and branch != MAIN:
        changed = changed_files(base)
        problem = None
        if need_note:
            problem = session_problem(changed, lambda path: (ROOT / path).read_text(encoding="utf-8"), ready)
        report.fail("session-note", [problem] if problem else [], "python tools/dev.py session wrapup")
        report.warn("stale-docs", stale_docs(changed))
        sensitive = [path for path in changed if is_under(path, CONFIG["human_approval_paths"])]
        if sensitive:
            report.notices.append("These changes need a human's explicit yes before merging: " + ", ".join(sensitive[:8])
                                  + (f" and {len(sensitive) - 8} more" if len(sensitive) > 8 else ""))
    return report


def options_from_env():
    """Values GitHub Actions passes as environment variables, never interpolated into shell code."""
    return {
        "branch": os.environ.get("PR_BRANCH") or None,
        "base": os.environ.get("PR_BASE") or None,
        "pr_title": os.environ.get("PR_TITLE") or None,
        "ready": os.environ.get("PR_DRAFT") == "false",
    }


def run_command(**options):
    """The `check` command: explicit options win over values from GitHub Actions."""
    env = options_from_env()
    merged = {key: options.get(key) or env[key] for key in env}
    merged["branch"] = merged["branch"] or current_branch()
    return evaluate(**merged).print()
