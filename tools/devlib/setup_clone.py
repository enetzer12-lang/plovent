"""Configures one clone. Git does not share these settings, so every machine runs this once."""
from . import unity
from .common import CONFIG, DevError, developer, git, has_remote, run as run_command

HOOKS_PATH = ".githooks"


def merge_driver():
    """Return the Git merge driver command for UnityYAMLMerge, or None if it is not installed."""
    tool = unity.find_merge_tool()
    if tool is None:
        return None
    # -p: keep as much as possible on conflict. -h: never open a dialog.
    # --force: Git passes temporary names without a .unity or .prefab extension.
    return f"'{tool.as_posix()}' merge -h -p --force %O %B %A %A"


def expected_config():
    """Git settings that every clone needs. `doctor` checks the same list."""
    settings = {
        "core.hooksPath": HOOKS_PATH,
        "core.longpaths": "true",
        "fetch.prune": "true",
        "pull.ff": "only",
        "push.autoSetupRemote": "true",
        "merge.unityyamlmerge.name": "Unity Smart Merge",
    }
    driver = merge_driver()
    if driver:
        settings["merge.unityyamlmerge.driver"] = driver
    return settings


def run(name=None):
    name = name or developer()
    if name not in CONFIG["developers"]:
        raise DevError(f"Say who you are: python tools/dev.py setup --developer <{'|'.join(CONFIG['developers'])}>")
    git("config", "--local", "dev.developer", name)

    # --skip-repo installs the filters but not Git LFS's own hooks: .githooks calls LFS instead.
    run_command(["git", "lfs", "install", "--local", "--skip-repo"])
    for key, value in expected_config().items():
        git("config", "--local", key, value)
    if has_remote():
        url = git("remote", "get-url", "origin")
        if url.startswith("https://"):
            base = url if url.endswith(".git") else url + ".git"
            git("config", "--local", f"lfs.{base}/info/lfs.locksverify", "true")
        run_command(["git", "lfs", "pull"])

    print(f"This clone is configured for '{name}'.")
    if merge_driver() is None:
        print(f"WARN  Unity {unity.pinned_version()} was not found, so Smart Merge is not registered. "
              "Install it, then run setup again.")
    print("Next: python tools/dev.py doctor")
    return 0
