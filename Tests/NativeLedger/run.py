"""Compile Flight.cs twice with the installed SDK. No restore, player, network or external save roots."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'Unity/Assets/Scripts'
OUT = ROOT / 'Evidence/NativeLedger'


def isolated(work):
    env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_EnableDiagnostics='0')
    for key in ('TEMP', 'TMP', 'TMPDIR', 'HOME', 'APPDATA', 'LOCALAPPDATA', 'USERPROFILE', 'DOTNET_CLI_HOME'):
        env[key] = str(work)
    return env


def run(work, *args):
    return subprocess.run(['dotnet', *args], cwd=work, env=isolated(work), timeout=90,
                          stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                          encoding='utf-8', errors='replace')


def api_check(work, sdk, sources):
    # Reference assemblies only: no loading a Unity runtime, project build, restore or package cache.
    net = sdk.parents[1]/'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1'
    engine = Path('C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed/UnityEngine')
    hdrp = HERE.parent/'UnityCompile/References/HDRP/bin/Release/netstandard2.1'
    refs = [*net.glob('*.dll'), *engine.glob('UnityEngine.*Module.dll'), *hdrp.glob('*.dll')]
    overrides = {p.name: p for p in sources if p.parent == work}
    files = [overrides.get(p.name, p) for area in ('Simulation','Session','Network','Client','Art','Rendering')
             for p in sorted((SRC/area).glob('*.cs'))]
    return run(work, sdk/'Roslyn/bincore/csc.dll', '-noconfig', '-nostdlib+', '-nologo', '-target:library',
               '-warnaserror+', '-langversion:9', '-out:Assembly-CSharp.dll',
               '-define:UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN;UNITY_2022_3;ENABLE_LEGACY_INPUT_MANAGER',
               *('-r:'+str(p) for p in refs), *files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--proposal', action='store_true', help='test parent changes only in disposable copies')
    parser.add_argument('--api', action='store_true', help='also compile against existing Unity and HDRP reference assemblies')
    parser.add_argument('--evidence', action='store_true', help='write current.txt or proposal.txt under Evidence/NativeLedger')
    args = parser.parse_args()
    sources = [*sorted((SRC/'Simulation').glob('*.cs')), *sorted((SRC/'Session').glob('*.cs')),
               SRC/'Client/Flight.cs', SRC/'Network/ProximityVoice.cs', *sorted((SRC/'Network').glob('Voice*.cs')),
               HERE.parent/'RadioWatch/Lab.cs', HERE/'Boundary.cs', HERE/'Controller.cs',
               HERE/'Crash.cs', HERE/'Voyages.cs', HERE/'Faults.cs']
    hashes = {p: hashlib.sha256(p.read_bytes()).hexdigest() for p in sources}
    OUT.mkdir(exist_ok=True)
    label = 'proposal' if args.proposal else 'current'
    failed = False
    with tempfile.TemporaryDirectory(prefix='work-', dir=OUT) as folder:
        work = Path(folder)
        versions = run(work, '--list-sdks').stdout.splitlines()
        version, install = next(s.split(' [') for s in reversed(versions) if s.startswith('8.'))
        sdk = Path(install.rstrip(']')) / version
        refs = max((sdk.parents[1]/'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'),
                   key=lambda p: tuple(map(int, p.parents[1].name.split('.'))))
        log = [f'{label} | .NET SDK {version} | managed Flight callbacks; in-memory Wire, prefs and JsonUtility stand-in']
        baseline = ''.join(f'{p.relative_to(ROOT).as_posix()} {h}\n' for p,h in hashes.items()).encode()
        log.append('Controller harness and original linked inputs sha256 '+hashlib.sha256(baseline).hexdigest())
        for p in (SRC/'Client/Flight.cs', SRC/'Session/SoloSlot.cs', SRC/'Session/VoyageFile.cs'):
            log.append(f'Original {p.name} sha256 {hashes[p]}')
        if args.proposal:
            from proposal import stage
            sources = stage(sources, work, OUT, args.evidence)
            for p in sources:
                if p.parent == work:
                    log.append(f'Candidate {p.name} sha256 {hashlib.sha256(p.read_bytes()).hexdigest()}')
        if args.api:
            result = api_check(work, sdk, sources)
            log.append(f'Unity references / .NET Standard 2.1 / C# 9 compile exit={result.returncode}')
            if result.returncode:
                log.append(result.stdout.rstrip())
                failed = True
        for branch in ('managed', 'unity'):
            dll = work/(branch+'.dll')
            dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
                'tfm': 'net8.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}))
            flags = 'NATIVE_LEDGER;ENABLE_LEGACY_INPUT_MANAGER;DIRECT;'
            flags += 'UNITY_5_3_OR_NEWER' if branch == 'unity' else 'NET5_0_OR_GREATER'
            build = run(work, sdk/'Roslyn/bincore/csc.dll', '-noconfig', '-nostdlib+', '-nologo', '-optimize+',
                        '-warnaserror+', '-define:'+flags, '-out:'+str(dll), *('-r:'+str(p) for p in refs.glob('*.dll')), *sources)
            log.append(f'\n{branch} compile exit={build.returncode}')
            if build.returncode:
                log.append(build.stdout.rstrip())
                failed = True
                continue
            test = run(work, dll)
            log.extend([test.stdout.rstrip(), f'{branch} run exit={test.returncode}'])
            failed |= test.returncode != 0
        changed = [p.name for p, h in hashes.items() if hashlib.sha256(p.read_bytes()).hexdigest() != h]
        if changed:
            raise SystemExit('Linked sources changed; rerun: '+', '.join(changed))
    trace = '\n'.join(log)+'\n'
    print(trace, end='')
    if args.evidence:
        (OUT/(label+'.txt')).write_text(trace, encoding='utf-8')
    return int(failed)


if __name__ == '__main__':
    raise SystemExit(main())
