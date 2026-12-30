"""Verify actual framebuffer changes and crop paired 4x details, no contrast edits."""
import argparse
import json
import math
from pathlib import Path
from PIL import Image, ImageChops


def dot(a, b):
    return sum(x*y for x, y in zip(a, b))


def cross(a, b):
    x, y, z = a
    u, v, w = b
    return y*w-z*v, z*u-x*w, x*v-y*u


def unit(v):
    length = math.hypot(*v)
    return [x/length for x in v]


def project(row, width, height):
    # Reproject the *managed* trace into Flight's 51-degree camera. In simulation
    # coordinates up x forward already gives screen right; do not reflect X again.
    eye, at, ship = row['eye'], row['at'], row['w']['ships'][0]['p']
    forward = unit([at[k]-eye[k] for k in 'xyz'])
    right = unit(cross([ship[k] for k in 'xyz'], forward))
    up = cross(forward, right)
    origin = [ship[k]-eye[k] for k in 'xyz']
    focal = height / (2*math.tan(math.radians(51)/2))
    pairs = row['pairs']  # Four centre/width/ink tuples per streak, tail first.

    def pixel(i):
        ray = [origin[k]+pairs[i+k] for k in range(3)]
        scale = focal/dot(ray, forward)
        return width/2 + scale*dot(ray, right), height/2 - scale*dot(ray, up)

    for i in range(0, len(pairs), 20):
        if (4*pairs[i+14]-.5) % 2 > 0:
            yield pixel(i), pixel(i+15)


def fit(group, contrast, tail, head):
    dx, dy = head[0]-tail[0], head[1]-tail[1]
    length2 = dx*dx + dy*dy
    error = weight = lead = 0
    for x, y in group:
        u, v = x+.5-tail[0], y+.5-tail[1]
        along = min(1, max(0, (dx*u+dy*v)/length2))
        error = max(error, math.hypot(u-dx*along, v-dy*along))
        signal = contrast.getpixel((x, y))
        weight += signal
        lead += along*signal
    return error, lead/weight


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--existing', action='store_true', help='read-only check of a previous scene, not its separate shader probe')
options = parser.parse_args()
root = Path(__file__).resolve().parents[2]
evidence = root / 'Evidence/Slipstream'
report = json.loads((evidence / 'webgl.json').read_text(encoding='utf-8'))
assert (report['design'], report['frame'], report['error']) == (2, 240, 0)
assert report['sceneTriangles'] > 100000 and (report['calls'], report['triangles']) == (1, 144)
if options.existing:
    print(f"Archived scene only; original probe {report['probePeak']} is not a fresh shader result")
before = Image.open(root / 'Tests/Slipstream/obj/base.png').convert('RGB')
after = Image.open(evidence / 'helm.png').convert('RGB')
assert before.size == after.size == (report['width'], report['height']) == (1440, 810)
diff = ImageChops.difference(before, after)
red, green, blue = diff.split()
contrast = ImageChops.lighter(ImageChops.lighter(red, green), blue)
points = {(i % diff.width, i // diff.width) for i, value in enumerate(contrast.tobytes()) if value >= 12}
count = len(points)
changed, peak = sum(contrast.histogram()[1:]), contrast.getextrema()[1]
assert (changed, count, peak) == (report['changed'], report['legible'], report['peak']), 'stale or mismatched frame pair'
assert changed < diff.width * diff.height * .002 and peak > 30
clusters = []
while points:
    group = [points.pop()]
    for x, y in group:
        near = {(x + u, y + v) for u in range(-2, 3) for v in range(-2, 3)} & points
        group.extend(near)
        points.difference_update(near)
    if len(group) >= 9:
        clusters.append(group)
print(f'{len(clusters)} distinct highlights, {changed} changed pixels, {count} with >=12/255 change, peak {peak}/255')
assert 4 <= len(clusters) <= 16 and 100 <= count < 850, 'dust too faint or too dense'
assert report['center'] == 0 and not contrast.crop((650, 335, 790, 475)).getbbox(), 'centre is not clear'
with (root / 'Tests/Slipstream/obj/trace.jsonl').open(encoding='utf-8') as trace:
    row = next(r for r in map(json.loads, trace)
               if r['w']['frame'] == report['frame'] and r['w']['ships'][0]['design'] == report['design'])
assert row['wind'] == report['wind'], 'capture and managed trace have different winds'
segments = list(project(row, *after.size))
matches = [min((*fit(group, contrast, *line), i) for i, line in enumerate(segments)) for group in clusters]
assert len({i for _, _, i in matches}) == len(clusters), 'highlights must map to distinct managed streaks'
worst = max(error for error, _, _ in matches)
lead = min(along for _, along, _ in matches)
assert worst < 3 and lead > .60, 'misplaced or upwind streak'
print(f'{len(matches)} managed matches, maximum offset {worst:.2f}px, brightness centroid >= {lead:.1%} downwind')
# Highest-contrast streaks, before on the left and after on the right.
sheet = Image.new('RGB', (776, 4 * 180 - 4), (13, 19, 26))
for i, group in enumerate(sorted(clusters, key=lambda g: (-len(g), min(g)))[:4]):
    left = max(0, min(1344, round(sum(x for x, y in group) / len(group)) - 48))
    top = max(0, min(766, round(sum(y for x, y in group) / len(group)) - 22))
    for column, frame in enumerate((before, after)):
        crop = frame.crop((left, top, left+96, top+44)).resize((384, 176), Image.Resampling.NEAREST)
        sheet.paste(crop, (392*column, 180*i))
if options.existing:
    with Image.open(evidence / 'details.png') as saved:
        assert saved.size == sheet.size and not ImageChops.difference(sheet, saved.convert('RGB')).getbbox(), 'stale details'
else:
    sheet.save(evidence / 'details.png')
