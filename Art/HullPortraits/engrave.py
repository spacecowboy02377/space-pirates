"""Copperplate miniatures from the fitted runtime GLBs. Single CPU, no scene export."""
from dataclasses import dataclass
from io import BytesIO
import os
from pathlib import Path
import struct
import sys
import zlib

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.dont_write_bytecode = True
for key in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[key] = '1'
sys.path.insert(0, str(ROOT / 'Tools/ShipLOD'))
sys.path.insert(0, str(ROOT))
from raster import raster
from Tools.Heraldry.compile import glb, transform, accessor
import numpy as np
from PIL import Image, ImageFilter, PngImagePlugin

SIZE = (392, 284)  # 4x Unity's 98:71 slot
SS = 3
# Port broadside first. Vary the second elevation to expose the wing spread,
# lateens, cutter roots or quarter gallery without losing the hull's identity.
# Signed GLB eye vector, camera roll in degrees, Flight registry enamel.
PLATES = {
    '02': ((1, .07, .075), (1, -.22, .78), 3, '#57efff'),
    '05': ((1, .07, .015), (-1, .28, .49), 2, '#ff89be'),
    '10': ((1, .10, .04), (1, .42, .82), 6, '#ff9965'),
    '24': ((1, .065, -.105), (1, .255, .54), -7, '#c899ff'),
}
VIEWS = ('broadside', 'oblique')


def color(h):
    return np.array(tuple(bytes.fromhex(h.lstrip('#'))), 'f')


@dataclass
class Surface:
    name: str
    finish: str
    tint: np.ndarray
    texture: np.ndarray | None
    crest: bool


def load(path, crest):
    """Resolve the default scene, including every primitive of the Meridian Bird."""
    doc, buf = glb(path.read_bytes())
    maps = []
    for image in doc.get('images', []):
        view = doc['bufferViews'][image['bufferView']]
        start = view.get('byteOffset', 0)
        with Image.open(BytesIO(buf[start:start+view['byteLength']])) as im:
            maps.append(np.asarray(im.convert('RGB')))

    def walk(i, parent):
        node = doc['nodes'][i]
        mx = parent @ transform(node)
        for child in node.get('children', []):
            yield from walk(child, mx)
        if 'mesh' not in node:
            return
        for prim in doc['meshes'][node['mesh']]['primitives']:
            att = prim['attributes']
            mat = doc['materials'][prim['material']]
            pbr = mat['pbrMetallicRoughness']
            base = np.asarray(pbr['baseColorFactor'][:3])
            tint = np.where(base <= .0031308, 12.92*base, 1.055*base**(1/2.4)-.055)
            tex = None
            if 'baseColorTexture' in pbr:
                tex = maps[doc['textures'][pbr['baseColorTexture']['index']]['source']]
            surface = Surface(node['name'], mat['name'], tint.astype('f')*255, tex, crest)
            xyz = accessor(doc, buf, att['POSITION'], 'POSITION') @ mx[:3, :3].T + mx[:3, 3]
            norm = accessor(doc, buf, att['NORMAL'], 'NORMAL') @ np.linalg.inv(mx[:3, :3])
            faces = accessor(doc, buf, prim['indices'], 'indices').reshape(-1, 3)
            if np.linalg.det(mx[:3, :3]) < 0:
                faces = faces[:, [0, 2, 1]]
            uv = np.zeros((len(xyz), 2), 'f')
            if tex is not None:
                a = doc['accessors'][att['TEXCOORD_0']]
                assert a['type'] == 'VEC2' and a['componentType'] == 5126 and a['count'] == len(uv)
                v = doc['bufferViews'][a['bufferView']]
                offset = v.get('byteOffset', 0) + a.get('byteOffset', 0)
                uv = np.ndarray(uv.shape, '<f4', buf, offset, (v.get('byteStride', 8), 4))
            yield np.column_stack((xyz, norm, uv)).astype('f'), faces, surface

    for i in doc['scenes'][doc.get('scene', 0)]['nodes']:
        yield from walk(i, np.eye(4))


