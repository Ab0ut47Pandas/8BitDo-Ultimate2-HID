"""Build and regression test from a Windows source checkout. No device I/O."""
import hashlib
import os
from pathlib import Path
import re
import subprocess
import sys
import zipfile

from reference import build_reference

ROOT = Path(__file__).resolve().parents[1]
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
                '/win32manifest:lab/app.manifest', '/out:' + str(exe),
                *['/reference:' + str(fw / (ref + '.dll')) for ref in refs.split()],
                reference, *sorted(Path('lab').glob('*.cs'))], check=True)
tests = out / 'test'
result = subprocess.run([exe, '--test', 'evidence', tests], timeout=45)
print((tests / 'test.txt').read_text(encoding='utf-8-sig'))
result.check_returncode()
if '--test-only' in sys.argv:
    sys.exit(0)

files = {'Ultimate2Lab.exe': exe, 'START HERE.txt': Path('lab/START HERE.txt'),
         'LICENSE': Path('LICENSE'), 'THIRD_PARTY.md': Path('THIRD_PARTY.md')}
for stem in ('stall', 'moving', 'idle'):
    files[f'replays/{stem}.csv.gz'] = Path(f'evidence/wireless-stall/{stem}.csv.gz')
for script in ('patch_controller_startup', 'controller_startup_fragment', 'patch_receiver',
               'receiver_fragment', 'test_controller_startup'):
    files[f'offline/{script}.py'] = Path('tools') / (script + '.py')
for f in ('docs/report-format.md', 'docs/wireless-stall.md', 'docs/sources.md', 'docs/stock-vs-patched.png',
          'docs/recovery.md', 'docs/firmware-backups.md', 'docs/firmware.png',
          'evidence/firmware-sources.json', 'evidence/restore.json'):
    files[f] = Path(f)
archive = out.parent / (NAME + '.zip')
if any(path.suffix.lower() not in {'.exe', '.txt', '.md', '.gz', '.py', '.png', '.json', ''}
       or path.is_symlink() for path in files.values()):
    raise ValueError("Unexpected release file")
with zipfile.ZipFile(archive, 'w') as z:
    for name, file in sorted(files.items()):
        item = zipfile.ZipInfo(NAME + '/' + name)
        item.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(item, file.read_bytes())
sha = hashlib.sha256(archive.read_bytes()).hexdigest()
archive.with_suffix('.zip.sha256').write_text(sha+'  '+archive.name+'\n', encoding='ascii')
print(archive, sha)
