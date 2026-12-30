"""Offline, private SDK build and fresh evidence directory. From root: python -B Tests/Armada/run.py NAME [cap|battle|mirror|handoff ...]"""
import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEST = ROOT / 'Evidence' / 'Armada'


def sources():
    inputs = list(HERE.glob('*.cs')) + [HERE / s for s in ('Armada.csproj', 'NuGet.Config', 'global.json', 'run.py', 'verify.py')]
    for item in ET.parse(HERE / 'Armada.csproj').iter('Compile'):
        for entry in item.get('Include').split(';'):
            inputs.extend(HERE.glob(entry))
    return {p.resolve().relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(inputs)}


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else ''
    modes = sys.argv[2:] or ['cap', 'battle', 'mirror', 'handoff']
    if (not re.fullmatch('[a-zA-Z0-9_-]{1,32}', name) or len(set(modes)) != len(modes)
            or not set(modes) <= {'cap', 'battle', 'mirror', 'handoff'}):
        raise SystemExit(__doc__)
    folder = DEST / name
    folder.mkdir(parents=True, exist_ok=False)
    index = {'utc': datetime.datetime.now(datetime.timezone.utc).isoformat(), 'sourceRoot': str(ROOT),
             'command': ['python', '-B', 'Tests/Armada/run.py', name, *modes], 'sha256': sources(), 'results': {}}
    with tempfile.TemporaryDirectory(dir=folder, prefix='private-') as tmp:
        stage = Path(tmp)
        env = os.environ.copy()
        for var in ('DOTNET_CLI_HOME', 'TMP', 'TEMP', 'TMPDIR', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH',
                    'NUGET_PLUGINS_CACHE_PATH', 'NUGET_SCRATCH', 'APPDATA', 'LOCALAPPDATA'):
            path = stage / var
            path.mkdir()
            env[var] = str(path)
        env.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                   DOTNET_EnableDiagnostics='0', MSBUILDDISABLENODEREUSE='1', MSBuildEnableWorkloadResolver='false')

        def run(*args):
            return subprocess.run(['dotnet', *args], cwd=HERE, env=env, capture_output=True, text=True,
                                  encoding='utf-8', errors='replace', timeout=120)

        index['sdk'] = run('--version').stdout.strip()
        result = run('build', 'Armada.csproj', '-c', 'Release', '-o', str(stage / 'bin'), '--disable-build-servers',
                     '-p:BaseIntermediateOutputPath=' + (stage / 'obj').as_posix() + '/',
                     '-p:BaseOutputPath=' + (stage / 'out').as_posix() + '/', '-m:1', '-nr:false')
        (folder / 'build.txt').write_text(result.stdout + result.stderr, encoding='utf-8')
        print(result.stdout, result.stderr, flush=True)
        if result.returncode:
            return result.returncode
        index['unchangedDuringBuild'] = sources() == index['sha256']
        if not index['unchangedDuringBuild']:
            raise SystemExit('Sources changed while building, rerun with a fresh directory')
        for mode in modes:
            result = run(str(stage / 'bin' / 'Armada.dll'), mode)
            index['results'][mode] = result.returncode
            if result.returncode and not (mode == 'handoff' and result.returncode == 2):
                print(result.stdout, result.stderr, flush=True)
                (folder / (mode + '.failure.txt')).write_text(result.stdout + result.stderr, encoding='utf-8')
                continue
            data = json.loads(result.stdout)
            if 'trace' in data:
                (folder / (mode + '.trace.json')).write_text(json.dumps(data.pop('trace'), separators=(',', ':')), encoding='utf-8')
            (folder / (mode + '.json')).write_text(json.dumps(data, indent=2), encoding='utf-8')
            print(mode, data['status'], data['summary'], flush=True)
        index['unchangedAtEnd'] = sources() == index['sha256']
    (folder / 'index.json').write_text(json.dumps(index, indent=2), encoding='utf-8')
    return 1 if any(c not in (0, 2) for c in index['results'].values()) else max(index['results'].values())


if __name__ == '__main__':
    sys.exit(main())
