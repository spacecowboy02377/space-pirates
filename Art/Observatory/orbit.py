"""Deterministic, linear 4K Radiance map, integrated solar disk and sky on the unit sphere."""
import numpy as np
from common import W, H, F, HERE, publish, sat

SUN_LON, SUN_LAT = 58.5, 18.5
SEED = 374615
POLE = np.array([.39, .797, -.461], F)
POLE /= np.linalg.norm(POLE)


def lattice(lut, x, y, z):
    # A lattice *in 3D*, evaluated along sight lines rather than projected equirectangular UV.
    # Wrapping is intrinsic, as are the longitude-dependent footprints of high-latitude filaments.
    def cell(p):
        q = np.floor(p)
        t = p-q
        i = np.int32(q) & 63
        return i, (i+1)&63, t*t*(3.-2.*t)
    x0, x1, tx = cell(x)
    y0, y1, ty = cell(y)
    z0, z1, tz = cell(z)
    def xy(k):
        a = lut[k, y0, x0] * (1-tx) + lut[k, y0, x1] * tx
        b = lut[k, y1, x0] * (1-tx) + lut[k, y1, x1] * tx
        return a + ty*(b-a)
    return xy(z0)*(1-tz) + xy(z1)*tz


def dust(lut, x, y, z):
    height = POLE[0]*x + POLE[1]*y + POLE[2]*z
    core = np.exp(-2.3 * (1 + .827*x - .537*y - .158*z))
    sweep = lattice(lut, 3.8*x, 3.8*y, 3.8*z)
    curl = lattice(lut, 7.1*y, 7.1*z+11, 7.1*x)
    wisps = lattice(lut, x*17.5+2*sweep, y*17.5, z*17.5+curl)
    bend = .064*sweep + .043*curl + .022*wisps
    u, v, w = x+.7*bend, y-.3*bend, z+.042*curl
    cloud = .2*sweep + .23*curl + .22*wisps
    for i, (hz, gain) in enumerate(((15,.47), (34,.37), (71,.28), (145,.18), (286,.14), (558,.105))):
        cloud += gain * lattice(lut, hz*u+i*9, hz*v, hz*w+i*4)
    plane = height + .61*bend
    belt = np.exp(-(plane/.155)**2)
    halo = np.exp(-(height/.38)**2)
    gas = np.exp(np.clip(1.27*cloud-.22, -3, 1.67))
    lane = np.exp(-((plane+.036*cloud+.02)/.035)**2) * sat(.77+.22*wisps)
    knots = (.37 + .57*belt + .42*core) * (1-lane) * gas
    hot = (.14 + 1.14*core) * np.exp(-((plane-.045)/.12)**2) * knots
    cool = (.29*halo + .71*belt) * knots
    # Keep most of the hemisphere quiet. A cold blue band, a muted warm core and intervening dust.
    floor = .81 + .21*halo + .05*sweep
    return np.stack([.00108*floor + .0039*cool + .0101*hot,
                     .00193*floor + .0068*cool + .0061*hot,
                     .00468*floor + .0116*cool + .0047*hot], 2)


def starfield(a, rng):
    # Two populations: isotropic field, plus dimmer stars concentrated in the warped band.
    n, k = 10400, 5700
    vec = rng.normal(size=(n+k, 3))
    vec[n:] -= np.sum(vec[n:] * POLE, axis=1, keepdims=True) * POLE
    vec[n:] += rng.normal(0, .107, (k, 1))*POLE
    vec /= np.linalg.norm(vec, axis=1, keepdims=True)
    lon = np.arctan2(vec[:, 2], vec[:, 0])
    lat = np.arcsin(vec[:, 1])
    sx = (lon/np.pi + 1) * H - .5
    sy = (.5 - lat/np.pi) * H - .5
    flux = np.clip(.053 * rng.random(n+k)**(-.91), .05, 24.)
    flux[n:] *= .38
    temp = rng.uniform(-1, 1, n+k)
    tint = np.column_stack([1-.31*np.maximum(0, temp), .94-.13*np.maximum(0, -temp),
                            1.03+.38*temp-.19*np.maximum(0, -temp)])
    for x, y, cs, f, color in zip(sx, sy, np.cos(lat), flux, tint):
        if cs < .022:
            continue
        sigma = .347 + .105 * min(f, 1.4)**.56
        # Angular Gaussians broaden only in U as cos(latitude) falls. Energy-normalize subpixel centres.
        r = 3 if f < 1.7 else (7 if f < 9 else 14)
        s = int(np.ceil(r/cs))
        iy = np.arange(round(y)-r, round(y)+r+1)
        ix = np.arange(round(x)-s, round(x)+s+1)
        d2 = (iy[:, None]-y)**2 + ((ix-x)*cs)**2
        kernel = np.exp(-.5*d2/(sigma*sigma))
        kernel *= f / (cs*kernel.sum())
        if f >= 1.7:
            kernel += .00165 * f * np.exp(-.49*d2/(1.5+.026*f)**2)
        a[iy[:, None], ix%W] += kernel[:, :, None]*color


