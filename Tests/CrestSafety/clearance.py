"""Closed triangle and segment tests in local metres. No geometry sampling."""
import numpy as np


def dot(a, b):
    return np.einsum('...i,...i->...', a, b)


def norm2(a):
    return dot(a, a)


def unit(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def point_dist2(tri, p):
    """If the orthogonal projection misses a face, its nearest point is on an edge."""
    a, b, c = tri.transpose(1, 0, 2)
    n = np.cross(b - a, c - a)
    e = np.roll(tri, -1, axis=1) - tri
    d = p - tri
    inside = (dot(np.cross(e, d), n[:, None]) >= 0).all(1)
    t = np.clip(dot(d, e) / norm2(e), 0, 1)
    edge = norm2(d - e * t[..., None]).min(1)
    return np.where(inside, dot(p - a, n)**2 / norm2(n), edge)


def distance(tri, start, end):
    """Minimum distance from a finite segment to a set of nondegenerate triangles."""
    p, q = np.asarray(start, float), np.asarray(end, float)
    d = q - p
    if not d.any():
        return np.sqrt(point_dist2(tri, p).min())
    a, b, c = tri.transpose(1, 0, 2)
    e, f, s = b - a, c - a, p - a
    h, k = np.cross(d, f), np.cross(s, e)
    det = dot(e, h)
    det[abs(det) < 1e-14] = np.nan
    u, v, t = dot(s, h) / det, dot(d, k) / det, dot(f, k) / det
    if ((u >= 0) & (v >= 0) & (u + v <= 1) & (t >= 0) & (t <= 1)).any():
        return 0.
    # Endpoint vs face, vertex vs segment, then the interior of two skew edges.
    best = min(point_dist2(tri, p).min(), point_dist2(tri, q).min())
    r = tri - p
    closest = np.clip(dot(r, d) / norm2(d), 0, 1)
    best = min(best, norm2(r - d * closest[..., None]).min())
    edge = np.roll(tri, -1, axis=1) - tri
    cross = np.cross(d, edge)
    det = norm2(cross)
    det[det == 0] = np.nan
    t = dot(np.cross(r, edge), cross) / det
    u = dot(np.cross(r, d), cross) / det
    interior = (t >= 0) & (t <= 1) & (u >= 0) & (u <= 1)
    return float(np.sqrt(min(best, (dot(r, cross)**2 / det)[interior].min(initial=np.inf))))


def packet_contact(tri, center, axis, radius, half_length):
    """Map the actual elongated sphere, including its rear half, to a unit ball."""
    n = unit(axis)
    delta = tri - center
    axial = dot(delta, n)[..., None] * n
    scaled = axial / half_length + (delta - axial) / radius
    return bool((point_dist2(scaled, np.zeros(3)) <= 1).any())


def intersects_prism(tri, low, high, extra=()):
    """Clip triangles against a closed box and optional planes n.p <= h (deck taper)."""
    candidates = tri[((tri.max(1) >= low) & (tri.min(1) <= high)).all(1)]
    planes = [*zip(np.eye(3), high), *zip(-np.eye(3), -np.asarray(low)), *extra]
    for face in candidates:
        polygon = list(face)
        for n, h in planes:
            clipped = []
            a = polygon[-1]
            for b in polygon:
                f, g = n @ a - h, n @ b - h
                if (f > 0) != (g > 0):
                    clipped.append(a + (b - a) * f / (f - g))
                if g <= 0:
                    clipped.append(b)
                a = b
            if not clipped:
                break
            polygon = clipped
        else:
            return True
    return False
