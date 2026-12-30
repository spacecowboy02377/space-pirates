"""Thin the actual UV lattice without filling a single cut-out cell."""
from fleet import np, pieces


def runs(row):
    return np.flatnonzero(np.diff(np.r_[False, row, False])).reshape(-1, 2)


def knots(last, step):
    return np.rint(np.linspace(0, last, int(np.ceil(last / step))+1)).astype(int)


def zipper(bottom, top, y0, y1, grid):
    # Adjacent strips can have different interior cuts but must share every edge knot.
    i = j = 0
    while i+1 < len(bottom) or j+1 < len(top):
        a = grid[y0,bottom[i]]
        c = grid[y1,top[j]]
        if j+1 == len(top) or (i+1 < len(bottom) and bottom[i]+bottom[i+1] <= top[j]+top[j+1]):
            i += 1
            yield a, grid[y0,bottom[i]], c
        else:
            j += 1
            yield a, grid[y1,top[j]], c


def simplify(uv, faces, step):
    xs, x = np.unique(uv[:,0], return_inverse=True)
    ys, y = np.unique(uv[:,1], return_inverse=True)
    nx, ny = len(xs)-1, len(ys)-1
    grid = np.full((ny+1,nx+1), -1, dtype=int)
    grid[y,x] = np.arange(len(uv))
    cells = np.zeros((ny,nx), dtype=bool)
    cells[y[faces].min(1),x[faces].min(1)] = True
    assert int(cells.sum())*2 == len(faces)
    # Every occupancy change (torn leech, holes, Ghost's digital fringes) is a hard stop.
    changes = np.flatnonzero((cells[:-1]!=cells[1:]).any(1))+1
    rows = np.unique(np.r_[knots(ny,step[1]), changes])
    stations = []
    for y0 in rows:
        extra = [runs(cells[j]).ravel() for j in (y0-1,y0) if 0<=j<ny]
        stations.append(np.unique(np.concatenate([knots(nx,step[0]), *extra])))
    output = []
    for y0,y1,lo,hi in zip(rows, rows[1:], stations, stations[1:]):
        for a,b in runs(cells[y0]):
            output.extend(zipper(lo[(lo>=a)&(lo<=b)], hi[(hi>=a)&(hi<=b)], y0,y1,grid))
    result = np.asarray(output, np.int32)
    assert result.min() >= 0
    return result


def cloth(batch, row):
    _, name, _, p, _, uv, _, f = row
    if name.startswith('Colours_'):
        stride = (4,3)
    elif 'Wing' in name:
        stride = (3,2)
    elif name in ('Curtain_SunShred','Curtain_AmberKnife') or len(p)>1800:
        stride = (5,3)
    else:
        stride = (3,2)
    chunks = list(pieces(f))
    for (front, triangles), (back, rev) in zip(chunks[::2], chunks[1::2], strict=True):
        assert np.array_equal(p[front],p[back]) and np.array_equal(uv[front],uv[back])
        assert np.array_equal(triangles[:,[0,2,1]],rev)
        # Detached Shearwater streamers are very small but read clearly in profile.
        if len(p)>1800 and len(chunks)==2:
            # Ghost has broken left/right edges but long clear vertical strips. Sweep in V.
            reduced = simplify(uv[front][:,::-1],triangles,(3,4))[:,[0,2,1]]
        else:
            reduced = simplify(uv[front],triangles, stride if len(triangles)>30 else (3,2))
        used, indices = np.unique(reduced, return_inverse=True)
        for reverse in (False,True):
            batch.add(p[front][used], uv[front][used], indices.reshape(-1,3), reverse)
