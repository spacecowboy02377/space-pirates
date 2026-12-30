"""Build Drydock from local exports, or rebuild the downloaded archive without Node."""
import argparse
import base64
import hashlib
import html
import io
import json
from pathlib import Path
import re
import struct
import subprocess
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ART = ROOT / 'Art'
OUT = ART / 'Drydock'
VENDOR = 'Tools/Drydock/vendor/'
ZONES = ('Bow', 'Hull', 'Stern', 'Keel', 'Drive', 'ForeSail', 'AftSail')
VIEWS = ('Quarter', 'Profile', 'Bow', 'Stern', 'Overhead')


def read_json(path):
    return json.loads(path.read_bytes())


def libraries(packed):
    if packed:
        return {name: (ROOT / VENDOR / name).read_bytes() for name in ('three.iife.js', 'credits.txt')}
    deps = ROOT / 'Playtest/node_modules'
    credits = []
    for name, license_file in [('three', 'LICENSE'), ('esbuild', 'LICENSE.md')]:
        version = read_json(deps / name / 'package.json')['version']
        license_text = (deps / name / license_file).read_text(encoding='utf-8').strip()
        credits.append(f'{name} {version}\n{license_text}')
    script = subprocess.check_output(['node', 'Tools/Drydock/vendor.mjs'], cwd=ROOT)
    return {'three.iife.js': script, 'credits.txt': '\n\n'.join(credits).encode()}


def validate_model(raw, expected):
    if hashlib.sha256(raw).hexdigest() != expected['glb_sha256']:
        raise ValueError('GLB no longer matches Art/ShipLOD/metrics.json')
    magic, version, total, size, tag = struct.unpack_from('<4sIII4s', raw)
    if (magic, version, total, tag) != (b'glTF', 2, len(raw), b'JSON'):
        raise ValueError('Invalid GLB container')
    doc = json.loads(raw[20:20+size])
    if any('uri' in item for item in doc['buffers'] + doc['images']):
        raise ValueError('All geometry and textures must be embedded')
    groups = [doc['nodes'][i] for i in doc['scenes'][doc.get('scene', 0)]['nodes']]
    if tuple(g['name'] for g in groups) != ZONES or not all(g['children'] for g in groups):
        raise ValueError('Invalid damage roots')
    return len(doc['images'])


def sources(vendor):
    metadata = ['Art/Locked/approved.json', 'Art/Shipyard/catalog.json', 'Art/ShipLOD/metrics.json']
    files = {name: (ROOT / name).read_bytes() for name in metadata}
    locked, catalog, metrics = [json.loads(files[name]) for name in metadata]
    ships = []
    for item in catalog:
        key = f"{item['design']:02}"
        ref = locked[key]
        expected_lock = 'Ghost-v3' if key == '24' else 'Broadside-v2'
        if item['name'] != ref['name'] or ref['source'] != expected_lock:
            raise ValueError(f'Unapproved design {key}')
        ship = dict(id=key, name=ref['name'], role=item['role'], lock=ref['source'], art={}, maps={})
        studies = ('Broadside', 'Bow', 'Stern', 'Overhead') if key == '24' else ('profile', 'front', 'stern', 'top')
        for view, filename in zip(VIEWS, ('Concept', *studies)):
            study = next(p for p in ref['files'] if p.endswith('/'+filename+'.jpg'))
            path = 'Art/Locked/' + study
            raw = (ROOT / path).read_bytes()
            if hashlib.sha256(raw).hexdigest() != ref['files'][study]:
                raise ValueError(f'Changed locked reference: {study}')
            files[path] = raw
            ship['art'][view] = path
        for tier, directory in [('near', 'Shipyard'), ('far', 'ShipLOD')]:
            path = f'Art/{directory}/Web/{key}.glb'
            files[path] = (ROOT / path).read_bytes()
            ship['maps'][tier] = validate_model(files[path], metrics['hulls'][key][tier])
            ship[tier] = path
        ship['blend'] = f'Art/Shipyard/Source/{key}.blend'
        files[ship['blend']] = (ROOT / ship['blend']).read_bytes()
        ships.append(ship)
    if [s['id'] for s in ships] != ['02', '05', '10', '24']:
        raise ValueError('Expected exactly the four shipyard designs')
    code = ('build.py', 'inspector.js', 'layout.html', 'style.css', 'vendor.mjs', 'README.md')
    for name in code:
        files['Tools/Drydock/'+name] = (HERE / name).read_bytes()
    for name in ('Tests/Drydock/check.py', 'Tests/Drydock/proof.mjs'):
        files[name] = (ROOT / name).read_bytes()
    files.update({VENDOR + key: data for key, data in vendor.items()})
    return files, ships


def pack(files):
    # The page and the download share one copy of the assets. The index lets a browser
    # decode just one GLB from the base64 ZIP without fetching a URL or a ZIP library.
    buf = io.BytesIO()
    index = {}
    with zipfile.ZipFile(buf, 'w') as archive:
        for name, data in sorted(files.items()):
            method = zipfile.ZIP_DEFLATED if name.endswith('.glb') else zipfile.ZIP_STORED
            info = zipfile.ZipInfo(name)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data, compress_type=method, compresslevel=4)
            if name.endswith(('.blend', '.glb', '.jpg')):
                index[name] = dict(start=buf.tell()-info.compress_size, length=info.compress_size,
                                   size=info.file_size, deflated=method == zipfile.ZIP_DEFLATED)
    return buf.getvalue(), index


def build(packed):
    vendor = libraries(packed)
    files, ships = sources(vendor)
    archive, index = pack(files)
    manifest = dict(ships=ships, zones=ZONES, views=VIEWS, files=index, archiveBytes=len(archive))
    parts = {
        'MANIFEST': json.dumps(manifest, ensure_ascii=True).replace('<', '\\u003c'),
        'ARCHIVE': base64.b64encode(archive).decode('ascii'),
        'STYLE': (HERE/'style.css').read_text(encoding='utf-8'),
        'CREDITS': html.escape(vendor['credits.txt'].decode()),
        'LIBRARY': vendor['three.iife.js'].decode(),
        'INSPECTOR': (HERE/'inspector.js').read_text(encoding='utf-8'),
    }
    template = (HERE/'layout.html').read_text(encoding='utf-8')
    page = re.sub(r'%%([A-Z]+)%%', lambda m: parts[m[1]], template)
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT/'Drydock-source.zip').write_bytes(archive)
    (OUT/'Drydock.html').write_bytes(page.encode())
    print('Built:', OUT / 'Drydock.html', f'({len(page.encode()):,} bytes)')
    print('Source:', OUT / 'Drydock-source.zip', f'({len(archive):,} bytes)')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--packed', action='store_true', help='Use the Three.js bundle already supplied in the source ZIP')
    build(parser.parse_args().packed)
