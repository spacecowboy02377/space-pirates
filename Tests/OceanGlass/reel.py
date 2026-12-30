"""Lossless, pixel-verified 1:1 crop; left 04.4, right candidate. Loop is a hard cut."""
import base64
import io
import json
from pathlib import Path
import sys
from PIL import Image
from fixture import OUT, sha


def save(folder, label, shots):
    assert folder.parent==OUT and label in ('coast','pan','inland')
    assert len(shots)==48
    frames=[Image.open(io.BytesIO(base64.b64decode(shots[str(i)].split(',')[1],validate=True))).convert('RGB') for i in range(48)]
    assert all(f.size==(768,224) for f in frames)
    path=folder/(label+'.webp')
    frames[0].save(path,save_all=True,append_images=frames[1:],duration=[17,16,17]*16,loop=0,lossless=True,method=2)
    with Image.open(path) as webp:
        assert webp.n_frames==len(frames)
        for i,source in enumerate(frames):
            webp.seek(i);assert webp.convert('RGB').tobytes()==source.tobytes()
    print(sha(path.read_bytes()))


if __name__=='__main__':
    save(Path(sys.argv[1]).resolve(),sys.argv[2],json.load(sys.stdin))
