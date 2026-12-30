"""Black-box checks on the files on disk, independent of Unity. Run with python -B checks.py."""
from pathlib import Path
import json
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Unity' / 'Assets' / 'Resources' / 'Surface'
GLOBE = (4096, 2048)
KEYS = ('metal', 'gold', 'wood', 'cloth', 'glass', 'rock')


def load(name, mode='RGB', size=GLOBE):
    f = OUT / (name + '.png')
    assert f.is_file(), f'Missing texture: {f.name}'
    with Image.open(f) as i:
        assert (i.format, i.mode, i.size) == ('PNG', mode, size), (f, i.mode, i.size)
        a = np.array(i)
    assert a.dtype == np.uint8
    return a


def caps(a):
    return [float(x) for x in np.round(np.percentile(a, [0, 1, 50, 99, 100]), 5)]


def measure(data):
    return {'min_p01_p50_p99_max': caps(data), 'mean': round(float(data.mean()), 5),
            'sigma': round(float(data.std()), 5)}


def patch(a, lon, lat, r=5):
    x, y = int((lon + 180) * a.shape[1] / 360), int((90 - lat) * a.shape[0] / 180)
    return a[y-r:y+r+1, x-r:x+r+1]


def seam(a, axis=1):
    x = a.astype(np.float32, copy=False)
    # Compare differences between distinct adjacent texel centres, not duplicated gutters.
    along = np.abs(np.diff(x, axis=axis)).mean(dtype=np.float64)
    across = np.abs(x.take(0, axis) - x.take(-1, axis)).mean(dtype=np.float64)
    return round(float(across / max(along, 1.e-7)), 4)


def planets():
    day = load('Earth')
    night = load('Night')
    clouds = load('Clouds', 'RGBA')
    moon = load('Moon')
    data = {}
    for name, m in [('Earth', day), ('Moon', moon), ('Night', night), ('Clouds', clouds[:, :, 3])]:
        ratio = seam(m)
        assert ratio < 1.6, (name, 'longitude edge', ratio)
        for y in (0, -1):
            assert np.ptp(m[y], axis=0).max() <= 2, (name, 'pole')
        data[name] = {**measure(m), 'longitude_jump_over_interior': ratio}
    # Distinguish transposed, wrong-centre, north/south or east/west reversed maps.
    assert patch(day, 10, 24).mean(0).mean(0)[0] > 160  # Sahara
    assert patch(day, -43, 74).mean() > 200  # Greenland ice
    amazon = patch(day, -64, -6).mean((0, 1))
    assert amazon[1] > amazon[0] and amazon[1] > amazon[2]
    for lon, lat in [(-145, -20), (-150, 30), (75, -32), (-31, 27)]:
        p = patch(day, lon, lat, 16).mean((0, 1))
        assert p[2] > 45 and p[2] > p[0] * 2, p
        assert patch(night, lon, lat, 16).max() == 0
    cities = {'London': (-.127, 51.507), 'Tokyo': (139.69, 35.69), 'New York': (-74, 40.71),
              'Sydney': (151.21, -33.87), 'Cape Town': (18.42, -33.92), 'Cairo': (31.24, 30.04)}
    levels = {city: int(patch(night, *ll, r=3).max()) for city, ll in cities.items()}
    assert min(levels.values()) >= 180, levels
    data['Night']['peak_near_city'] = levels
    dark = float(np.mean(night.max(2) == 0))
    assert .80 < dark < .99 and night.max() >= 250
    data['Night']['fraction_rgb_zero'] = round(dark, 5)
    alpha = clouds[:, :, 3]
    assert alpha.min() == 0 and alpha.max() == 255 and alpha.std() > 44
    assert 25 < alpha.mean() < 110 and clouds[:, :, :3].min() >= 205
    data['Clouds']['transparent_fraction'] = round(float((alpha == 0).mean()), 5)
    # Match geographic ordering to the actual cloud composite without assuming a specific alpha curve.
    with Image.open(HERE / 'sources' / 'cloud_combined_8192.tif') as i:
        ref = np.array(i.convert('L').resize((512, 256)))
    corr = np.corrcoef(ref.ravel(), np.asarray(Image.fromarray(alpha).resize((512, 256))).ravel())[0, 1]
    assert corr > .93
    data['Clouds']['source_alignment_r'] = round(float(corr), 6)
    # A dark mare on the east limb and the bright Tycho region south of the centre.
    crisium, tycho = patch(moon, 59, 17, 14).mean(), patch(moon, -11, -43, 16).mean()
    assert crisium + 32 < tycho and crisium + 18 < patch(moon, -59, -17, 14).mean(), (crisium, tycho)
    data['Moon']['Crisium_and_Tycho'] = [round(float(x), 2) for x in (crisium, tycho)]
    return data


def decode_sky():
    """Independent Radiance RGBE reader with scanline and packet bounds checks."""
    path = OUT / 'Sky.hdr'
    assert path.is_file(), 'Missing texture: Sky.hdr'
    w, h = GLOBE
    with path.open('rb') as stream:
        assert stream.readline() == b'#?RADIANCE\n'
        assert stream.readline() == b'FORMAT=32-bit_rle_rgbe\n'
        assert stream.readline() == b'\n'
        assert stream.readline() == b'-Y 2048 +X 4096\n'
        rows = bytearray()
        for _ in range(h):
            assert stream.read(4) == b'\x02\x02\x10\x00'
            for _ in range(4):
                end = len(rows) + w
                while len(rows) < end:
                    code = stream.read(1)[0]
                    assert code != 0
                    if code > 128:
                        rows.extend(stream.read(1)*(code-128))
                    else:
                        rows.extend(stream.read(code))
                assert len(rows) == end
        assert stream.read() == b''
    a = np.frombuffer(rows, dtype='uint8').reshape(h, 4, w).transpose(0, 2, 1)
    return np.ldexp(a[:, :, :3].astype(np.float32), a[:, :, 3:].astype(np.int16) - 136)


