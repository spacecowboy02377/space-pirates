"""Independent CPU reference for real, mapped triangle samples. Nothing is rendered here."""
from collections import Counter
import hashlib
import math
import re
import sys

import numpy as np
from PIL import Image
from managed import HDRP, RES, ROOT

sys.path.insert(0,str(ROOT/'Art/Observatory'))
import materials

INTERIOR={'cabin','deck','robot'}
CREW={'Crew','Captain','Officer'}
WEIGHT=np.array([.25,.4375,.3125])
MIRROR=np.array([-1,1,1])


def linear(x):
    x=np.asarray(x,dtype=float)
    return np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4)


def unit(v):
    return v/np.maximum(1e-20,np.linalg.norm(v,axis=-1,keepdims=True))


def angle(a,b):
    return math.degrees(math.acos(np.clip(unit(a)@unit(b),-1,1)))


def close(a,b,tol=2e-6):
    worst=np.max(np.abs(np.asarray(a)-np.asarray(b)))
    assert worst<=tol,(a,b,worst)


def lit_defaults():
    # Read numeric ShaderLab data for properties left at their defaults by Finish.Get.
    src=(HDRP/'Runtime/Material/Lit/Lit.shader').read_text(encoding='utf-8-sig')
    props={k:float(v) for k,v in re.findall(r'\b(_\w+)\s*\("[^"\n]*",\s*(?:Float|Range\([^)]+\))\)\s*=\s*([-+.\d]+)',src)}
    return {k:props[k] for k in ('_NormalMapSpace','_NormalScale','_AORemapMin','_AORemapMax','_MetallicRemapMin','_AlbedoAffectEmissive')}


class Maps:
    def __init__(self,work,policy,packing):
        self.work=work
        self.policy=policy
        self.cache={}
        self.defaults=lit_defaults()
        self.height={}
        for family,p in packing.items():
            mask=self.pixels('Surface/'+family+'_M.png')
            assert hashlib.sha256(mask).hexdigest()==p['straightMaskRGBA']
            assert p['pixels']==mask.shape[0]*mask.shape[1] and not p['mismatch']
            # A second oracle for the normal sign: the actual scalar height field, not the other renderer.
            # Re-evaluate just the recipe in memory. No asset-generation entry point, files or RNG state shared.
            h=materials.RECIPES[family](materials.Field(4310+materials.KEYS.index(family)*127))[0]
            rgb=self.pixels('Surface/'+family+'_N.png')[:,:,:3].astype('f')/127.5-1
            slopes=rgb[:,:,:2]/rgb[:,:,2:3]
            coeff=[]
            for k,axis in enumerate([1,0]):
                d=(np.roll(h,-1,axis)-np.roll(h,1,axis))*(1 if k else -1)
                coeff.append(float(np.corrcoef(d.ravel(),slopes[:,:,k].ravel())[0,1]))
            assert min(coeff)>.97,(family,coeff)
            self.height[family]=dict(xAgainstMinusColumn=coeff[0],yAgainstPlusRow=coeff[1])

    def pixels(self,path):
        if path not in self.cache:
            f=(RES if path.startswith('Surface/') else self.work)/path
            with Image.open(f) as im:self.cache[path]=np.asarray(im.convert('RGBA'))
        return self.cache[path]

    def config(self,mat):
        p=mat['maps']['_BaseColorMap']
        base=self.policy.get(p,dict(srgb=not mat['paintLinear'],wrapU=mat['paintWrap'],wrapV=mat['paintWrap']))
        return {'base':base,'normal':self.policy[mat['maps']['_NormalMap']], 'orm':self.policy[mat['maps']['_MaskMap']]}

    def footprint(self,path,uv,wrap):
        a=self.pixels(path)
        h,w=a.shape[:2]
        x,y=uv*np.array([w,h])-.5
        i,j=math.floor(x),math.floor(y)
        def addr(v,n,mode):return v%n if mode=='Repeat' else max(0,min(n-1,v))
        cols=[addr(i,w,wrap[0]),addr(i+1,w,wrap[0])];rows=[addr(j,h,wrap[1]),addr(j+1,h,wrap[1])]
        weights=np.outer([j+1-y,y-j],[i+1-x,x-i]).ravel()
        return dict(columns=cols,rows=rows,rgba8=a[np.ix_(rows,cols)].reshape(4,4),weights=weights)

    def at(self,path,uv,srgb,wrap):
        sample=self.footprint(path,uv,wrap);tile=sample['rgba8'].astype(float)/255
        if srgb:tile[:,:3]=linear(tile[:,:3])
        return sample['weights']@tile


