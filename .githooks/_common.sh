# Shared by the hooks in this folder. Git runs hooks with its own sh on every platform.

# Windows has a fake `python3` that only opens the Microsoft Store, so test each candidate.
find_python() {
    for candidate in python3 python py; do
        if "$candidate" -c 'import sys; sys.exit(sys.version_info < (3, 9))' >/dev/null 2>&1; then
            echo "$candidate"
            return 0
        fi
    done
    echo "Python 3.9 or newer is required. See docs/guides/onboarding.md" >&2
    return 1
}

require_lfs() {
    if ! command -v git-lfs >/dev/null 2>&1; then
        echo "Git LFS is required but was not found. Install it from https://git-lfs.com" >&2
        exit 2
    fi
}
