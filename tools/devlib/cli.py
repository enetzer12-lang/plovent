"""Command-line parsing. Each command lives in its own module."""
import argparse
import sys

from .common import DevError


def build_parser():
    parser = argparse.ArgumentParser(prog="dev.py", description="Project tooling for developers, agents and CI.")
    commands = parser.add_subparsers(dest="command", required=True, metavar="<command>")

    p = commands.add_parser("setup", help="configure hooks, LFS and the merge tool for this clone (safe to re-run)")
    p.add_argument("--developer", help="your short name from tools/config.json")

    commands.add_parser("doctor", help="diagnose tools, versions and configuration")

    p = commands.add_parser("check", help="run the policy checks GitHub Actions runs")
    p.add_argument("--branch", help="branch name to validate (default: current branch)")
    p.add_argument("--base", help="revision to compare with (default: origin/main)")
    p.add_argument("--pr-title", help="pull request title to validate")
    p.add_argument("--ready", action="store_true", help="apply the rules for a pull request that is ready to merge")

    p = commands.add_parser("verify", help="compile and run the Unity tests on a clean tree")
    p.add_argument("--publish", action="store_true", help="post the result to GitHub for this exact commit")

    p = commands.add_parser("build", help="produce a packaged Windows build")
    p.add_argument("--profile", choices=["development", "release"], default="development")
    p.add_argument("--no-smoke", action="store_true", help="skip launching the finished build")
    p.add_argument("--server", action="store_true", help="build the dedicated Linux server instead of the game")
    p.add_argument("--single-file", action="store_true",
                   help="also wrap it in one .exe; a release build always does this")

    commands.add_parser("release", help="build the tagged version and publish it on GitHub Releases")

    p = commands.add_parser("server", help="set up the multiplayer server on a Linux machine over SSH")
    p.add_argument("action", choices=["install", "push"],
                   help="install: service and updater; push: try the newest --server build there")
    p.add_argument("--host", required=True, help="SSH name of the machine, with root access")

    p = commands.add_parser("playtest", help="make a playable build of one scene in its own folder")
    p.add_argument("--scene", help="scene to build (default: playtest_scene in tools/config.json)")
    p.add_argument("--play", action="store_true", help="start the game when it is ready")

    p = commands.add_parser("autoplay", help="play set routes automatically and check the measured results")
    p.add_argument("--scene", help="scene to play (default: playtest_scene in tools/config.json)")
    p.add_argument("--route", help="play only this route")

    p = commands.add_parser("index", help="regenerate docs/INDEX.md")
    p.add_argument("--check", action="store_true", help="fail if the index is stale instead of writing it")

    p = commands.add_parser("sync-skills", help="copy .agents/skills to .claude/skills")
    p.add_argument("--check", action="store_true", help="fail on drift instead of writing")

    session = commands.add_parser("session", help="session start and wrapup protocols")
    actions = session.add_subparsers(dest="action", required=True, metavar="start|wrapup")
    p = actions.add_parser("start", help="show project state; with --type, --slug and --goal also create a branch")
    p.add_argument("--type", help="branch type, such as feat or fix")
    p.add_argument("--slug", help="short kebab-case name for the work")
    p.add_argument("--goal", help="one sentence describing what this session should achieve")
    p.add_argument("--touching", nargs="*", default=[], metavar="PATH",
                   help="files or folders you plan to edit, checked against open pull requests")
    p = actions.add_parser("wrapup", help="check the work and the session note")
    p.add_argument("--wip", action="store_true", help="the work is unfinished: keep the note in-progress")

    p = commands.add_parser("hook", help="internal: called by .githooks")
    p.add_argument("name", choices=["pre-commit", "commit-msg", "pre-push"])
    p.add_argument("args", nargs="*")
    return parser


def dispatch(args):
    if args.command == "setup":
        from . import setup_clone
        return setup_clone.run(args.developer)
    if args.command == "doctor":
        from . import doctor
        return doctor.run()
    if args.command == "check":
        from . import policy
        return policy.run_command(branch=args.branch, base=args.base, pr_title=args.pr_title, ready=args.ready)
    if args.command == "verify":
        from . import verify
        return verify.run(publish=args.publish)
    if args.command == "build":
        from . import build
        return build.run(profile=args.profile, smoke=not args.no_smoke, single_file=args.single_file, server=args.server)
    if args.command == "server":
        from . import server
        return server.run(args.action, args.host)
    if args.command == "release":
        from . import release
        return release.run()
    if args.command == "playtest":
        from . import playtest
        return playtest.run(scene=args.scene, play=args.play)
    if args.command == "autoplay":
        from . import playtest
        return playtest.autoplay(scene=args.scene, route=args.route)
    if args.command == "index":
        from . import docs
        return docs.run(check=args.check)
    if args.command == "sync-skills":
        from . import skills
        return skills.run(check=args.check)
    if args.command == "session":
        from . import session
        if args.action == "start":
            return session.start(args.type, args.slug, args.goal, args.touching)
        return session.wrapup(args.wip)
    from . import hooks
    return hooks.run(args.name, args.args)


def main(argv=None):
    for stream in (sys.stdout, sys.stderr):
        # Windows consoles and pipes may default to a legacy code page.
        stream.reconfigure(encoding="utf-8", errors="replace", line_buffering=True)
    args = build_parser().parse_args(argv)
    try:
        return dispatch(args)
    except DevError as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 1
    except KeyboardInterrupt:
        print("Interrupted.", file=sys.stderr)
        return 130
