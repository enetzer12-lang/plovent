"""Logic behind .githooks. Hooks catch mistakes early; the merge checks on GitHub are the real gate."""
import sys
from pathlib import Path

from . import policy
from .common import MAIN, ZERO_SHA, DevError, changed_files, current_branch, git, git_ok, rev


def pre_commit():
    """Block commits to main, except the first commit of a new repository."""
    branch = current_branch()
    if branch == MAIN and rev("HEAD"):
        raise DevError(f"Nobody commits to {MAIN} directly. Move your work to a branch:\n"
                       "  git switch -c <type>/<developer>/<slug>")
    # The session note is written at wrapup, so only pushing requires it.
    report = policy.evaluate(branch=branch, need_note=False)
    report.warnings, report.notices = [], []
    return report.print()


def commit_msg(path):
    lines = [line for line in Path(path).read_text(encoding="utf-8").splitlines() if not line.startswith("#")]
    subject = lines[0] if lines else ""
    if subject.startswith(("Merge ", "fixup! ", "squash! ")):
        return 0
    problem = policy.title_problem(subject)
    if problem:
        raise DevError(f"Commit message {problem}")
    return 0


def check_pushed_branch(name, sha):
    problem = policy.branch_problem(name)
    if problem:
        raise DevError(f"Branch name {problem}")
    base = f"origin/{MAIN}"
    if not rev(base):
        return
    problem = policy.session_problem(changed_files(base, sha), lambda path: git("show", f"{sha}:{path}"))
    if problem:
        raise DevError(f"{problem}.\n"
                       "Run the session-wrapup skill, or for unfinished work:\n"
                       "  python tools/dev.py session wrapup --wip\n"
                       "Then commit the note and push to a draft pull request.")


def pre_push(lines):
    """Check every ref being pushed. Git passes one line per ref on standard input."""
    for line in lines:
        if not line.strip():
            continue
        _local_ref, local_sha, remote_ref, remote_sha = line.split()
        deleting = local_sha == ZERO_SHA
        if remote_ref == f"refs/heads/{MAIN}":
            if deleting or remote_sha != ZERO_SHA:
                raise DevError(f"Nobody pushes to {MAIN} directly. Push a branch and open a pull request.")
        elif remote_ref.startswith("refs/heads/") and not deleting:
            check_pushed_branch(remote_ref[len("refs/heads/"):], local_sha)
        elif remote_ref.startswith("refs/tags/v") and not deleting:
            if not git_ok("merge-base", "--is-ancestor", local_sha, f"origin/{MAIN}"):
                raise DevError(f"Release tags must point to a commit on origin/{MAIN}.")
    report = policy.evaluate(need_note=False)
    report.notices = []
    return report.print()


def run(name, arguments):
    if name == "pre-commit":
        return pre_commit()
    if name == "commit-msg":
        return commit_msg(arguments[0])
    return pre_push(sys.stdin.read().splitlines())
