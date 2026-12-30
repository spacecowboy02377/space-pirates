"""Rebuild only Ghost in a private tree; no writes by the shared art tools."""
from io import BytesIO
from pathlib import Path
import json, os, shutil, struct, subprocess, sys
from zipfile import ZipFile
from PIL import Image, __version__ as pillow
import numpy as np
from check import ROOT, OUT, WORK, YARD, check, load, sha

HERE=Path(__file__).resolve().parent
PATCH=HERE/'GhostMark.patch'
SOURCE=Path('Art/Shipyard/paint.py')
OLD='787b309093efcc7b22c1c788feeed9c1864a9170234e051f3072dce33665dcf6'
STOCK=WORK/'stock'
ART=OUT/'Originals'
PACK=ROOT/'Evidence/Packages/Release044'

def run(*args,cwd=WORK):
    subprocess.run(args,cwd=cwd,check=True)

def copy(src,dst):
    dst.parent.mkdir(exist_ok=True,parents=True)
    shutil.copyfile(src,dst)

def setup():
    if not __debug__: raise RuntimeError('Checks require assertions')
    assert WORK.absolute()==WORK.resolve() and WORK.is_relative_to(OUT)
    for folder in (WORK,STOCK,ART): folder.mkdir(exist_ok=True,parents=True)
    for k in ('TMPDIR','TEMP','TMP'): os.environ[k]=str(WORK)
    for folder,files in [
      ('Art/Shipyard','build.py carving.py exchange.py forge.py hull.py quarter.py rig.py test_art.py'),
      ('Tools/ShipLOD','atlas.py build.py canvas.py fleet.py raster.py reduce.py'),
      ('Tools/Heraldry','compile.py'),('Art/HullPortraits','engrave.py'),
      ('Tests/ShipLOD','proof.py'),('Art/Heraldry/24','24.glb')]:
        for name in files.split(): copy(ROOT/folder/name,WORK/folder/name)
    git=['git','-c','core.autocrlf=false','apply','--no-index','--include=Art/Shipyard/paint.py']
    copy(ROOT/SOURCE,STOCK/SOURCE)
    if sha((STOCK/SOURCE).read_bytes())!=OLD: run(*git,'-R',str(PATCH),cwd=STOCK)
    assert sha((STOCK/SOURCE).read_bytes())==OLD,'not the 04.4 source'
    copy(STOCK/SOURCE,WORK/SOURCE)
    run(*git,'--check',str(PATCH));run(*git,str(PATCH))
    # Only the two 24 meshes per format. No executable, user data, or bulk extraction.
    for edition in ['Flight','Unity']:
        with ZipFile(PACK/f'SolarCutthroats-{edition}.zip') as z:
            for distant in (False,True):
                glb=f'Art/{"ShipLOD" if distant else "Shipyard"}/Web/24.glb'
                scf=f'Unity/Assets/Resources/Fleet{"LOD" if distant else ""}/24.bytes'
                name=f'Builds/Playtest/Flight/hull/{"lod/" if distant else ""}24.glb'
                web=edition=='Flight'; dst=STOCK/(glb if web else scf)
                dst.parent.mkdir(exist_ok=True,parents=True);dst.write_bytes(z.read(name if web else scf))

def decode(raw):
    n=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+n]);data=raw[28+n:]
    assert len(data)==doc['buffers'][0].pop('byteLength')
    index=next(i['bufferView'] for i in doc['images'] if i['name']=='24_great')
    maps=[];end=0
    for i,v in enumerate(doc['bufferViews']):
        start=v.pop('byteOffset');size=v['byteLength']
        assert start%4==0 and start==end+(-end)%4 and not any(data[end:start]);end=start+size
        if i==index:
            v.pop('byteLength');png=data[start:end]
        else: maps.append(sha(data[start:end]))
    assert not any(data[end:])
    j=next(i for i,m in enumerate(doc['materials']) if m['name']=='great')
    assert [m['name'] for m in doc['meshes'] if m['primitives'][0]['material']==j]==['Curtain_PixelSkull']
    return (doc,maps),png

def stats(a,b):
    return dict(bytes=[len(a),len(b)],delta=len(b)-len(a),sha256=[sha(a),sha(b)])

