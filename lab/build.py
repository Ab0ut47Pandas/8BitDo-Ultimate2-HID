"""Build and regression test from a Windows source checkout. No device I/O."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import subprocess
import sys
import zipfile
import tempfile

from reference import build_reference

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--test-only', action='store_true', help='Skip the release ZIP')
parser.add_argument('--readbacks', type=Path, help='Optional directory of local test images for simulations')
parser.add_argument('--steam-check', nargs=3, type=Path, metavar=('CLIENT', 'OCTOBER', 'DECEMBER'),
                    help='Test disposable copies using a Steam folder and two local replay fixture folders')
args = parser.parse_args()
if args.steam_check:
    args.steam_check = [p.resolve() for p in args.steam_check]
if args.readbacks:
    args.readbacks = args.readbacks.resolve()
os.chdir(ROOT)
VERSION = re.search(r'const string Version="(.*?)"', Path('lab/Program.cs').read_text(encoding='utf-8'))[1]
NAME = f'Ultimate2Lab-{VERSION}-win-x64'
out = Path('artifacts') / NAME
out.mkdir(parents=True, exist_ok=True)
exe = out / 'Ultimate2Lab.exe'
reference = out / 'Reference.g.cs'
build_reference(reference)
sdk = subprocess.check_output(['dotnet', '--list-sdks'], text=True).splitlines()[-1]
version, where = sdk.split(' [')
compiler = Path(where.rstrip(']')) / version / 'Roslyn/bincore/csc.dll'
fw = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319'
refs = 'mscorlib System System.Core System.Windows.Forms System.Drawing System.IO.Compression System.IO.Compression.FileSystem'
subprocess.run(['dotnet', compiler, '/nologo', '/noconfig', '/nostdlib+', '/optimize+', '/debug-', '/warnaserror+',
                '/langversion:latest', '/deterministic+', '/codepage:65001', '/platform:x64', '/target:winexe',
                '/win32manifest:lab/app.manifest', '/resource:docs/checklist.md,Ultimate2Lab.checklist.md', '/out:' + str(exe),
                *['/reference:' + str(fw / (ref + '.dll')) for ref in refs.split()],
                reference, *sorted(Path('lab').glob('*.cs'))], check=True)
tests = out / 'test'
result = subprocess.run([exe, '--test', 'evidence', tests], timeout=45)
print((tests / 'test.txt').read_text(encoding='utf-8-sig'))
result.check_returncode()
if args.readbacks:
    checks = Path('lab/tests')
    evidence = args.readbacks
    paths = {}
    for component in ('controller','receiver'):
        for state, when in [('stock','after'), ('modified','before')]:
            (path,) = evidence.glob(f'*-{component}-{when}/lower.bin')
            paths[f'--{component}-{state}'] = path
    subprocess.run([sys.executable, checks / 'check_backups.py', *[v for pair in paths.items() for v in pair]], check=True)
    with tempfile.TemporaryDirectory() as tmp:
        check = Path(tmp)/'CheckMaint.exe'
        subprocess.run(['dotnet', compiler, '/nologo', '/noconfig', '/nostdlib+', '/optimize+', '/warnaserror+',
                        '/langversion:latest', '/codepage:65001', '/platform:x64', '/target:exe',
                        '/main:Ultimate2Lab.MaintenanceChecks', '/out:'+str(check), '/win32manifest:lab/app.manifest', '/resource:docs/checklist.md,Ultimate2Lab.checklist.md',
                        *['/reference:' + str(fw / (ref + '.dll')) for ref in refs.split()],
                        reference, *sorted(Path('lab').glob('*.cs')), *sorted(checks.glob('*.cs'))], check=True)
        result = subprocess.run([check, tmp, tests, *paths.values()], timeout=120,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        summary = result.stdout.decode(errors='replace').replace('\r','')
        (tests / 'maintenance.txt').write_text(summary,encoding='utf-8')
        print(summary)
        result.check_returncode()
if args.steam_check:
    with tempfile.TemporaryDirectory() as tmp:
        check = Path(tmp)/'CheckReader.exe'
        subprocess.run(['dotnet', compiler, '/nologo', '/noconfig', '/nostdlib+', '/optimize+', '/warnaserror+',
                        '/langversion:latest', '/codepage:65001', '/platform:x64', '/target:exe',
                        '/define:STEAM_FIXTURE_TEST', '/main:Ultimate2Lab.SteamChecks', '/out:'+str(check),
                        *['/reference:' + str(fw / (ref + '.dll')) for ref in refs.split()],
                        'lab/Firmware.cs', 'lab/SteamReader.cs', 'lab/SteamBuilds.cs',
                        'lab/tests/SteamChecks.cs'], check=True)
        process = subprocess.run([check, *args.steam_check],timeout=90,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        report = process.stdout.decode(errors='replace').replace('\r','')
        (tests/'steam.txt').write_text(report,encoding='utf-8')
        print(report)
        process.check_returncode()
if args.test_only:
    sys.exit(0)
files = {'Ultimate2Lab.exe': exe, 'START HERE.txt': Path('lab/START HERE.txt'),
         'LICENSE': Path('LICENSE'), 'THIRD_PARTY.md': Path('THIRD_PARTY.md')}
for stem in ('stall', 'moving', 'idle'):
    files[f'replays/{stem}.csv.gz'] = Path(f'evidence/wireless-stall/{stem}.csv.gz')
files['replays/receiver-hid.csv.gz'] = Path('evidence/round-trip/receiver-hid.csv.gz')
for script in ('patch_controller_startup', 'controller_startup_fragment', 'patch_receiver',
               'receiver_fragment', 'test_controller_startup'):
    files[f'offline/{script}.py'] = Path('tools') / (script + '.py')
for f in ('docs/checklist.md', 'docs/live-test.md', 'docs/install-restore.md', 'docs/validation.md', 'docs/round-trip.md', 'docs/steam-input.md',
          'docs/report-format.md', 'docs/wireless-stall.md', 'docs/sources.md', 'docs/steam-reader.md',
          'docs/controller-startup.md', 'patches/controller-startup.json', 'patches/steam-reader.json',
          'evidence/controller-startup/results.json',
          'docs/recovery.md', 'docs/firmware-backups.md', 'docs/firmware.png',
          'evidence/firmware-sources.json', 'evidence/restore.json'):
    files[f] = Path(f)
for filename in ('01-stick-comparison', '02-receiver-replay', '03-receiver-install',
                 '04-controller-startup', '05-receiver-restore', '06-controller-restore',
                 '07-steam-reader', '08-steam-restore', '09-checklist', '10-firmware',
                 '11-restart-test', '12-steam-install'):
    pic = f'docs/screenshots/{filename}.png'
    files[pic] = Path(pic)
archive = out.parent / (NAME + '.zip')
if any(path.suffix.lower() not in {'.exe', '.txt', '.md', '.gz', '.py', '.png', '.json', ''}
       or path.is_symlink() for path in files.values()):
    raise ValueError("Unexpected release file")
with zipfile.ZipFile(archive, 'w') as z:
    for name, file in sorted(files.items()):
        item = zipfile.ZipInfo(NAME + '/' + name)
        item.compress_type = zipfile.ZIP_DEFLATED
        data = file.read_bytes()
        if file.suffix.lower() in {'.md', '.txt', '.json', '.py', ''}:
            data = data.replace(b'\r\n', b'\n')
        if name == 'docs/live-test.md':
            data = data.replace(b'../measurement/README.md', b'https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/blob/v'+VERSION.encode('ascii')+b'/measurement/README.md')
        if name == 'docs/wireless-stall.md':
            data = data.replace(b'../evidence/wireless-stall/', b'../replays/')
        z.writestr(item, data)
sha = hashlib.sha256(archive.read_bytes()).hexdigest()
archive.with_suffix('.zip.sha256').write_text(sha+'  '+archive.name+'\n', encoding='ascii')
print(archive, sha)
