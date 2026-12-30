"""Bake First-voyage.html from private, downsampled evidence; never read a live test run.

Initially: --freeze DIR takes flat copies of the reviewed PNGs (pinned in plates.py).
Normally:  python -B Tools/FirstChart/build.py  or add --check for a read-only comparison.
"""
import argparse
from base64 import b64encode
from hashlib import sha256
from html import escape
from io import BytesIO
import json
from pathlib import Path
import re

from plates import PLATES
from stops import STOPS

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Docs/First-voyage.html'
PACK = ROOT / 'Evidence/FirstChart/Frames'
STAMP = '<!-- Solar Cutthroats: built by Tools/FirstChart from reviewed Flight Test captures. -->'


def freeze(directory):
    from PIL import Image
    files = {}
    index = {}
    for name, plate in PLATES.items():
        original = (directory / Path(plate.source).name).read_bytes()
        if sha256(original).hexdigest() != plate.sha256:
            raise ValueError(f'{name}: changed capture, review the HUD and coordinates before replacing')
        with Image.open(BytesIO(original)) as source:
            image = source.convert('RGB')
        record = {'source': plate.source, 'sha256': plate.sha256, 'size': image.size, 'assets': {}}
        index[name] = record
        for role, box in [('view', None), ('A', plate.a.box), ('B', plate.b.box)]:
            if box:
                x, y, right, bottom = box
                if not (0 <= x < right <= image.width and 0 <= y < bottom <= image.height):
                    raise ValueError(f'{name}: crop outside frame')
                view = image.crop(box)
            else:
                view = image.copy()
                width = 1104 if image.width > 1104 else 880
                view.thumbnail((width, image.height), Image.Resampling.LANCZOS)
            stream = BytesIO()
            # Keep fine type crisp in the small readings. Only the overview needs lossy compression.
            view.save(stream, format='WEBP', method=5, lossless=bool(box), quality=87)
            filename = f'{name}-{role}.webp'
            data = files[filename] = stream.getvalue()
            record['assets'][role] = {'file': filename, 'box': box, 'size': view.size, 'sha256': sha256(data).hexdigest()}
    PACK.mkdir(parents=True, exist_ok=False)
    for filename, data in files.items():
        (PACK / filename).write_bytes(data)
    (PACK / 'index.json').write_text(json.dumps(index, indent=2)+'\n', encoding='utf-8', newline='\n')
    print(f'Pinned {len(index)} Flight Test frames and {len(files)-len(index)} HUD details')


def uri(data, mime):
    return 'data:'+mime+';base64,'+b64encode(data).decode('ascii')


def typefaces():
    css, notices = [], []
    for family, slug, weight in [('Cinzel', 'cinzel', 600), ('Barlow', 'barlow-condensed', 600), ('Plex', 'ibm-plex-mono', 400)]:
        folder = ROOT / 'Playtest/node_modules/@fontsource' / slug
        font = folder / f'files/{slug}-latin-{weight}-normal.woff2'
        url = uri(font.read_bytes(), 'font/woff2')
        css.append(f'@font-face{{font-family:{family};font-weight:{weight};src:url({url}) format("woff2");font-display:swap}}')
        licence = escape((folder / 'LICENSE').read_text(encoding='utf-8'))
        notices.append(f'<h3>{slug}</h3><pre>{licence}</pre>')
    return '\n'.join(css), '\n'.join(notices)


def rich(text):
    printed = re.sub(r'\[([A-Za-z0-9]+)\]', r'<kbd>\1</kbd>', escape(text))
    return re.sub(r'\*([^*]+)\*', r'<strong>\1</strong>', printed)


def embed(asset, alt):
    raw = (PACK / asset['file']).read_bytes()
    if sha256(raw).hexdigest() != asset['sha256']:
        raise ValueError('Changed asset: '+asset['file'])
    width, height = asset['size']
    url = uri(raw, 'image/webp')
    return f'<img width="{width}" height="{height}" alt="{escape(alt)}" src="{url}">'


