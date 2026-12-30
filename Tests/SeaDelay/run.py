"""Offline GameSession replay. All compiled copies and evidence stay in Evidence/SeaDelay."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SCRIPTS = ROOT / 'Unity/Assets/Scripts'
EVIDENCE = ROOT / 'Evidence/SeaDelay'
DOTNET = Path(shutil.which('dotnet') or 'dotnet').resolve()
SDK = DOTNET.parent / 'sdk/8.0.408'
REF = DOTNET.parent / 'packs/Microsoft.NETCore.App.Ref/8.0.15/ref/net8.0'
GAME = sorted((SCRIPTS / 'Simulation').glob('*.cs')) + sorted(
    p for p in (SCRIPTS / 'Session').glob('*.cs') if p.name not in {'Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs'})
GUARDS = {
    'VersionGate': [ROOT/'Tests/VersionGate/Program.cs'],
    'TriggerGuard': [ROOT/'Tests/TriggerGuard/Trial.cs', ROOT/'Tests/BroadsideCrew/Battle.cs'],
    'AuthorityShift': sorted((ROOT/'Tests/AuthorityShift').glob('*.cs')),
    'MountLock': [*sorted((ROOT/'Tests/MountLock').glob('*.cs')), ROOT/'Tests/PayAudit/Session.cs'],
    'StationRace': sorted((ROOT/'Tests/StationRace').glob('*.cs')),
}


def pin_for_station_race():
    # Use the same one-core constraint as StationRace/run.py, only in this runner and its children.
    if os.name == 'nt':
        import ctypes
        lib = ctypes.WinDLL('kernel32', use_last_error=True)
        handle = ctypes.c_void_p(-1)
        process, system = ctypes.c_size_t(), ctypes.c_size_t()
        if not lib.GetProcessAffinityMask(handle, ctypes.byref(process), ctypes.byref(system)):
            raise ctypes.WinError(ctypes.get_last_error())
        if not lib.SetProcessAffinityMask(handle, ctypes.c_size_t(process.value & -process.value)):
            raise ctypes.WinError(ctypes.get_last_error())
    else:
        os.sched_setaffinity(0, {min(os.sched_getaffinity(0))})

def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def manifest(paths):
    return {p.relative_to(ROOT).as_posix(): digest(p) for p in paths}


def build(local, files, entry, dest, env):
    # Use the installed compiler directly: no restore, package feeds, daemons or SDK mutation.
    prefix = dest / entry
    lib = prefix.with_suffix('.dll')
    rsp = prefix.with_suffix('.rsp')
    refs = sorted(REF.glob('*.dll'))
    if not refs or not (SDK/'Roslyn/bincore/csc.dll').is_file():
        raise RuntimeError('Missing local .NET SDK 8.0.408 / net8.0 ref pack 8.0.15')
    # Also check that the private game sources compile under Unity's C# language level.
    language = 9 if entry == 'VersionGate' else 12
    if language == 9:
        files = [p for p in files if p.name != 'Usings.cs']
    flags = ['-nologo', '-utf8output', '-nostdlib+', f'-langversion:{language}', '-deterministic+',
             '-warnaserror+', '-optimize+', '-target:exe', f'-out:"{lib}"',
             *[f'-r:"{p}"' for p in refs], *[f'"{p}"' for p in [*local, *files]]]
    rsp.write_text('\n'.join(flags), encoding='utf-8')
    subprocess.run([DOTNET, SDK/'Roslyn/bincore/csc.dll', '-noconfig', '@'+str(rsp)],
                   check=True, cwd=dest, env=env)
    prefix.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': 'net8.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}))
    return lib


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('label', help='new output subdirectory in Evidence/SeaDelay')
    ap.add_argument('--smoke', action='store_true', help='one deterministic shot witness')
    ap.add_argument('--guards', action='store_true', help='also run existing in-memory acceptance and held-input programs')
    ap.add_argument('--candidate', action='store_true', help='apply only to the private copies; never patch game sources')
    opts = ap.parse_args()
    if not opts.label.replace('-', '').replace('_', '').isalnum():
        ap.error('Use a simple, unused label')
    out = EVIDENCE / opts.label
    out.mkdir(parents=True)
    if not DOTNET.is_file() or len(GAME) < 20:
        raise RuntimeError('Installed dotnet or shared game scripts not found')
    work = out / '.work'
    work.mkdir()
    env = {**os.environ, 'DOTNET_CLI_TELEMETRY_OPTOUT': '1', 'DOTNET_NOLOGO': '1',
           'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE': 'true', 'DOTNET_EnableDiagnostics': '0',
           'DOTNET_PROCESSOR_COUNT': '1', 'DOTNET_CLI_HOME': str(work), 'TEMP': str(work),
           'TMP': str(work), 'TMPDIR': str(work)}
    files = sorted(HERE.glob('*.cs'))
    programs = {'SeaDelay': files, **(GUARDS if opts.guards else {})}
    inputs = [*GAME, HERE/'run.py', *(p for xs in programs.values() for p in xs)]
    change = HERE/'candidate.patch'
    if opts.candidate:
        inputs.append(change)
    original = manifest(inputs)
    local = [Path(shutil.copyfile(p, work / p.name)) for p in GAME]
    if [digest(p) for p in local] != [digest(p) for p in GAME]:
        raise RuntimeError('Source changed during snapshot')
    if opts.candidate:
        for p in local:
            if p.name in {'GameSession.cs', 'Explain.cs'}:
                p.write_text(p.read_text(encoding='utf-8'), encoding='utf-8', newline='\n')
        subprocess.run(['git', 'apply', '--no-index', '--whitespace=error', '-p5', str(change)],
                       cwd=work, check=True, env=env)
    compiled = {p.name: digest(p) for p in local}
    globals_cs = work / 'Usings.cs'
    globals_cs.write_text('global using System; global using System.Linq; global using System.IO; '
                          'global using System.Collections.Generic;\n', encoding='ascii')
    exits = {}
    for name, program in programs.items():
        if compiled != {p.name: digest(p) for p in local}:
            raise RuntimeError('Private game inputs changed during verification')
        lib = build(local, [globals_cs, *program], name, work, env)
        if name == 'StationRace':
            pin_for_station_race()
        arguments = [str(out), 'smoke' if opts.smoke else 'full'] if name == 'SeaDelay' else []
        result = subprocess.run([DOTNET, lib, *arguments], cwd=work, env=env, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT)
        text = result.stdout.decode('utf-8', errors='replace').replace('\r\n', '\n')
        (out / f'{name}.log').write_text(text, encoding='utf-8', newline='\n')
        exits[name] = result.returncode
        print(name, result.returncode, text if name == 'SeaDelay' or result.returncode else f'{len(text.splitlines())} lines')
    receipt = {'source': original, 'unchanged': original == manifest(inputs), 'exits': exits,
               'compiled': compiled, 'candidate': opts.candidate,
               'sdk': SDK.name, 'ref': REF.parents[1].name, 'smoke': opts.smoke,
               'files': {p.name: digest(p) for p in sorted(out.iterdir()) if p.is_file()}}
    (out / 'manifest.json').write_text(json.dumps(receipt, indent=2)+'\n', encoding='utf-8')
    shutil.rmtree(work)
    return int(not receipt['unchanged'] or any(exits.values()))


if __name__ == '__main__':
    sys.exit(main())
