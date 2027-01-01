"""Installs the multiplayer server on a Linux machine over SSH. Guide: docs/guides/server.md"""
import io
import subprocess
import tarfile
import time

from . import build, unity
from .common import CONFIG, ROOT, DevError

SOURCE = ROOT / "tools" / "server"
UNITS = ("plovent-server.service", "plovent-update.service", "plovent-update.timer")
SETUP = """set -e
command -v python3 >/dev/null || { echo "This machine needs python3."; exit 1; }
id plovent >/dev/null 2>&1 || useradd --system --home-dir /var/lib/plovent --create-home --shell /usr/sbin/nologin plovent
mkdir -p /opt/plovent/versions
tar x --no-same-owner -C / -f -
mkdir -p /etc/plovent
if [ ! -s /etc/plovent/password ]; then
  # Without letters and digits that look alike, because people type it.
  python3 -c 'import secrets; print("-".join("".join(secrets.choice("abcdefghjkmnpqrstuvwxyz23456789") for _ in range(4)) for _ in range(4)))' > /etc/plovent/password
fi
chown root:plovent /etc/plovent/password
chmod 640 /etc/plovent/password
systemctl daemon-reload
systemctl enable --quiet plovent-server
systemctl enable --quiet --now plovent-update.timer
echo "Installed. The updater looks for releases every 3 minutes. The players' password is in /etc/plovent/password."
"""
PUSH = """set -e
mkdir -p /opt/plovent/versions/@NAME@
tar xz --no-same-owner -C /opt/plovent/versions/@NAME@ -f -
chmod 755 /opt/plovent/versions/@NAME@/@EXECUTABLE@
ln -sfn versions/@NAME@ /opt/plovent/current
rm -f /var/lib/plovent/server.txt
systemctl restart plovent-server
for i in $(seq 60); do [ -s /var/lib/plovent/server.txt ] && break; sleep 1; done
cat /var/lib/plovent/server.txt
"""


def ssh(host, script, data):
    # The script is an argument, because the files arrive on standard input.
    command = ["ssh", "-o", "BatchMode=yes", "-o", "ClearAllForwardings=yes", host, script]
    result = subprocess.run(command, capture_output=True, input=data)
    print(result.stdout.decode("utf-8", "replace").strip())
    if result.returncode != 0:
        raise DevError(f"{host} reported an error:\n{result.stderr.decode('utf-8', 'replace').strip()}")


def setup_files():
    """A tar archive with the updater and the systemd units, at their paths on the server."""
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w") as bundle:
        files = {"opt/plovent/update.py": "update.py", **{f"etc/systemd/system/{unit}": unit for unit in UNITS}}
        for target, name in files.items():
            content = (SOURCE / name).read_text(encoding="utf-8").replace("@RELEASES@", CONFIG["releases_url"]).encode()
            entry = tarfile.TarInfo(target)
            entry.size, entry.mode, entry.mtime = len(content), 0o644, int(time.time())
            bundle.addfile(entry, io.BytesIO(content))
    return buffer.getvalue()


def run(action, host):
    if host.startswith("-"):
        raise DevError("Give the SSH name of the server.")
    if action == "install":
        ssh(host, SETUP, setup_files())
        return 0
    archives = sorted(build.SERVER_FOLDER.glob(f"*/{build.server_archive_name()}"), key=lambda path: path.stat().st_mtime)
    if not archives:
        raise DevError("There is no server build yet. Run: python tools/dev.py build --server")
    name = f"test-{time.strftime('%Y%m%d-%H%M%S')}"
    print(f"Sending {archives[-1].relative_to(ROOT).as_posix()} as {name}. This ends running games on {host}.")
    ssh(host, PUSH.replace("@NAME@", name).replace("@EXECUTABLE@", f"{unity.project_setting('productName')}.x86_64"),
        archives[-1].read_bytes())
    return 0
