#!/usr/bin/env python3
"""Single entry point for project tooling: python tools/dev.py <command>.

Standard library only, so a fresh machine needs nothing but Python 3.9+.
"""
import sys

if sys.version_info < (3, 9):
    sys.exit("Python 3.9 or newer is required. Found " + sys.version.split()[0])

from devlib.cli import main  # noqa: E402

if __name__ == "__main__":
    sys.exit(main())