def figure(stop, record):
    plate = PLATES[stop.slug]
    if record['sha256'] != plate.sha256 or record['source'] != plate.source:
        raise ValueError('Unreviewed frame: '+stop.slug)
    width, height = record['size']
    assets = record['assets']
    spots, captions = [], []
    for letter, reading in [('A',plate.a), ('B',plate.b)]:
        asset = assets[letter]
        if tuple(asset['box']) != reading.box:
            raise ValueError('Rebuild the crop for '+stop.slug)
        left, top, right, bottom = reading.box
        bounds = (f'left:{left/width:.5%};top:{top/height:.5%};'
                  f'width:{(right-left)/width:.5%};height:{(bottom-top)/height:.5%};'
                  f'--offset:{100*top/width:.5f}cqw')
        caption = f'{stop.slug}-{letter}'
        label = escape(reading.label)
        spots.append(f'<div class="spot {reading.side}" style="{bounds}" data-letter="{letter}">'
                     f'<button class="pin" aria-label="Inspect {letter}: {label}" aria-controls="{caption}">'
                     f'<span>{letter}</span></button></div>')
        crop = embed(asset, f'{label}: detail from the marked area')
        captions.append(f'<div class="reading" id="{caption}" data-letter="{letter}">'
                        f'<div class="crop">{crop}</div><div><b>{letter} / {label}</b>'
                        f'<p>{escape(reading.note)}</p></div></div>')
    return f'''<figure>
  <div class="scene">{embed(assets['view'],stop.scene)}{''.join(spots)}</div>
  <figcaption aria-live="polite" aria-atomic="true">{''.join(captions)}</figcaption>
</figure>'''


def article(i, stop, record):
    name = stop.slug
    step = f'{i+1:02} / {len(STOPS):02}'
    chapter = 'Free sail' if i < 5 else 'Raid'
    prev = f'<a class="prev" href="#{STOPS[i-1].slug}">← Back</a>' if i else '<a class="prev" href="#disable">Jump to raid</a>'
    after = STOPS[i+1] if i+1 < len(STOPS) else None
    next_slug, next_text = (after.slug, 'Next · '+after.label) if after else (STOPS[0].slug, 'Start again')
    return f'''<article id="{name}" aria-labelledby="{name}-title" data-detail="A">
  <header class="heading">
    <div class="meta">{chapter} <span>/</span> Step {step}</div>
    <h2 id="{name}-title" tabindex="-1">{escape(stop.title)}</h2>
  </header>
  {figure(stop,record)}
  <div class="orders">
    <ol><li><span>A</span><p>{rich(stop.first)}</p></li>
        <li><span>B</span><p>{rich(stop.second)}</p></li></ol>
    <p class="check"><b>Check</b> {rich(stop.check)}</p>
    <details><summary>{escape(stop.question)}</summary><p>{rich(stop.answer)}</p></details>
  </div>
  <div class="turn">{prev}<a class="next" href="#{next_slug}">{next_text} <span>→</span></a></div>
</article>'''


def track(title, start):
    stops = ''.join(f'<a href="#{s.slug}"><span>{n+1:02}</span>{escape(s.label)}</a>'
                    for n,s in enumerate(STOPS[start:start+5], start=start))
    return f'<div class="leg"><div class="meta">{title}</div><div class="track">{stops}</div></div>'


def bake():
    if [s.slug for s in STOPS] != list(PLATES):
        raise ValueError('Route and plates disagree')
    manifest = json.loads((PACK/'index.json').read_text(encoding='utf-8'))
    fonts, notices = typefaces()
    seal = uri((ROOT/'Art/Insignia/framed.svg').read_bytes(),'image/svg+xml')
    values = {'stamp':STAMP, 'fonts':fonts, 'notices':notices, 'seal':seal,
              'route':track('Free sail · First haul',0)+track('Raid · First prize',5),
              'articles':'\n'.join(article(i,s,manifest[s.slug]) for i,s in enumerate(STOPS))}
    html = (HERE/'voyage.html.in').read_text(encoding='utf-8')
    for key, val in values.items():
        html = html.replace('{{'+key+'}}', val)
    if '{{' in html or STAMP not in html[:160]:
        raise ValueError('Check template tokens')
    payload = html.encode('utf-8')
    if len(payload) >= 2*1024*1024:
        raise ValueError(f'{len(payload)} bytes exceeds the guide budget')
    return payload


def main():
    args = argparse.ArgumentParser(description=__doc__)
    mode = args.add_mutually_exclusive_group()
    mode.add_argument('--freeze', type=Path, metavar='DIR')
    mode.add_argument('--check', action='store_true')
    opts = args.parse_args()
    if opts.freeze:
        freeze(opts.freeze)
    payload = bake()
    if opts.check:
        if not OUT.exists() or OUT.read_bytes() != payload:
            raise SystemExit('Rebuild Docs/First-voyage.html')
    else:
        if OUT.exists() and STAMP.encode() not in OUT.read_bytes()[:160]:
            raise FileExistsError('Not a FirstChart output: '+str(OUT))
        OUT.write_bytes(payload)
    print(f'{OUT.name}: {len(payload):,} bytes; {len(STOPS)} stops; {len(PLATES)} verified views with two close-ups each')


if __name__ == '__main__':
    main()
