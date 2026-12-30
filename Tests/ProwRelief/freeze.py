"""One-way extraction of the authoring inputs and measured replay witnesses."""
import gzip, hashlib, json, re, zipfile
from survey import BASE, DEV, PLAY, FLIGHT, OUT, emit

INPUT=OUT/'source'
YARD=['build','forge','carving','quarter','exchange','hull','rig','paint']
NEAR=('Art/Shipyard/Web/24.glb','Unity/Assets/Resources/Fleet/24.bytes')
FAR=('Art/ShipLOD/Web/24.glb','Unity/Assets/Resources/FleetLOD/24.bytes')

def sha(b): return hashlib.sha256(b).hexdigest()

def freeze():
    INPUT.mkdir(parents=True)
    info={'developer':{},'flight':{},'tools':{},'record':{}}
    with zipfile.ZipFile(DEV) as a,zipfile.ZipFile(PLAY) as b:
        todo=[f'Art/Shipyard/{m}.py' for m in YARD]+[*NEAR,*FAR,'Art/Anchors/fleet.json','Unity/Assets/Scripts/Art/FleetMesh.cs']
        todo+=[q for q in a.namelist() if re.fullmatch(r'Unity/Assets/Scripts/Simulation/\w+\.cs',q)]
        todo+=[q for q in a.namelist() if re.fullmatch(r'Tools/ShipLOD/(?:build|fleet|atlas|canvas|raster|reduce)\.py',q)]
        for name in todo:
            raw=a.read(name);emit(INPUT/name,raw);info['developer'][name]=sha(raw)
        # Ocean.prepare requires all yard members, texture families and globes. Read the
        # remaining large files on demand from the ZIP in memory, not duplicate copies.
        for name in b.namelist():
            if not name.startswith(FLIGHT):continue
            path=name[len(FLIGHT):]
            if path=='flight.js' or re.fullmatch(r'(?:hull/(?:lod/)?\w+\.(?:glb|json)|surface/\w+\.(?:hdr|png))',path):
                raw=b.read(name); info['flight'][path]=sha(raw)
                if path=='flight.js':emit(INPUT/path,raw)
        for m,f in [(NEAR,'hull/24.glb'),(FAR,'hull/lod/24.glb')]:
            assert info['developer'][m[0]]==info['flight'][f]
    for name in ['Tools/Anchors/geometry.py','Tools/Anchors/export.py','Tests/CrestSafety/clearance.py','Tests/CrestSafety/Trace.cs','Art/Shipyard/Tests/LoaderContract.cs']:
        raw=(BASE/name).read_bytes();emit(INPUT/name,raw);info['tools'][name]=sha(raw)
    rec=BASE/'Evidence/Breakup/tape.jsonl.gz'; raw=rec.read_bytes(); assert sha(raw)==json.loads((rec.parent/'managed.json').read_bytes())['gzip']
    info['record'][rec.relative_to(BASE).as_posix()]=sha(raw)
    chosen={};
    for row in map(json.loads,gzip.decompress(raw).splitlines()):
        if row['name']!='coast' or row['tag'] not in ('torn','sail36','approach21','lost','age24','age60','age90','age120'):continue
        chosen[row['tag']]=row['home']
        if row['tag']=='torn': chosen['away']=row['away']
    assert len(chosen)==9
    emit(INPUT/'witness.json',json.dumps(chosen,separators=(',',':')).encode())
    emit(OUT/'input-sha256.json',json.dumps(info,indent=2).encode())
    print('Release files:',{k:len(v) for k,v in info.items()});print('Packets:',[(k,p['world']['frame'],p['ui']['room'],p['world']['ships'][0]['mode']) for k,p in chosen.items()]);print('Away:',[(s['id'],s['design'],s['p']) for s in chosen['away']['world']['ships']]);print('ID',chosen['away']['id'],chosen['away']['ui']['ship'])

if __name__=='__main__':freeze()
