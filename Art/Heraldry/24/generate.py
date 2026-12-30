"""The Borrowed Hour | 24 Secondhand Ghost, middle gallery transom.

python -B generate.py     # Python 3 + NumPy; accessory only, in ship metres
python -B test_fit.py     # compare the baked GLB to the actual hull and anchors

Draw in the plane of the stern, right/up/out as seen looking towards the bow.
The four small tenons are let into the existing brass glazing bars. No changes to
ship meshes or coordinate correction on attachment to the Stern break group.
"""
import json
from math import cos, pi, sin
from pathlib import Path
import struct

import numpy as np

HERE = Path(__file__).resolve().parent
# Right + up + out is right handed: two sign changes preserve the face order.
ORIGIN = np.array([0, 5.850, -20.700])
AXES = np.array([-1, 1, -1])
LEAD, OLD, GOLD, GHOST, GLASS = range(5)
FINISHES = [
    ('FuneraryLead',   '241e36', .43, .52),
    ('SalvageBrass',   '96613b', .69, .50),
    ('ChasedEdge',     'efbd6b', .66, .36),
    ('GhostEnamel',    'c2fbf0', .12, .29),
    ('VioletLight',    '7b3ac3', .24, .33),
]


def unit(v):
    return v / np.linalg.norm(v, axis=-1, keepdims=True)


def bezier(a, b, c, d, steps=8):
    t = np.linspace(0., 1., steps + 1)[:, None]
    return np.stack([(1-t)**3, 3*(1-t)**2*t, 3*(1-t)*t**2, t**3], 1)[:, :, 0] @ np.array([a, b, c, d])


def mirror_half(path):
    """Right edge from bottom to top, returned as a complete CCW contour."""
    return path + [(-x, y) for x, y in reversed(path) if x]


class Carving:
    def __init__(self):
        self.faces = [[] for _ in FINISHES]

    def face(self, m, a, b, c, d=None):
        self.faces[m].append((a, b, c))
        if d is not None:
            self.faces[m].append((a, c, d))

    def ring(self, m, a, b):
        for j in range(len(a)):
            self.face(m, a[j-1], a[j], b[j], b[j-1])

    def tablet(self, outline, back, front, m, edge=None, inset=.91, relief=.008, center=None, rise=0.):
        # Closed casting with a perimeter chamfer. The central fan must be inside
        # the contour's visibility kernel; split the two pinched bulbs separately.
        q = np.asarray(outline, float)
        area = q[:, 0] @ np.roll(q[:, 1], -1) - q[:, 1] @ np.roll(q[:, 0], -1)
        if area < 0:
            q = q[::-1]
        mid = q.mean(0) if center is None else np.asarray(center)
        rim = mid + (q-mid) * inset
        assert np.all((q[:, 0]-mid[0])*np.roll(q[:, 1]-mid[1], -1) >
                      (q[:, 1]-mid[1])*np.roll(q[:, 0]-mid[0], -1)), 'inverted fan'
        low, top, bevel = [np.column_stack((points, np.full(len(q), z))) for points, z in
                           ((q, back), (q, front-relief), (rim, front))]
        self.ring(m, low, top)
        self.ring(m if edge is None else edge, top, bevel)
        for i in range(len(q)):
            self.face(m, low[i], low[i-1], (*mid, back))
            self.face(m, bevel[i-1], bevel[i], (*mid, front+rise))

    def gem(self, x, y, w, h, back, front, m, n=4, angle=0.):
        # Point-cut lozenges and navettes, buried back faces key into the bezel.
        points = [(x+w*cos(i*2*pi/n)*cos(angle)-h*sin(i*2*pi/n)*sin(angle),
                   y+w*cos(i*2*pi/n)*sin(angle)+h*sin(i*2*pi/n)*cos(angle),
                   back+(front-back)*.54) for i in range(n)]
        for i in range(n):
            self.face(m, points[i-1], points[i], (x, y, front))
            self.face(m, points[i], points[i-1], (x, y, back))

    def rib(self, path, w, back, front, bright=GOLD, shade=OLD):
        # Gabled moulding: a sharp ridge and two vertical returns. Width tapers
        # along the curve; a miter keeps the inside of each crocket continuous.
        path = np.asarray(path, float)
        directions = unit(np.diff(path, axis=0))
        tangent = unit(np.vstack([directions[0], directions[1:]+directions[:-1], directions[-1]]))
        left = tangent[:, ::-1]*[-1, 1]
        width = np.interp(np.linspace(0, 1, len(path)), np.linspace(0, 1, np.size(w)), np.atleast_1d(w))
        shoulders = back+(front-back)*.49
        rings = []
        for p, v, r in zip(path, left, width):
            a, b = p-v*r, p+v*r
            rings.append([(*a, back), (*b, back), (*b, shoulders), (*p, front), (*a, shoulders)])
        for a, b in zip(rings, rings[1:]):
            for j in range(5):
                self.face(bright if j in (3, 4) else shade, a[j-1], a[j], b[j], b[j-1])
        for cap in (rings[0][::-1], rings[-1]):
            for j in range(2, 5):
                self.face(shade, cap[0], cap[j-1], cap[j])

    def batches(self):
        for faces in self.faces:
            # Work at final precision. Share position+normal pairs along the flat
            # lands, not across the knife cuts. Weld independently per material.
            p = (ORIGIN+np.asarray(faces)*AXES).astype('<f4')
            a, b, c = p.astype(float).transpose(1, 0, 2)
            n = unit(np.cross(b-a, c-a)).round(6)
            packed = np.c_[p.reshape(-1, 3), np.repeat(n, 3, axis=0)].astype('<f4')
            v, f = np.unique(packed, axis=0, return_inverse=True)
            assert len(v) < 65535
            yield v[:, :3], v[:, 3:], f.flatten().astype('<u2')


