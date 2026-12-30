"""Pinned-core offline build + replay. No repo-level tooling or real client."""
import argparse
import ctypes
import hashlib
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
EVIDENCE = ROOT / 'Evidence' / 'StationRace'
WORK = EVIDENCE / '.work'
GAME = ROOT / 'Unity' / 'Assets' / 'Scripts'


def pin_cpu():
    if os.name == 'nt':
        kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        mask, system = ctypes.c_size_t(), ctypes.c_size_t()
        handle = ctypes.c_void_p(-1)  # current process pseudo-handle
        if not kernel.GetProcessAffinityMask(handle, ctypes.byref(mask), ctypes.byref(system)):
            raise ctypes.WinError(ctypes.get_last_error())
        one = mask.value & -mask.value
        if not kernel.SetProcessAffinityMask(handle, ctypes.c_size_t(one)):
            raise ctypes.WinError(ctypes.get_last_error())
    else:
        os.sched_setaffinity(0, {min(os.sched_getaffinity(0))})


def fingerprint(files):
    digest = hashlib.sha256()
    for path in sorted(files):
        digest.update(path.relative_to(ROOT).as_posix().encode() + b'\0' + path.read_bytes() + b'\0')
    return digest.hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--candidate', action='store_true', help='try isolated proposed changes only')
    parser.add_argument('--case', help='run a single named scenario')
    args = parser.parse_args()
    pin_cpu()
    variant = 'candidate' if args.candidate else 'linked'
    lab = WORK / variant
    for part in ('tmp', 'cli', 'packages', 'nuget', 'http'):
        (WORK / part).mkdir(parents=True, exist_ok=True)
    env = dict(os.environ, DOTNET_PROCESSOR_COUNT='1', DOTNET_NOLOGO='1',
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_CLI_HOME=str(WORK / 'cli'), MSBUILDDISABLENODEREUSE='1',
               NUGET_PACKAGES=str(WORK / 'packages'), NUGET_HTTP_CACHE_PATH=str(WORK / 'http'),
               NUGET_SCRATCH=str(WORK / 'nuget'), TMP=str(WORK / 'tmp'), TEMP=str(WORK / 'tmp'),
               TMPDIR=str(WORK / 'tmp'), DOTNET_CLI_UI_LANGUAGE='en-US')
    sources = [f for part in ('Simulation', 'Session') for f in (GAME / part).glob('*.cs')
               if f.name != 'Direct.cs']
    original = fingerprint(sources)
    suite = fingerprint([p for p in HERE.iterdir() if p.suffix in ('.cs', '.csproj', '.props', '.py', '.json', '.Config')])
    patch_hash = 'none'
    if args.candidate:
        # Only the disposable overlay is ever a patch target. No index or working tree.
        overlay = lab / 'overlay'
        for name in ('Simulation/Navigation.cs', 'Simulation/WalkUp.cs', 'Session/Instruments.cs', 'Session/Panels.cs'):
            dest = overlay / name
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_text((GAME / name).read_text(encoding='utf-8'), encoding='utf-8', newline='\n')
        change = HERE / 'candidate.patch'
        patch_hash = hashlib.sha256(change.read_bytes()).hexdigest()
        subprocess.run(['git', 'apply', '--no-index', '--whitespace=error', '-p4', str(change)],
                       cwd=overlay, env=env, check=True)
    build = subprocess.run(['dotnet', 'build', 'StationRace.csproj', '-c', 'Release',
                            '--disable-build-servers', '-m:1', '-p:Variant=' + variant,
                            '-p:RestoreDisableParallel=true', '-v:q', '--nologo'],
                           cwd=HERE, env=env, capture_output=True, text=True)
    if build.returncode:
        print((build.stdout + build.stderr)[:1800])
        return build.returncode
    binary = lab / 'bin' / 'Release' / 'net8.0' / 'StationRace.dll'
    run = subprocess.run(['dotnet', str(binary)] + ([args.case] if args.case else []), cwd=HERE,
                         env=env, capture_output=True, encoding='utf-8')
    report = (f'variant={variant} original_sources={len(sources)} sha256={original}\n'
              + f'suite_sha256={suite} patch_sha256={patch_hash}\n'
              + build.stdout.strip() + '\n' + run.stdout + run.stderr)
    if original != fingerprint(sources):
        print('Game source changed during replay; run again for consistent evidence.')
        return 3
    if not args.case:
        (EVIDENCE / (variant + '.log')).write_text(report, encoding='utf-8')
        if run.returncode == 1 and 'FAIL ' in run.stdout and not args.candidate:
            first = EVIDENCE / 'red.log'
            if not first.exists():
                first.write_text(report, encoding='utf-8')
    for line in (run.stdout + run.stderr).splitlines():
        if not line.startswith('  ') or args.case and ' at Race.' in line:
            print(line[:320])
    return run.returncode


if __name__ == '__main__':
    sys.exit(main())
