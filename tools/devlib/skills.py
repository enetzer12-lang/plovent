"""Copies shared skills from .agents/skills (Codex) to .claude/skills (Claude Code)."""
import shutil

from .common import ROOT, DevError

SOURCE = ROOT / ".agents" / "skills"
TARGET = ROOT / ".claude" / "skills"
MARKER = "<!-- GENERATED from .agents/skills/{name}/{file}. Edit that file, then run: python tools/dev.py sync-skills -->"


def mark_generated(text, name, file):
    """Insert the generated notice after the frontmatter, which must stay first."""
    parts = text.split("---\n", 2)
    if len(parts) != 3 or parts[0]:
        raise DevError(f".agents/skills/{name}/{file} must start with --- frontmatter.")
    header = dict(line.split(":", 1) for line in parts[1].splitlines() if ":" in line)
    if header.get("name", "").strip() != name or not header.get("description", "").strip():
        raise DevError(f".agents/skills/{name}/{file} needs 'name: {name}' and a description.")
    return f"---\n{parts[1]}---\n\n{MARKER.format(name=name, file=file)}\n{parts[2]}"


def expected_files():
    """Return {path relative to TARGET: bytes} for every generated file."""
    files = {}
    for skill in sorted(path for path in SOURCE.iterdir() if path.is_dir()):
        if not (skill / "SKILL.md").exists():
            raise DevError(f".agents/skills/{skill.name} has no SKILL.md.")
        for path in sorted(skill.rglob("*")):
            if not path.is_file():
                continue
            content = path.read_bytes().replace(b"\r\n", b"\n")
            relative = path.relative_to(skill).as_posix()
            if relative == "SKILL.md":
                content = mark_generated(content.decode("utf-8"), skill.name, relative).encode("utf-8")
            files[f"{skill.name}/{relative}"] = content
    return files


def actual_files():
    if not TARGET.exists():
        return {}
    return {path.relative_to(TARGET).as_posix(): path.read_bytes().replace(b"\r\n", b"\n")
            for path in TARGET.rglob("*") if path.is_file()}


def drift():
    """Describe every difference between the shared skills and the generated copies."""
    try:
        expected = expected_files()
    except DevError as error:
        return [str(error)]
    actual = actual_files()
    problems = [f".claude/skills/{name} is missing" for name in sorted(expected.keys() - actual.keys())]
    problems += [f".claude/skills/{name} has no source in .agents/skills" for name in sorted(actual.keys() - expected.keys())]
    problems += [f".claude/skills/{name} differs from its source" for name in sorted(expected.keys() & actual.keys())
                 if expected[name] != actual[name]]
    return problems


def run(check=False):
    if check:
        problems = drift()
        for problem in problems:
            print(f"FAIL  {problem}")
        print("Edit .agents/skills, then run: python tools/dev.py sync-skills" if problems else "Skills are in sync.")
        return 1 if problems else 0

    expected = expected_files()
    sources = {name.split("/", 1)[0] for name in expected}
    # A folder without the generated marker was written by hand; deleting it would lose work.
    for folder in [path for path in TARGET.iterdir() if path.is_dir()] if TARGET.exists() else []:
        skill_file = folder / "SKILL.md"
        generated = skill_file.exists() and "GENERATED from .agents/skills/" in skill_file.read_text(encoding="utf-8")
        if folder.name not in sources and any(folder.iterdir()) and not generated:
            raise DevError(f".claude/skills/{folder.name} was not generated. Move it to .agents/skills/ so both agents get it.")
        shutil.rmtree(folder)
    for name, content in expected.items():
        path = TARGET / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
    print(f"Copied {len(sources)} skills to .claude/skills.")
    return 0