def shrine(t):
    # Window behind: z=-20.638; outer edge of the crossbars: z=-20.735933.
    for x in (-.23, .23):
        for y in (-.28375, .272081):
            # A shallow lower key rests within the brass rail, not the glass.
            dx, dy = (.093, .012) if y < 0 else (.054, .035)
            t.tablet([(x-dx, y-dy), (x+dx, y-dy), (x+dx, y+dy),
                      (x-dx, y+dy)], .021, .068, OLD)
    right = [(0, -.652), (.272, -.552), (.37, -.442), (.382, .225), (.367, .412),
             (.303, .554), (.198, .651), (.077, .735), (0, .862)]
    # Open the spandrels under the waist; show the gallery light between
    # the lead field and the outer ribs on both sides of the falling sand.
    field = [(0, -.652), (.165, -.56), (.185, -.36), (.177, -.25), (.37, -.04), *right[3:]]
    t.tablet(mirror_half(field), .061, .080, LEAD, OLD, .93, .011, center=(0, -.25))
    # A pointed hood over the dial; the outer lancets let the hull's warm
    # gallery light show through, rather than blanking the whole aperture.
    for s in (-1, 1):
        flip = [s, 1]
        t.rib(np.array(right)*flip, [.012, .022, .019, .016, .008], .065, .098)
        stem = [(s*.352, -.42), (s*.35, .157), (s*.334, .376), (s*.279, .518),
                (s*.174, .616), (s*.043, .702)]
        t.rib(stem, [.012, .018, .007], .077, .096, GLASS, LEAD)
        # Lateral paired cusps: a little of the wrought, curving structure of
        # the existing stern scrolls rather than a second rectangular plaque.
        for k in (-1, 1):
            sg = [s, k]
            t.rib(bezier((.307, .407), (.244, .203), (.299, .100), (.396, 0), 7)*sg,
                  [.022, .014, .030], .078, .109)
            t.rib(bezier((.395, 0), (.501, .076), (.45, .262), (.540, .393), 9)*sg,
                  [.033, .013, .019], .069, .101)
            t.rib(bezier((.509, .29), (.451, .243), (.386, .334), (.339, .427), 7)*sg,
                  [.018, .009, .020], .072, .097)
            t.rib(bezier((.54, .379), (.571, .227), (.618, .038), (.685, .015), 8)*sg,
                  [.014, .024, .005], .065, .100)
            t.gem(.545*s, .246*k, .025, .109, .071, .104, GLASS, 6, -.15*s*k)
        t.rib(np.array([(.543, -.471), (.541, .415), (.526, .547), (.539, .638)])*flip,
              [.007, .023, .021, .003], .066, .100)
        for y in (-.389, .39):
            t.gem(.54*s, y, .045, .076, .059, .112, OLD)
            t.gem(.54*s, y, .029, .054, .084, .119, GOLD)
        t.gem(.54*s, .017, .111, .183, .063, .106, LEAD)
        t.gem(.54*s, .017, .093, .167, .072, .113, GOLD)
        t.gem(.54*s, .017, .074, .142, .089, .123, GLASS)
        t.gem(.54*s, .017, .023, .059, .113, .131, GHOST)
        # Small enamel shards locked to the ribs shatter like the solar cloth.
        t.gem(.399*s, 0, .042, .085, .067, .119, OLD)
        t.gem(.399*s, 0, .028, .064, .091, .125, GOLD)
        # Recessed amethyst spandrels inside the hourglass frame.
        for k in (-1, 1):
            t.tablet(np.array([(.129, .038), (.233, .179), (.25, .110), (.295, .044),
                               (.257, .028)])*[s, k], .077, .092, GLASS, OLD, .78, .007)


