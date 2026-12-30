"""Validate the file:// payload and reproduce it from its downloadable ZIP offline."""
import base64
import hashlib
import io
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
PAGE = ROOT / 'Art/Drydock/Drydock.html'
PROOF = ROOT / 'Evidence/Drydock'


def sha(data):
    return hashlib.sha256(data).hexdigest()


def script(html, label):
    match = re.search(rb'<script type="[^"\n]+" id="' + label.encode() + rb'">([^<]+)</script>', html)
    assert match, f'Missing inline {label}'
    return match[1]


def check():
    assert PAGE.is_file(), 'Missing standalone Drydock.html'
    html = PAGE.read_bytes()
    manifest = json.loads(script(html, 'manifest'))
    archive = base64.b64decode(script(html, 'archive'), validate=True)
    zip_path = PAGE.with_name('Drydock-source.zip')
    assert archive == zip_path.read_bytes(), 'Download must be identical to the adjacent source ZIP'
    approved = json.loads((ROOT / 'Art/Locked/approved.json').read_bytes())
    assert {s['id'] for s in manifest['ships']} == {'02', '05', '10', '24'}
    report = {'page':sha(html), 'archive':sha(archive), 'ships':{}}
    PROOF.mkdir(parents=True, exist_ok=True)
    with ZipFile(io.BytesIO(archive)) as z, tempfile.TemporaryDirectory(dir=PROOF) as tmp:
        assert z.testzip() is None
        assert len(z.namelist()) == len(set(z.namelist()))
        assert all(not Path(n).is_absolute() and '..' not in Path(n).parts for n in z.namelist())
        for name in z.namelist():
            if not name.startswith('Tools/Drydock/vendor/'):
                assert z.read(name) == (ROOT/name).read_bytes(), name
        for s in manifest['ships']:
            key = s['id']
            sources = [f'Art/{directory}/Web/{key}.glb' for directory in ('Shipyard', 'ShipLOD')]
            sources.append(f'Art/Shipyard/Source/{key}.blend')
            assert [s[k] for k in ('near', 'far', 'blend')] == sources
            assert set(s['art']) == {'Quarter', 'Profile', 'Bow', 'Stern', 'Overhead'}
            assert len(set(s['art'].values())) == 5
            for name in s['art'].values():
                assert sha(z.read(name)) == approved[key]['files'][name.removeprefix('Art/Locked/')]
            report['ships'][key] = {n:sha(z.read(n)) for n in sources + list(s['art'].values())}
        z.extractall(tmp)
        subprocess.run([sys.executable, '-B', 'Tools/Drydock/build.py', '--packed'], cwd=tmp, check=True)
        assert (Path(tmp)/PAGE.relative_to(ROOT)).read_bytes() == html, 'Rebuilt page differs'
        report['offlineRebuild'] = 'byte-identical'
    (PROOF/'archive.json').write_text(json.dumps(report, indent=2)+'\n',encoding='utf-8')
    print('PASS: offline rebuild is identical; all GLBs, editable sources and approved studies match.')


if __name__ == '__main__':
    check()
