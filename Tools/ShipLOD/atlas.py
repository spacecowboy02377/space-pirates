"""Project the exterior's own trim, ports, gallery windows and deck onto its retained skin."""
from fleet import np, Image, bitmap, png
from raster import raster, merge

# Half-pixel guard plus margin for mips. Rows: starboard, port, deck, transom. End strip: swatches.
WIDTH, HEIGHT, BAND = 384, 512, 120
VIEWS = ('right', 'left', 'top', 'back')


def project(p, view):
    x, y, z = p.T
    a, b, depth, winding = {
        'right': (z-6, 3-y, x, 1),
        'left': (z-6, 3-y, -x, -1),
        'top': (z-6, x, y, 1),
        'back': (x, 3-y, -z, 1),
    }[view]
    return np.column_stack((WIDTH/2 + 5.6*a, BAND/2 + 5.6*b, depth)), winding


def uv_for(p, source, material, view):
    if view:
        projected, _ = project(p, view)
        x, y = projected[:,:2].T
        return np.column_stack((x/WIDTH, 1-(BAND*VIEWS.index(view)+y)/HEIGHT))
    # Remap the local UV patch into one solid atlas chip. Keep a non-zero basis for normal maps.
    lo = source.min(0)
    span = np.maximum(np.ptp(source, axis=0), 1.e-7)
    u, v = ((source-lo)/span-.5).T
    return np.column_stack(((16+32*material+u*6)/WIDTH,(16+v*6)/HEIGHT))


def bake(materials, parts):
    p, faces, mid = merge([r for r in parts if r[0] in ('Hull','Bow','Stern')])
    palette = np.rint(np.asarray([m[1] for m in materials[:10]])*255).astype(np.uint8)
    atlas = np.zeros((HEIGHT,WIDTH,3),np.uint8)
    for i, rgb in enumerate(palette):
        atlas[-32:, i*32:(i+1)*32] = rgb
    ss = 3
    for j, view in enumerate(VIEWS):
        q, winding = project(p, view)
        px, tri, _ = raster(q*ss, faces, WIDTH*ss, BAND*ss, winding)
        image = np.zeros((BAND*ss,WIDTH*ss,4), np.uint8)
        image.reshape(-1,4)[px,:3] = palette[mid[tri]]
        image.reshape(-1,4)[px,3] = 255
        # Downsample before extending edge colours so fine detail doesn't widen into the margins.
        tile = np.asarray(Image.fromarray(image).resize((WIDTH,BAND),Image.Resampling.BOX)).copy()
        for _ in range(7):
            opaque = tile[:,:,3]>0
            for axis in (0,1):
                for sign in (-1,1):
                    take = (~opaque) & np.roll(opaque,sign,axis)
                    tile[take] = np.roll(tile,sign,axis)[take]
        atlas[j*BAND:(j+1)*BAND] = tile[:,:,:3]
    return png(Image.fromarray(atlas))


def distant_canvas(name, source):
    size = {'flag': (64,44), 'silk':(128,96), 'great':(192,128)}[name]
    return png(bitmap(source).resize(size,Image.Resampling.LANCZOS))
