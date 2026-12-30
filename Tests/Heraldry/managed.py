"""Isolated Roslyn run. No csproj, restores, engine, or shared build directory."""
import json
from pathlib import Path
import re
import subprocess


def installed(kind, match):
    entries = subprocess.check_output(['dotnet', '--list-' + kind], text=True).splitlines()
    for entry in reversed(entries):
        hit = re.fullmatch(match + r'(\d+\.\d+\.\d+) \[(.+)\]', entry)
        if hit:
            return hit[1], Path(hit[2]) / hit[1]
    raise RuntimeError('No .NET ' + kind + ' found')


def check(root, fixture):
    _, sdk = installed('sdks', '')
    version, runtime = installed('runtimes', r'Microsoft\.NETCore\.App ')
    (fixture / 'Contract.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': 'net' + version.rsplit('.', 1)[0],
        'framework': {'name': 'Microsoft.NETCore.App', 'version': version},
    }}))
    executable = fixture / 'Contract.dll'
    art = root / 'Unity/Assets/Scripts/Art'
    subprocess.run(['dotnet', sdk / 'Roslyn/bincore/csc.dll', '-nologo', '-noconfig', '-nostdlib',
                    '-langversion:9', '-warnaserror+', '-out:' + str(executable),
                    *['-r:' + str(runtime / f'System.{name}.dll') for name in
                      ('Private.CoreLib', 'Runtime', 'Collections', 'Console', 'Linq', 'Text.Json', 'Memory')],
                    art / 'FleetMesh.cs', art / 'Heraldry.cs', Path(__file__).with_name('Contract.cs')],
                   check=True, cwd=fixture)
    subprocess.run(['dotnet', executable, root, fixture], check=True, cwd=fixture)