class Vessel:
    def __init__(self, key):
        self.key = key
        self.enamel = color(PLATES[key][-1])
        yard = ROOT / 'Art/Shipyard/Web' / (key+'.glb')
        crest = ROOT / 'Art/Heraldry' / key / (key+'.glb')
        parts = [*load(yard, False), *load(crest, True)]
        blocks, faces, ids, self.surfaces = [], [], [], []
        offset = 0
        for i, (v, f, s) in enumerate(parts):
            blocks.append(v)
            faces.append(f.astype(np.int32)+offset)
            ids.append(np.full(len(f), i, 'i'))
            self.surfaces.append(s)
            offset += len(v)
        self.vertices = np.vstack(blocks)
        self.faces = np.vstack(faces)
        self.ids = np.concatenate(ids)

    def project(self, view, ss):
        broad, oblique, roll, _ = PLATES[self.key]
        eye = np.array(broad if view == 'broadside' else oblique)
        eye /= np.linalg.norm(eye)
        right = np.cross([0, 1, 0], eye)
        right /= np.linalg.norm(right)
        down = np.cross(right, eye)
        a = np.deg2rad(roll if view == 'oblique' else 0)
        basis = np.column_stack((right, down, eye)) @ np.array([
            [np.cos(a), np.sin(a), 0], [-np.sin(a), np.cos(a), 0], [0, 0, 1]])
        points = self.vertices[:, :3] @ basis
        screen = points[:, :2]
        size = np.array(SIZE)*ss
        scale = .939 * np.min(size/np.ptp(screen, axis=0))
        screen[:] = (screen-(screen.min(0)+screen.max(0))*.5)*scale + size*.5
        return points, basis


def exposure(vessel, view):
    w, h = [x*SS for x in SIZE]
    points, basis = vessel.project(view, SS)
    pix, tri, weights = raster(points, vessel.faces, w, h, winding=-1)
    faces = vessel.faces[tri]
    ids = vessel.ids[tri]
    weights = weights.astype('f')
    flat = np.einsum('ij,ijk->ik', weights, vessel.vertices[faces, 3:])
    normal = flat[:, :3] @ basis.astype('f')
    normal /= np.maximum(1e-6, np.linalg.norm(normal, axis=1, keepdims=True))
    uv = flat[:, 3:]
    depth = np.einsum('ij,ij->i', weights, points[faces, 2]).astype('f')
    surfaces = vessel.surfaces
    rgb = np.array([s.tint for s in surfaces])[ids]
    for i, s in enumerate(surfaces):
        if s.texture is None:
            continue
        active = ids == i
        tex = s.texture
        x, y = np.rint(uv[active].clip(0, 1)*[tex.shape[1]-1, tex.shape[0]-1]).astype(int).T
        rgb[active] *= tex[y, x]/255
    return engrave(vessel, pix, ids, normal, uv, depth, rgb, w, h)