def rose(t):
    # A pierced quatrefoil in the arch, with a lone star at the key.
    for j in range(4):
        angle = (j+.5)*pi/2
        rot = np.array([[cos(angle), sin(angle)], [-sin(angle), cos(angle)]])
        for sign in (-1, 1):
            path = bezier((0, .005), (sign*.091, .049), (sign*.058, .129), (0, .133), 6)
            t.rib(path@rot+[0, .596], [.011, .013, .009], .078, .106)
        x, y = np.array([0, .076])@rot + [0, .596]
        t.gem(x, y, .031, .055, .076, .107, GLASS, angle=angle)
    t.gem(0, .596, .057, .066, .079, .115, GOLD)
    t.gem(0, .596, .029, .049, .101, .125, GHOST)
    t.gem(0, .79, .032, .111, .064, .103, GOLD)
    t.gem(0, .765, .016, .049, .087, .111, GLASS)
    for s in (-1, 1):
        t.rib(bezier((.006, .748), (.080, .735), (.146, .594), (.27, .537), 8)*[s, 1],
              [.006, .016, .005], .076, .102, OLD, GOLD)
        t.gem(.193*s, .519, .019, .074, .073, .102, GLASS, angle=-s*1.16)
        t.rib(bezier((.007, -.62), (.089, -.522), (.179, -.567), (.31, -.461), 8)*[s, 1],
              [.009, .016, .020], .079, .107)
    t.gem(0, -.547, .073, .104, .074, .111, GOLD)
    t.gem(0, -.547, .049, .080, .086, .121, GLASS)
    t.gem(0, -.547, .016, .043, .108, .132, GHOST)


def hour(t):
    # Two cut violet bowls under the same brass waist. A hooded negative-space
    # face is carried by the falling sand, with dark sockets and a scalloped hem.
    rim = [(.036, .005), (.047, .062), (.117, .123), (.198, .208), (.227, .275),
           (.235, .335), (.214, .396)]
    for k in (-1, 1):
        # A slender lower bowl gives the keyed brass fret room to breathe.
        scale = [.745 if k < 0 else 1., k]
        t.tablet(np.array(mirror_half(rim))*scale, .081, .101, GLASS, OLD, .85, .011,
                 center=(0, .265*k), rise=.005)
        for s in (-1, 1):
            t.rib(np.array(rim)*[s*scale[0], k], [.011, .020, .017], .083, .122, GOLD, OLD)
            t.rib(bezier((.065, .067), (.160, .147), (.224, .224), (.195, .345), 8)*[s*scale[0], k],
                  [.004, .012, .004], .098, .115, GHOST, GLASS)
        sill = [(-.324, .438), (-.262, .386), (.262, .386), (.324, .438), (.29, .466), (-.29, .466)]
        t.tablet(np.array(sill)*[1, k], .078, .117, OLD, GOLD, [.92, .58], .014)
        t.rib([(-.294, .438*k), (0, .438*k), (.294, .438*k)], [.009, .015, .009], .11, .13)
        t.rib([(-.253, .39*k), (.253, .39*k)], .011, .103, .126, GOLD, OLD)
        for s in (-1, 1):
            t.gem(.275*s, .428*k, .023, .028, .110, .139, GOLD, 6)
        t.gem(0, .433*k, .06, .034, .103, .133, LEAD)
        t.gem(0, .433*k, .043, .025, .117, .139, GLASS)
    for s in (-1, 1):
        t.rib(bezier((.036, .034), (.112, .005), (.187, .008), (.248, 0), 6)*[s, 1],
              [.016, .005, .002], .079, .101, GOLD, OLD)
    mask = [(0, .029), (.044, .123), (.076, .101), (.087, .169), (.136, .153),
            (.131, .212), (.164, .201), (.144, .311), (.107, .350), (.060, .366), (0, .371)]
    t.tablet(mirror_half(mask), .098, .119, GHOST, GHOST, .87, .010, center=(0, .290), rise=.008)
    for s in (-1, 1):
        eye = np.array([(.024, .254), (.036, .275), (.082, .294), (.089, .267),
                        (.070, .219), (.046, .206), (.037, .230)])*[s, 1]
        t.tablet(eye, .114, .132, LEAD, GLASS, .84, .004)
        t.rib(bezier((.021, .263), (.051, .298), (.087, .286), (.108, .322), 5)*[s, 1],
              [.005, .012, .002], .116, .138, GHOST, GHOST)
    t.gem(0, .169, .015, .031, .113, .133, LEAD, 6)
    t.gem(0, .001, .061, .046, .096, .126, GOLD)
    t.gem(0, 0, .029, .036, .112, .137, GHOST)
    for x, y, size in [(.002, -.058, .013), (-.012, -.111, .018), (.009, -.174, .023),
                       (.066, -.201, .010), (-.061, -.152, .009)]:
        t.gem(x, y, size, size*1.47, .092, .124, GHOST)
    sand = [(.153, -.364), (.17, -.334), (.125, -.316), (.073, -.297),
            (.034, -.264), (0, -.231), (-.044, -.277), (-.124, -.315),
            (-.168, -.326), (-.16, -.363), (-.075, -.374), (.065, -.372)]
    t.tablet(np.array(sand)*[.75,1], .097, .119, GHOST, GHOST, .87, .01, center=(0, -.337), rise=.008)
    # A few grains spill sideways from the thread, recalling the disintegrating sail.
    for x, y, size in [(.039, -.244, .006), (.074, -.27, .009), (-.042, -.222, .006),
                       (-.097, -.274, .011), (-.124, -.251, .005)]:
        t.gem(x, y, size, size*1.2, .096, .121, GHOST)


