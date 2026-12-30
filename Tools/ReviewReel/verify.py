"""Check the delivered edit against its sources and decode every frame. No network."""
import argparse
from fractions import Fraction
from hashlib import sha256
import json
from math import log10
from pathlib import Path
import re
import subprocess as sp

from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/ReviewReelFinal'
SOURCES = 'Sources'
MOVIE = 'Solar-Cutthroats.mp4'
OUTPUTS = (MOVIE, 'shots.json', 'Contact.jpg')
SUMS = 'SHA256SUMS'
RATE = 30
SIZE = (1280, 720)
FF = ['ffmpeg', '-nostdin', '-v', 'error', '-xerror', '-protocol_whitelist', 'file,pipe', '-filter_threads', '1',
      '-filter_complex_threads', '1', '-threads', '1']


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(path):
    with path.open('rb') as src:
        return sha256(src.read()).hexdigest()


def cut_path(name):
    if name is None:
        return OUT
    require(re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_-]{0,47}', name), 'Invalid cut name')
    path = OUT / 'Cuts' / name
    require(path.resolve() == path, 'Cut cannot redirect elsewhere')
    return path


def checksums(folder):
    # shots.json covers all the original media under Sources/.
    return ''.join(f'{digest(folder / name)}  {name}\n' for name in OUTPUTS)


def media_path(base, rel):
    path = base / rel
    require(rel.startswith(('Art/', 'Evidence/')) and path.resolve() == path
            and path.is_relative_to(base), f'Not project media: {rel}')
    return path


def private_sources(folder, picks):
    base = folder.resolve() / SOURCES
    paths = {}
    for rel, value in picks.items():
        path = media_path(base, rel)
        info = path.stat()
        require(info.st_nlink == 1 and not info.st_mode & 0o222, f'Not a private read-only file: {rel}')
        require(digest(path) == value, f'Source drifted: {rel}')
        paths[rel] = path
    return paths


def probe(path, *, final=True):
    args = ['ffprobe', '-v', 'error', '-protocol_whitelist', 'file', '-threads', '1', '-show_streams',
            '-show_format', '-show_entries', 'packet=pts,duration', '-of', 'json', path]
    meta = json.loads(sp.check_output(args))
    require('mp4' in meta['format']['format_name'], 'Not an MP4')
    require(len(meta['streams']) == 1, 'Expected one video stream and no other tracks')
    stream = meta['streams'][0]
    require(stream['codec_type'] == 'video' and stream['codec_name'] == 'h264', 'Not H.264')
    require((stream['width'], stream['height']) == SIZE, 'Wrong frame size')
    # The two original effects clips are full-range yuvj420p. Delivery is limited-range only.
    require(stream['pix_fmt'] == ('yuv420p' if final else 'yuvj420p'), 'Wrong pixel format')
    require(stream['avg_frame_rate'] == stream['r_frame_rate'] == f'{RATE}/1', 'Wrong rate')
    duration = float(meta['format']['duration'])
    if final:
        require(20 <= duration <= 40, 'Duration must be between 20 and 40 seconds')
        require(stream['color_space'] == 'bt709' and stream['color_range'] == 'tv', 'Wrong colour range')
    frames = int(stream['nb_frames'])
    require(abs(frames / RATE - duration) < .001, 'Container time differs from edit length')
    # Decode order can differ for B-frames. Check every presentation slot, not just the average.
    ticks = 1 / (RATE * Fraction(stream['time_base']))
    packets = sorted((p['pts'], p['duration']) for p in meta['packets'])
    require(len(packets) == frames and stream['duration_ts'] == frames * ticks
            and all(pair == (i * ticks, ticks) for i, pair in enumerate(packets)), 'Irregular timestamps')
    return frames


def check_shot(s, paths):
    kind, label = s['kind'], s['label']
    assets = [paths[p] for p in s['sources']]
    if kind == 'fx':
        require(label == 'Effects test' and len(assets) == 1 and assets[0].suffix == '.mp4', 'Effects label/source mismatch')
        require(0 <= s['source_frame'] <= probe(assets[0], final=False) - s['frames'], 'Invalid effects trim')
        return
    require(s['source_frame'] == 0, 'Unexpected nonzero trim')
    if kind == 'duel':
        require(label == 'Animation test' and len(assets) == 1 and assets[0].suffix == '.webp', 'Animation label/source mismatch')
        with Image.open(assets[0]) as sprite:
            elapsed = 0
            for i in range(sprite.n_frames):
                sprite.seek(i)
                sprite.load()
                elapsed += sprite.info['duration']
        require(elapsed * RATE == 1000 * s['frames'], 'Animation timing changed')
    elif kind in ('flight', 'end'):
        require(label == 'Flight Test still' and len(assets) == 1 and assets[0].suffix == '.png'
                and s['sources'][0].startswith(('Evidence/QA/', 'Evidence/BridgeDeck/release/', 'Evidence/Plunder/')),
                'Flight still label/source mismatch')
    else:
        require(kind in ('open', 'fleet', 'ghost') and all(p.startswith('Art/') and p.endswith(('.jpg', '.png'))
                                                          for p in s['sources']), 'Unexpected art source')


