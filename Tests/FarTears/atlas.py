"""Register rest cloth in UV0, respecting repeated UVs, winding and named panels."""
import json

import numpy as np

from coverage_uv import summarize


ROOTS = ['Bow', 'Hull', 'Stern', 'Keel', 'Drive', 'ForeSail', 'AftSail']


def islands(faces, uv):
    # Shearwater's seven loose streamers reuse patches of the main panel UVs.
    # Split on *index* connectivity: a common position is not a common sheet.
    edges = {}
    for tri in faces.tolist():
        for i in tri:
            edges.setdefault(i, set()).update(tri)
    result = {}
    while edges:
        pending = {next(iter(edges))}
        group = set()
        while pending:
            vertex = pending.pop()
            group.add(vertex)
            pending.update(edges.pop(vertex) - group)
        bound = uv[list(group)]
        key = (*bound.min(axis=0), *bound.max(axis=0))
        assert key not in result, 'ambiguous UV islands'
        result[key] = np.flatnonzero(np.isin(faces[:, 0], list(group)))
    return dict(sorted(result.items()))


def cross(a, b):
    return a[..., 0] * b[..., 1] - a[..., 1] * b[..., 0]


def registration(uv, indices, n):
    """Barycentric interpolation at fixed subpixel UV addresses, once per island."""
    lo = uv.min(axis=(0, 1))
    hi = uv.max(axis=(0, 1))
    steps = np.maximum(16, np.ceil((hi-lo) * n)).astype(int)
    dx, dy = (hi-lo) / steps
    x = lo[0] + (np.arange(steps[0]) + .38196601125) * dx
    y = lo[1] + (np.arange(steps[1]) + .64142135624) * dy
    owner = np.full((len(y), len(x)), -1, np.int32)
    bary = np.empty((*owner.shape, 3))
    for face, corners in zip(indices, uv):
        xl, xr = np.searchsorted(x, [corners[:, 0].min(), corners[:, 0].max()])
        yl, yr = np.searchsorted(y, [corners[:, 1].min(), corners[:, 1].max()])
        a, b, c = corners
        ab, ac = b-a, c-a
        u = x[None, xl:xr] - a[0]
        v = y[yl:yr, None] - a[1]
        d = cross(ab, ac)
        p = (u * ac[1] - v * ac[0]) / d
        q = (ab[0] * v - ab[1] * u) / d
        keep = (p >= 0) & (q >= 0) & (p + q <= 1)
        target = owner[yl:yr, xl:xr]
        assert np.all(target[keep] < 0), 'overlapping UV sheets not separated'
        target[keep] = face
        bary[yl:yr, xl:xr][keep] = np.stack((1-p[keep]-q[keep], p[keep], q[keep]), axis=1)
    valid = owner >= 0
    return valid.ravel(), owner[valid], bary[valid], dx * dy


def fraction_port(x):
    # Exact area ratio for a triangle clipped by ship-local X = 0.
    a, b, c = np.sort(x).T
    out = (c <= 0).astype(float)
    single = (a < 0) & (b >= 0) & (c > 0)
    pair = (b < 0) & (c > 0)
    out[single] = a[single]**2 / ((b-a)[single] * (c-a)[single])
    out[pair] = 1 - c[pair]**2 / ((c-a)[pair] * (c-b)[pair])
    return out