def glb(carving):
    doc = {'asset': {'version': '2.0', 'generator': 'Secondhand Ghost / The Borrowed Hour'},
           'scene': 0, 'scenes': [{'nodes': [0]}],
           'nodes': [{'name': 'Stern_BorrowedHour', 'children': []}], 'meshes': [],
           'materials': [], 'bufferViews': [], 'accessors': []}
    binary = bytearray()

    def accessor(a, position=False):
        index = a.ndim == 1
        binary.extend(b'\0'*(-len(binary) % 4))
        doc['bufferViews'].append({'buffer': 0, 'byteOffset': len(binary), 'byteLength': a.nbytes,
                                   'target': 34963 if index else 34962})
        binary.extend(a.tobytes())
        entry = {'bufferView': len(doc['bufferViews'])-1, 'type': 'SCALAR' if index else 'VEC3',
                 'componentType': 5123 if index else 5126, 'count': len(a)}
        if position:
            entry.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        doc['accessors'].append(entry)
        return len(doc['accessors'])-1

    for i, ((name, tint, metal, rough), (p, n, f)) in enumerate(zip(FINISHES, carving.batches())):
        rgb = [(v/255+.055)/1.055 for v in bytes.fromhex(tint)]  # all channels above the sRGB toe
        pbr = {'baseColorFactor': [*[round(c**2.4, 7) for c in rgb], 1.0],
               'metallicFactor': metal, 'roughnessFactor': rough}
        doc['materials'].append({'name': name, 'alphaMode': 'OPAQUE', 'pbrMetallicRoughness': pbr})
        prim = {'attributes': {'POSITION': accessor(p, True), 'NORMAL': accessor(n)},
                'indices': accessor(f), 'material': i, 'mode': 4}
        key = 'Stern_Hour_' + name
        doc['nodes'][0]['children'].append(i+1)
        doc['nodes'].append({'name': key, 'mesh': i})
        doc['meshes'].append({'name': key, 'primitives': [prim]})
    binary.extend(b'\0'*(-len(binary) % 4))
    doc['buffers'] = [{'byteLength': len(binary)}]
    meta = json.dumps(doc, separators=(',', ':'), allow_nan=False).encode('ascii')
    meta += b' '*(-len(meta) % 4)
    return (struct.pack('<4sIII4s', b'glTF', 2, 28+len(meta)+len(binary), len(meta), b'JSON') + meta
            + struct.pack('<I4s', len(binary), b'BIN\0') + binary)


def main():
    carving = Carving()
    shrine(carving)
    rose(carving)
    hour(carving)
    count = sum(map(len, carving.faces))
    assert count < 5500
    data = glb(carving)
    (HERE/'24.glb').write_bytes(data)
    print('The Borrowed Hour /', count, 'triangles /', len(data), 'bytes')


if __name__ == '__main__':
    main()
