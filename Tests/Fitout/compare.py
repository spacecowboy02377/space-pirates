"""Summarise paired, like-for-like 1080p Flight captures. No live game or player data."""
from pathlib import Path
from collections import Counter
import json
from PIL import Image, ImageDraw, ImageFont

BASE = Path(__file__).resolve().parents[2] / 'Evidence' / 'Fitout'


def exported():
    for layer in ('cabin', 'deck', 'robot'):
        old, new = [json.loads((BASE / folder / (layer + '.json')).read_text(encoding='utf-8'))
                    for folder in ('Before', 'Export')]
        assert all(p.keys() == old[0].keys() and min(p['w'], p['h'], p['d']) > 0 for p in new), layer
        axes = ('x', 'y', 'z', 'w', 'h', 'd', 'yaw', 'bank', 'pipe')
        assert len({tuple(p[k] for k in axes) for p in new}) == len(new), 'duplicate geometry'
        if layer == 'robot':
            assert Counter(tuple(p.items()) for p in old) == Counter(tuple(p.items()) for p in new)
        for tag in ('station pad', 'grille', 'airlock', 'lookout pedestal', 'socket'):
            a, b = [sorted((p['x'], p['z']) for p in data if p['tag'] == tag) for data in (old, new)]
            assert a == b, tag


def paired():
    reports = [json.loads((BASE / folder / 'measurements.json').read_text(encoding='utf-8'))
               for folder in ('Before', '.')]
    old, new = reports
    assert old['views'].keys() == new['views'].keys()
    assert {shot['hull'] for shot in new['views'].values()} == {2, 5, 10, 24}
    for name, case in new['views'].items():
        prior = old['views'][name]
        assert all(case[k] == prior[k] for k in ('hull', 'room', 'level', 'x', 'z', 'people', 'scars', 'prompt')), name
        assert case['gl'] == 0 and prior['gl'] == 0
        with Image.open(BASE / (name + '.png')) as a, Image.open(BASE / 'Before' / (name + '.png')) as b:
            assert a.size == b.size == (1920, 1080)
        print(f"{name}: full scene {prior['calls']} -> {case['calls']} calls; "
              f"{prior['triangles']} -> {case['triangles']} submitted triangles")
    for layer in ('cabin', 'deck'):
        a, b = (r['fitout'][layer] for r in reports)
        assert b['meshes'] < a['meshes'] and b['runs'] == b['meshes']
        print(f"{layer}: {a['meshes']} -> {b['meshes']} materials ({(b['meshes']/a['meshes']-1):+.1%}); "
              f"{a['triangles']} -> {b['triangles']} triangles ({(b['triangles']/a['triangles']-1):+.1%})")
    return reports


def sheet(reports, name, pairs):
    # Crop the same port/starboard span on both sides. Preserve the uncropped captures beside this sheet.
    image = Image.new('RGB', (1624, 44 + len(pairs)*612), '#081521')
    draw = ImageDraw.Draw(image)
    font = ImageFont.load_default(size=21)
    for col, folder in enumerate(('Before', '.')):
        x = 8+col*812
        draw.text((x+7, 12), 'ORIGINAL' if not col else 'REFIT', fill='#efbf7d', font=font)
        for row, (view, layer) in enumerate(pairs):
            y = 43 + row*612
            stat = reports[col]['fitout'][layer]
            with Image.open(BASE / folder / (view+'.png')) as frame:
                thumb = frame.crop((192,0,1728,1080)).resize((796,560), Image.Resampling.LANCZOS)
                image.paste(thumb, (x,y))
            draw.text((x+7, y+571), f"{view}   /   {stat['meshes']} groups   /   {stat['triangles']:,} triangles",
                      fill='#bee7eb', font=font)
    image.save(BASE / (name + '.jpg'), quality=94, subsampling=0)


if __name__ == '__main__':
    exported()
    data = paired()
    sheet(data,'Compare',[('Below','cabin'),('Deck','deck')])
    sheet(data,'Stations',[('Gundeck','cabin'),('Forward','cabin'),('Aft','deck'),('Bow','deck')])
    sheet(data,'Repairs',[('Pressure','cabin'),('Repair','deck')])
