"""Build an offline, byte-exact GLB library. Store every shared image once, not once per GLB."""
import argparse
import base64
import hashlib
import html
from io import BytesIO
import json
from pathlib import Path
import re
import struct
import subprocess
import zlib

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ART = ROOT / 'Art'
OUT = ART / 'FittedFleet'
TARGET = OUT / 'Fleet.html'
DEPS = ROOT / 'Playtest/node_modules'
KEYS = ('02', '05', '10', '24')
FONTS = {'Display':('cinzel',600), 'Text':('barlow-condensed',600), 'Mono':('ibm-plex-mono',400)}


def sha(b):
    return hashlib.sha256(b).hexdigest()


def b64(b):
    return base64.b64encode(b).decode('ascii')


def libraries():
    fonts, credits = [], []
    for name, file in [('three.js r174 / GLTFLoader, RGBELoader, OrbitControls', DEPS / 'three/LICENSE'),
                       ('fflate 0.8.2', ROOT / 'Tests/Notices/licenses/fflate-0.8.2.txt'),
                       ('Mapbox Earcut 2.2.4 port', ROOT / 'Tests/Notices/licenses/earcut-2.2.4.txt')]:
        credits.append(name + '\n' + file.read_text(encoding='utf-8'))
    for css, (name, weight) in FONTS.items():
        folder = DEPS / '@fontsource' / name
        raw = (folder / 'files' / f'{name}-latin-{weight}-normal.woff2').read_bytes()
        fonts.append('@font-face{font-family:Fleet' + css + ';src:url(data:font/woff2;base64,' + b64(raw)
                     + ') format("woff2");font-weight:' + str(weight) + ';font-display:swap}')
        credits.append(name + ' / latin ' + str(weight) + '\n' + (folder / 'LICENSE').read_text(encoding='utf-8'))
    if json.loads((DEPS/'three/package.json').read_bytes())['version'] != '0.174.0':
        raise ValueError('Review license and loader changes before bundling another Three version')
    lib = subprocess.check_output(['node', 'Tools/FittedFleet/vendor.mjs'], cwd=ROOT).decode('utf-8')
    return {'VENDOR':lib, 'FONTS':'\n'.join(fonts), 'CREDITS':html.escape('\n\n'.join(credits))}


class Store:
    def __init__(self):
        self.lookup = {}
        self.chunks = []
        self.original = 0

    def chunk(self, raw, compress=True):
        digest = sha(raw)
        self.original += len(raw)
        if digest not in self.lookup:
            blob = zlib.compress(raw, level=6, wbits=-15) if compress else raw
            self.lookup[digest] = len(self.chunks)
            self.chunks.append((b64(blob), len(raw) if compress else 0))
        return self.lookup[digest]

    def model(self, code, tier):
        raw = (OUT / tier / (code+'.glb')).read_bytes()
        size = struct.unpack_from('<I', raw, 12)[0]
        doc = json.loads(raw[20:20+size])
        meta = doc['asset']['extras']
        if meta['tier'] != tier or meta['design'] != code or len(doc['animations']) != 1:
            raise ValueError('Wrong fitted asset: ' + code)
        spans = []
        for image in doc['images']:
            view = doc['bufferViews'][image['bufferView']]
            offset = 28 + size + view.get('byteOffset',0)
            spans.append((offset, view['byteLength']))
        pos, chunks = 0, []
        for offset, length in sorted(spans):
            if offset < pos:
                raise ValueError('Overlapping texture data')
            if pos < offset:
                chunks.append(self.chunk(raw[pos:offset], offset-pos > 128))
            pos = offset+length
            chunks.append(self.chunk(raw[offset:pos], False))
        if pos < len(raw):
            chunks.append(self.chunk(raw[pos:]))
        return dict(bytes=len(raw), chunks=chunks, sha=sha(raw), images=len(spans))

    def html(self):
        return '\n'.join(f'<script id="p{i}" type="application/octet-stream">{s}</script>'
                         for i,(s,_) in enumerate(self.chunks))


def poster(code):
    # An explicit static fallback when WebGL 2 is unavailable. Never displayed in place of a live canvas.
    with Image.open(OUT / 'Renders' / (code+'_beauty.png')) as image:
        image.thumbnail((1280,880),Image.Resampling.LANCZOS)
        f = BytesIO()
        image.save(f, 'WEBP', quality=92, method=5)
    return b64(f.getvalue())


def assemble():
    store = Store()
    manifest = {'sky':store.chunk((OUT/'Light/Rig.hdr').read_bytes()), 'ships':{}}
    views = json.loads((HERE / 'views.json').read_bytes())
    catalog = json.loads((ART / 'Shipyard/catalog.json').read_bytes())
    buttons = []
    for code in KEYS:
        item = next(s for s in catalog if s['design'] == int(code))
        name = item['name']
        thumb = b64((ART / 'HullPortraits' / (code+'-oblique.png')).read_bytes())
        nl = html.escape(name)
        buttons.append(f'<button class="ship" data-ship="{code}" aria-label="{code} {nl}" '
                       f'aria-pressed="{str(code == KEYS[0]).lower()}"><span>{code}</span>'
                       f'<img alt="" src="data:image/png;base64,{thumb}"><strong>{nl}</strong></button>')
        manifest['ships'][code] = dict(name=name, role=item['role'], views=list(views[code].values()),
            Near=store.model(code,'Near'), Far=store.model(code,'Far'), poster=poster(code))
    manifest['sizes'] = [s for _,s in store.chunks]
    js = (HERE/'viewer.js').read_text(encoding='utf-8')
    parts = {**libraries(), 'MANIFEST':json.dumps(manifest,separators=(',',':')).replace('<','\\u003c'),
             'DATA':store.html(), 'SHIPS':'\n'.join(buttons), 'CSS':(HERE/'sheet.css').read_text(encoding='utf-8'), 'JS':js}
    for key in ['VENDOR','JS']:
        if '</script' in parts[key].lower():
            raise ValueError('Unexpected end script in ' + key)
    frame = (HERE/'frame.html').read_text(encoding='utf-8')
    if set(re.findall(r'%%([A-Z]+)%%', frame)) != set(parts):
        raise ValueError('Template parts missing')
    page = re.sub(r'%%([A-Z]+)%%', lambda m: parts[m[1]], frame).encode('utf-8')
    print('Assets:',store.original,'bytes;',len(store.chunks),'distinct blocks')
    return page


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--check', action='store_true')
    args = ap.parse_args()
    data = assemble()
    if args.check:
        if TARGET.read_bytes() != data:
            raise ValueError('HTML rebuild differs')
    else:
        TARGET.write_bytes(data)
    print(TARGET, len(data), 'bytes;', sha(data))
