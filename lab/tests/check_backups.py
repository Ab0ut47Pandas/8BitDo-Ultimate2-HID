"""Test with private local readbacks, never with an attached device."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

parser = argparse.ArgumentParser()
for name in ("receiver", "controller"):
    for state in ("stock", "modified"):
        parser.add_argument(f"--{name}-{state}", type=Path, required=True)
inputs = vars(parser.parse_args())
lab = Path(__file__).resolve().parents[1]
version, where = subprocess.check_output(["dotnet", "--list-sdks"], text=True).splitlines()[-1].split(" [")
csc = Path(where.rstrip("]")) / version / "Roslyn/bincore/csc.dll"
fw = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
refs = "mscorlib System System.Core System.IO.Compression System.IO.Compression.FileSystem"
with tempfile.TemporaryDirectory() as tmp:
    exe = Path(tmp) / "Checks.exe"
    subprocess.run(["dotnet", csc, "/nologo", "/noconfig", "/nostdlib+", "/codepage:65001",
                    "/out:" + str(exe), *["/reference:" + str(fw / (lib + ".dll")) for lib in refs.split()],
                    lab / "Firmware.cs", lab / "tests/BackupChecks.cs"], check=True)
    for key, path in inputs.items():
        device, state = key.split("_")
        subprocess.run([exe, Path(tmp) / key, device, path, state], check=True)
