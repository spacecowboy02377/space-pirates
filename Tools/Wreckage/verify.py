"""Check paired framebuffer captures, then make a contact sheet from the silent clip."""
import json
import subprocess
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[2] / 'Evidence' / 'Wreckage'


def picture(name):
    with Image.open(OUT / (name + '.png')) as im:
        assert im.size == (1440, 810)
        return im.convert('RGB')


def coverage(name):
    rgb = ImageChops.difference(picture(name), picture(name + '-stock')).split()
    peak = ImageChops.lighter(rgb[0], ImageChops.lighter(rgb[1], rgb[2]))
    return sum(peak.histogram()[16:])


def review(filename, names, width):
    height = width * 9 // 16
    sheet = Image.new('RGB', (2 * width, (height + 24) * (len(names) // 2)), '#08101d')
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.load_default(size=15)
    for i, name in enumerate(names):
        x, y = i % 2 * width, i // 2 * (height + 24)
        sheet.paste(picture(name).resize((width, height), Image.Resampling.LANCZOS), (x, y))
        draw.text((x + 6, y + height + 2), name, font=font, fill='white')
    sheet.save(OUT / filename, quality=94, subsampling=0)


def verify():
    tests = json.loads((OUT / 'webgl.json').read_text())
    assert not tests['errors'] and tests['info']['hdr']
    shots = tests['report']
    assert len(shots) == len({row['name'] for row in shots}) == 9
    assert {row['design'] for row in shots if row['extra']} == {2, 5, 10, 24}
    assert {row['mode'] for row in shots if not row['extra']} == {1, 3, 4}
    for item in shots:
        picture(item['name'])
        old, new = item['stock'], item['full']
        assert old['error'] == new['error'] == 0 and old['frame'] == new['frame']
        assert old['quality'] == new['quality'] and old['extraIndices'] == 0
        assert old['sections'] == new['sections'] == 7 and old['sparks'] == new['sparks']
        assert new['calls'] - old['calls'] == item['extra'] == int(new['extraIndices'] > 0)
        assert (new['tris'] - old['tris']) * 3 == new['extraIndices']
        assert item['extra'] == int(item['mode'] == 3 and item['age'] < 4.4)
    pixels = {key: coverage(key) for key in ['24-break', '24-close', '24-clear']}
    assert pixels['24-break'] > 1000 and pixels['24-close'] > 6000
    assert ImageChops.difference(picture('24-clear'), picture('24-clear-stock')).getbbox() is None
    clip = OUT / '24-split.mp4'
    info = subprocess.check_output(['ffprobe', '-v', 'error', '-count_frames', '-of', 'json', '-show_entries',
                                    'stream=codec_name,codec_type,width,height,r_frame_rate,nb_frames,nb_read_frames,duration', str(clip)])
    stream, = json.loads(info)['streams']
    assert stream['codec_type'] == 'video' and stream['codec_name'] == 'h264'
    assert stream['r_frame_rate'] == '30/1' and int(stream['nb_frames']) == int(stream['nb_read_frames']) == 174
    assert (stream['width'], stream['height']) == (1280, 720)
    samples = [(7, 'Under sail'), (38, 'Frame joints open'), (57, 'Hot edges'),
               (89, 'Cooling steel'), (133, 'Last plates'), (169, 'Modular wreck only')]
    select = '+'.join(f'eq(n\\,{n})' for n, _ in samples)
    raw = subprocess.check_output(['ffmpeg', '-v', 'error', '-i', str(clip), '-vf',
                                   f'select={select},scale=640:360:flags=lanczos', '-fps_mode', 'passthrough',
                                   '-pix_fmt', 'rgb24', '-f', 'rawvideo', '-'])
    stride = 640 * 360 * 3
    assert len(raw) == len(samples) * stride
    sheet = Image.new('RGB', (1304, 1220), '#080e18')
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.load_default(size=17)
    for i, (n, label) in enumerate(samples):
        x, y = 8 + (i % 2) * 648, 8 + (i // 2) * 404
        sheet.paste(Image.frombytes('RGB', (640, 360), raw[i * stride:(i + 1) * stride]), (x, y))
        draw.text((x + 8, y + 368), f'{(n - 24) / 30:+.2f} s', font=font, fill='#ffb36b')
        draw.text((x + 108, y + 368), label, font=font, fill='#dbe9f8')
    sheet.save(OUT / '24-lifecycle.jpg', quality=94, subsampling=0)
    review('24-pairs.jpg', ['24-break-stock', '24-break', '24-close-stock', '24-close',
                            '24-disabled', '24-air', '24-clear-stock', '24-clear'], 480)
    review('fleet-review.jpg', ['02-break', '05-break', '10-break', '24-cooling'], 560)
    result = {'pairedPixelsDeltaAtLeast16': pixels, 'postExpiryIdentical': True,
              'webglPairs': len(shots), 'videoOnly': stream, 'decodedSampleFrames': [n for n, _ in samples]}
    details = json.dumps(result, indent=2)
    (OUT / 'verification.json').write_text(details + '\n')
    print(details)


if __name__ == '__main__':
    verify()
