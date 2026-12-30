"""Optional Windows/Pillow font-fit measurement over an existing NativeLayout trace.

This is independent of the rectangle gates. A wrap risk is not proof of Unity
pixel clipping: OS font substitution, hinting and Unity line metrics can differ.
"""
import gzip
import hashlib
import json
from pathlib import Path

from PIL import ImageFont, __version__

OUT = Path(__file__).resolve().parents[2] / 'Evidence/NativeLayout'
FACES = {'Consolas':'consola.ttf', 'Bahnschrift':'bahnschrift.ttf', 'Georgia':'georgia.ttf'}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run():
    trace = OUT / 'actual.draws.jsonl.gz'
    report = json.loads((OUT/'actual.json').read_text('utf-8'))
    before = digest(trace)
    fonts, hashes, measured, risks = {}, {}, {}, {}
    frames = labels = 0
    with gzip.open(trace, 'rt', encoding='utf-8') as stream:
        for record in map(json.loads, stream):
            frames += 1
            for op in record['ops']:
                if op['kind'] != 'text' or not op.get('text') or 'visible' in op:
                    continue  # no partially scrolled rows
                labels += 1
                # Recorded rects are logical; font metrics are in draw-space px.
                k = record['scale'] / op['drawScale']
                w, h = [round(x*k, 2) for x in op['rect'][2:]]
                name, size, text = op['font'], op['size'], op['text']
                key = name, size, op['owner'], text, w, h
                if key not in measured:
                    if (name, size) not in fonts:
                        font = ImageFont.truetype(FACES[name], size)
                        fonts[name, size] = font
                        hashes[name] = digest(Path(font.path))
                    font = fonts[name, size]
                    advance = font.getlength(text)
                    line = font.font.height
                    measured[key] = advance > w and 2*line > h
                    if measured[key]:
                        risks[key] = dict(id=record['id'], owner=op['owner'], text=text, font=name, size=size,
                                          advance=advance, width=w, lineHeight=line, height=h, occurrences=0, views=set())
                if measured[key]:
                    risks[key]['occurrences'] += 1
                    risks[key]['views'].add(record['view'])
    if frames != report['frames'] or digest(trace) != before:
        raise RuntimeError('Trace changed or incomplete: rerun after the layout recorder finishes.')
    verdict = dict(traceSHA256=before, pillow=__version__, fontSHA256=hashes, frames=frames, labels=labels,
                   unique=len(measured), wrapRisks=[dict(v,views=sorted(v['views'])) for v in risks.values()])
    (OUT/'typefit.json').write_text(json.dumps(verdict, indent=2, ensure_ascii=False)+'\n',encoding='utf-8')
    print(f'{labels} fully exposed text draws, {len(measured)} distinct samples, {len(risks)} wrap risks (not Player measurements)')
    for v in risks.values():
        print(f"{v['id']}: {v['text']!r} {v['advance']:g} > {v['width']:g} px, 2 lines {v['lineHeight']*2} > {v['height']:g} px")


if __name__=='__main__':
    run()