class Panel:
    def __init__(self, scf, glb, n):
        assert scf['root'] == glb['root'] and scf['root'] in ROOTS[5:]
        self.zone = ROOTS.index(scf['root'])
        # Prove both runtime loads have exactly the same static surface. Undo
        # GLB handedness and winding, check the single-precision V flip forward.
        p = np.float32(glb['p']) * [-1., 1., 1.]
        uv = np.float32(scf['uv'])
        f = np.array(glb['f']).reshape(-1, 3)[:, [0, 2, 1]]
        assert np.array_equal(p, np.float32(scf['p']))
        assert np.array_equal(f.ravel(), scf['f'])
        assert np.array_equal(np.column_stack((uv[:, 0], 1-uv[:, 1])), np.float32(glb['uv']))
        assert np.isfinite(p).all() and uv.min() == 0 and uv.max() == 1
        assert f.min() >= 0 and f.max() < len(p)
        uv = uv.astype(float)
        a, b, c = uv[f].transpose(1, 0, 2)
        determinant = cross(b-a, c-a)
        front, back = np.flatnonzero(determinant > 0), np.flatnonzero(determinant < 0)
        assert len(front) == len(back) == len(f)//2
        assert np.array_equal(p[f[front]], p[f[back][:, [0, 2, 1]]])
        assert np.array_equal(uv[f[front]], uv[f[back][:, [0, 2, 1]]])
        self.faces = np.stack((front, back), axis=1)
        self.tri = p[f]
        self.area = np.linalg.norm(np.cross(self.tri[:, 1]-self.tri[:, 0], self.tri[:, 2]-self.tri[:, 0]), axis=1) / 2
        assert self.area.min() > 0
        self.port = fraction_port(self.tri[:, :, 0])
        self.facing = np.sign(determinant)
        self.bounds = p.min(axis=0), p.max(axis=0)
        self.footprint = {}
        samples, positions, weights = [], [], []
        for key, idx in islands(f[front], uv).items():
            valid, owner, bary, cell = registration(uv[f[front[idx]]], idx, n)
            self.footprint[key] = np.packbits(valid)
            samples.append(owner)
            selected = front[owner]
            positions.append(np.einsum('ni,nij->nj', bary, self.tri[selected]))
            weights.append(cell * 2 * self.area[selected] / determinant[selected])
        self.sample = np.concatenate(samples)
        self.xyz = np.concatenate(positions)
        self.weight = np.concatenate(weights)
        assert len(np.unique(self.sample)) == len(front), 'raise UV resolution: missed triangle'
        assert abs(self.weight.sum() / self.area[front].sum() - 1) < .01
        # Keep shader arithmetic in GLB coordinates (X is reflected, sin is odd).
        self.buffer = np.ascontiguousarray(self.xyz.T, dtype=np.float32)
        x, y, z = self.buffer
        self.ragged = .12 * np.sin(-x*8.5) * np.cos(y*13.) + .072 * np.sin(z*15.2)

    def discard(self, at, radius):
        lo, hi = self.bounds
        if np.any(at < lo-radius-.193) or np.any(at > hi+radius+.193):
            return None
        x, y, z = self.buffer
        d = np.sqrt((x-at[0])**2 + (y-at[1])**2 + (z-at[2])**2) + self.ragged - radius
        idx = np.flatnonzero(d < 0)
        if len(idx):
            return idx, self.xyz[idx], self.weight[idx]
        return None

    def native(self, removed):
        # Distinct front/back addresses: duplicated skins are not OR'ed into one
        # artificial hole. Area is per material face averaged over the two sides.
        mask = np.zeros(len(self.area), bool)
        mask[removed] = True
        indices = np.flatnonzero(mask[self.faces][self.sample])
        cells = indices // 2
        return indices, self.xyz[cells], self.weight[cells] / 2


def read_tier(out, code, tier, n):
    raw = {kind: json.loads((out / f'{code}-{tier}-{kind}.json').read_bytes()) for kind in ('scf', 'glb')}
    panels = {}
    for kind, data in raw.items():
        assert data['names'] == ROOTS
        panels[kind] = {m['name']: m for m in data['panels']}
        assert len(panels[kind]) == len(data['panels'])
    assert panels['scf'].keys() == panels['glb'].keys()
    atlas = {name: Panel(meta, panels['glb'][name], n) for name, meta in panels['scf'].items()}
    assert {m.zone for m in atlas.values()} == {5, 6}
    return atlas, {kind: data['cuts'] for kind, data in raw.items()}


def register(near, far):
    assert near.keys() == far.keys(), 'missing curtain'
    for name, a in near.items():
        b = far[name]
        assert a.zone == b.zone and a.footprint.keys() == b.footprint.keys(), name
        assert all(np.array_equal(v, b.footprint[k]) for k, v in a.footprint.items()), name
        assert len(a.xyz) == len(b.xyz)


def measure(atlas, kind, cut, zone):
    if kind == 'glb':
        at = np.float32(cut['anchor'])
        masks = {}
        for name, panel in atlas.items():
            if panel.zone == zone:
                mask = panel.discard(at, np.float32(cut['radius']))
                if mask is not None:
                    masks[name] = mask
        result = summarize(masks)
        result['front'] = result['back'] = result['through'] = result['area']
        result['through_port'] = result['port']
        return result
    # Native triangles give exact areas, centroids and half-space fractions.
    # UV rasterization is only needed for the overlap between tessellations.
    masks, areas = {}, {}
    port = front = back = through = through_left = 0.
    moment = np.zeros(3)
    for name, removed in cut['removed'].items():
        panel = atlas[name]
        assert panel.zone == zone
        if not removed:
            continue
        masks[name] = panel.native(removed)
        w = panel.area[removed]
        front += float(w[panel.facing[removed] > 0].sum())
        back += float(w[panel.facing[removed] < 0].sum())
        paired = np.isin(panel.faces, removed).all(axis=1)
        both = panel.faces[paired, 0]
        through += float(panel.area[both].sum())
        through_left += float((panel.area[both] * panel.port[both]).sum())
        areas[name] = float(w.sum()/2)
        moment += (panel.tri[removed].mean(axis=1) * w[:, None]).sum(axis=0) / 2
        port += float((panel.port[removed] * w).sum()) / 2
    area = sum(areas.values())
    return dict(masks=masks, area=area, panel=max(areas, key=areas.get, default=None), areas=areas,
                xyz=(moment/area).tolist() if area else None, port=port/area if area else 0.,
                starboard=(area-port)/area if area else 0., front=front, back=back, through=through,
                through_port=through_left/through if through else None)
