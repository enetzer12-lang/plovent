"""Session start and wrapup protocols, identical for every agent and human."""
import datetime
import json
import re

from . import docs, doctor, policy
from .common import (CONFIG, MAIN, ROOT, DevError, base_revision, changed_files, current_branch, developer, dirty_files,
                     git, git_ok, has_remote, is_under, rev, run as run_command, unity_changes, write_text)

SESSIONS = ROOT / "docs" / "sessions"
DOCS_STATUS = ROOT / "docs" / "STATUS.md"
SECTIONS = ("Goal", "What changed", "Evidence", "Decisions", "Failed approaches", "Open problems", "Next step")
PLACEHOLDER = "_Fill in at wrapup._"
DEBUG_LEFTOVERS = re.compile(r"Debug\.(Log|DrawRay|DrawLine)|Debugger\.Break|\bprint\(|console\.log|\b(TODO|FIXME|HACK|XXX)\b")


def heading(text):
    print(f"\n=== {text} ===")


def require_developer():
    name = developer()
    if name not in CONFIG["developers"]:
        raise DevError("This clone has no developer name. Run: python tools/dev.py setup --developer <name>")
    return name


# --- GitHub state ----------------------------------------------------------------------------

def open_pull_requests():
    """Return open PRs, or None when GitHub cannot be reached."""
    if not has_remote():
        return None
    try:
        result = run_command(["gh", "pr", "list", "--state", "open", "--limit", "50", "--json",
                              "number,title,headRefName,isDraft,files"], check=False, timeout=60)
        return json.loads(result.stdout) if result.returncode == 0 else None
    except (DevError, ValueError):
        return None


def overlaps(pull_requests, branch, paths):
    """Return messages for other open PRs that change the same files or folders."""
    found = []
    for request in pull_requests or []:
        if request["headRefName"] == branch:
            continue
        files = [item["path"] for item in request.get("files") or []]
        shared = [file for file in files if is_under(file, paths) and not file.startswith("docs/")]
        if shared:
            found.append(f"#{request['number']} {request['title']} ({request['headRefName']}) changes {', '.join(shared[:5])}")
    return found


def print_locks():
    if not has_remote():
        print("No remote yet, so there are no locks.")
        return
    result = run_command(["git", "lfs", "locks"], check=False, timeout=60)
    print(result.stdout.strip() or ("None" if result.returncode == 0 else f"Could not read locks: {result.stderr.strip()}"))


# --- Session notes ---------------------------------------------------------------------------

def branch_note(branch):
    """Return the newest session note that belongs to this branch, or None."""
    for path in sorted(SESSIONS.glob("*.md"), reverse=True):
        if f"\nBranch: `{branch}`\n" in path.read_text(encoding="utf-8"):
            return path
    return None


def create_note(name, slug, branch, goal):
    now = datetime.datetime.now()
    path = SESSIONS / f"{now:%Y-%m-%d-%H%M}-{name}-{slug}.md"
    clean_goal = re.sub(r"\s+", " ", goal).strip()
    body = [f"## {section}\n\n{clean_goal if section == 'Goal' else PLACEHOLDER}\n" for section in SECTIONS]
    write_text(path, "\n".join([
        "---", f"title: Session {now:%Y-%m-%d %H:%M} {name} {slug}", f"summary: {clean_goal}", "tags: [session]",
        "status: in-progress", f"updated: {now:%Y-%m-%d}", "paths: []", "---", "", f"# {slug}", "",
        f"Branch: `{branch}`", "", *body]))
    return path


def note_problems(text):
    """Return the sections that are missing or still unfilled."""
    problems = []
    for section in SECTIONS:
        match = re.search(rf"^## {re.escape(section)}\n(.*?)(?=^## |\Z)", text, re.M | re.S)
        if not match:
            problems.append(f"section '{section}' is missing")
        elif not match.group(1).strip() or PLACEHOLDER in match.group(1):
            problems.append(f"section '{section}' is empty (write 'None' if there is nothing to say)")
    return problems


def set_note_status(path, status):
    text = path.read_text(encoding="utf-8")
    text = re.sub(r"^status: .*$", f"status: {status}", text, count=1, flags=re.M)
    text = re.sub(r"^updated: .*$", f"updated: {datetime.date.today()}", text, count=1, flags=re.M)
    write_text(path, text)


# --- start -----------------------------------------------------------------------------------

def show_state(branch):
    heading("Git")
    print(f"Branch: {branch or 'detached HEAD'}")
    dirty = dirty_files()
    print("Uncommitted work: " + ("none" if not dirty else "\n  " + "\n  ".join(dirty[:20])))
    base = base_revision()
    if base and branch != MAIN:
        behind, ahead = git("rev-list", "--left-right", "--count", f"{base}...HEAD").split()
        print(f"Compared with {base}: {ahead} ahead, {behind} behind")


def show_knowledge(paths):
    heading("docs/STATUS.md")
    print(docs.parse_body(DOCS_STATUS.read_text(encoding="utf-8")) if DOCS_STATUS.exists() else "missing")
    documents, _problems = docs.load()
    sessions = [path for path in documents if docs.section_of(path) == "sessions"]
    heading("Read next")
    print("- docs/INDEX.md")
    if sessions:
        newest = max(sessions, key=lambda path: path.name)
        print(f"- {newest.relative_to(ROOT).as_posix()} (newest session)")
    for path, data in documents.items():
        related = any(is_under(mine, data["paths"]) or is_under(theirs, [mine]) for mine in paths for theirs in data["paths"])
        if docs.section_of(path) != "sessions" and related:
            print(f"- {path.relative_to(ROOT).as_posix()}: {data['summary']}")


