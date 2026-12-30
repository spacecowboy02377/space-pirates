"""Single-process CPU orthographic triangle rasterizer. Screen y down, depth toward eye."""
from fleet import np


def raster(pos, triangles, width, height, winding=1):
    # Winding = sign of dot(cross(screen right, screen down), toward viewer).
    # Bound memory by total candidate samples, not triangle count.
    xyz = pos[triangles].astype(float)
    a, b, c = xyz.transpose(1, 0, 2)
    e = b-a
    h = c-a
    det = e[:,0]*h[:,1] - e[:,1]*h[:,0]
    limit = (width, height)
    low = np.clip(np.ceil(xyz[:,:,:2].min(axis=1)-.5), 0, limit).astype(int)
    end = np.clip(np.floor(xyz[:,:,:2].max(axis=1)+.5), 0, limit).astype(int)
    dx, dy = (end-low).T
    keep = np.flatnonzero((det*winding > 1e-10) & (dx>0) & (dy>0))
    counts = (dx*dy)[keep]
    ends = np.cumsum(counts)
    depth = np.full(width*height, -np.inf)
    index = np.full(width*height, -1, dtype=np.int32)
    for start in range(0, int(ends[-1]) if len(ends) else 0, 420000):
        sample = np.arange(start, min(start+420000, int(ends[-1])))
        row = np.searchsorted(ends, sample, side='right')
        local = sample - ends[row] + counts[row]
        tri = keep[row]
        y, x = np.divmod(local, dx[tri])
        x += low[tri,0]
        y += low[tri,1]
        sx, sy = x+.5-a[tri,0], y+.5-a[tri,1]
        u = (sx*h[tri,1]-sy*h[tri,0])/det[tri]
        v = (sy*e[tri,0]-sx*e[tri,1])/det[tri]
        inside = (u>=-1.e-9) & (v>=-1.e-9) & (u+v<=1.000000001)
        tri, u, v = tri[inside], u[inside], v[inside]
        px = y[inside]*width + x[inside]
        z = a[tri,2] + e[tri,2]*u + h[tri,2]*v
        np.maximum.at(depth, px, z)
        visible = depth[px] == z
        index[px[visible]] = tri[visible]
    pixels = np.flatnonzero(index>=0)
    i = index[pixels]
    y, x = np.divmod(pixels, width)
    sx, sy = x+.5-a[i,0], y+.5-a[i,1]
    u = (sx*h[i,1]-sy*h[i,0])/det[i]
    v = (sy*e[i,0]-sx*e[i,1])/det[i]
    return pixels, i, np.column_stack((1-u-v, u, v))


def merge(parts):
    positions, faces, material = [], [], []
    offset = 0
    for group, name, m, p, n, uv, t, f in parts:
        positions.append(p)
        faces.append(f.astype(np.int32)+offset)
        material.append(np.full(len(f), m, np.int32))
        offset += len(p)
    return np.vstack(positions), np.vstack(faces), np.concatenate(material)
