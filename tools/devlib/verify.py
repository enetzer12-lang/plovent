"""Compiles the project, runs its tests and reports the result for one exact commit."""
import xml.etree.ElementTree as ElementTree

from . import unity
from .common import (CONFIG, MAIN, STATE_DIR, DevError, base_revision, changed_files, current_branch, dirty_files, git,
                     has_remote, rev, run as run_command, unity_changes)


def require_clean_tree(when):
    files = dirty_files()
    if files:
        raise DevError(f"{when}\n  " + "\n  ".join(files[:20]))


def read_results(path):
    """Return (passed, total, [failed test names]) from an NUnit report."""
    try:
        root = ElementTree.parse(path).getroot()
    except (OSError, ElementTree.ParseError):
        return 0, 0, []
    failed = [case.get("fullname") for case in root.iter("test-case") if case.get("result") == "Failed"]
    return int(root.get("passed", 0)), int(root.get("total", 0)), failed


def run_tests(platform):
    """Run one test platform. Returns (ok, summary). Unity compiles all scripts first."""
    results = STATE_DIR / f"results-{platform}.xml"
    results.unlink(missing_ok=True)
    code, log = unity.batch(platform, ["-runTests", "-testPlatform", platform, "-testResults", results])
    passed, total, failed = read_results(results)
    if total == 0:
        # A compile error, a licence problem or an empty suite must never count as a pass.
        for line in unity.log_errors(log):
            print(f"  {line}")
        return False, f"{platform}: no tests ran"
    for name in failed:
        print(f"  FAILED {name}")
    return code == 0 and not failed and passed > 0, f"{platform}: {passed}/{total} passed"


def verify_commit():
    """Verify HEAD. Returns (ok, one-line summary)."""
    base = base_revision()
    on_branch = current_branch() not in (None, MAIN)
    if on_branch and base and not unity_changes(changed_files(base)):
        return True, f"No Unity changes since {MAIN} {git('merge-base', base, 'HEAD')[:7]}; Unity was not run"
    summaries = []
    for platform in ("EditMode", "PlayMode"):
        ok, summary = run_tests(platform)
        summaries.append(summary)
        if not ok:
            return False, "; ".join(summaries)
    return True, "; ".join(summaries)


def post_status(sha, ok, summary):
    """Attach the result to the commit as a GitHub status."""
    run_command(["gh", "api", "--method", "POST", f"repos/{{owner}}/{{repo}}/statuses/{sha}",
                 "-f", f"state={'success' if ok else 'failure'}",
                 "-f", f"context={CONFIG['status_context']}",
                 "-f", f"description={summary[:140]}"])
    print(f"Published {CONFIG['status_context']}={'success' if ok else 'failure'} for {sha}.")


def require_pushed(sha):
    if not has_remote():
        raise DevError("There is no 'origin' remote, so there is nowhere to publish the result.")
    git("fetch", "--quiet", "origin")
    if not git("branch", "--remotes", "--contains", sha):
        raise DevError(f"Commit {sha[:7]} is not on GitHub yet. Push the branch, then run this again.")


def run(publish=False):
    sha = rev("HEAD")
    if sha is None:
        raise DevError("There is no commit to verify yet.")
    require_clean_tree("verify tests one exact commit, so commit or remove these files first:")
    if publish:
        require_pushed(sha)

    ok, summary = verify_commit()

    if rev("HEAD") != sha:
        raise DevError("HEAD moved while the tests were running, so the result belongs to no single commit. Run it again.")
    if ok and dirty_files():
        ok, summary = False, "Unity changed files while it ran; commit them and run verify again"
        print("  " + "\n  ".join(dirty_files()[:20]))

    print(f"{'PASS' if ok else 'FAIL'}  {sha[:7]}  {summary}")
    if publish:
        post_status(sha, ok, summary)
    return 0 if ok else 1
