"""Replay the one-line neutral-release fix in a disposable source copy only."""
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/KeyParity'
PATCH = HERE / 'neutral-release.patch'
NAV = 'Unity/Assets/Scripts/Simulation/Navigation.cs'


def main():
    # The same source-copy helper that consumes this lab. Never call KeelMove's main.
    helpers = runpy.run_path(str(ROOT / 'Tests/KeelMove/run.py'))
    digest = helpers['digest']
    OUT.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(prefix='neutral-', dir=OUT) as tmp:
        tree = Path(tmp)
        env = dict(os.environ, TMP=tmp, TEMP=tmp, TMPDIR=tmp, DOTNET_CLI_HOME=tmp,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', GIT_CEILING_DIRECTORIES=str(OUT))
        helpers['stage'](tree)
        # Stage has already redirected web.mjs imports to the installed renderer.
        original = {f.relative_to(tree).as_posix(): digest(f) for f in tree.rglob('*') if f.is_file()}
        web = 'Tests/KeyParity/web.mjs'
        linked = (ROOT / web).read_text('utf8').replace("from '../../Playtest/", "from '" + (ROOT / 'Playtest').as_uri() + '/')
        assert (tree / web).read_text('utf8') == linked
        subprocess.run(['git', 'apply', '--no-index', '--whitespace=error', str(PATCH)],
                       cwd=tree, env=env, check=True)
        changed = [p for p, sha in original.items() if digest(tree / p) != sha]
        assert changed == [NAV], changed
        subprocess.run(['node', 'Tests/KeyParity/repeat.mjs'], cwd=tree, env=env, check=True)
        result = tree / 'Evidence/KeyParity'
        data = json.loads((result / 'results.json').read_bytes())
        assert not data['failures'] and not data['summary']['divergentWorlds']
        assert data['hashes'][NAV] == digest(tree / NAV)
        # Three and the renderer imports resolve from the actual Playtest install.
        for path, sha in data['hashes'].items():
            if path != web:
                assert digest(ROOT / path) == (original[NAV] if path == NAV else sha), path + ' changed, rerun'
        dest = OUT / 'candidate'
        dest.mkdir(exist_ok=True)
        for name in ('cases.tsv', 'results.json', 'repeat.json'):
            shutil.copyfile(result / name, dest / name)
        proof = dict(base=original[NAV], candidate=data['hashes'][NAV], patch=digest(PATCH))
        (dest / 'navigation.json').write_text(json.dumps(proof, indent=2)+'\n', encoding='utf8')


if __name__ == '__main__':
    main()