def start(branch_type=None, slug=None, goal=None, touching=()):
    creating = any((branch_type, slug, goal))
    if creating and not all((branch_type, slug, goal)):
        raise DevError("To create a branch, give all of --type, --slug and --goal.")

    heading("Doctor")
    if doctor.run() != 0:
        raise DevError("Fix the problems above before starting work.")
    if has_remote():
        git("fetch", "--quiet", "--prune", "origin")
    branch = current_branch()
    show_state(branch)

    heading("Open pull requests")
    requests = open_pull_requests()
    if requests is None:
        print("Unavailable: there is no remote, or GitHub could not be reached. Ask the other developer what is in use.")
    for request in requests or []:
        print(f"#{request['number']} {'[draft] ' if request['isDraft'] else ''}{request['title']} ({request['headRefName']})")
    if requests == []:
        print("None")
    heading("LFS locks")
    print_locks()

    paths = [path.replace("\\", "/").rstrip("/") for path in touching]
    base = base_revision()
    if not creating and base and branch not in (None, MAIN):
        paths += changed_files(base)
    show_knowledge(paths)

    conflicts = overlaps(requests, branch, paths)
    if conflicts:
        heading("STOP")
        print("Another open pull request is changing the same files:")
        print("  " + "\n  ".join(conflicts))
        print("Agree with the other developer who goes first before you edit them.")
        return 2
    if creating:
        create_branch(branch_type, slug, goal)
    elif branch == MAIN:
        heading("Next")
        print("Confirm the goal, then run this again with --type, --slug, --goal and --touching to create a branch.")
    return 0


def create_branch(branch_type, slug, goal):
    name = require_developer()
    branch = f"{branch_type}/{name}/{slug}"
    problem = policy.branch_problem(branch)
    if problem:
        raise DevError(f"Branch name {problem}")
    if dirty_files():
        raise DevError("Commit or stash your uncommitted work before starting a new branch.")
    if git_ok("show-ref", "--verify", "--quiet", f"refs/heads/{branch}"):
        raise DevError(f"{branch} already exists. Resume it with: git switch {branch}")
    base = f"origin/{MAIN}" if rev(f"origin/{MAIN}") else MAIN
    git("switch", "--no-track", "-c", branch, base)
    note = create_note(name, slug, branch, goal)
    docs.write_index()
    relative = note.relative_to(ROOT).as_posix()
    heading("Ready")
    print(f"Created {branch} from {base}, and {relative}.")
    print("Open a draft pull request now, so the other developer sees what is in use:\n"
          f"  git add {relative} docs/INDEX.md\n"
          f"  git commit -m \"docs: start {slug}\"\n"
          "  git push\n"
          f"  gh pr create --draft --title \"{branch_type}: {slug.replace('-', ' ')}\" "
          "--body-file .github/pull_request_template.md\n"
          "Then fill in the description with: gh pr edit --body-file <file>")


# --- wrapup ----------------------------------------------------------------------------------

def debug_leftovers(base):
    """Return added lines that look like debugging aids, as 'path: text'."""
    found, path = [], ""
    for line in git("diff", "--unified=0", base, "--", "*.cs", "*.py", "*.shader", "*.hlsl", check=False).splitlines():
        if line.startswith("+++ "):
            path = line[6:]
        elif line.startswith("+") and DEBUG_LEFTOVERS.search(line):
            found.append(f"{path}: {line[1:].strip()[:120]}")
    return found


def wrapup(wip=False):
    name, branch, base = require_developer(), current_branch(), base_revision()
    if branch in (None, MAIN):
        raise DevError(f"Wrap up from your work branch, not from {branch or 'a detached HEAD'}.")
    if base is None:
        raise DevError(f"There is no {MAIN} to compare with.")
    fork = git("merge-base", base, "HEAD")

    heading("Changes on this branch")
    print(git("diff", "--stat", fork) or "Nothing yet")
    leftovers = debug_leftovers(fork)
    if leftovers:
        print("\nWARN  Possible debug leftovers. Remove them, or keep them on purpose:")
        print("  " + "\n  ".join(leftovers[:20]))

    heading("Session note")
    problems = []
    note = branch_note(branch)
    if note is None:
        note = create_note(name, branch.rsplit("/", 1)[1], branch, "State the goal of this session.")
        print("Created a new note because this branch had none.")
    relative = note.relative_to(ROOT).as_posix()
    print(relative)
    missing = note_problems(note.read_text(encoding="utf-8"))
    if missing and not wip:
        problems += [f"{relative}: {item}" for item in missing]
    finished = not wip and not missing
    set_note_status(note, "done" if finished else "in-progress")
    docs.write_index()

    heading("Policy checks")
    report = policy.evaluate(branch=branch, need_note=False)
    if report.print() != 0:
        problems.append("the policy checks above failed")

    if problems:
        heading("Not finished")
        print("  " + "\n  ".join(problems))
        print("Fix these and run wrapup again. If the work is unfinished, use: session wrapup --wip")
        return 1

    unity_work = unity_changes(changed_files(base) + [line[3:] for line in dirty_files()])
    heading("Finish in this order")
    print("1. Update docs/STATUS.md, decisions and knowledge files this work affects, then: python tools/dev.py index")
    print("2. Commit everything, including the session note, and push.")
    if wip:
        print("3. Keep the pull request a draft and say in it what is unfinished.")
    else:
        print("3. python tools/dev.py verify --publish   (last, because each new commit needs its own result)"
              + ("" if unity_work else "\n   No Unity files changed, so this takes seconds."))
        print("4. Update the pull request description and mark it ready: gh pr ready")
    print("Release locks you no longer need: git lfs unlock <path>")
    print("Report plainly anything unfinished or untested.")
    return 0
