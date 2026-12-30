"""Off-line visual acceptance: rasterize exported near and far triangles, not source art."""
import json
import hashlib
from pathlib import Path
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[2]/'Tools/ShipLOD'))
from fleet import ART, DEST, YARD, NAMES, pair, np, bitmap, Image
from raster import merge, raster
from PIL import ImageDraw, ImageFont

VIEWS = {
    'Starboard': (1,0,0), 'Bow': (0,0,1), 'Stern': (0,0,-1), 'Deck': (0,1,0),
    'Chase': (.66,.46,-1), 'Port bow': (-1,.35,.68), 'Keel': (.16,-1,.28),
    'Port': (-1,0,0), 'Low quarter': (-.85,-.28,-1),
}
SIZES = (170,128,80)
SS = 4
BG = (12,22,37)


def sample(image, uv):
    h,w = image.shape[:2]
    x = np.clip(uv[:,0]*w-.5,0,w-1)
    y = np.clip((1-uv[:,1])*h-.5,0,h-1)
    i,j = x.astype(int),y.astype(int)
    ii,jj = np.minimum(i+1,w-1),np.minimum(j+1,h-1)
    u,v = (x-i)[:,None],(y-j)[:,None]
    return (image[j,i]*(1-u)+image[j,ii]*u)*(1-v)+(image[jj,i]*(1-u)+image[jj,ii]*u)*v


def frame(direction, p):
    eye = np.asarray(direction)/np.linalg.norm(direction)
    right = np.cross(eye, [0,1,0] if abs(eye[1])<.99 else [-1,0,0])
    right /= np.linalg.norm(right)
    down = np.cross(eye,right)
    matrix = np.column_stack((right,down,eye))
    bounds = p @ matrix[:,:2]
    center = (bounds.max(0)+bounds.min(0))*.5
    return matrix, center, np.ptp(bounds,axis=0).max()


class Model:
    def __init__(self,key,distant):
        mats, parts, _, sizes = pair(key,distant)
        fleet, web = (ART/'Fleet', ART/'Web') if distant else (DEST, YARD/'Web')
        self.p,self.f,self.mat = merge(parts)
        self.uv = np.vstack([r[5] for r in parts])
        self.n = np.vstack([r[4] for r in parts])
        self.is_sail = np.concatenate([np.full(len(r[-1]),r[1].startswith('Curtain_')) for r in parts])
        self.maps = {}
        self.rgb = np.asarray([m[1] for m in mats])*255
        texels = 0
        for i,m in enumerate(mats):
            if m[-1]:
                im = bitmap(m[-1])
                texels += im.width*im.height
                # A common upper sampling limit for cloth at this proof resolution.
                if m[0]=='cloth':
                    im.thumbnail((256,192),Image.Resampling.LANCZOS)
                self.maps[i] = np.asarray(im)
        self.stats = dict(triangles=len(self.f),vertices=len(self.p),draws=len(parts),
                          scf2_bytes=sizes[0],glb_bytes=sizes[1],
                          scf2_sha256=hashlib.sha256((fleet/(key+'.bytes')).read_bytes()).hexdigest(),
                          glb_sha256=hashlib.sha256((web/(key+'.glb')).read_bytes()).hexdigest(),
                          mesh_bytes=sum(48*len(r[3])+r[-1].nbytes for r in parts),
                          rgba8_base_bytes=4*texels,
                          bounds_m=np.round(np.array([self.p.min(0),self.p.max(0)],float),5).tolist())

    def render(self, view):
        matrix,center,extent = view
        projected = self.p @ matrix
        side = (SIZES[0]+10)*SS
        projected[:,:2] = (projected[:,:2]-center)*(SIZES[0]*SS/extent) + side/2
        px,ix,w = raster(projected, self.f, side,side)
        tri = self.f[ix]
        materials = self.mat[ix]
        rgb = self.rgb[materials].copy()
        uv = np.einsum('ij,ijk->ik',w,self.uv[tri])
        for slot,tex in self.maps.items():
            mask = materials==slot
            rgb[mask] *= sample(tex, uv[mask])/255
        normal = np.einsum('ij,ijk->ik',w,self.n[tri])
        normal /= np.maximum(np.linalg.norm(normal,axis=1,keepdims=True),1.e-9)
        light = matrix @ [.25,-.52,.81]
        response = .69 + .37*np.maximum(0,normal@light)
        # RGB display, fractional opacity, visible cloth mask and premultiplied unlit cloth RGB.
        data = np.zeros((side*side,8),dtype=np.float32)
        data[:,:3] = BG
        data[px,:3] = np.minimum(255,rgb*response[:,None])
        data[px,3] = 1
        sail = self.is_sail[ix]
        data[px[sail],4] = 1
        data[px[sail],5:] = rgb[sail]
        return data.reshape(side,side,8)


def rescale(data, pixels):
    if pixels==SIZES[0]:
        edge = data.shape[0]//SS
        return data.reshape(edge,SS,edge,SS,8).mean((1,3))
    # Retain one common projection and a proportionate border, using area resampling.
    size = int(round(data.shape[0]*pixels/(SIZES[0]*SS)))
    return np.stack([np.asarray(Image.fromarray(a).resize((size,size),Image.Resampling.BOX))
                     for a in data.transpose(2,0,1)],axis=2)


