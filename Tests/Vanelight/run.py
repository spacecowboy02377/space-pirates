"""Isolated Vanelight replay. No server, saves, editor, microphone or installs."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence/Vanelight'
INPUTS = ['Unity/Assets/Scripts/Simulation/*.cs', 'Unity/Assets/Scripts/Session/*.cs',
          'Tests/RigTrial/*.cs', 'Tests/FireCard/Measure.cs', 'Tests/Vanelight/*.cs',
          'Tests/Vanelight/*.csproj', 'Tests/Vanelight/*.mjs', 'Tests/Vanelight/run.py',
          'Playtest/src/*', 'Tools/Heraldry/catalog.mjs', 'Art/Anchors/fleet.json',
          'Docs/Fire-control.html', 'Docs/Field-guide.md']


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def preview(stage):
    # Context is exact. Do not use a patch if another writer changed any relevant line.
    delta = (HERE / 'candidate.patch').read_text(encoding='utf-8')
    parts = re.split(r'^--- a/(.+)\n\+\+\+ b/\1\n', delta, flags=re.M)
    assert not parts[0] and len(parts) >= 3
    for name, change in zip(parts[1::2], parts[2::2]):
        path = (stage / name).resolve()
        assert path.is_relative_to(stage) and path.is_file()
        lines = path.read_text(encoding='utf-8').splitlines(keepends=True)
        for hunk in re.split(r'^@@ [^\n]*\n', change, flags=re.M)[1:]:
            body = hunk.splitlines(keepends=True)
            assert all(line[0] in '+- ' for line in body)
            old = ''.join(line[1:] for line in body if line[0] != '+')
            new = ''.join(line[1:] for line in body if line[0] != '-')
            text = ''.join(lines)
            assert old and text.count(old) == 1, f'{name} diverged or already applied'
            lines = text.replace(old, new).splitlines(keepends=True)
        path.write_text(''.join(lines), encoding='utf-8', newline='\n')


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('label', type=str)
    ap.add_argument('--candidate', action='store_true')
    ap.add_argument('--survey-only', action='store_true')
    ap.add_argument('--proof', action='store_true')
    ap.add_argument('--controls', action='store_true', help='also run the original sight and arc contracts in the private copy')
    args = ap.parse_args()
    assert re.fullmatch('[a-z][a-z0-9-]{0,36}', args.label)
    dest = EVIDENCE / args.label
    dest.mkdir(parents=True, exist_ok=False)
    with tempfile.TemporaryDirectory(prefix='_private-', dir=EVIDENCE) as tmp:
        stage = Path(tmp).resolve()
        env = {**os.environ, 'TMPDIR': tmp, 'TEMP': tmp, 'TMP': tmp, 'DOTNET_CLI_HOME': tmp,
               'NUGET_PACKAGES': str(stage / 'nuget'), 'DOTNET_CLI_TELEMETRY_OPTOUT': '1',
               'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE': '1', 'DOTNET_NOLOGO': '1',
               'DOTNET_GENERATE_ASPNET_CERTIFICATE': 'false', 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH': 'false'}
        controls = ['GunDirector', 'ArcSafety'] if args.controls else []
        sources = INPUTS + [f'Tests/{n}/*.{ext}' for n in controls for ext in ('cs', 'csproj')]
        inputs = {p.relative_to(ROOT).as_posix(): sha(p) for pattern in sources for p in ROOT.glob(pattern) if p.is_file()}
        for name, digest in inputs.items():
            (stage / name).parent.mkdir(exist_ok=True, parents=True)
            shutil.copyfile(ROOT / name, stage / name)
            assert sha(stage / name) == digest
        (stage / 'global.json').write_text('{"sdk":{"version":"8.0.100","rollForward":"latestFeature"}}')
        (stage / 'NuGet.Config').write_text('<configuration><packageSources><clear /></packageSources></configuration>')
        if args.candidate:
            preview(stage)
        changed = {k: sha(stage / k) for k, v in inputs.items() if sha(stage / k) != v}
        record = dict(baseline=inputs, changed=changed, patch=sha(HERE/'candidate.patch') if args.candidate else None)
        def run(*cmd):
            subprocess.run(cmd, cwd=stage, env=env, check=True)
        try:
            run('dotnet', 'build', 'Tests/Vanelight', '-c', 'Release', '--disable-build-servers', '-v:q')
            dll = stage / 'Tests/Vanelight/bin/Release/net8.0/Vanelight.dll'
            run('dotnet', dll, 'study', dest)
            for name in controls:
                with (dest / (name + '.txt')).open('wb') as log:
                    subprocess.run(['dotnet', 'run', '--project', f'Tests/{name}', '-c', 'Release',
                                    '--disable-build-servers', '-p:UseSharedCompilation=false'],
                                   cwd=stage, env=env, check=True, stdout=log, stderr=subprocess.STDOUT)
                print(f'PASS {name}', flush=True)
            if not args.survey_only:
                run('node', 'Tests/Vanelight/check.mjs', ROOT, dest, dll, 'proof' if args.proof else 'check')
        finally:
            record['drift'] = [k for k, v in inputs.items() if sha(ROOT / k) != v]
            (dest / 'inputs.json').write_text(json.dumps(record, indent=2), encoding='utf-8')
            assert not record['drift'], record['drift']


if __name__ == '__main__':
    main()
