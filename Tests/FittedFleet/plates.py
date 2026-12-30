"""Independent output checks: unclipped exports, occupied image cells and consumed renders."""
from hashlib import sha256
import json
from pathlib import Path

from PIL import Image, ImageStat

ART = Path(__file__).resolve().parents[2] / 'Art/FittedFleet'
NAMES = ('02', '05', '10', '24')
MORE = {'02':'dial', '05':'scroll', '10':'crown', '24':'transom'}
VIEWS = ('Fleet', 'Castings', 'Breakup')


def expect(code, mode):
    if mode in ('beauty', 'split'):
        return (2880, 1980) if mode == 'beauty' else (2560, 1760)
    return {'02':[(1920,1440), (1728,1440)], '05':[(1440,1920)] * 2,
            '10':[(1920,1440), (1920,1280)], '24':[(1640,1920), (1920,1440)]}[code][mode != 'casting']


def renders():
    entries = {}
    for code in NAMES:
        for kind in ('beauty','split','casting',MORE[code]):
            file = ART / 'Renders' / (code+'_'+kind+'.png')
            with Image.open(file) as im:
                assert im.mode == 'RGBA' and im.size == expect(code, kind), file
                w,h = im.size
                if kind in ('beauty','split'):
                    a,b,c,d = im.getbbox()
                    assert min(a,b,w-c,h-d) > 65, (file, 'clipped')
                    assert c-a > .76*w and d-b > .60*h, (file, 'small')
                mask = im.getchannel('A').point(lambda v: 255 if v >= 170 else 0)
                assert mask.histogram()[-1] > w*h*.034, file
                assert ImageStat.Stat(im.convert('L'), mask).stddev[0] > 16, file
                entries[file.name] = sha256(file.read_bytes()).hexdigest()
    assert len(set(entries.values())) == 16
    return entries


def main():
    sources = renders()
    print('PASS 16 distinct RGBA exports; reference sizes, opaque content, framing and luma')
    folder = ART / 'Plates'
    records = json.loads((folder / 'Sources.json').read_bytes())
    assert set(records) == set(VIEWS)
    seen = {}
    for name in VIEWS:
        with Image.open(folder / (name + '.jpg')) as plate:
            assert plate.format == 'JPEG' and plate.size == (3200,2380), name
            for num, code in enumerate(NAMES):
                key = ('beauty' if name == 'Fleet' else 'split')
                kinds = ['casting',MORE[code]] if name == 'Castings' else [key]
                x = 80 + num%2*1536
                y = 206 + num//2*1040
                for kind in kinds:
                    f = f'{code}_{kind}.png'
                    record = records[name][f]
                    assert record['sha256'] == sources[f] and f not in seen, f
                    seen[f] = sources[f]
                    a,b,c,d = record['rect']
                    assert x <= a < c <= x+1504 and y+87 <= b < d <= y+1008, (f,record)
                    assert (c-a)*(d-b) > 334000, (f,'tiny image region')
                    assert ImageStat.Stat(plate.crop((a,b,c,d)).convert('L')).stddev[0] > 14, f
    assert seen == sources
    print('PASS 3 plates, 16 unique indexed image regions, each in the right panel and fully inside it')


if __name__ == '__main__':
    main()
