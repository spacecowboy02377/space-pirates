"""Reproject the shared RGBE into a *private*, zero-yaw HDRP panorama. Python + NumPy, CPU only."""
import hashlib
import json
from pathlib import Path
import re
import tempfile

import numpy as np

HERE = Path(__file__).resolve().parent
ORIGINAL = HERE.parents[1] / 'Unity/Assets/Resources/Surface/Sky.hdr'
OUTPUT = HERE / 'SkyFlight.hdr'
SHA = '9ad33f686c1f6b8e104edf44d2e81bb966057f0f2555fb4a312cc8e30108f2bd'
RUN = re.compile(rb'(.)\1{3,126}', re.S)


def attitude():
    # Output atlas -> Core cube ray (swap X/Z) -> Flight ray (reflect X) -> original atlas.
    report = json.loads((HERE.parent / 'StaticSea/report.json').read_text(encoding='utf-8'))
    a = np.array(report['flightAttitudeColumnMajor']).reshape(3, 3).T
    r = a @ np.diag([-1., 1., 1.]) @ np.eye(3)[::-1]
    if abs(np.linalg.det(r) - 1) > 1e-7 or np.max(abs(r.T @ r - np.eye(3))) > 1e-7:
        raise ValueError('Expected a proper rotation from StaticSea')
    return r


def read_hdr(path):
    with path.open('rb') as f:
        if f.readline().strip() != b'#?RADIANCE':
            raise ValueError('Expected a Radiance panorama')
        headers = []
        while line := f.readline().strip():
            headers.append(line)
        if b'FORMAT=32-bit_rle_rgbe' not in headers or f.readline().strip() != b'-Y 2048 +X 4096':
            raise ValueError('Expected -Y 2048 +X 4096 RGBE')
        rgb = np.empty((2048, 4096, 3), dtype=np.float32)
        for row in rgb:
            if f.read(4) != b'\x02\x02\x10\x00':
                raise ValueError('Invalid Radiance RLE scanline')
            scan = bytearray()
            while len(scan) < 4 * len(row):
                size = f.read(1)[0]
                if not size:
                    raise ValueError('Empty RGBE packet')
                scan.extend(f.read(1) * (size - 128) if size > 128 else f.read(size))
            rgbe = np.frombuffer(scan, dtype=np.uint8).reshape(4, len(row)).T
            row[:] = np.ldexp(rgbe[:, :3].astype(np.float32), rgbe[:, 3:].astype(np.int16) - 136)
        return rgb


def packet(channel):
    # Radiance's modern scanline format: 1..128 literals or 1..127 copies of one byte.
    packed = bytearray()
    start = 0
    for match in RUN.finditer(channel):
        while start < match.start():
            n = min(128, match.start() - start)
            packed.append(n)
            packed.extend(channel[start:start+n])
            start += n
        packed.extend((128 + match.end() - start, channel[start]))
        start = match.end()
    for i in range(start, len(channel), 128):
        packed.append(min(128, len(channel) - i))
        packed.extend(channel[i:i+128])
    return packed


def encode(pixels):
    brightest = pixels.max(axis=-1)
    _, exponent = np.frexp(brightest)
    rgb = np.ldexp(pixels, 8 - exponent[..., None])
    rgbe = np.empty((*pixels.shape[:2], 4), dtype=np.uint8)
    rgbe[..., :3] = np.minimum(np.rint(rgb), 255)
    rgbe[..., 3] = np.where(brightest == 0, 0, 128 + exponent)
    for row in rgbe:
        yield b'\x02\x02' + len(row).to_bytes(2, 'big')
        for channel in row.T:
            yield packet(channel.tobytes())


def reproject(image, rotation):
    h, w = image.shape[:2]
    lon = (np.arange(w) + .5) * (2*np.pi/w) - np.pi
    lat = np.pi/2 - (np.arange(h) + .5)[:, None] * (np.pi/h)
    sinlon, coslon = np.sin(lon), np.cos(lon)
    for j in range(0, h, 32):
        sl, cl = np.sin(lat[j:j+32]), np.cos(lat[j:j+32])
        x, y, z = (a*cl*coslon + b*sl + c*cl*sinlon for a, b, c in rotation)
        u = (.5 + np.arctan2(z, x) / (2*np.pi))*w - .5
        v = (.5 - np.arctan2(y, np.hypot(x, z)) / np.pi)*h - .5
        # Interpolate radiance, never RGBE bytes. Match Flight's periodic U and clamped V.
        u0 = np.floor(u).astype(np.int32)
        v0 = np.floor(v).astype(np.int32)
        du, dv = (u-u0)[..., None], (v-v0)[..., None]
        u0, u1 = u0 % w, (u0+1) % w
        v0, v1 = np.maximum(v0, 0), np.minimum(v0+1, h-1)
        top = image[v0, u0]*(1-du) + image[v0, u1]*du
        bottom = image[v1, u0]*(1-du) + image[v1, u1]*du
        yield top*(1-dv) + bottom*dv


def main():
    if hashlib.sha256(ORIGINAL.read_bytes()).hexdigest() != SHA:
        raise ValueError('Sky.hdr changed; rerun the orientation survey before generating a new sky')
    r = attitude()
    image = read_hdr(ORIGINAL)
    with tempfile.TemporaryDirectory(dir=HERE) as tmp:
        pending = Path(tmp) / OUTPUT.name
        with pending.open('wb') as stream:
            stream.write(b'#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y 2048 +X 4096\n')
            for block in reproject(image, r):
                stream.writelines(encode(block))
        pending.replace(OUTPUT)
    print(OUTPUT.name, hashlib.sha256(OUTPUT.read_bytes()).hexdigest())


if __name__ == '__main__':
    main()