def sky():
    a = decode_sky()
    w, h = GLOBE
    assert np.isfinite(a).all() and a.min() >= 0 and 35000 < a.max() < 65000
    lum = a @ np.array([.2126, .7152, .0722], np.float32)
    y, x = np.where(lum > 400)
    lon, lat = (x.mean()+.5)*360/w-180, 90-(y.mean()+.5)*180/h
    assert abs(lon-58.5) < .1 and abs(lat-18.5) < .1
    assert 5 <= np.ptp(x) <= 8 and 5 <= np.ptp(y) <= 8 and 27 <= len(x) <= 51
    weight = np.cos(np.pi*((y+.5)/h-.5)) * (np.pi/h)**2
    flux = (lum[y, x] * weight).sum()
    assert 2.0 < flux < 4.0
    all_flux = ((lum.sum(axis=1, dtype=np.float64) * np.sin(np.pi*(np.arange(h)+.5)/h)).sum() * (np.pi/h)**2)
    assert .95 < flux/all_flux < 1.
    assert .0005 < np.median(lum) < .01 and np.percentile(lum, 95) < .04
    assert (lum > .3).sum() > 700 and (lum > 1).sum() > 90
    # The distribution of points must not turn into a bright cap or a line on the meridian.
    ratio = seam(np.minimum(lum, .03))
    assert ratio < 1.8 and np.ptp(lum[[0, -1]], axis=1).max() < .0025
    return {'linear_luminance': measure(lum), 'peak_channel': float(a.max()),
            'solar_centroid_deg_E_N': [round(float(lon), 4), round(float(lat), 4)],
            'solar_solid_angle_integral_Y': round(float(flux), 5),
            'solar_fraction_of_integrated_Y': round(float(flux/all_flux), 6),
            'solar_texels_over_400': len(x), 'texels_above_1': int((lum > 1).sum()),
            'clipped_seam_ratio': ratio}


def surfaces():
    out = {}
    normalized = []
    for key in KEYS:
        size = (1024, 1024)
        albedo = load(key, 'RGB', size)
        assert np.array_equal(albedo[:, :, :1], albedo[:, :, 1:2]) and np.array_equal(albedo[:, :, 0], albedo[:, :, 2])
        a = albedo[:, :, 0]
        n = load(key + '_N', 'RGB', size)
        m = load(key + '_M', 'RGBA', size)
        metal, ao, detail, gloss = m.transpose(2, 0, 1)
        assert np.all(metal == (255 if key in ('metal', 'gold') else 0))
        assert 154 < a.mean() < 234 and 1.5 < a.std() < 27, (key, 'albedo')
        assert ao.mean() > 190 and detail.std() > 3 and ao.std() > .8, key
        assert gloss.std() > 4 and np.ptp(gloss) > 20, key
        normal = n.astype('f')/127.5 - 1.
        unit_err = np.max(np.abs(np.linalg.norm(normal, axis=2)-1))
        assert unit_err < .007 and np.min(normal[:, :, 2]) > 0
        slope_x, slope_y = [normal[:, :, i]/normal[:, :, 2] for i in range(2)]
        # With +Y-up tangent normals from a scalar height, mixed derivatives cancel in image space.
        dd = lambda ch, axis: (np.roll(ch, -1, axis) - np.roll(ch, 1, axis))*.5
        curl = (dd(slope_y, 1) + dd(slope_x, 0)).std()
        assert curl < .008, (key, 'curl', curl)
        signed_grad = (-dd(a.astype('f'),1), dd(a.astype('f'),0))
        alignment = [round(float(np.corrcoef(s.ravel(),grad.ravel())[0,1]),5)
                     for s, grad in zip((slope_x,slope_y),signed_grad)]
        assert min(alignment) > .1, (key, 'incorrect tangent orientation', alignment)
        angle = np.rad2deg(np.arccos(np.clip(normal[:, :, 2], 0, 1)))
        rms = np.rad2deg(np.arctan(np.sqrt((slope_x**2+slope_y**2).mean())))
        assert (.7 if key == 'glass' else 3) < rms < 38, (key, rms)
        assert np.abs(normal.mean((0, 1))[:2]).max() < .015
        jump = {nm: [seam(ch, 1), seam(ch, 0)] for nm, ch in [('albedo', a), ('normal', n), ('mask', m)]}
        assert all(max(x) < 2.8 for x in jump.values()), (key, jump)
        normalized.append(((a.astype('f')-a.mean())/a.std())[::3, ::3].ravel())
        out[key] = {'albedo': measure(a), 'smoothness': measure(gloss), 'AO': measure(ao),
                    'detail': measure(detail), 'metallic': int(metal[0, 0]),
                    'rms_slope_degrees': round(float(rms), 4), 'angle_p99': round(float(np.percentile(angle, 99)), 3),
                    'max_unit_length_error': round(float(unit_err), 6), 'curl_sigma': round(float(curl), 6),
                    'xy_correlation_to_signed_albedo_gradient': alignment,
                    'UV_jump_over_interior': jump}
    cross = np.corrcoef(normalized)
    assert np.max(np.abs(cross-np.eye(len(KEYS)))) < .2, cross
    g = {k: out[k]['smoothness']['mean'] for k in KEYS}
    assert g['glass'] > g['gold'] > g['metal'] > g['wood'] > g['cloth'] and g['rock'] < g['wood']
    return out


if __name__ == '__main__':
    print(json.dumps({**planets(), 'Sky': sky(), **surfaces()}, indent=2))