def sun(a):
    # The core lies comfortably within half-float range. Its solid angle matters more for IBL
    # than a cosmetic hot pixel. Subsample the limb in angular space, not a hard UV circle.
    lon, lat = np.radians([SUN_LON, SUN_LAT])
    cx, cy = (lon/np.pi+1)*H-.5, (.5-lat/np.pi)*H-.5
    rad = np.radians(.533/2)
    yy, xx = np.ogrid[-8:9, -8:9]
    xx, yy = xx+round(cx), yy+round(cy)
    radiance = np.zeros((17,17), np.float64)
    samp = (np.arange(16)+.5)/16-.5
    for j in samp:
        v = (.5 - (yy+.5+j)/H)*np.pi
        for i in samp:
            u = ((xx+.5+i)/H-1)*np.pi
            dot = np.sin(v)*np.sin(lat) + np.cos(v)*np.cos(lat)*np.cos(u-lon)
            mu2 = 1. - (2.-2.*dot)/rad**2
            radiance += np.where(mu2 > 0., .58+.42*np.sqrt(np.maximum(0., mu2)), 0.)
    a[yy, xx] += (radiance*54800/(len(samp)**2))[:, :, None] * np.array([1., .97, .903])
    latgrid = (.5 - (np.arange(H)+.5)/H)*np.pi
    longrid = ((np.arange(W)+.5)/H-1)*np.pi
    dot = np.sin(latgrid[:, None])*np.sin(lat)+np.cos(latgrid[:, None])*np.cos(lat)*np.cos(longrid-lon)
    angle = np.sqrt(np.maximum(0, 2-2*dot))
    t = np.maximum(1., angle/rad)
    # Tight restrained corona, not a baked bloom streak or fake lens flare.
    corona = .509/t**2.57 + .026*np.exp(-angle/.031) + .0021*np.exp(-angle/.127)
    a += corona[:, :, None]*np.array([1., .929, .835])


def pack_row(channel):
    # Radiance RLE: packet length <= 127 for repeats and <= 128 for literals.
    raw = channel.tobytes()
    edges = np.flatnonzero(np.r_[True, channel[1:] != channel[:-1], True])
    runs = np.nonzero(np.diff(edges) >= 5)[0]
    dst = bytearray()
    pos = 0
    for k in runs:
        start, end = int(edges[k]), int(edges[k+1])
        while pos < start:
            n = min(start-pos, 128)
            dst.append(n)
            dst.extend(raw[pos:pos+n])
            pos += n
        while pos < end:
            n = min(end-pos, 127)
            dst.extend((128+n, raw[pos]))
            pos += n
    while pos < W:
        n = min(W-pos, 128)
        dst.append(n)
        dst.extend(raw[pos:pos+n])
        pos += n
    return dst


def save_hdr(a):
    assert np.all(np.isfinite(a)) and a.min() >= 0 and a.max() < 65000
    tmp = HERE / 'Sky.building'
    with tmp.open('wb') as f:
        f.write(b'#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n')
        f.write(f'-Y {H} +X {W}\n'.encode('ascii'))
        for row in a:
            hi = row.max(axis=1)
            exp = np.frexp(hi)[1]
            c = np.floor(np.ldexp(row, 8-exp[:, None])).astype(np.uint8)
            e = np.where(hi>1e-32, exp+128, 0).astype(np.uint8)
            f.write(bytes([2,2,W>>8,W&255]))
            for chan in (*c.T, e):
                f.write(pack_row(chan))
    publish(tmp, 'Sky.hdr')


def build():
    rng = np.random.default_rng(SEED)
    lut = rng.standard_normal((64,64,64), dtype=F)
    sky = np.empty((H,W,3), F)
    u = ((np.arange(W, dtype=F)+.5)/H-1) * np.pi
    for start in range(0, H, 96):
        end = min(start+96, H)
        v = (.5-(np.arange(start, end, dtype=F)[:, None]+.5)/H)*np.pi
        sky[start:end] = dust(lut, np.cos(v)*np.cos(u), np.sin(v), np.cos(v)*np.sin(u))
    starfield(sky, rng)
    sun(sky)
    save_hdr(sky)


if __name__ == '__main__':
    build()
