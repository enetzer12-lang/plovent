"""Wraps a packaged build in one self-updating .exe. The launcher itself is tools/launcher/Launcher.cs."""
import json
import os
import shutil
import subprocess
import tempfile
import zipfile
from pathlib import Path

from .common import CONFIG, ROOT, DevError, checksum

SOURCE = ROOT / "tools" / "launcher" / "Launcher.cs"
UPDATE_FILE = "update.txt"
HOME_VARIABLE = "GAME_LAUNCHER_HOME"  # also in Launcher.cs
REFERENCES = ("System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll",
              "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll")


def find_compiler():
    """Return the C# compiler of the .NET Framework, which is part of Windows."""
    path = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if not path.is_file():
        raise DevError(f"The Windows C# compiler is missing: {path}")
    return path


def pack(folder, archive):
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as target:
        for path in sorted(folder.rglob("*")):
            if path.is_file() and path.name != ".building":
                target.write(path, path.relative_to(folder).as_posix())


def build_class(name, company, version, payload_id, releases):
    """C# source with everything that differs between two launchers."""
    numbers = version.split("-")[0]
    quoted = {key: json.dumps(value) for key, value in {
        "name": name, "company": company, "version": version, "payload": payload_id, "releases": releases,
        "numbers": numbers}.items()}
    return ("[assembly: System.Reflection.AssemblyTitle({name})]\n"
            "[assembly: System.Reflection.AssemblyProduct({name})]\n"
            "[assembly: System.Reflection.AssemblyCompany({company})]\n"
            "[assembly: System.Reflection.AssemblyVersion({numbers})]\n"
            "[assembly: System.Reflection.AssemblyInformationalVersion({version})]\n"
            "internal static class Build\n{{\n"
            "    public const string Name = {name};\n"
            "    public const string Version = {version};\n"
            "    public const string PayloadId = {payload};\n"
            "    public const string Releases = {releases};\n}}\n").format(**quoted)


def create(folder, output, name, company, version, releases=None):
    """Write <output>/<name>.exe with the game from `folder` inside, and the update.txt that announces it."""
    compiler = find_compiler()
    output.mkdir(parents=True, exist_ok=True)
    executable = output / f"{name}.exe"
    with tempfile.TemporaryDirectory() as temporary:
        payload, generated = Path(temporary) / "payload.zip", Path(temporary) / "Build.cs"
        pack(folder, payload)
        generated.write_text(build_class(name, company, version, checksum(payload)[:12],
                                         releases or CONFIG["releases_url"]), encoding="utf-8")
        command = [str(compiler), "-nologo", "-target:winexe", "-platform:x64", "-optimize+", "-warnaserror+",
                   f"-out:{executable}", f"-resource:{payload},payload", *(f"-r:{item}" for item in REFERENCES),
                   str(SOURCE), str(generated)]
        result = subprocess.run(command, capture_output=True, text=True, errors="replace")
    if result.returncode != 0:
        raise DevError(f"The launcher did not compile:\n{result.stdout.strip()}")
    (output / UPDATE_FILE).write_text(
        f"version={version}\nsha256={checksum(executable)}\nbytes={executable.stat().st_size}\n",
        encoding="utf-8", newline="\n")
    return executable


def prepare_output(output):
    """Empty the output folder, but only if it holds nothing except an earlier single file."""
    if output.exists():
        strangers = [item.name for item in output.iterdir() if item.suffix != ".exe" and item.name != UPDATE_FILE]
        if strangers:
            raise DevError(f"{output} has files this tool did not create: {', '.join(strangers[:5])}")
        shutil.rmtree(output)