def route(maps,native,web):
    mat=native['material'];m=web['material'];family=m['family'];config=maps.config(mat)
    assert not config['normal']['flipGreen'] and not config['normal']['convert']
    assert config['normal']['format']=='BC5' and config['normal']['type']=='NormalMap'
    assert config['orm']['alpha']=='FromInput' and not config['orm']['transparency'] and not config['orm']['preserve']
    assert mat['maps']['_MaskMap']=='Surface/'+family+'_M.png' and mat['maps']['_NormalMap']=='Surface/'+family+'_N.png'
    for k,prop in [('base','_BaseColorMap'),('normal','_NormalMap'),('orm','_MaskMap')]:
        t=m['maps'][k];conf=config[k]
        assert t['file']==mat['maps'][prop],(mat['name'],m['name'],k)
        assert conf['srgb']==(t['color']=='srgb')==(k=='base')
        assert t['wrap']==[conf['wrapU'],conf['wrapV']] and t['uv']==0
        if k!='base':assert t['color']==''
        assert t['size']==list(maps.pixels(t['file']).shape[:2][::-1])
    f=maps.defaults|mat['floats'];assert f['_NormalMapSpace']==0
    close(linear(mat['tint']),m['tint'])
    assert m['mappedMetal']==(m['metal']>.2)
    close(m['ao'],.45)
    assert all(not t['flip'] for t in m['maps'].values())
    if 'glow' in native:close(linear(mat['tint'])*native['glow'],m['emission'])
    if m.get('old'):
        rough=1-f['_Smoothness']
        close(m['old']['metal'],f['_Metallic']);close(m['old']['rough'],max(.16,rough) if native['explicitTangents'] else rough)
        close(m['rough'],np.clip(1.4*m['old']['rough'],.4,1))
        if m['old']['painted']:assert m['old']['painted']==mat['maps']['_BaseColorMap']
    return f,config


def derivative(corners,uv,n):
    # Three r174 getTangentFrame. A front-facing triangle's edges stand in for screen derivatives;
    # both unnormalised columns pick up the same positive Jacobian, removed by the common scale.
    q=corners[1:,:3]-corners[0,:3];st=uv[1:]-uv[0]
    a=np.cross(q[1],n);b=np.cross(n,q[0])
    tb=st.T@np.stack((a,b))
    tb/=np.max(np.linalg.norm(tb,axis=1))
    return np.vstack([tb,n]),q,st


def frames(nc,wc,web,is_ship):
    n=WEIGHT@nc[:,3:6];norm=np.linalg.norm(n)
    mat=web['material'];tex=mat['maps']['normal'];tr=np.array(tex['transform']).reshape(3,3).T
    transformed=np.c_[wc[:,10:],np.ones(3)]@tr[:2].T
    w=WEIGHT[[0,2,1]] if is_ship else WEIGHT
    wn=unit(w@unit(wc[:,3:6]))
    wtbn,q,st=derivative(wc,transformed,wn)
    if is_ship:
        v=WEIGHT@nc[:,6:10]; t=v[:3]
        ntbn=np.vstack([t,np.cross(n,t)*(1 if v[3]>0 else -1),n])/norm
        # Flight forms B in the vertex shader; HDRP forms it after interpolation.
        ts=unit(wc[:,6:9]);bs=unit(np.cross(unit(wc[:,3:6]),ts)*wc[:,9,None])
        wtbn=np.array([unit(w@ts),unit(w@bs),wn])
    else:
        # A reflected instance (e.g. Market) reverses screen winding too. The same local test must hold.
        mirrored=wc[[0,2,1]].copy();mirrored[:,:3]*=MIRROR
        transformed_basis,_,_=derivative(mirrored,transformed[[0,2,1]],wn*MIRROR)
        close(transformed_basis,wtbn*MIRROR,1e-10)
        # Only a per-face analytic reference for RecalculateTangents/primitive geometry, NOT Unity output.
        du,dv=np.linalg.solve(nc[1:,10:]-nc[0,10:],nc[1:,:3]-nc[0,:3]);n=unit(n)
        t=unit(du-n*(n@du));b=np.cross(n,t)
        ntbn=np.array([t,b*np.sign(b@dv),n])
    # The PNG's +Y points towards *decreasing* file row. Derivatives use UVs BEFORE wrap.
    # Compare the two independent lobe directions at this point; exclude grazing/skew or degenerate axes.
    film=st.copy()
    if not tex['flip']:film[:,1]*=-1
    axes=unit(np.linalg.solve(film,q));cos=np.sum(axes*unit(wtbn[:2]),axis=1)
    align=cos*np.sign(mat['normal'])
    facing=float(unit(np.cross(*q))@wn)
    native_axes=unit(np.linalg.solve(nc[1:,10:]-nc[0,10:],nc[1:,:3]-nc[0,:3]))
    native_cos=np.sum(native_axes*unit(ntbn[:2]),axis=1)
    return ntbn,wtbn,q,st,align,native_cos,facing


