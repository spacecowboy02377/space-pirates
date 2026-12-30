"""Assemble unretouched WebGL samples saved by Tests/Fencing/webgl.mjs."""
import sys
from pathlib import Path
from PIL import Image

source, dest = map(Path, sys.argv[1:])
frames = [Image.open(p).convert('RGB') for p in sorted(source.glob('??.png'))]
assert len(frames) == 60
frames[0].save(dest / 'duel.webp', save_all=True, append_images=frames[1:], loop=0,
               quality=88, method=4, duration=[42, 42, 41] * 20)
board = Image.new('RGB', (1928, 1088), '#131c2c')
for y, close in enumerate(['false','true']):
    for x, kind in enumerate(['cutlass','bullet']):
        board.paste(Image.open(source / f'{kind}-{close}.png'), (x * 968, y * 548))
board.save(dest / 'contact.jpg', quality=95, subsampling=0)
with Image.open(dest / 'duel.webp') as image:
    assert image.n_frames == len(frames)
    print('PASS: WebGL frame samples:', image.n_frames, image.size, 'contact sheet:', board.size)
