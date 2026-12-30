"""Retain only the inspected crops. Concurrent QA can replace DamageControl files in place."""
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'Evidence/DamageControl'
OUT = ROOT / 'Evidence/RescueCard/Frames-094140'
# A different layout can move gauges without changing the file name or viewport size.
FRAMES = [
    ('damage-01-breach', 'aebd6161d4d0fb', (268, 239, 588, 399), (378, 44, 582, 70)),
    ('damage-02-hands-free', '1d866dba2e0c33', (225, 129, 745, 389), (370, 426, 591, 459)),
    ('damage-03-outer-skin', 'f18c49ad605f02', (605, 187, 843, 306), (12, 187, 162, 208)),
    ('damage-03b-exterior-placement', 'd330a278cd0a6c', (316, 264, 636, 424), (370, 426, 591, 459)),
    ('damage-04-restored', '14d6f6e3fba830', (265, 269, 585, 429), (609, 404, 835, 437)),
    ('oxygen-01-exhausted', '7c7ef26b11fd8b', (185, 224, 775, 454), (13, 507, 203, 540)),
]


def freeze():
    record = json.loads((SOURCE / 'damage.json').read_text(encoding='utf-8'))
    assert record['passed'] and not record['errors'] and record['started'].startswith('2026-12-29T09:41:40')
    assert record['screenshots'] == [name + '.png' for name, *_ in FRAMES[:-1]]
    keys = ('label', 'ship', 'berth', 'hull', 'air', 'kPa', 'tank', 'repair')
    manifest = {'started': record['started'], 'checkpoints': [
        {k: c[k] for k in keys} for c in record['checkpoints'] if c['ship'] == 'Secondhand Ghost'
    ], 'frames': []}
    crops = {}
    for n, (stem, prefix, scene, status) in enumerate(FRAMES, 1):
        raw = (SOURCE / f'{stem}.png').read_bytes()
        digest = sha256(raw).hexdigest()
        assert digest.startswith(prefix), f'Inspect new HUD before cropping {stem}'
        frame = Image.open(BytesIO(raw)).convert('RGB')
        boxes = {'view': scene, 'status': status}
        if n <= 5:
            boxes['gauge'] = (13, 82, 233, 153)
        for role, box in boxes.items():
            crops[f'{n}-{role}.png'] = frame.crop(box)
        manifest['frames'].append({'source': f'DamageControl/{stem}.png', 'sha256': digest, 'boxes': boxes})
    OUT.mkdir(exist_ok=False)
    for name, crop in crops.items():
        crop.save(OUT / name, optimize=True)
    (OUT / 'index.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'{len(crops)} inspected crops from {len(FRAMES)} sources')


def freeze_readouts():
    # Advice is cropped separately so it can be read next to the suit gauge on side A.
    boxes = [(387, 73, 574, 100), (373, 73, 589, 100)]
    for number, (record, box) in enumerate(zip(FRAMES, boxes), 1):
        stem, prefix, *_ = record
        raw = (SOURCE / f'{stem}.png').read_bytes()
        assert sha256(raw).hexdigest().startswith(prefix)
        with (OUT / f'{number}-advice.png').open('xb') as dest:
            Image.open(BytesIO(raw)).crop(box).save(dest, format='PNG', optimize=True)


if __name__ == '__main__':
    freeze()
    freeze_readouts()
