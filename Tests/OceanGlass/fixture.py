"""Offline fixture assets. Read-only source ZIPs and test tape, no service or install."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import gzip
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
TEST = ROOT / 'Tests/OceanGlass'
OUT = ROOT / 'Evidence/OceanGlass'
PACK = ROOT / 'Evidence/Packages/Release044'
FLIGHT = '0981dcb1a8c1e584b7d709866793b3fd4e5b5af5399361f621f0d9c1ba1686aa'
UNITY = '000ec6c55bc8c52f47e31be61af462ceaae4467d24790bd181f66eae859543a6'
EARTH = '88a0efed97e24733e41fe53a481866a9555886cf65d0ae83dc2bdecb6e1ae3a1'
NIGHT = 'dd2f0be67e8ff5a10c4aecfbb4418f9b856cee05957fed392ef5666dcccc9b51'
SURFACE = ROOT / 'Unity/Assets/Resources/Surface'


def sha(data):
    return sha256(data).hexdigest()


def archive(name, digest):
    path = PACK / f'SolarCutthroats-{name}.zip'
    assert sha(path.read_bytes()) == digest, 'Release changed: ' + str(path)
    return ZipFile(path)


def prepare(dest):
    assert dest.is_relative_to(OUT) and not dest.exists() and dest.name == 'art'
    root = 'Builds/Playtest/Flight/'
    receipt = {'Flight': FLIGHT, 'Unity': UNITY, 'art': {}}
    with archive('Flight', FLIGHT) as f, archive('Unity', UNITY) as u:
        for name in f.namelist():
            if not name.startswith(root):
                continue
            rel = name[len(root):]
            if not re.fullmatch(r'(hull/(lod/)?\w+\.(glb|json)|surface/\w+\.(png|hdr))', rel):
                continue
            data = f.read(name)
            if rel.startswith('surface/'):
                asset = 'Unity/Assets/Resources/Surface/' + Path(rel).name
                assert data == u.read(asset) == (ROOT / asset).read_bytes()
            receipt['art'][rel] = sha(data)
            (dest / rel).parent.mkdir(exist_ok=True, parents=True)
            (dest / rel).write_bytes(data)
        assert receipt['art']['surface/Earth.png'] == EARTH
        assert receipt['art']['surface/Night.png'] == NIGHT
        receipt['retailJS'] = sha(f.read(root + 'flight.js'))
    tape = (ROOT / 'Evidence/Reembark/stock/views.tsv.gz').read_bytes()
    receipt['tape'] = sha(tape)
    records = gzip.decompress(tape).decode().splitlines()
    row = next(s for s in records if s.startswith('1\t') and '\tfree\tlaunch\t' in s)
    launch = json.loads(row.split('\t')[4])
    assert launch['world']['frame'] == 0 and launch['ui']['room'] == 1
    (dest / 'launch.json').write_text(json.dumps(launch), encoding='utf8')
    (dest / 'receipt.json').write_text(json.dumps(receipt), encoding='utf8')


if __name__ == '__main__':
    prepare(Path(sys.argv[1]).resolve())
