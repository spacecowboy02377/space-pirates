"""Release asset audit. Run from the project, with Pillow installed outside Unity."""
from pathlib import Path
import json, hashlib, struct, wave, math
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Art'; U=ROOT/'Unity/Assets/Resources'; REPORT=ROOT/'Evidence/QA/Asset-check.json'
checked={'references':{},'hulls':{},'harbor':{},'surface':{},'foley':{}}
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def glb(path):
    raw=path.read_bytes();magic,version,total=struct.unpack_from('<4sII',raw)
    assert magic==b'glTF' and version==2 and total==len(raw),path
    length,tag=struct.unpack_from('<I4s',raw,12);assert tag==b'JSON'
    doc=json.loads(raw[20:20+length].decode())
    assert all('uri' not in t or t['uri'].startswith('data:') for t in doc.get('buffers',[])+doc.get('images',[])),(path,'external dependencies')
    nodes=doc['nodes'];mesh=doc['meshes'];access=doc['accessors'];faces=0;vertices=0
    for n in nodes:
        if 'mesh' not in n:continue
        for prim in mesh[n['mesh']]['primitives']:
            assert prim.get('mode',4)==4,(path,prim.get('mode'))
            pa=access[prim['attributes']['POSITION']];vertices+=pa['count']
            faces+=(access[prim['indices']]['count'] if 'indices' in prim else pa['count'])//3
            for v in pa.get('min',[])+pa.get('max',[]):assert math.isfinite(v)
    assert faces>0 and len(doc.get('materials',[]))>0
    return doc,dict(bytes=len(raw),triangles=faces,vertices=vertices,materials=len(doc['materials']),meshes=len(mesh),digest=sha(path))
manifest=json.loads((ART/'Locked/approved.json').read_text())
assert set(manifest)=={'02','05','10','24'}
for code,entry in manifest.items():
    assert entry['source']==('Ghost-v3' if code=='24' else 'Broadside-v2')
    for path,digest in entry['files'].items():assert sha(ART/'Locked'/path)==digest,path
    checked['references'][code]=dict(source=entry['source'],count=len(entry['files']))
    doc,stats=glb(ART/'Shipyard/Web'/(code+'.glb'))
    named=[n.get('name','') for n in doc['nodes']];missing=set(['Bow','Hull','Stern','Keel','Drive','ForeSail','AftSail'])-set(named)
    assert not missing,(code,'missing zones',missing)
    stats['curtains']=sum(n.startswith('Curtain') for n in named);assert stats['curtains']>=2,(code,stats)
    assert (U/'Cards'/(code+'.jpg')).is_file();checked['hulls'][code]=stats
assert len({s['digest'] for s in checked['hulls'].values()})==4
for key in ['Captain','Crew','Officer','Port','Market']:
    doc,stats=glb(ART/'Harbor/Web'/(key+'.glb'));checked['harbor'][key]=stats
for key in ['Earth','Moon','Clouds','Night']+[key+suffix for key in ['cloth','gold','glass','rock','metal','wood'] for suffix in ('','_M','_N')]:
    path=U/'Surface'/(key+'.png')
    with Image.open(path) as image:
        assert image.width>=256 and image.height>=256,(key,image.size)
        if key.endswith('_M') or key=='Clouds':assert 'A' in image.getbands(),key
        checked['surface'][key]=[image.width,image.height,image.mode];image.verify()
path=U/'Surface/Sky.hdr'
with path.open('rb') as f:assert f.readline().strip() in [b'#?RADIANCE',b'#?RGBE']
checked['surface']['Sky.hdr']={'bytes':path.stat().st_size}
for name in 'cannon missile laser bullet impact tear explosion breach alarm patch seal dock cutlass hurt flare ore buy click wind engine'.split():
    path=U/'Foley'/(name+'.wav')
    with wave.open(str(path)) as sound:
        hz=sound.getframerate();seconds=sound.getnframes()/hz
        assert hz>=16000 and seconds>0 and any(sound.readframes(sound.getnframes()))
        checked['foley'][name]={'rate':hz,'seconds':round(seconds,3)}
REPORT.parent.mkdir(exist_ok=True,parents=True);REPORT.write_text(json.dumps(checked,indent=2))
print('PASS assets • '+', '.join(k+' '+str(len(v)) for k,v in checked.items()))
print('Rendered triangles:',{k:v['triangles'] for k,v in checked['hulls'].items()})
