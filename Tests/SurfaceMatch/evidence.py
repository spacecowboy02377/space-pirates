"""Provenance and machine-readable traces. No extracted PNGs, models or assemblies are published."""
import csv
import gzip
from hashlib import sha256
import io
import json
import numpy as np
from managed import ROOT,RES,OUT,HERE,SOURCES,EDITOR,BUILT,HDRP


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def inputs(suffix='M'):
    approved=ROOT/'Art/Locked/approved.json'
    locks={approved.parent/k:v for row in json.loads(approved.read_bytes()).values() for k,v in row['files'].items()}
    stage=ROOT/'Evidence/Builds'/('Stage-'+suffix)
    manifest=stage/'flight-build.json'
    recorded=json.loads(manifest.read_bytes())
    deployed={}
    for src,pattern,folder in [('Art/Fitout','*.json','hull'),('Art/Shipyard/Web','*.glb','hull'),
                               ('Art/ShipLOD/Web','*.glb','hull/lod'),('Art/Harbor/Web','*.glb','hull'),
                               ('Unity/Assets/Resources/Surface','*.png','surface')]:
        for p in (ROOT/src).glob(pattern):deployed[p]=folder+'/'+p.name
    files=[*locks,approved,manifest,*deployed,*SOURCES,*EDITOR,*BUILT.glob('Unity*.dll'),
           *(ROOT/'Playtest/src'/x for x in ['assets.js','PoseRig.js','earthshine.js']),
           ROOT/'Unity/Packages/manifest.json',ROOT/'Art/Observatory/materials.py',
           ROOT/'Art/Harbor/forge.py',ROOT/'Art/Shipyard/exchange.py']
    for key in ['Fleet','FleetLOD','Harbor']:files.extend((RES/key).glob('*.bytes'))
    hashes={p:digest(p) for p in files}
    for p,v in locks.items():assert hashes[p]==v,p
    for p,k in deployed.items():assert hashes[p]==recorded[k]==digest(stage/'Flight'/k),p
    return dict(lockedApproved=len(locks),stage=suffix,identicalFiles=len(deployed),
                sha256={p.relative_to(ROOT).as_posix():v for p,v in sorted(hashes.items())},
                hdrp={f:digest(HDRP/'Runtime/Material/Lit'/f) for f in ['Lit.shader','LitDataIndividualLayer.hlsl']})


def scalar(v):
    if isinstance(v,np.ndarray):return v.tolist()
    if isinstance(v,np.generic):return v.item()
    raise TypeError(type(v))


def jtext(v):return json.dumps(v,default=scalar,allow_nan=False,indent=2,sort_keys=True)+'\n'


def cell(v):
    if isinstance(v,(list,np.ndarray,tuple)):return ' '.join(f'{n:.10g}' for n in v)
    if isinstance(v,(float,np.floating)):return f'{v:.10g}'
    return v


def table(rows):
    buf=io.StringIO(newline='');out=csv.DictWriter(buf,fieldnames=list(rows[0]),lineterminator='\n');out.writeheader()
    for row in rows:out.writerow({k:cell(v) for k,v in row.items()})
    return buf.getvalue().encode('utf-8')


def paired_row(a,b):
    keys='group id slot mesh family triangle paint uv flightUV nativeImageUV nativeMask nativeMAS nativeLinear nativeNormalRGB unityAxisCos'.split()
    rv={k:a[k] for k in keys};ship=a['shader']['ship']
    mat=a['shader']['web'];params=a['shader']['params']
    rv.update(source=mat['maps']['base']['file'],signedW=a['signedW'] if ship else None,
              tintSRGB=a['shader']['native']['tint'],tintLinear=mat['tint'],nativeMetal=params['_Metallic'],
              nativeSmoothness=params['_Smoothness'],nativeRemapS=[params['_SmoothnessRemapMin'],params['_SmoothnessRemapMax']],
              flightRough=mat['rough'],flightMetal=mat['metal'],flightUseM=mat['mappedMetal'],aoGain=mat['ao'],
              validPair=a['valid'] and b['valid'],nativeNormal=a['nativeModel'] if ship else None)
    for label,r in [('live',a),('trial',b)]:
        rv[label+'_normalGain']=r['shader']['web']['normal']
        rv[label+'_baseUV']=r['fileUV']['base']
        rv[label+'_ormUV']=r['fileUV']['orm']
        for k in ['flightImageUV','uvErrorPx','webORM','flightMAS','flatFlightGloss','flightLinear','flightNormalRGB',
                  'flightAxisCos','valid','wrongGreen','wrongRed','wrongUV']:
            rv[label+'_'+k]=r[k]
        for k in ['flightModel','degrees','equalGainDegrees']:rv[label+'_'+k]=r[k] if ship else None
    return rv


def save(work,report,witnesses,pairs,physical,tests):
    tx=table([paired_row(a,b) for a,b in pairs]);pr=table(physical)
    assert len(list(csv.DictReader(io.StringIO(tx.decode()))))==len(pairs)
    assert len(list(csv.DictReader(io.StringIO(pr.decode()))))==len(physical)
    artifacts={'traces.csv.gz':gzip.compress(tx,compresslevel=6,mtime=0),'primitives.csv':pr,
               'witnesses.json':jtext(witnesses).encode(),'existing.txt':tests.encode()}
    report['artifactsSHA256']={k:sha256(v).hexdigest() for k,v in artifacts.items()}
    report['artifactsSHA256']['flight.diff']=digest(OUT/'flight.diff')
    report['harnessSHA256']={f.name:digest(f) for f in HERE.iterdir() if f.suffix in {'.py','.cs','.mjs','.hlsl'}}
    artifacts['report.json']=jtext(report).encode()
    for k,v in artifacts.items():(work/k).write_bytes(v)
    for k in artifacts:(work/k).replace(OUT/k)
