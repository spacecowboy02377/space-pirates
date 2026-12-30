"""Mesh-space reduction for Shipyard's hard-seamed lofts, swept profiles and fittings."""
from fleet import np, pieces
from atlas import uv_for
from forge import grid


def subsample(rows, tolerance):
    """Douglas-Peucker on a swept surface, bounding error on every retained generator."""
    keep = [0, len(rows)-1]
    todo = [tuple(keep)]
    while todo:
        a, b = todo.pop()
        if b <= a+1:
            continue
        delta = rows[b]-rows[a]
        points = rows[a+1:b]-rows[a]
        t = np.clip((points*delta).sum(2) / np.maximum((delta*delta).sum(1),1.e-15), 0, 1)
        d = points-t[:,:,None]*delta
        errors = (d*d).sum(2).max(1)
        k = errors.argmax()
        if errors[k] > tolerance*tolerance:
            split = int(a+1+k)
            todo.extend(((a, split), (split,b)))
            keep.append(split)
    return sorted(keep)


def spokes(n, r):
    count = 3 if r<.12 else 4 if r<.38 else 6 if r<.85 else 8 if r<1.28 else 10
    return np.rint(np.linspace(0, n, min(count,n)+1)).astype(int)


def sweep_filter(design, group, mat, centers, radius):
    # Radius and extent are measured on actual rings, never on world-aligned boxes alone.
    length = np.linalg.norm(np.ptp(centers,axis=0))
    r = radius.max()
    ring = length<.3 and np.linalg.norm(centers[0]-centers[-1])<1.e-4 and len(centers)>2
    if group.endswith('Sail'):
        if ring:
            return r>=1.35 or 1.07<r<1.12  # upper rails of large and small baskets
        if mat=='inset' and len(centers)>10 and r<.036:
            return False  # thread-sized parallel seams already on the painted fabric
        if r<.03 and length<2.4:
            return False
        if mat=='inset' and r<.07 and length<1.6:
            return False
        return length>1.03 or r>.43 or (r>.12 and centers[:,1].max()>18)
    if group=='Drive':
        if ring:
            return (mat=='flux' and r>.8) or (mat=='brass' and centers[:,2].mean()<-20.8)
        return r>.25
    if group=='Keel':
        if ring:
            return False
        if design in (2,10) and length>6:
            return mat=='brass' or (mat=='iron' and np.abs(centers[:,0]).max()>2.25) or r>.25
        return r>.25
    if mat=='ion':
        return True
    if ring:
        return False
    x,y,z = centers.mean(axis=0)
    if design==24 and group=='Stern' and z<-20 and y<9.5 and mat=='brass':
        return False  # flush transom scrolling is in the rear bake
    if group=='Bow' and centers[:,2].max()>19.7:
        # Keep outside of Silk Knife's reverse curl; the two interior billets are occluded.
        if design==5 and len(centers)==49 and mat!='iron':
            return False
        return r>.115 or (length>3 and r>.065)
    if group=='Stern' and y>7.4:
        return r>.28 or (length>1.45 and r>.105) or length>5
    if y>1.99 and length>5:
        return r>=.073  # long rails and cornices
    if y>=2.15:
        return (r>.145 and length>1.1) or (r>.097 and length>.36 and z>-11.1)
    if design==5 and mat=='iron' and r>.2 and length>2:
        return True
    # Retain the projecting batteries and angled nozzles; recessed ports are in the bake.
    return r>.64 or (r>.44 and length>.65 and design!=24)


def sweep(out, design, group, mat, slot, p, uv, cols):
    rings = p.reshape(-1,cols,3)
    centers = rings[:,:-1].mean(1)
    radius = np.linalg.norm(rings[:,0]-centers,axis=1)
    # The two exposed gun decks on 10 and the upper bank on 24 project beyond the skin.
    # Use a single taper and cap instead of four rings, rim wire and an interior bore.
    if (design in (10,24) and group in ('Hull','Bow','Stern') and mat=='iron'
            and rings.shape[:2]==(4,11) and .26<radius.max()<.50):
        ids = [0,2,5,8,10]
        pts = rings[[0,-1]][:,ids].reshape(-1,3)
        tex = uv.reshape(-1,cols,2)[[0,-1]][:,ids].reshape(-1,2)
        grid(out,pts,uv_for(pts,tex,slot,None),len(ids),wrap=True)
        cap = pts[-5:-1]
        out.add(cap,uv_for(cap,None,slot,'left' if cap[0,0]<0 else 'right'),[(0,1,2),(0,2,3)])
        return
    closed = np.linalg.norm(centers[0]-centers[-1])<1.e-4
    torus = closed and np.linalg.norm(np.ptp(centers,axis=0))<.3
    # A closed cornice follows the whole roof, unlike a torus with a stationary axis.
    if group=='Stern' and closed and not torus and radius.max()<.15 and centers[:,1].mean()<7.6:
        return
    if not sweep_filter(design,group,mat,centers,radius):
        return
    around = spokes(cols-1,radius.max())
    long_line = group.endswith('Sail') and np.ptp(centers,axis=0).max()>6 and not torus
    if long_line and (cols==12 or (cols<=6 and mat=='iron')):
        around = np.arange(cols)  # mast taper and load-bearing shrouds at grazing incidence
    rings = rings[:,around]
    tolerance = .042 if long_line else .095 if group.endswith('Sail') or mat=='ion' else .135
    if torus:
        # One triangular wire section, not five or six nearly coincident loops.
        along = np.rint(np.linspace(0,len(rings)-1,4)).astype(int)
    else:
        along = subsample(rings,tolerance)
    pts = rings[along].reshape(-1,3)
    tex = uv.reshape(-1,cols,2)[:,around][along].reshape(-1,2)
    if out.finish_id=='laminate':
        painted = design==5 and mat=='iron' and radius.max()<.24 and group in ('Bow','Hull','Stern')
        view = ('left' if centers[0,0]<0 else 'right') if painted else None
        tex = uv_for(pts,tex,slot,view)
    grid(out,pts,tex,len(around),wrap=True)