def check_sources(edit, total, folder=OUT):
    require(edit.get('source_root') == SOURCES, 'Expected a cut-private source selection')
    approved = json.loads((ROOT / 'Art/Locked/approved.json').read_text(encoding='utf-8'))
    require(edit['fps'] == RATE, 'Wrong edit rate')
    require(set(approved) == {'02', '05', '10', '24'}, 'Unexpected approved fleet')
    files = edit['sha256']
    require(set(files) == {p for s in edit['shots'] for p in s['sources']}, 'Source selection mismatch')
    for hull in approved.values():
        for key, value in hull['files'].items():
            if key.endswith('/Concept.jpg'):
                require(files.get('Art/Locked/' + key) == value, 'Concept not the locked original: ' + key)
    paths = private_sources(folder, files)
    cursor = 0
    samples = []
    for s in edit['shots']:
        require(s['first'] == cursor and s['frames'] > 0, 'Gap or overlap in edit')
        require(s['sources'] and all(p in files for p in s['sources']), 'Missing shot source')
        require(s['samples'] and sorted(set(s['samples'])) == s['samples']
                and all(0 <= t < s['frames'] for t in s['samples']), 'Invalid shot sample')
        check_shot(s, paths)
        samples.extend(cursor + t for t in s['samples'])
        cursor += s['frames']
    require(cursor == total, 'Edit and encoded length disagree')
    return samples


def decode(movie, total, samples, references=None):
    # Inspect native decoded pixels before shrinking the proofs. Read through the final fade.
    w, h = 352, 198
    grid = Image.new('RGB', (4*w, ((len(samples)+3)//4)*(h+23)), '#060d19')
    pen = ImageDraw.Draw(grid)
    font = ImageFont.truetype('consola.ttf', 15)
    cmd = [*FF, '-err_detect', 'explode', '-i', movie, '-map', '0:v:0', '-an',
           '-fps_mode', 'passthrough', '-pix_fmt', 'rgb24', '-threads', '1', '-f', 'rawvideo', '-']
    stride = SIZE[0] * SIZE[1] * 3
    found, scores = 0, {}
    with sp.Popen(cmd, stdout=sp.PIPE) as proc:
        for number in range(total):
            b = proc.stdout.read(stride)
            require(len(b) == stride, f'Decode stopped on frame {number}')
            if number not in samples:
                continue
            frame = Image.frombytes('RGB', SIZE, b)
            gray = frame.convert('L')
            require(ImageStat.Stat(gray).stddev[0] > 10, f'Blank frame {number}')
            if references is not None:
                rms = ImageStat.Stat(ImageChops.difference(gray, references[number])).rms[0]
                scores[str(number)] = round(20 * log10(255 / max(rms, .001)), 2)
                require(scores[str(number)] >= 30, f'Low fidelity at frame {number}')
            x, y = found % 4 * w, found // 4 * (h+23)
            grid.paste(frame.resize((w, h), Image.Resampling.LANCZOS), (x, y))
            pen.text((x+8, y+h+3), f'{number/RATE:05.2f} s', font=font, fill='#efd4a1')
            found += 1
        require(not proc.stdout.read() and proc.wait() == 0, 'Unexpected frames or decoder failure')
    require(found == len(samples), 'Missing contact sheet samples')
    return grid, scores


def inspect_cut(folder, edit, references=None):
    movie = folder / MOVIE
    n = probe(movie)
    samples = check_sources(edit, n, folder)
    grid, scores = decode(movie, n, samples, references)
    if references is None:
        scores = edit['proof_luma_psnr_db']
        require(set(scores) == set(map(str, samples)) and min(scores.values()) >= 30, 'Missing or failed quality proof')
        with Image.open(folder / 'Contact.jpg') as saved:
            require(saved.size == grid.size and max(ImageStat.Stat(ImageChops.difference(grid, saved)).rms) < 8,
                    'Contact sheet differs from decoded movie')
    print(f'PASS: {n} frames decoded, {n/RATE:.3f}s, 1280x720 H.264 30fps yuv420p, no audio. '
          f'{len(samples)} proofs (min {min(scores.values()):.2f} dB), {len(edit["sha256"])} sources.')
    return grid, scores


def verify(folder=OUT):
    require((folder / SUMS).read_text(encoding='ascii') == checksums(folder), 'Delivery digest mismatch')
    edit = json.loads((folder / 'shots.json').read_text(encoding='utf-8'))
    inspect_cut(folder, edit)
    print(f'{digest(folder / MOVIE)}  {folder / MOVIE}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--cut', help='Verify a named cut inside ReviewReelFinal/Cuts')
    verify(cut_path(parser.parse_args().cut))

