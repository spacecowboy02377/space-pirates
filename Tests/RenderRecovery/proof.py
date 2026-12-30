"""Recheck all four archived A/B recordings and make a contact sheet (offline)."""
import hashlib
import json
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageStat

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence' / 'RenderRecovery'
RUNS = ('stock', 'listener', 'stock-optics', 'listener-optics')


def read(run):
    path = OUT / run / 'result.json'
    r = json.loads(path.read_text(encoding='utf-8'))
    stock = run.startswith('stock')
    check = subprocess.run(['node', HERE / 'check.mjs', path], capture_output=True, encoding='utf-8')
    failures = json.loads(check.stdout)['failures']
    expected = [f'cycle {c} frame {f} {s} environment probe' for c in (1, 2)
                for f in (1, 2) for s in ('sail', 'hull', 'stone', 'crystal')] if stock else []
    assert check.returncode == int(stock) and failures == r['failures'] == expected, (run, failures)
    assert r.get('optics', False) == run.endswith('optics')
    if not stock:
        assert r['patch'] == hashlib.sha256((HERE / 'probe-refresh.diff').read_bytes()).hexdigest()
    for cycle in r['cycles']:
        for f in cycle['after']['frames']:
            for key in ('sail', 'hull', 'stone', 'crystal'):
                env = f[key]['envMap']
                if stock:
                    assert env['w'] == env['h'] == 1 and env['nonzero'] == 0
                else:
                    assert (env['w'], env['h']) == (1536, 2048)
        assert cycle['after']['hud']['target'] == r['before']['hud']['target'] == 'Iron · 2'
    for label in ('before', 'restored-1', 'restored-2', 'lost-1', 'lost-2', 'helm',
                  'before-gl', 'restored-1-gl', 'restored-2-gl'):
        with Image.open(path.parent / (label + '.png')) as image:
            assert image.size == (960, 540)
            # Central ship area is clear of HUD elements and the ore marker.
            spread = ImageStat.Stat(image.crop((370, 145, 620, 372)).convert('L')).stddev[0]
            assert spread < 1 if label.startswith('lost') else spread > 10, (run, label, spread)
    return r


def env_label(frame):
    e = frame['sail']['envMap']
    return f"{e['w']} x {e['h']}   /   SHA-256 {e['sha256'][:12]}..."


def main():
    data = {run: read(run) for run in RUNS}
    assert len({r['dll'] for r in data.values()}) == len({r['bundle'] for r in data.values()}) == 1
    assert len({r['before']['frames'][0]['sail']['envMap']['sha256'] for r in data.values()}) == 1
    assert len({r['served'] for r in data.values()}) == 2
    a, b = data['stock'], data['listener']
    cyan, white, gold = '#79e4d0', '#eaf1f5', '#ffd184'
    sheet = Image.new('RGB', (1500, 1084), '#091321')
    pen = ImageDraw.Draw(sheet)

    def line(x, y, text, size, color):
        pen.text((x, y), text, font=ImageFont.load_default(size=size), fill=color)

    line(21, 10, 'FLIGHT  /  WebGL context recovery', 31, white)
    line(21, 52, 'Stage-J     ·     Keelwing, Free sail     ·     High     ·     Chrome / SwiftShader     ·     Live HUD and real .NET host', 18, cyan)
    cards = [
        ('stock/before', 'Before loss', env_label(a['before']['frames'][-1]), white),
        ('stock/lost-1', 'While lost', '3D blank; HUD, radar and ore marker remain', gold),
        ('stock/restored-2', 'Stage-J  /  second restore', env_label(a['cycles'][1]['after']['frames'][-1]), gold),
        ('listener/restored-2', 'Listener trial  /  second restore', env_label(b['cycles'][1]['after']['frames'][-1]), cyan),
    ]
    for i, (path, label, desc, color) in enumerate(cards):
        x, y = 20 + i % 2 * 740, 87 + i // 2 * 469
        line(x, y, label, 21, color)
        line(x, y + 26, desc, 17, white)
        with Image.open(OUT / (path + '.png')) as source:
            sheet.paste(source.resize((720, 405), Image.Resampling.LANCZOS), (x, y + 53))
    line(20, 1035, 'Dimensions and hashes refer to the sampled environment texture and its centre patch, not the moving screenshots.', 18, white)
    sheet.save(OUT / 'proof.png')
    for run, r in data.items():
        samples = [r['before']] + [c['after'] for c in r['cycles']]
        print(run, 'world:', [s['wire']['frame'] for s in samples], 'env:',
              [s['frames'][1]['sail']['envMap']['w'] for s in samples], 'motion:',
              [f['taa']['velocity'].get('motion') for s in samples for f in s['frames']])
    print('Verified stock failure signature and candidate pass:', OUT / 'proof.png')


if __name__ == '__main__':
    main()
