"""Offline rules replay. Only Evidence/Footing and Tests/Footing are writable targets."""
import argparse
import ctypes
import difflib
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

from measure import measure

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / 'Footing'
WORK = OUT / '.work'
GAME = ROOT / 'Unity/Assets/Scripts'
PATCH = HERE / 'candidate.patch'
SUITES = ('Footing', 'Simulation', 'Reach', 'BoardBalance', 'Trials', 'StationRace')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def snapshot():
    names = [p.relative_to(GAME).as_posix() for d in ('Simulation', 'Session') for p in sorted((GAME / d).glob('*.cs'))
             if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs')]
    manifest = OUT / 'sources.json'
    if not manifest.exists():
        original = {n: digest(GAME/n) for n in names}
        for n in names:
            p = OUT/'baseline'/n
            p.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(GAME/n, p)
        assert original == {n: digest(GAME/n) for n in names}
        manifest.write_text(json.dumps(original, indent=2) + '\n', encoding='utf8')
    expected = json.loads(manifest.read_text('utf8'))
    assert expected == {n: digest(OUT/'baseline'/n) for n in expected}, 'baseline was modified'
    print('Frozen', len(expected), 'files; current source differences:',
          [n for n in sorted(set(names) | set(expected)) if n not in names or expected.get(n) != digest(GAME/n)])
    return expected


def harness():
    # Keep concurrently edited scenarios paired with their own simulation rules.
    base = OUT/'harness'
    manifest = OUT/'harness.json'
    if not manifest.exists():
        inputs = [p for suite in SUITES[1:] for p in sorted((ROOT/'Tests'/suite).glob('*.cs'))]
        inputs.append(ROOT/'Art/Anchors/fleet.json')
        expected = {p.relative_to(ROOT).as_posix():digest(p) for p in inputs}
        for name in expected:
            (base/name).parent.mkdir(exist_ok=True,parents=True)
            shutil.copyfile(ROOT/name, base/name)
        assert expected == {n:digest(ROOT/n) for n in expected}
        manifest.write_text(json.dumps(expected,indent=2)+'\n',encoding='utf8')
    expected = json.loads(manifest.read_text('utf8'))
    assert expected == {p.relative_to(base).as_posix():digest(p) for p in base.rglob('*') if p.is_file()}
    return expected


def environment():
    env = {k: os.environ[k] for k in ('SystemRoot', 'SYSTEMROOT', 'COMSPEC', 'PATH', 'PATHEXT', 'WINDIR', 'ProgramFiles',
                                     'ProgramFiles(x86)', 'ProgramW6432', 'PROCESSOR_ARCHITECTURE') if k in os.environ}
    for folder, keys in [('tmp', 'TMP TEMP TMPDIR'), ('home', 'USERPROFILE HOME DOTNET_CLI_HOME'),
                         ('app', 'APPDATA LOCALAPPDATA'), ('packages', 'NUGET_PACKAGES'),
                         ('cache', 'NUGET_HTTP_CACHE_PATH NUGET_SCRATCH NUGET_PLUGINS_CACHE_PATH')]:
        d = WORK/folder
        d.mkdir(exist_ok=True, parents=True)
        for key in keys.split():
            env[key] = str(d)
    return dict(env, DOTNET_NOLOGO='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_PROCESSOR_COUNT='2',
                DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_UI_LANGUAGE='en-US', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0', MSBUILDDISABLENODEREUSE='1')


def overlay(env):
    if not (OUT/'candidate').exists():
        shutil.copytree(OUT/'baseline', OUT/'candidate')
        if PATCH.exists():
            subprocess.run(['git', 'apply', '--no-index', '--whitespace=error', '-p4', str(PATCH)],
                           cwd=OUT/'candidate', env=env, check=True)


def diff():
    text = ''
    for path in sorted((OUT/'candidate').glob('*/*.cs')):
        rel = path.relative_to(OUT/'candidate')
        orig = OUT/'baseline'/rel
        name = 'Unity/Assets/Scripts/' + rel.as_posix()
        text += ''.join(difflib.unified_diff(orig.read_text('utf8').splitlines(True) if orig.exists() else [],
                         path.read_text('utf8').splitlines(True), 'a/'+name if orig.exists() else '/dev/null', 'b/'+name))
    return text


def replay(variant, suite, env, twice):
    artifacts = WORK / variant / suite
    prefix = ['dotnet', 'run', '--project', 'Footing.csproj', '--artifacts-path', str(artifacts),
              '--disable-build-servers', '-c', 'Release', '-p:Variant='+variant, '-p:Suite='+suite]
    # SDK 8 reevaluates the launch path without the CLI's --artifacts-path switch.
    def execute(cmd):
        child = dict(env, ArtifactsPath=str(artifacts), Variant=variant, Suite=suite)
        p = subprocess.run(cmd, env=child, cwd=HERE, capture_output=True, encoding='utf8', errors='replace')
        return p.returncode, p.stdout + p.stderr
    if suite == 'StationRace':
        # Match the original race runner; bind only this short-lived process and its child.
        env = dict(env,DOTNET_PROCESSOR_COUNT='1')
        kernel = ctypes.WinDLL('kernel32',use_last_error=True)
        handle = ctypes.c_void_p(-1)
        available, system = ctypes.c_size_t(), ctypes.c_size_t()
        if not kernel.GetProcessAffinityMask(handle,ctypes.byref(available),ctypes.byref(system)):
            raise ctypes.WinError(ctypes.get_last_error())
        if not kernel.SetProcessAffinityMask(handle,ctypes.c_size_t(available.value & -available.value)):
            raise ctypes.WinError(ctypes.get_last_error())
        try:
            code, text = execute(prefix)
        finally:
            if not kernel.SetProcessAffinityMask(handle,available):
                raise ctypes.WinError(ctypes.get_last_error())
    else:
        code, text = execute(prefix)
    if twice and suite == 'Footing' and code in (0, 1) and 'CHECKPOINTS' in text:
        assert (code, text) == execute(['dotnet', str(artifacts/'bin/Footing/release/Footing.dll')]), 'replay mismatch'
        print('identical replay x2')
    (OUT / f'{variant}-{suite}.log').write_text(text, encoding='utf8')
    print(f'{variant}/{suite} exit {code}:', text.strip() if code and 'CHECKPOINTS' not in text else text.strip().splitlines()[-1])
    return code


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('variant', choices=['baseline', 'candidate', 'both', 'snapshot', 'diff'])
    parser.add_argument('suites', nargs='*')
    args = parser.parse_args()
    if any(s not in SUITES for s in args.suites):
        parser.error('unknown suite; ' + ', '.join(SUITES))
    env = environment()
    snapshot()
    harness()
    overlay(env)
    if args.variant == 'diff':
        PATCH.write_text(diff(), encoding='utf8', newline='\n')
        print('private diff:', PATCH, digest(PATCH))
        return 0
    models = measure()
    (OUT/'models.json').write_text(json.dumps(models, indent=2)+'\n', encoding='utf8')
    assert 2 * max(m['bindCoreRadius'] for m in models.values()) < .90
    if args.variant == 'snapshot':
        return 0
    variants = ('baseline','candidate') if args.variant == 'both' else (args.variant,)
    codes = {}
    for v in variants:
        for s in args.suites or ('Footing',):
            codes[v, s] = replay(v, s, env, twice=True)
    return int(any(codes.values()))


if __name__ == '__main__':
    sys.exit(main())