def iou(a,b):
    return float(np.minimum(a,b).sum()/np.maximum(a,b).sum())


def assess(name,pixels,a,b):
    cover = np.maximum(a[:,:,3],b[:,:,3])
    common = np.minimum(a[:,:,4],b[:,:,4])
    ma = a[:,:,5:]/np.maximum(a[:,:,4:5],1.e-9)
    mb = b[:,:,5:]/np.maximum(b[:,:,4:5],1.e-9)
    sail_error = float((np.abs(ma-mb).mean(2)*common).sum()/common.sum())
    rgb_error = float(np.abs(a[:,:,:3]-b[:,:,:3]).mean(2).sum()/cover.sum())
    return dict(view=name,pixels=pixels,coverage_iou=round(iou(a[:,:,3],b[:,:,3]),5),
                sail_iou=round(iou(a[:,:,4],b[:,:,4]),5),sail_rgb_mae=round(sail_error,3),
                display_rgb_mae=round(rgb_error,3))


def label(d,xy,text,size=15,color='#F1E6CB'):
    d.text(xy,text,fill=color,font=ImageFont.load_default(size))


def picture(arr):
    return Image.fromarray(np.rint(arr[:,:,:3]).clip(0,255).astype(np.uint8))


def sheet(key,name,stats,images):
    canvas = Image.new('RGB',(1320,1036),'#09111e')
    d = ImageDraw.Draw(canvas)
    label(d,(25,19),f'{key}    /    {name.upper()}     +     DISTANT FLEET',24)
    label(d,(26,58),'Original  /  Distant     -     170 px, matched scale and camera     -     CPU, 4x4 coverage samples',15,'#96c5c8')
    for index,(view,(a,b,c,distant)) in enumerate(images.items()):
        x,y = 24+(index%3)*431,99+(index//3)*245
        score = next(row['coverage_iou'] for row in stats['projections'] if row['view']==view and row['pixels']==170)
        label(d,(x,y),view.upper(),15)
        label(d,(x+208,y),f'{score*100:.1f}% silhouette IoU',14,'#7fe1ce')
        canvas.paste(a,(x,y+28)); canvas.paste(b,(x+208,y+28))
    label(d,(24,844),'80 px      /      Original, distant',15)
    for j,view in enumerate(('Starboard','Bow','Stern','Deck','Chase','Port bow')):
        x = 25+214*j
        label(d,(x,873),view,13,'#96c5c8')
        canvas.paste(images[view][2],(x,895));canvas.paste(images[view][3],(x+95,895))
    label(d,(25,998),'    /    '.join(f"{stats['near'][k]:,} > {stats['far'][k]:,} {k}" for k in ('triangles','vertices','draws')),16)
    canvas.save(ART/(key+'_comparison.png'))


def proof(key,name):
    near,far = Model(key,False),Model(key,True)
    stats = dict(name=name, near=near.stats,far=far.stats,projections=[])
    images = {}
    for view,direction in VIEWS.items():
        camera = frame(direction, near.p)
        a,b = near.render(camera),far.render(camera)
        frames = []
        for size in SIZES:
            x,y = rescale(a,size),rescale(b,size)
            stats['projections'].append(assess(view,size,x,y))
            if size in (80,170):
                frames.extend([picture(x),picture(y)])
        images[view] = frames
    sheet(key,name,stats,images)
    print(key, 'mean/min IoU, max sail MAE, mean display MAE',
          np.mean([r['coverage_iou'] for r in stats['projections']]),
          min(r['coverage_iou'] for r in stats['projections']),
          max(r['sail_rgb_mae'] for r in stats['projections']),
          np.mean([r['display_rgb_mae'] for r in stats['projections']]),flush=True)
    return stats


if __name__=='__main__':
    table = {f'{n:02}':proof(f'{n:02}',name) for n,name in NAMES.items()}
    totals = {level:{field:sum(v[level][field] for v in table.values())
              for field,value in table['02'][level].items() if isinstance(value,int)} for level in ('near','far')}
    reduction = {field:round((1-totals['far'][field]/n)*100,3) for field,n in totals['near'].items()}
    comparisons = [r for s in table.values() for r in s['projections']]
    summary = dict(count=len(comparisons),mean_iou=round(float(np.mean([r['coverage_iou'] for r in comparisons])),6),
                   min_iou=min(r['coverage_iou'] for r in comparisons),
                   mean_sail_mae=round(float(np.mean([r['sail_rgb_mae'] for r in comparisons])),4),
                   max_sail_mae=max(r['sail_rgb_mae'] for r in comparisons))
    report = dict(hulls=table, totals=totals, reduction_percent=reduction, comparisons=summary, directions=VIEWS,
                  method='Shared original ortho camera. 4x4 SSAA at 170 px; area filtered to 128 and 80. Fractional coverage IoU; unlit visible common cloth RGB MAE (0-255); shaded display RGB absolute error per union pixel. Draws = opaque batches, not GPU calls. Memory excludes mip chain, shared finishes, engine and object overhead.')
    (ART/'metrics.json').write_text(json.dumps(report,indent=2,allow_nan=False)+'\n',encoding='utf-8')
    print(totals,reduction,summary)
