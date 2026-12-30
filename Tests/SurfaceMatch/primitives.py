"""Separate matched-point control for Unity's installed cube/cylinder, before native CombineMeshes."""
from collections import Counter
import hashlib
import struct
import numpy as np
from managed import DATA
from audit import WEIGHT,MIRROR,unit,linear,native_values

RESOURCES=DATA/'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Resources/unity default resources'


def meshes():
    # Narrow v22, little-endian, type-tree-free Win64 reader. Index the object table, not name substrings.
    b=RESOURCES.read_bytes()
    version,endian,_,length,base=struct.unpack_from('>I4xB3xIQQ',b,8)
    assert (version,endian,length)==(22,0,len(b))
    k=b.index(b'\0',48)+1
    platform,tree,types=struct.unpack_from('<i?I',b,k);k+=9
    assert platform==5 and not tree
    ids=[]
    for _ in range(types):
        cls,=struct.unpack_from('<i',b,k);ids.append(cls);k+=23+(16 if cls==114 else 0)
    count,=struct.unpack_from('<I',b,k);k=(k+7)&~3
    selected={};source={}
    for j in range(count):
        ident,off,size,kind=struct.unpack_from('<qQII',b,k+j*24)
        if ids[kind]!=43:continue
        p=base+off;chars,=struct.unpack_from('<I',b,p)
        name=b[p+4:p+4+chars].decode()
        if name not in ('Cube','Cylinder'):continue
        a=(p+7+chars)&~3;h=struct.unpack_from('<25I',b,a)
        assert h[0]==1 and h[1]==h[3]==h[4]==h[5]==h[23]==0 and h[2]*2==h[24]
        ix=np.frombuffer(b,'<u2',h[2],a+100).reshape(-1,3)
        start=a+100+h[24];points,n=struct.unpack_from('<II',b,start)
        channels=np.frombuffer(b,'u1',4*n,start+8).reshape(n,4)
        assert channels[[0,1,2,4]].tolist()==[[0,0,0,3],[0,12,0,3],[0,24,0,4],[0,40,0,2]]
        start+=8+4*n;nb,=struct.unpack_from('<I',b,start)
        assert nb%points==0 and points==h[6] and ix.max()<points and start+4+nb<=p+size
        vertex=np.frombuffer(b,'<f4',nb//4,start+4).reshape(points,-1)[:,:12].astype(float)
        tri=vertex[ix];selected[name]=tri
        source[name]=dict(id=ident,triangles=len(ix),vertices=points,uvExtrema=[vertex[:,10:].min(0),vertex[:,10:].max(0)])
    assert len(selected)==2
    return selected,dict(objects=source,fileSHA256=hashlib.sha256(b).hexdigest(),serializedVersion=b[48:b.index(b'\0',48)].decode())


def intersect(tri,kind,local):
    p=WEIGHT@local[:,:3]*MIRROR
    if kind=='Cube':
        ray=local[0,3:6]*MIRROR;origin=p-ray*.5
    elif abs(p[1])>.499999:
        origin=p.copy();origin[1]=0;ray=np.array([0,np.sign(p[1]),0])
    else:
        origin=np.array([0,2*p[1],0]);ray=unit(np.array([p[0],0,p[2]]))
    a=tri[:,0,:3];e=tri[:,1:,:3]-a[:,None,:]
    mats=np.concatenate([e,np.broadcast_to(-ray,(len(tri),1,3))],axis=1).transpose(0,2,1)
    for i in np.flatnonzero(abs(np.linalg.det(mats))>1e-8):
        u,v,t=np.linalg.solve(mats[i],origin-a[i]);weights=np.array([1-u-v,u,v])
        if t>0 and min(weights)>=-1e-6:return int(i),weights
    raise ValueError((kind,p,'no corresponding surface'))


def physical(maps,rows):
    built,source=meshes();result=[]
    for r in rows:
        obj=r['primitive']
        if obj is None:continue
        kind=obj['kind'];tri=built[kind];idx,w=intersect(tri,kind,np.array(obj['local']))
        v=w@tri[idx];uv=v[10:];tex=np.array([uv[0],1-uv[1]])
        n=v[3:6];t=v[6:9];basis=np.array([t,np.cross(n,t)*np.sign(v[9]),n])/np.linalg.norm(n)
        q=tri[idx,1:,:3]-tri[idx,0,:3];st=tri[idx,1:,10:]-tri[idx,0,10:]
        axes=np.sum(unit(np.linalg.solve(st,q))*unit(basis[:2]),axis=1)
        assert min(axes)>.5,(kind,idx,axes)
        mat=r['shader']['native'];f=r['shader']['params'];mapping=mat['maps']
        base,normal,mask=[maps.at(mapping[name],tex,maps.policy[mapping[name]]['srgb'],('Repeat','Repeat'))
                          for name in ['_BaseColorMap','_NormalMap','_MaskMap']]
        xy=normal[:2]*2-1;nz=np.sqrt(max(1-xy@xy,2**-7))
        d=uv-r['uv'];size=r['shader']['web']['maps']['normal']['size']
        err=float(max(abs(d-np.round(d))*size))
        result.append(dict(layer=r['id'],slot=r['slot'],tag=obj['tag'],family=r['family'],kind=kind,
            mergedTri=r['triangle'],threeTri=obj['i'],unityTri=idx,unityUV=uv,flightUV=r['uv'],chartDeltaPx=err,
            nativeAxisCos=axes,flightAxisCos=r['flightAxisCos'],unityMask=mask,flightORM=r['webORM'],
            unityMAS=native_values(mask,f),flightMAS=r['flightMAS'],unityLinear=linear(mat['tint'])*base[:3],
            flightLinear=r['flightLinear'],unityNormalRGB=normal[:3],flightNormalRGB=r['flightNormalRGB'],
            unityLocalNormal=unit(np.r_[xy*f['_NormalScale'],nz]@basis)))
    source['samples']={}
    for kind in built:
        selected=[r for r in result if r['kind']==kind]
        source['samples'][kind]=dict(layers=dict(Counter(r['layer'] for r in selected)),
            count=len(selected),sameChartPoint=sum(r['chartDeltaPx']<.01 for r in selected),
            minPositiveAxisCos=min(float(min(r['nativeAxisCos'])) for r in selected),
            minFlightAxisCos=min(float(min(r['flightAxisCos'])) for r in selected))
    return result,source