def face_filter(design,group,mat,p,fan):
    """Returns None to strip, a projection for architectural surfaces, or '' for flat trim."""
    x,y,z = p.mean(0)
    width,height,length = np.ptp(p,axis=0)
    if group.endswith('Sail'):
        if not fan:
            return '' if height>.15 else None  # detached digital cells
        return '' if max(width,length)>1.55 else None
    if group=='Drive':
        if design==24:
            # Keep all aperture faces, including all six inset ion slats. Lose rim bevels.
            if fan:
                return '' if p[0,2] < -20.01 else None
            return '' if max(width,height)>1.2 and length>.08 else None
        if fan:
            return '' if mat in ('ion','flux','iron') and max(width,height)>.48 else None
        return '' if mat in ('iron','brass') and height>.45 else None
    if group=='Keel':
        if design==24 and fan and max(width,length)>1:
            return ''
        return None
    if fan:
        if group=='Stern' and mat=='iron' and height<.001 and width>5 and length>4:
            return ''
        if mat=='ion' or (mat=='iron' and max(length,height)>1.12 and y<1.9 and design!=24):
            return ''
        if y>7.0 and max(length,width)>2:
            return 'top' if height<.02 else ''
        if mat=='inset' and width>5 and length>4:
            return 'top'
        return None
    if mat=='deck':
        return None  # the adjacent continuous deck lid gets the projected plank texture
    if group=='Bow' and z>20 and mat in ('shell','blade','brass'):
        return ''
    if mat=='iron' and height<.001 and abs(y-1.957)<.002:
        return 'top'
    if mat=='iron' and (abs(abs(z)-7)<.005 or abs(abs(z)-20)<.005) and length<.002:
        return 'back' if z<-19 else ''
    if mat=='iron' and y<0 and x*x<.0001:
        return ''
    if group=='Stern' and height>1.45 and max(length,width)>1.0:
        if width>length and z<-17:
            return 'back'
        if length>=width*.96:
            return 'left' if x<0 else 'right'
        return ''
    if 2<=y<4.5 and length>.62 and height>.22 and mat in ('shell','inset'):
        return 'left' if x<0 else 'right'
    if max(length,width)>2.3 and (height>.11 or y>3):
        return ''
    return None


def rail_strip(out, quads):
    # Sheer is smooth at this scale. Join adjacent quads at identical source points.
    quads.sort(key=lambda q:q[0][0,2])
    vertices = [q[0][[0,3]] for q in quads] + [quads[-1][0][[1,2]]]
    assert all(np.array_equal(q[0][[1,2]],next_pair) for q,next_pair in zip(quads,vertices[1:]))
    rail = np.asarray(vertices)
    pts = rail[subsample(rail,.058)].transpose(1,0,2).reshape(-1,3)
    view = 'left' if pts[0,0]<0 else 'right'
    grid(out,pts,uv_for(pts,None,None,view),len(pts)//2,reverse=quads[0][1])


def rigid(out, design, mat, row):
    group, _, slot, p, normals, uv, _, faces = row
    if mat=='deck':
        return
    rails = {}
    for span, f in pieces(faces):
        pts, tex = p[span],uv[span]
        cols = int(f[0].max())-1
        fan = len(f)>2 and np.all(f[:,0]==0)
        if len(f)==2 or fan:
            if (len(f)==2 and group in ('Bow','Hull','Stern') and mat in ('shell','inset')
                    and np.all(pts[:2,1]==2) and np.all(pts[2:,1]>2) and pts[1,2]>pts[0,2]):
                reverse = f[0,1]>f[0,2]
                rails.setdefault((pts[0,0]<0,reverse),[]).append((pts,reverse))
                continue
            if group=='Keel' and fan and design==24 and normals[span][0,1]>0:
                continue
            if group=='Drive' and fan and design==24 and normals[span][0,2]>0:
                continue  # back faces sit entirely inside the transom
            view = face_filter(design, group, mat, pts, fan)
            if view is None:
                continue
            if fan and not (design==24 and group in ('Drive','Keel')):
                radius = np.linalg.norm(pts[1]-pts[0])
                ids = spokes(len(pts)-1,radius)[:-1]+1
                sel = np.r_[0,ids]
                pts,tex = pts[sel],tex[sel]
                edge = np.arange(1,len(pts))
                if f[0,1]>f[0,2]:
                    edge = edge[::-1]
                f = np.column_stack((np.zeros(len(edge),int),edge,np.roll(edge,-1)))
        elif np.linalg.norm(pts[0]-pts[cols-1])<1.e-4:
            sweep(out,design,group,mat,slot,pts,tex,cols)
            continue
        elif cols>2:
            # On the continuous loft remove only interpolated stations; never move break planes.
            strip = pts.reshape(2,cols,3)
            stations = subsample(strip.transpose(1,0,2),.0001)
            pts = strip[:,stations].reshape(-1,3)
            tex = uv_for(pts,None,slot,'left' if pts[0,0]<0 else 'right')
            grid(out,pts,tex,len(stations),reverse=f[0,1]>f[0,2])
            continue
        else:
            view = 'back'
        if out.finish_id=='laminate':
            tex = uv_for(pts,tex,slot,view)
        out.add(pts,tex,f)
    for quads in rails.values():
        rail_strip(out,quads)
