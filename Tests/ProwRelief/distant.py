"""Assert paired exported near/far geometry + surface maps. Count actual changed texels."""
import io, json, sys
import numpy as np
from PIL import Image
from bench import fresh, emit, sha
from check import INPUT


def decode(target):
    sys.path.insert(0,str(INPUT/'Tools/ShipLOD'))
    import fleet
    fleet.ART=target/'Art/ShipLOD';fleet.YARD=target/'Art/Shipyard';fleet.DEST=target/'Unity/Assets/Resources/Fleet'
    fleet.pair('24')
    return fleet.pair('24',True)


def compare(target):
    mats,parts,names,sizes=decode(target)
    source,old,ref,pre=decode(fresh('baseline'))
    assert ref==names and len(parts)==16
    for a,b in zip(parts,old,strict=True):
        assert a[:3]==b[:3] and all(np.array_equal(x,y) for x,y in zip(a[3:],b[3:],strict=True))
    delta=[]
    for i,(a,b) in enumerate(zip(mats,source,strict=True)):
        assert a[:-1]==b[:-1]
        if a[-1]==b[-1]:continue
        bright,control=(np.asarray(Image.open(io.BytesIO(k[-1])).convert('RGB')) for k in [a,b]);r,c=np.nonzero(np.any(bright!=control,2))
        delta.append(dict(name=names[i],size=list(bright.shape[:2]),n=len(r),rect=[int(x) for x in [c.min(),r.min(),c.max(),r.max()]],old=sha(b[-1]),new=sha(a[-1])))
    assert len(delta)<=1 and all(item['n']<1000 for item in delta)
    result={'batches':len(parts),'faces':sum(len(b[-1]) for b in parts),'vertices':sum(len(b[3]) for b in parts),'changed_far_geometry':0,'changed_atlases':delta,'delta_bytes_scf2_glb':[x-y for x,y in zip(sizes,pre)]}
    assert result['faces']==11880
    return result
if __name__=='__main__':
    target=fresh(sys.argv[1]);result=compare(target);print(result)
    if '--record' in sys.argv:emit(target/'distant.json',json.dumps(result,indent=2).encode())
