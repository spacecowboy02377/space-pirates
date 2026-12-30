"""Run CPU command checks from a disposable source copy, optionally applying route.patch there."""
from pathlib import Path
import hashlib
import json
import os
import re
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/RepairRoute'
SCRIPTS = Path('Unity/Assets/Scripts')


def run(work, patched):
    # Direct SDK compiler: no project evaluation, restore, package feeds, build server or editor.
    os.environ.update({k: str(work) for k in ('TEMP', 'TMP', 'TMPDIR', 'DOTNET_CLI_HOME')})
    os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_EnableDiagnostics='0')
    os.chdir(work)
    sdk, path = re.findall(r'^(8\.\d+\.\d+) \[([^\]]+)\]', subprocess.check_output(
        ['dotnet', '--list-sdks'], text=True), re.M)[-1]
    csc = Path(path) / sdk / 'Roslyn/bincore/csc.dll'
    refs = max((Path(path).parent / 'packs/Microsoft.NETCore.App.Ref').glob('8.*'),
               key=lambda p: tuple(map(int, p.name.split('.')))) / 'ref/net8.0'
    files = [f.relative_to(ROOT) for d in ['Session', 'Simulation']
             for f in sorted((ROOT / SCRIPTS / d).glob('*.cs'))
             if f.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs')]
    files += list(map(Path, ['Tests/RepairRoute/Checks.cs', 'Tests/Triage/Checks.cs', 'Tests/Session/DeckChecks.cs']))
    for file in files:
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_bytes((ROOT / file).read_bytes().replace(b'\r\n', b'\n'))
    if patched:
        data = (OUT / 'route.patch').read_bytes().replace(b'\r\n', b'\n')
        for line in data.splitlines():
            if line.startswith((b'--- ', b'+++ ')) and not re.fullmatch(
                    rb'(--- a|\+\+\+ b)/Unity/Assets/Scripts/Session/(Instruments|Panels|Triage)\.cs', line):
                raise ValueError('Out of scope: ' + str(line))
        print('Patch SHA256', hashlib.sha256(data).hexdigest(), flush=True)
        subprocess.run(['patch', '--batch', '--forward', '--fuzz=0', '-p1'], input=data, check=True)
    print('SDK', sdk, '· source copy SHA256', hashlib.sha256(b''.join(f.read_bytes() for f in files)).hexdigest(), flush=True)
    args = [f'-r:"{ref}"' for ref in sorted(refs.glob('*.dll'))] + [str(file) for file in files]
    Path('input.rsp').write_bytes(('\n'.join(args) + '\n').encode())
    subprocess.run(['dotnet', csc, '-noconfig', '-nostdlib+', '-nologo', '-langversion:9', '-target:exe',
                    '-warnaserror+', '-main:RepairRoute', '-out:RepairRoute.dll', '@input.rsp'], check=True)
    Path('RepairRoute.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': 'net8.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}))
    result = subprocess.run(['dotnet', 'RepairRoute.dll'], stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    sys.stdout.buffer.write(result.stdout)
    return result.returncode


if __name__ == '__main__':
    if sys.argv[1:] not in ([], ['--patch']):
        raise SystemExit('Usage: python -B Tests/RepairRoute/run.py [--patch]')
    OUT.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=OUT) as temp:
        try:
            raise SystemExit(run(Path(temp), '--patch' in sys.argv))
        finally:
            os.chdir(ROOT)
