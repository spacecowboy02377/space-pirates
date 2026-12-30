"""Project the web renderer's fleet.json mounts into Unity, without runtime file I/O."""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'Art/Anchors/fleet.json'
TARGET = ROOT / 'Unity/Assets/Scripts/Client/IonWake.cs'
START = '        // BEGIN generated: python -B Tools/Wakes/bake.py\n'
END = '        // END generated\n'


def vector(xyz):
    return 'new Vector3(' + ', '.join(f'{value}f' for value in xyz) + ')'


def mount(a, trim):
    origin = a['exit' if trim else 'center']
    fields = ['Area.' + a['group'], vector(origin), vector(a['direction'])]
    if trim:
        fields += [f"{a['size'][0]}f * .29f", str(a['yaw']), str(a['pitch'])]
    elif a['kind'] == 'bell':
        fields.append(f"{a['coreRadius']}f")
    else:
        # The slit centres in the export are absolute, not offsets from the bank.
        if len(a['slats']) != 3 or a['direction'] != [0, 0, -1]:
            raise ValueError('Unexpected transom layout')
        slits = []
        for slit in a['slats']:
            x, y, z = slit['center']
            if x != origin[0] or z != origin[2]:
                raise ValueError('Expected flush, aligned apertures')
            w, h = slit['size']
            slits.append(f'new Slit({round(y-origin[1], 6)}f, {w}f, {h}f)')
        fields.append('slats: new[] { ' + ', '.join(slits) + ' }')
    return 'new Mount(' + ', '.join(fields) + '),'


def generate(fleet):
    lines = ['        internal static Mount[] Layout(int design) => design switch {']
    for key, hull in fleet.items():
        if len(hull['drives']) != 2 or len(hull['trim']) != 4:
            raise ValueError(f'Unexpected outlet count on {key}')
        lines.append(f"            {int(key)} => new[] {{ // {hull['name']}")
        for group in ('drives', 'trim'):
            for a in hull[group]:
                lines.append('                ' + mount(a, group == 'trim'))
        lines.append('            },')
    lines += ['            _ => throw new ArgumentOutOfRangeException(nameof(design))', '        };']
    return '\n'.join(lines) + '\n'


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    old = TARGET.read_text(encoding='utf8')
    before, block = old.split(START)
    _, after = block.split(END)
    text = before + START + generate(json.loads(SOURCE.read_bytes())) + END + after
    if args.check:
        if text != old:
            raise SystemExit('Stale Unity outlets. Run python -B Tools/Wakes/bake.py')
    elif text != old:
        TARGET.write_text(text, encoding='utf8', newline='\n')
    print('Verified' if args.check else 'Baked', TARGET.relative_to(ROOT), 'from', SOURCE.relative_to(ROOT))