def native_values(mask,f):
    def remap(channel,x):
        lo=f['_'+channel+'RemapMin'];hi=f['_'+channel+'RemapMax'];return lo+(hi-lo)*x
    values=np.array([remap('Metallic',mask[0]),remap('AO',mask[1]),remap('Smoothness',mask[3])])
    s=f['_Smoothness'];assert 0<=s<=1
    close(values,[mask[0]*f['_Metallic'],mask[1],(1-mask[3])*s*.5+mask[3]*min(1,1.5*s)])
    return values


def trace(maps,id,slot,native,web,point,k,f,config):
    wn=web['material'];nm=native['material']; interior=id in INTERIOR;ship=native.get('explicitTangents',False)
    wc=np.array(point['corners']);nc=wc if interior else np.array(native['sample'][k]['corners'],dtype='f').astype(float)
    if ship:
        ref=nc[[0,2,1]].copy();ref[:,[0,3,6]]*=-1;ref[:,11]=np.float32(1-ref[:,11]);close(ref,wc,1e-6)
    else:close(nc,wc,1e-7)
    st=WEIGHT@nc[:,10:];target=np.array([st[0],1-st[1]])
    nv={};wv={};delta=[]
    for name,tex in wn['maps'].items():
        conf=config[name];wrap=[conf['wrapU'],conf['wrapV']];uv=np.array(point[name]['uv']);d=uv-target
        for j,key in enumerate(wrap):
            if key=='Repeat':d[j]-=round(d[j])
            else:d[j]=uv[j]-np.clip(target[j],0,1)
        delta.append(float(np.max(abs(d)*tex['size'])))
        nv[name]=maps.at(tex['file'],target,conf['srgb'],wrap)
        val=maps.at(tex['file'],uv,tex['color']=='srgb',tex['wrap'])
        wv[name]=np.array(point[name]['val'])
        if name=='orm':val=np.array([val[1],1-val[3],val[0],1])
        close(val,wv[name],3e-6)
    mask=nv['orm'];orm=wv['orm']
    native_mas=native_values(mask,f)
    flight_mas=np.array([wn['metal']*(orm[2] if wn['mappedMetal'] else 1),1+(orm[0]-1)*wn['ao'],1-wn['rough']*orm[1]])
    nbase=linear(nm['tint'])*nv['base'][:3];wbase=wn['tint']*wv['base'][:3]
    nt,wt,q,ds,align,na,facing=frames(nc,wc,web,ship)
    xy=nv['normal'][:2]*2-1
    nz=math.sqrt(max(1-xy@xy,2**-7));ns=unit(np.r_[xy*f['_NormalScale'],nz]@nt)
    xyz=wv['normal'][:3]*2-1;ws=unit((xyz*np.r_[wn['normal'],1])@wt)
    axis_valid=facing>.8 and min(abs(align))>.5 and min(abs(na))>.5 and abs(xyz[1])>.025
    group=('lod-' if id.startswith('lod/') else '')+('sail' if native.get('name','').startswith('Curtain_') else
        'flag' if wn['family']=='cloth' else 'hull') if ship else 'crew' if id in CREW else 'fittings' if interior else 'station'
    # Matching the same reference signal with flight gain removes hand-tuned strength from the angle.
    same_gain=unit(np.r_[xy*np.abs(wn['normal']),nz]@nt)
    compare=ws*MIRROR if ship else ws
    return dict(group=group,id=id,slot=slot,mesh=web['mesh'] or native.get('hex'),family=wn['family'],triangle=point['i'],
       uv=st,flightUV=point['st'],nativeImageUV=target%1,flightImageUV=point['normal']['uv'],uvErrorPx=max(delta),
       fileUV={name:point[name]['uv'] for name in wn['maps']},
       nativeMask=mask,webORM=orm,nativeMAS=native_mas,flightMAS=flight_mas,flatFlightGloss=1-max(1-flight_mas[2],.0525),
       nativeLinear=nbase,flightLinear=wbase,nativeNormalRGB=nv['normal'][:3],flightNormalRGB=wv['normal'][:3],
       unityAxisCos=na,flightAxisCos=align,valid=bool(axis_valid),wrongGreen=bool(axis_valid and align[1]<0),
       wrongRed=bool(axis_valid and align[0]<0),wrongUV=bool(max(delta)>.01),nativeModel=ns,flightModel=ws,
       degrees=angle(ns,compare),equalGainDegrees=angle(same_gain,compare),sourceGreen=xyz[1],
       signedW=nc[0,9],paint=not nm['maps']['_BaseColorMap'].startswith('Surface/'),primitive=point.get('primitive'),
       shader=dict(native=nm,web=wn,params=f,nativeFrames=nt,webFrames=wt,deltaP=q,deltaUV=ds,
         webInputs=wv,nativeInputs=nv,ship=ship,rawCorners=wc))


