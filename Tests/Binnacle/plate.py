"""Lay out ungraded, matched deck captures for review. No image resampling."""
import argparse
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


FONTS = Path('C:/Windows/Fonts')
GOLD, WHITE, ICE = '#fbd49b', '#f2ede2', '#94d8e2'


def plate(folder, design, output):
    names = {'02':'Keelwing', '05':'Silk Knife', '10':'Shearwater', '24':'Secondhand Ghost'}
    record = json.loads((folder/'data.json').read_bytes())
    row, = [x for x in record['captures'] if x['name'] == design+'-deck' and x['q'] == 1]
    assert record['lamps'] == record['glasses'] == 10 and row['brighter'] > 200000
    assert row['noise'] == 0 and row['darker'] == 0 and not record['errors']
    card = Image.new('RGB', (1488, 888), '#071321')
    draw = ImageDraw.Draw(card)

    def label(x, y, text, face, size, colour, anchor='lm'):
        font = ImageFont.truetype(str(FONTS/(face+'.ttf')), size)
        bounds = draw.textbbox((x, y), text, font=font, anchor=anchor)
        assert 0 <= bounds[0] and bounds[2] < card.width and 0 <= bounds[1] and bounds[3] < card.height
        draw.text((x, y), text, font=font, fill=colour, anchor=anchor)

    label(24, 32, 'SOLAR CUTTHROATS   /   FLIGHT', 'consolab', 20, ICE)
    label(24, 82, 'Night watch', 'georgia', 48, WHITE)
    label(1464, 80, design+'   /   '+names[design], 'georgia', 31, GOLD, 'rm')
    draw.line((24, 123, 1464, 123), fill='#395361', width=1)
    for x, suffix, title, colour in [(24, '-dark', 'Glass glow only', WHITE), (752, '', 'Ten working lanterns', GOLD)]:
        label(x, 155, title, 'seguisb', 24, colour)
        src = Image.open(folder/(design+suffix+'.png')).convert('RGB')
        assert src.size == (1280, 720)
        card.paste(src.crop((284, 0, 996, 680)), (x, 184))
    card.save(output)
    saved = Image.open(output).convert('RGB')
    for x, suffix in [(24, '-dark'), (752, '')]:
        source = Image.open(folder/(design+suffix+'.png')).convert('RGB')
        assert saved.crop((x, 184, x+712, 864)).tobytes() == source.crop((284, 0, 996, 680)).tobytes()
    print('PASS', design, 'two pixel-identical 712 x 680 crops:', output)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('design', choices=['02','05','10','24'])
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    plate(args.source, args.design, args.output)
