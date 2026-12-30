"""Optional local evidence sheet: original-size HUD crops, one source frame per row."""
import json
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def font(size, bold=False):
    path = Path('C:/Windows/Fonts') / ('segoeuib.ttf' if bold else 'segoeui.ttf')
    return ImageFont.truetype(str(path), size) if path.exists() else ImageFont.load_default(size=size)


def sheet(source):
    root = Path(__file__).resolve().parents[2] / 'Evidence' / 'SalvageLedger'
    run = (root / source).resolve()
    if run.parent != root or not run.name.startswith('run-'):
        raise ValueError('Use a run-XXXXXX directory name under Evidence/SalvageLedger')
    trace = json.loads((run / 'trace.json').read_text(encoding='utf8'))
    if not trace.get('behaviorPassed'):
        raise ValueError('Only build a sheet from a completed player run')
    rows = [('02-new-helm', 'New hull'), ('04-before-crash', 'Before the crash'),
            ('08-primary', 'From primary'), ('13-unsaved-purchase', 'Write blocked'),
            ('14-after-toast', 'Still blocked'), ('17-last-successful', 'After restart'),
            ('20-retried-continue', 'After successful retry'), ('23-backup-trade', 'From backup'),
            ('24-recovered-and-paid', 'Delivered after recovery')]
    canvas = Image.new('RGB', (1420, 126 + 154 * len(rows)), '#071523')
    draw = ImageDraw.Draw(canvas)
    def label(x, y, text, size=17, color='#cef7ff', bold=False):
        draw.text((x, y), text, font=font(size, bold), fill=color)
    label(20, 11, 'Solar Cutthroats  /  05 Silk Knife  /  Solo', 25, '#f2ce90', True)
    label(20, 49, 'Stage-L   ·   Actual HUD crops at native size. Each row comes from one screenshot.   ·   ' + source, 16)
    for x, title in [(20, 'Frame'), (236, 'Hull, credits and suit'), (538, 'Player advice and save messages'), (1058, 'Trade')]:
        label(x, 87, title, 16, '#f2ce90', True)
    for index, (name, title) in enumerate(rows):
        file = name + '.jpg'
        if file not in trace['screens']:
            raise ValueError('Wrong run or missing frame: ' + file)
        y = 118 + index * 154
        draw.line((20, y-5, 1400, y-5), fill='#28415b')
        label(20, y+32, name[:2], 15, '#f2ce90', True)
        label(20, y+60, title, 16, '#f8f7ef', True)
        with Image.open(run / file) as image:
            if image.size != (1280, 800):
                raise ValueError('Expected the standard 1280 by 800 viewport')
            canvas.paste(image.crop((20, 20, 313, 104)), (236, y+6))
            canvas.paste(image.crop((20, 686, 272, 722)), (236, y+96))
            canvas.paste(image.crop((390, 15, 890, 155)), (538, y))
            canvas.paste(image.crop((788, 198, 1126, 313)), (1058, y+10))
    target = run / 'hud-comparison.png'
    canvas.save(target)
    print(target)


if __name__ == '__main__':
    sheet(sys.argv[1])