def run(maps,native,flight):
    traces=[]
    for id,rows in native.items():
        for slot,(n,w) in enumerate(zip(rows,flight['models'][id],strict=True)):
            props,config=route(maps,n,w)
            for k,p in enumerate(w['points']):traces.append(trace(maps,id,slot,n,w,p,k,props,config))
    return traces


def metrics(rows):
    counts=Counter(r['family'] for r in rows)
    result=dict(samples=len(rows),byFamily=dict(counts),batches=len({(r['id'],r['slot']) for r in rows}),
                axisWitnesses=sum(r['valid'] for r in rows),reversedY=sum(r['wrongGreen'] for r in rows),
                reversedX=sum(r['wrongRed'] for r in rows),misregistered=sum(r['wrongUV'] for r in rows),
                nativeReversed=sum(bool(min(r['unityAxisCos'])<0) for r in rows),
                painted=sum(r['paint'] for r in rows),outside01=sum(bool(np.any((r['uv']<0)|(r['uv']>1))) for r in rows),
                maxUVErrorTexels=max(r['uvErrorPx'] for r in rows),
                maxBaseDelta=max(float(max(abs(r['nativeLinear']-r['flightLinear']))) for r in rows),
                maxTintDelta=max(float(max(abs(linear(r['shader']['native']['tint'])-r['shader']['web']['tint']))) for r in rows),
                meanAbsMAS=np.mean([abs(r['nativeMAS']-r['flightMAS']) for r in rows],axis=0),
                minX=min(r['flightAxisCos'][0] for r in rows if r['valid']),
                rangeY=np.percentile([r['flightAxisCos'][1] for r in rows if r['valid']],[0,100]))
    result['minimumFlatRoughnessHits']=sum(bool(1-r['flightMAS'][2]<.0525) for r in rows)
    result['unmappedLowMetal']=sum(not r['shader']['web']['mappedMetal'] for r in rows)
    result['highSmoothnessClamp']=sum(r['shader']['params']['_Smoothness']*1.5>1 for r in rows)
    if rows[0]['shader']['ship']:
        result['explicitAngleP50P95']=np.percentile([r['degrees'] for r in rows],[50,95])
        result['explicitEqualGainP50P95']=np.percentile([r['equalGainDegrees'] for r in rows],[50,95])
        result['bothSigns']=sorted({r['signedW'] for r in rows if r['valid']})
    return result


def summarize(rows):
    return {group:metrics([r for r in rows if r['group']==group]) for group in sorted({r['group'] for r in rows})}


def reject(rows):
    failures=[]
    for group,r in summarize(rows).items():
        assert r['axisWitnesses']>0
        for key in ('reversedY','reversedX','misregistered','nativeReversed'):
            if r[key]:failures.append(f'{group}: {r[key]} {key}')
    if failures:raise AssertionError('; '.join(failures))
    # Compare the input signal directly, not the two deliberately different material response curves.
    # The allowance covers the float32 V inversion in SCF2 -> GLB, including across repeat seams.
    for r in rows:
        tol=2e-4 if r['shader']['ship'] else 3e-6
        metal,ao,_,smooth=r['nativeMask']
        close([ao,1-smooth,metal,1],r['webORM'],tol)
        close(r['nativeNormalRGB'],r['flightNormalRGB'],tol)
        close(r['nativeLinear'],r['flightLinear'],tol)
