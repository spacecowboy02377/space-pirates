"""Read Shipyard's actual runtime payloads, never execute the art build."""
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path
import sys

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
YARD = ROOT / 'Art/Shipyard'
sys.dont_write_bytecode = True  # no __pycache__ under Shipyard
sys.path.insert(0, str(YARD))
from exchange import parse_fleet, parse_glb
from forge import DEST, PARTS, NAMES
from hull import STATIONS


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


@dataclass
class Cap:
    center: np.ndarray
    direction: np.ndarray
    rim: np.ndarray

    @property
    def radius(self):
        return np.linalg.norm(self.rim - self.center, axis=1).mean()


@dataclass
class Mesh:
    group: str
    name: str
    p: np.ndarray
    n: np.ndarray
    uv: np.ndarray
    f: np.ndarray

    @cached_property
    def caps(self):
        # forge.fan emits a hub shared by >=5 triangles and a closed rim.
        # Quads and the continuous revolve/grid sides don't share such hubs.
        hubs = np.where(np.bincount(self.f[:, 0]) >= 5)[0]
        result = []
        for hub in hubs:
            edges = self.f[self.f[:, 0] == hub, 1:]
            require(np.array_equal(np.sort(edges[:, 0]), np.sort(edges[:, 1])),
                    self.name + ': non-closed fan')
            result.append(Cap(self.p[hub], self.n[hub], self.p[edges[:, 0]]))
        return result


class Surface:
    """Nearest two-sided mesh hit on a short segment, including edge contacts."""
    def __init__(self, meshes):
        meshes = list(meshes)
        self.triangles = np.concatenate([m.p[m.f] for m in meshes])
        self.ends = np.cumsum([len(m.f) for m in meshes])
        self.names = [m.name for m in meshes]
        self.lo = self.triangles.min(axis=1).T.copy()
        self.hi = self.triangles.max(axis=1).T.copy()

    def first(self, origin, direction, length):
        end = origin + direction * length
        low, high = np.minimum(origin, end) - 1e-7, np.maximum(origin, end) + 1e-7
        mask = (self.hi[0] >= low[0]) & (self.lo[0] <= high[0])
        for j in (1, 2):
            mask &= (self.hi[j] >= low[j]) & (self.lo[j] <= high[j])
        indices = np.flatnonzero(mask)
        a, b, c = self.triangles[indices].transpose(1, 0, 2)
        # Möller–Trumbore on the small set of overlapping triangle AABBs.
        e, f, d = b - a, c - a, origin - a
        h, q = np.cross(direction, f), np.cross(d, e)
        det = np.einsum('ij,ij->i', e, h)
        det[np.abs(det) < 1e-12] = np.nan
        u = np.einsum('ij,ij->i', d, h) / det
        v = (q @ direction) / det
        t = np.einsum('ij,ij->i', f, q) / det
        inside = (u >= -1e-7) & (v >= -1e-7) & (u + v <= 1 + 1e-7) & (t >= 0) & (t <= length)
        if not inside.any():
            return np.inf, None
        i = np.argmin(np.where(inside, t, np.inf))
        return t[i], self.names[np.searchsorted(self.ends, indices[i], side='right')]


def load(key):
    """Only accept identical, untransformed SCF2 and X-reflected GLB batches."""
    raw = (DEST / (key + '.bytes')).read_bytes()
    require(raw[:4] == b'SCF2' and int.from_bytes(raw[4:8], 'little') == int(key), key + ': SCF2 id')
    _, blocks = parse_fleet(raw)
    doc, glb = parse_glb((YARD / 'Web' / (key + '.glb')).read_bytes())
    scene = doc['scenes'][doc['scene']]
    require(scene['name'] == NAMES[int(key)], key + ': scene')
    groups = {}
    for i in scene['nodes']:
        root = doc['nodes'][i]
        for child in root['children']:
            node = doc['nodes'][child]
            groups[node['mesh']] = root['name'], node['name']
    require(all(not {'translation', 'scale', 'rotation', 'matrix'}.intersection(node)
                for node in doc['nodes']), key + ': non-identity transform')
    result = {}
    for i, (scf, web) in enumerate(zip(blocks, glb, strict=True)):
        group, name, _, p, n, uv, _, faces = scf
        wp, wn, wuv, _, wf = web
        require(groups[i] == (group, name) and doc['meshes'][i]['name'] == name and name not in result,
                key + ': hierarchy mismatch: ' + name)
        require(np.array_equal(wp * [-1, 1, 1], p) and np.array_equal(wn * [-1, 1, 1], n)
                and np.array_equal(wf[:, [0, 2, 1]], faces) and np.array_equal(wuv[:, 0], uv[:, 0])
                and np.array_equal(wuv[:, 1], 1 - uv[:, 1]), key + ': GLB/SCF2 mismatch: ' + name)
        result[name] = Mesh(group, name, p.astype(float), n.astype(float), uv.astype(float), faces)
    require(set(PARTS) == {m.group for m in result.values()}, key + ': damage roots')
    return result
