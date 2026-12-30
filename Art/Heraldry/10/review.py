"""Refresh proof.png from the actual mounted triangles, single CPU, no editor.

Use the same review cameras as proof.py, and the project ShipLOD depth raster.
Compare visible coverage with the archived pre-refit kit at precisely the same
projection. Rendering is illustrative (studio lights, not a runtime shader).
"""
import hashlib
import json
import os
from pathlib import Path
import sys
import tempfile

os.environ['OPENBLAS_NUM_THREADS'] = os.environ['OMP_NUM_THREADS'] = '1'
sys.dont_write_bytecode = True
import fit
import proof
from PIL import Image
import numpy as np

ROOT = fit.ART.parent
EVIDENCE = ROOT / 'Evidence/FirewakeFit'
sys.path.insert(0,str(ROOT/'Tools/ShipLOD'))
from fleet import bitmap, pair
from raster import merge, raster

FLIP = np.array([-1.,1.,1.])


def read_kit(path):
    doc, meshes = fit.load(path)
    mats = []
    for m in doc['materials']:
        p = m['pbrMetallicRoughness']
        c = np.array(p['baseColorFactor'][:3])
        rgb = np.where(c<=.0031308,12.92*c,1.055*c**(1/2.4)-.055)
        mats.append(('crest',rgb,p['metallicFactor'],1-p['roughnessFactor'],[0,0,0],None))
    parts = [(name.split('_')[0],name,m,p*FLIP,n*FLIP,np.zeros((len(p),2)),None,f[:,[0,2,1]])
             for name,(p,n,f,m) in meshes.items()]
    return Batch(mats,parts)


class Batch:
    def __init__(self, mats, parts):
        self.p,self.f,self.mat = merge(parts)
        self.n = np.vstack([r[4] for r in parts]).astype('f')
        self.uv = np.vstack([r[5] for r in parts]).astype('f')
        self.rgb = np.array([m[1] for m in mats],'f')
        self.spec = np.array([m[2:4] for m in mats],'f')
        self.emission = np.array([m[4] for m in mats],'f')
        self.maps = {i:np.asarray(bitmap(m[5])) for i,m in enumerate(mats) if m[5]}

    def layer(self, view, w, h, depth, rgba=None):
        matrix,center,scale = view
        points = self.p@matrix
        points[:,:2] = (points[:,:2]-center)*scale + [w/2,h/2]
        pix,ix,weights = raster(points,self.f,w,h)
        keep = np.zeros(len(depth),bool)
        for j in range(0,len(pix),75000):
            sub = slice(j,j+75000)
            pt = pix[sub]
            faces = self.f[ix[sub]]
            z = np.einsum('ij,ij->i',weights[sub],points[faces,2])
            mask = z > depth[pt]
            if not mask.any(): continue
            pt = pt[mask]; keep[pt] = True
            if rgba is None: continue
            depth[pt] = z[mask]
            tri = faces[mask]
            blend = weights[sub][mask].astype('f')
            mat = self.mat[ix[sub][mask]]
            colour = self.rgb[mat]
            for slot,tex in self.maps.items():
                live = mat==slot
                if not live.any(): continue
                uv = np.einsum('ij,ijk->ik',blend[live],self.uv[tri[live]])
                sy,sx = tex.shape[:2]
                x = np.clip(uv[:,0]*sx,0,sx-1).astype(int)
                y = np.clip((1-uv[:,1])*sy,0,sy-1).astype(int)
                colour[live] *= tex[y,x]/255
            normal = np.einsum('ij,ijk->ik',blend,self.n[tri])@matrix.astype('f')
            normal /= np.maximum(1e-6,np.linalg.norm(normal,axis=1,keepdims=True))
            metal,gloss = self.spec[mat].T
            rgb = shade(colour,normal,metal[:,None],gloss[:,None],self.emission[mat])
            rgba[pt,:3] = np.clip(rgb*255+.5,0,255).astype('uint8')
            rgba[pt,3] = 255
        return keep


def shade(rgb,n,metal,gloss,emission):
    # Camera-relative key, cool rim and a pair of narrow reflected softboxes.
    def lobe(v):
        v = np.asarray(v,'f')
        return np.clip(n@(v/np.linalg.norm(v)),0,1)[:,None]
    key = lobe([-.52,-.84,.62])
    edge = lobe([.83,-.51,-.26])
    bounce = lobe([.65,.7,.25])
    spec = lobe([-.29,-.54,.84])**(12+74*gloss) + .68*lobe([.62,-.29,.73])**(18+78*gloss)
    light = np.array([.38,.395,.45],'f') + key*[.86,.77,.62] + edge*[.32,.47,.69] + bounce*[.28,.20,.15]
    tint = .25+.75*rgb
    return rgb*light + spec*(.12+.63*metal)*tint + .15*emission


def camera(direction,target,field,positions,w,h):
    eye = FLIP*direction/np.linalg.norm(direction)
    right = np.cross(eye,[0,1,0]); right /= np.linalg.norm(right)
    matrix = np.column_stack((right,np.cross(eye,right),eye))
    if target is None:
        bounds = positions@matrix[:,:2]
        center = (bounds.min(0)+bounds.max(0))/2
        x,y = np.ptp(bounds,axis=0)
        field = 1.085*max(x,y*w/h)
    else:
        center = (target*FLIP)@matrix[:,:2]
    return matrix,center,w/field


def main():
    mats,parts,_,_ = pair('10')
    hull = Batch(mats,parts)
    kit = read_kit(fit.KIT)
    before = read_kit(EVIDENCE/'before.glb')
    assert len(hull.f)==157740 and len(kit.f)==len(before.f)<5500
    w,h = 1680,945
    report = dict(glb_sha256=hashlib.sha256(fit.KIT.read_bytes()).hexdigest(), raster=[w,h], views={})
    with tempfile.TemporaryDirectory(dir=EVIDENCE) as temp:
        folder = Path(temp)
        for name,direction,target,field,_ in proof.VIEWS:
            view = camera(direction,target,field,hull.p,w,h)
            depth = np.full(w*h,-np.inf)
            rgba = np.zeros((w*h,4),'uint8')
            hull.layer(view,w,h,depth,rgba)
            old = before.layer(view,w,h,depth)
            new = kit.layer(view,w,h,depth,rgba)
            assert old.any() and new.any()
            data = dict(before=int(old.sum()), after=int(new.sum()), visible_ratio=float(new.sum()/old.sum()),
                        overlap_iou=float((old&new).sum()/(old|new).sum()))
            report['views'][name] = data
            print(name,data,flush=True)
            image = Image.fromarray(rgba.reshape(h,w,4))
            image.resize((1120,630),Image.Resampling.LANCZOS).save(folder/(name+'.png'))
        proof.plate(folder,False,'CPU RASTER')
    (EVIDENCE.parent/'Fairlead/projection.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')


if __name__=='__main__':
    main()