def engrave(vessel, pix, ids, normal, uv, depth, rgb, w, h):
    """Cut the shadow into lines, keep the gilding sharp and the sail colours luminous."""
    surfaces = vessel.surfaces
    sail = np.array([s.name.startswith('Curtain_') for s in surfaces])[ids]
    flag = np.array([s.finish == 'flag' for s in surfaces])[ids]
    crest = np.array([s.crest for s in surfaces])[ids]
    blade = np.array([s.finish == 'blade' for s in surfaces])[ids]
    brass = np.array([s.finish == 'brass' for s in surfaces])[ids]
    lights = np.array([s.finish in ('lamp', 'ion', 'flux') for s in surfaces])[ids]
    gallery = np.array([s.finish == 'window' for s in surfaces])[ids]
    y, x = np.divmod(pix, w)
    y, x = y.astype('f')/SS, x.astype('f')/SS
    u, v = uv.T
    nx, ny, nz = normal.T
    enamel = vessel.enamel
    canvas = np.zeros((h*w, 4), 'uint8')
    canvas[pix, 3] = 255

    def layer(values):
        field = np.zeros(w*h, 'uint8')
        field[pix] = values
        return Image.fromarray(field.reshape(h, w))

    def read(im):
        return np.asarray(im).ravel()[pix].astype('f')

    def mix(a, b, amount):
        return a + (b-a)*np.clip(amount[:, None], 0, 1)

    silhouette = layer(255)
    # Thin rigging must not inherit the same width of gilt as the gunwale.
    density = read(silhouette.filter(ImageFilter.BoxBlur(SS*1.7)))/255
    outside = 1-read(silhouette.filter(ImageFilter.MinFilter(5)))/255
    mask = layer(np.where(sail, ids+1, 0))
    rim = sail & ((read(mask.filter(ImageFilter.MinFilter(7))) != ids+1) |
                  (read(mask.filter(ImageFilter.MaxFilter(7))) != ids+1))
    soft = sail*(1-read(layer(255*sail).filter(ImageFilter.GaussianBlur(SS*3.1)))/255)
    lip = (~sail)*(~flag)*(density > .53)*(1-read(silhouette.filter(ImageFilter.BoxBlur(SS*3.8)))/255)
    signal = read(layer(255*lights).filter(ImageFilter.GaussianBlur(SS*1.6)))/255
    glass = read(layer(255*gallery).filter(ImageFilter.GaussianBlur(SS*2.7)))/255
    # Local depth jumps: shadow the far lip, highlight the near one. Use metres,
    # not raw triangle edges, so smooth skins don't turn into a wireframe.
    z = np.full(w*h, np.nan, 'f')
    z[pix] = depth
    ledge = np.zeros_like(depth)
    shade = np.zeros_like(depth)
    for step in (-w*2, -2, 2, w*2):
        dz = np.nan_to_num(depth-z[pix+step])
        ledge = np.maximum(ledge, dz)
        shade = np.maximum(shade, -dz)
    ink = (shade*1.8-.52).clip(0, 1)
    gold = (ledge*2.2-.7).clip(0, 1)

    def lobe(a, b, c):
        return ((nx*a + ny*b + nz*c)/(a*a+b*b+c*c)**.5).clip(0, 1)

    key = lobe(-.48, -.86, .5)
    fill = lobe(.73, -.18, .08)
    spark = lobe(-.34, -.42, .83)**34 + .67*lobe(.55, -.28, .86)**58
    # Indigo shadows, brass highlights and a cold reflected Earth edge at the keel.
    bright = .34 + .87*key + .16*fill + .1*gold - .22*ink
    hull = rgb*bright[:, None] + color('05102a')*(.68-.46*key[:, None])
    hull += color('ffda8a') * ((.54*brass+.24+.31*crest)*spark)[:, None]
    hull += color('65c9f5') * (.21*ny.clip(0, 1)**2)[:, None]
    hull = mix(hull, color('ffd588'), brass*(.31+.41*key))
    hull = mix(hull, color('fff2c9'), blade*(.42+.44*key))
    light_glass = color('ffcd7b') if vessel.key in ('10', '24') else color('55eaff')
    hull = mix(hull, light_glass, gallery*.70)
    hull = mix(hull, rgb*1.35+36, lights*.91)
    hull = mix(hull, rgb*1.13+9, flag*.92)
    hull = mix(hull, color('ffe4b2'), gold*(.095+.21*key)*(~lights))

    # Solar curtains: transfer the actual GLB embroidery and cell faults. A curved
    # wash follows the leech; the cut pitch stays constant in projected space.
    billow = np.sin(np.pi*v)
    band = (.5+.5*np.cos(5.8*v + 1.4*u-1.8))
    sheen = .66+.39*band+.12*key+.17*(1-nz.clip(0, 1))**2-.12*ink
    cloth = rgb*sheen[:, None] + color('060c24')*.40
    cloth = mix(cloth, enamel, .07+.075*billow)
    peak = cloth.max(axis=1)
    cloth += ((255-peak).clip(0, 106)*.36)[:, None]*(cloth/np.maximum(1, peak[:, None]))**2
    cloth = np.maximum(0, cloth + .18*(cloth-cloth.mean(axis=1, keepdims=True)))
    # Leave the white skull, stars and ion tracery unhatched.
    ivory = ((rgb.min(axis=1)-172)/56).clip(0, 1)
    cloth = mix(cloth, color('fffce3'), ivory)
    cloth = mix(cloth, enamel*1.16+7, soft*.77*(1-ivory))
    paint = np.where(sail[:, None], cloth, hull)
    value = paint @ np.array([.26, .65, .09], 'f')
    cut = (1-value/245).clip(.1, .93)
    # Reversed burin strokes: an irregular fine highlight against a dark cut.
    phase = (x*.276 + y*.177 + .31*np.sin(.071*y+.029*x) + depth*.042) % 1
    cross = (x*.117 - y*.249 + depth*.024) % 1
    groove = (phase < (.084+.26*cut))*.37 + (cross < .14)*(cut>.63)*.29
    groove *= (1-.95*ivory)*(~lights)*(~blade)
    paint = mix(paint, color('040f21'), groove)
    paint = mix(paint, color('ffeac4'), (phase>.916)*(.07+.11*cut)*(~sail))
    rim_tint = .53*enamel + .47*color('ffefbf')
    paint = mix(paint, rim_tint+34, rim*(.46+.35*band))
    paint = mix(paint, color('fffae7'), rim*outside*.85)
    # A fine edge lift, dark rigging over the lit panels, warm at the silhouette.
    outline = outside*(.18+.72*density)*(.91-.31*ny)
    paint = mix(paint, color('ffde9f'), outline*(~sail))
    paint = mix(paint, color('fff9de'), crest*spark*.45)
    # Keep every glow inside its source silhouette. Wider reflective edges and
    # lamp highlights survive minification without boxing the thumbnail in fog.
    paint += color('87c4ec') * (.59*lip**1.4)[:, None]
    ion = color('52e1ff') if vessel.key in ('02', '05') else enamel
    paint += ion * (.86*signal)[:, None] + light_glass * (.38*glass)[:, None]
    canvas[pix, :3] = np.clip(paint+.5, 0, 255).astype('uint8')
    img = Image.fromarray(canvas.reshape(h, w, 4))
    return img.resize(SIZE, Image.Resampling.LANCZOS), int(crest.sum())


