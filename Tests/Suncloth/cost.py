"""Measure the five-process allocation gate on controlled old/new loader snapshots."""
from pathlib import Path
from collections import Counter
from tempfile import TemporaryDirectory
import argparse
import os
import shutil
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'NativeLifetime'))
import production as h


def run(where, loader, reps):
    with TemporaryDirectory(dir=where) as tmp:
        work = Path(tmp)
        paths = []
        for source in sorted(h.native.SRC.glob('*/*.cs')):
            dest = work/source.relative_to(h.native.SRC)
            dest.parent.mkdir(exist_ok=True)
            shutil.copyfile(loader if source.name == 'FleetMesh.cs' else source, dest)
            paths.append(dest)
        h.recorder(work, paths)
        result = {}
        for tier in ('default', '0'):
            if tier == 'default':
                os.environ.pop('DOTNET_TieredCompilation', None)
            else:
                os.environ['DOTNET_TieredCompilation'] = tier
            seen = Counter()
            for i in range(reps):
                data = h.native.run(['Probe.dll',h.ROOT,'cost','3'],work,gate=True)
                assert data['clean'] and not data['unowned']
                if not result: result = data['calls']
                assert result == data['calls']
                seen[tuple(data['allocated'].values())] += 1
            print(loader, tier, tuple(data['allocated']), dict(seen), flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('loader', type=Path, nargs='+')
    parser.add_argument('--samples', type=int, default=8)
    args = parser.parse_args()
    dest = h.ROOT/'Evidence/Suncloth'
    dest.mkdir(exist_ok=True)
    for loader in args.loader:
        run(dest, loader, args.samples)
