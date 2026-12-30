"""Capture immutable offline input bytes before the replay, not expected answers."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import argparse
import json

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence' / 'ReadyLight'


def capture():
    tree = 'Unity/Assets/Scripts/'
    patterns = [tree + 'Simulation/*.cs', tree + 'Session/*.cs', tree + 'Network/*Voice*.cs',
                tree + 'Client/CanvasHud.cs', tree + 'Client/TacticalDisplay.cs', tree + 'Client/Flight.cs',
                'Playtest/Host/Bridge.cs', 'Playtest/src/hud.js', 'Playtest/src/flight.js', 'Playtest/src/index.html',
                'Tests/RadioWatch/Lab.cs', 'Tests/HelmPause/Program.cs', 'Tests/KeyParity/Surface.cs']
    files = sorted({p for pattern in patterns for p in ROOT.glob(pattern)})
    contents = {p.relative_to(ROOT).as_posix(): p.read_bytes() for p in files}
    for name, data in contents.items():
        if (ROOT / name).read_bytes() != data:
            raise RuntimeError(f'Concurrent edit during capture: {name}')
    return contents


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('name', nargs='?', default='baseline', help='new archive stem, never overwrite')
    name = parser.parse_args().name
    if not name.isidentifier():
        parser.error('use an identifier as the archive stem')
    contents = capture()
    OUT.mkdir(parents=True, exist_ok=True)
    with ZipFile(OUT / (name + '.zip'), 'x', ZIP_DEFLATED) as archive:
        for path, data in contents.items():
            archive.writestr(path, data)
        archive.writestr('manifest.json', json.dumps({p: sha256(v).hexdigest() for p, v in contents.items()}, indent=2))
    print(f'Frozen: {len(contents)} inputs, archive {name}.zip')