def write_png(image, path):
    # Separate coverage from pigment. Reserve the whole main ink palette for
    # solid pixels and fit each AA coverage band separately to avoid dark fringes.
    source = np.asarray(image)
    bands = 18
    a = np.rint(source[:, :, 3]*(bands/255)).astype(int)
    rgba = np.zeros_like(source)
    rgba[:, :, 3] = np.rint(a*(255/bands)).astype('uint8')
    for band in range(1, bands+1):
        mask = a == band
        if not mask.any():
            continue
        colours = 248 if band == bands else 10 + 16*band//bands
        strip = Image.fromarray(source[mask, :3].reshape(1, -1, 3))
        inks = strip.quantize(colours, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        rgba[mask, :3] = np.asarray(inks.convert('RGB'))[0]
    # Truecolour RGBA8 for both importers. Filter 0 retains repeated ink tuples;
    # adaptive per-row predictors cost much more on this kind of linework.
    rows = b''.join(b'\0'+row.tobytes() for row in rgba)
    with path.open('wb') as stream:
        stream.write(b'\x89PNG\r\n\x1a\n')
        PngImagePlugin.putchunk(stream, b'IHDR', struct.pack('>2I5B', *image.size, 8, 6, 0, 0, 0))
        PngImagePlugin.putchunk(stream, b'sRGB', b'\0')
        PngImagePlugin.putchunk(stream, b'IDAT', zlib.compress(rows, 9))
        PngImagePlugin.putchunk(stream, b'IEND', b'')


def main():
    for key in PLATES:
        model = Vessel(key)
        for view in VIEWS:
            img, crests = exposure(model, view)
            path = HERE / f'{key}-{view}.png'
            write_png(img, path)
            print(path.name, len(model.faces), 'tris,', crests, 'visible crest samples,', path.stat().st_size, 'bytes', flush=True)


if __name__ == '__main__':
    main()
