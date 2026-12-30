"""Offline-only. Never patch, serve or build the game tree. All temporary files live in our evidence."""
from pathlib import Path
from tempfile import TemporaryDirectory
from shutil import copyfile
from subprocess import run, CalledProcessError, STDOUT, PIPE
import argparse
import hashlib
import json
import os
import re
from managed import managed

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RELEASE = ROOT / 'Evidence/Release045/Source/Build 04.5'
PATHS = ['Playtest/src/stage.js', 'Playtest/src/livery.js', 'Unity/Assets/Scripts/Client/OrbitalStage.cs', 'Unity/Assets/Scripts/Art/Livery.cs']

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('label', type=str)
    parser.add_argument('--stock', action='store_true', help='Red control, no patch')
    parser.add_argument('--quick', action='store_true', help='Contract only')
    parser.add_argument('--preview', action='store_true', help='Three rendered scenarios, no managed checks')
    parser.add_argument('--managed', action='store_true', help='Managed checks only')
    args = parser.parse_args()
    assert __debug__ and re.fullmatch('[A-Za-z0-9_-]+', args.label)
    out = ROOT / 'Evidence/Colours' / args.label
    out.mkdir(parents=True)
    logged = []
    with TemporaryDirectory(dir=out) as tmp:
        w = Path(tmp)
        env = dict(os.environ, TEMP=tmp, TMPDIR=tmp, TMP=tmp, DOTNET_CLI_HOME=tmp,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   DOTNET_EnableDiagnostics='0', DOTNET_NOLOGO='1', DOTNET_PROCESSOR_COUNT='3')
        def invoke(*cmd, cwd=w):
            result = run(cmd, cwd=cwd, env=env, stdout=PIPE, stderr=STDOUT, text=True, encoding='utf8', errors='replace')
            logged.append(result.stdout)
            (out/'log.txt').write_text(''.join(logged), 'utf8')
            print(result.stdout, end='', flush=True)
            if result.returncode:
                raise CalledProcessError(result.returncode, cmd)
        sources = {p:digest(ROOT/p) for p in PATHS}
        for rel in PATHS:
            assert sources[rel] == digest(RELEASE/rel), 'source differs from 04.5: '+rel
            (w/rel).parent.mkdir(parents=True, exist_ok=True)
            copyfile(ROOT/rel, w/rel)
        diff = HERE / 'colours.diff'
        if not args.stock:
            invoke('git', 'apply', '--no-index', '--whitespace=error', '--check', diff)
            invoke('git', 'apply', '--no-index', '--whitespace=error', diff)
        candidate = {p:digest(w/p) for p in PATHS}
        (out/'inputs.json').write_text(json.dumps(dict(stock=sources, candidate=candidate,
            patch=None if args.stock else digest(diff), tape=digest(RELEASE/'Evidence/Deck/Crew.json')), indent=2))
        try:
            if not (args.stock or args.preview or args.quick):
                managed(w,out,invoke)
            if args.managed:
                return
            invoke('node', HERE/'render.mjs', 'quick' if args.quick else 'preview' if args.preview else 'full')
        finally:
            assert sources == {p:digest(ROOT/p) for p in PATHS}, 'production source drifted'

if __name__ == '__main__':
    main()