def compare(distant):
    web=f'Art/{"ShipLOD" if distant else "Shipyard"}/Web/24.glb'
    scf=f'Unity/Assets/Resources/Fleet{"LOD" if distant else ""}/24.bytes'
    glbs=[(s/web).read_bytes() for s in [STOCK,WORK]]
    meshes=[(STOCK/scf).read_bytes(),(WORK/('Art/ShipLOD/Fleet/24.bytes' if distant else scf)).read_bytes()]
    (meta,a),(other,b)=map(decode,glbs)
    assert a!=b and meta==other, 'only the one map and packaging offsets may change'
    fields=[struct.pack('<I',len(p))+p for p in (a,b)]
    assert all(m.count(f)==1 for m,f in zip(meshes,fields))
    assert meshes[0].replace(fields[0],fields[1])==meshes[1],'SCF2 changed outside the great paint'
    aa,bb=[Image.open(BytesIO(src)) for src in (a,b)];assert aa.mode==bb.mode and aa.size==bb.size
    if distant:
        (OUT/'04.4-lod.png').write_bytes(a);(ART/'24_great-lod.png').write_bytes(b)
    else:
        assert a==(OUT/'04.4.png').read_bytes() and b==(ART/'24_great.png').read_bytes()
    return dict(glb=stats(*glbs),scf=stats(*meshes),png=stats(a,b),unchangedBufferViews=len(meta[1]),dimensions=aa.size)

def plates():
    gen=load(WORK/SOURCE); old=load(STOCK/SOURCE);other={}
    for design in (2,5,10,24):
        for kind in ('flag','great','silk'):
            if (design,kind)==(24,'great'): continue
            name=f'{design:02}_{kind}.png'; raw=gen.fabric(design,kind)
            assert raw==old.fabric(design,kind),name
            if (YARD/'Paint'/name).exists():assert raw==(YARD/'Paint'/name).read_bytes(),name
            other[name]=sha(raw)
    layers=[]; orig=gen._last_fix
    def record(rng):
        plate=orig(rng);layers.append(plate.copy());return plate
    gen._last_fix=record
    a,b=old.fabric(24,'great'),gen.fabric(24,'great')
    assert b==(WORK/'Art/Shipyard/Paint/24_great.png').read_bytes()
    assert (WORK/'Art/Shipyard/Paint/24_silk.png').read_bytes()==(YARD/'Paint/24_silk.png').read_bytes()
    (OUT/'04.4.png').write_bytes(a);(ART/'24_great.png').write_bytes(b)
    plate=Image.new('RGBA',layers[0].size,(255,253,241));plate.putalpha(layers[0]);plate.save(ART/'Last-Fix.png')
    return dict(**check(a,b),unchangedGeneratorCases=other)

def main():
    setup()
    run(sys.executable,'-B','-c','import build;build.build(24)',cwd=WORK/'Art/Shipyard')
    run(sys.executable,'-B','-m','unittest','test_art.PaintTest',cwd=WORK/'Art/Shipyard')
    run(sys.executable,'-B','Tools/ShipLOD/build.py','24')
    run(sys.executable,'-B','-c',"from Tests.ShipLOD import proof; import json; from pathlib import Path; t=proof.proof('24','Secondhand Ghost');Path('Art/ShipLOD/24-proof.json').write_text(json.dumps(t,indent=2))")
    run(sys.executable,'-B','-c',"from Art.HullPortraits import engrave as e;e.PLATES={'24':e.PLATES['24']};e.main()")
    lock=ROOT/'Art/Locked';approved=json.loads((lock/'approved.json').read_bytes())['24']
    assert approved['source']=='Ghost-v3' and all(sha((lock/p).read_bytes())==v for p,v in approved['files'].items())
    report=dict(source=stats((STOCK/SOURCE).read_bytes(),(WORK/SOURCE).read_bytes()),patch=sha(PATCH.read_bytes()),
                python=sys.version,numpy=np.__version__,pillow=pillow,lockedGhostFiles=len(approved['files']),paint=plates(),
                near=compare(False),far=compare(True),portraits={})
    for name in ('24-broadside.png','24-oblique.png'):
        a,b=[(p/'Art/HullPortraits'/name).read_bytes() for p in (ROOT,WORK)]
        before,after=[np.asarray(Image.open(BytesIO(x))) for x in (a,b)]
        assert np.array_equal(before[:,:,3],after[:,:,3])
        report['portraits'][name]=dict(**stats(a,b),alphaChanges=0,changedPixels=int(np.any(before!=after,axis=2).sum()))
    proof=json.loads((WORK/'Art/ShipLOD/24-proof.json').read_bytes());rows=proof['projections']
    stock=json.loads((ROOT/'Art/ShipLOD/metrics.json').read_bytes())['hulls']['24']['projections']
    assert [(a['view'],a['pixels'],a['coverage_iou']) for a in rows]==[(a['view'],a['pixels'],a['coverage_iou']) for a in stock]
    assert len(rows)==27 and max(a['sail_rgb_mae'] for a in rows)<8
    for key in ('near','far'):
        for field in ('draws','triangles','vertices','rgba8_base_bytes'):report[key][field]=proof[key][field]
    report['lodChecks']={'projections':len(rows),'minIoU':min(a['coverage_iou'] for a in rows),'worstClothMAE':max(a['sail_rgb_mae'] for a in rows)}
    (OUT/'assets.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
    print('PASS: only 24_great changed; both tiers & formats, full PLTE, unaltered UV/mesh/materials and lock.')

if __name__=='__main__':main()
