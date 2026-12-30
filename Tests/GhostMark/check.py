"""Run the source generator, not a saved screenshot. Fails on the 04.4 stencil."""
from pathlib import Path
from io import BytesIO
from hashlib import sha256
import importlib.util
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Evidence/GhostMark'
WORK=OUT/'work'
YARD=ROOT/'Art/Shipyard'

def load(path):
    spec=importlib.util.spec_from_file_location('pigment',path)
    m=importlib.util.module_from_spec(spec); spec.loader.exec_module(m); return m

def rgb(im): return np.asarray(im.convert('RGB'))
def sha(b): return sha256(b).hexdigest()

def contour(im):
    a=rgb(im).min(axis=2)>225
    # Box-filter to 4px bins, exclude the detached fringe and trace both shoulders.
    crown=np.array(im.convert('RGB').crop((450,95,1086,350)).resize((159,64),Image.Resampling.BOX)).min(axis=2)>200
    left=np.argmax(crown,axis=1); right=np.argmax(crown[:,::-1],axis=1)
    return {'bright_pct':round(float(a.mean()*100),4),'crown_x_levels':[len(set(left)),len(set(right))]}

def check(base,other):
    a,b=[Image.open(BytesIO(d)) for d in (base,other)]; stats=[contour(i) for i in (a,b)]
    print(stats,flush=True)
    assert min(stats[1]['crown_x_levels'])>=20,'stepped dome: insufficient shoulder variation'
    assert 10<stats[1]['bright_pct']<22,'ivory mass or contrast lost'
    assert a.size==b.size==(1536,1024) and a.mode==b.mode=='P' and a.getpalette()==b.getpalette()
    assert 'transparency' not in b.info
    d=np.any(rgb(a)!=rgb(b),axis=2); y,x=np.where(d)
    assert x.min()>260 and x.max()<1276 and y.min()>22 and y.max()<1002,'unrelated cloth changed'
    return {'texture':[stats[0],stats[1]],'changed_pixels':len(y),'bounds_xyxy':[int(v) for v in [x.min(),y.min(),x.max(),y.max()]],'palette_sha256':sha(bytes(a.getpalette()))}

if __name__=='__main__':
    g=load(WORK/'Art/Shipyard/paint.py')
    print(check((OUT/'04.4.png').read_bytes(),g.fabric(24,'great')))
