"""Private two-file snapshot; read all original assets in place, never regenerate them."""
from pathlib import Path
import gzip, json, hashlib, shutil, subprocess, sys, difflib, re

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EV = ROOT/'Evidence/RivenHull'
JS = 'Playtest/src/ships.js'
CS = 'Unity/Assets/Scripts/Client/CombatArt.cs'
NEW = ['Playtest/src/riven.js','Unity/Assets/Scripts/Client/Riven.cs']
PATCH = HERE/'riven.patch'

def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def check(label):
    assert re.fullmatch('[a-z0-9-]+',label)
    return EV/label

def stage(out,apply=False):
    out.mkdir(parents=True,exist_ok=False)
    for branch in ('base','trial'):
        for name in (JS, CS):
            target=out/branch/name
            target.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(ROOT/name,target)
    paths=[ROOT/JS,ROOT/CS,ROOT/'Art/Locked/approved.json',ROOT/'Evidence/Fairlead/shots.json.gz',ROOT/'Art/Anchors/fleet.json',ROOT/'Tools/Heraldry/catalog.mjs']
    for folder,glob in [('Playtest/src','*.js'),('Unity/Assets/Scripts','*/*.cs'),('Unity/Assets/Resources','Fleet*/*.bytes'),('Unity/Assets/Resources','Heraldry/*.bytes'),('Art/FittedFleet','*/*.glb'),('Art/Shipyard/Web','*.glb'),('Art/ShipLOD/Web','*.glb')]:
        paths.extend((ROOT/folder).glob(glob))
    for folder,glob in [('Unity/Assets/Resources/Surface','*.*'),('Art/Harbor/Web','*.glb'),('Art/Fitout','*.json')]:
        paths.extend(p for p in (ROOT/folder).glob(glob) if p.suffix!='.meta' and p.is_file())
    paths.extend([ROOT/'Art/Shipyard/hull.py',ROOT/'Unity/Assets/Editor/RenderAssets.cs',ROOT/'Art/Shipyard/catalog.json'])
    hashes={p.relative_to(ROOT).as_posix():sha(p) for p in sorted(set(paths))}
    (out/'inputs.json').write_text(json.dumps(hashes,indent=2)+'\n')
    audit=json.load(gzip.open(ROOT/'Evidence/Fairlead/shots.json.gz','rt'))
    drift=[k for k,h in audit['inputs'].items() if sha(ROOT/k)!=h]
    (out/'archive-drift.json').write_text(json.dumps(drift,indent=2)+'\n')
    print('Historical Fairlead inputs differing from the present workspace:',drift)
    hits={}
    for i,r in enumerate(audit['rows']):
        if r.get('label')!='lock' or r['room']!='Helm' or r['target']!=[65,0,0] or r['dial']!='Hull':continue
        b=r['hit'];assert b['area']=='Hull' and b['loss']>0
        hits[str(r['design'])]=dict(index=i,**b)
    assert sorted(map(int,hits))==[2,5,10,24]
    (out/'hits.json').write_text(json.dumps(hits,indent=2)+'\n')
    if apply:
        for args in (['--check'],[]):
            subprocess.run(['git','apply',*args,'--whitespace=error',str(PATCH)],cwd=out/'trial',check=True)
    print('Snapshot:',out,len(hashes),'sources & assets;',len(hits),'actual storm lance contacts')

def diff(out):
    text=''
    for name in [JS, CS, *NEW]:
        original=out/'base'/name; updated=out/'trial'/name
        old=original.read_text(encoding='utf-8').splitlines(True) if original.exists() else []
        if not old:text+='diff --git a/'+name+' b/'+name+'\nnew file mode 100644\n'
        text+=''.join(difflib.unified_diff(old,updated.read_text(encoding='utf-8').splitlines(True),'a/'+name if old else '/dev/null','b/'+name,n=3))
    PATCH.write_bytes(text.encode('utf-8'))
    print('Candidate:',len(text),'chars')

def verify(out):
    pinned=json.loads((out/'inputs.json').read_text())
    changed=[k for k,h in pinned.items() if sha(ROOT/k)!=h]
    print('Pinned source and art changes:',changed)
    assert not changed
    lock=ROOT/'Art/Locked';approved=json.loads((lock/'approved.json').read_text())
    expected={k:h for v in approved.values() for k,h in v['files'].items()}
    assert {k:sha(lock/k) for k in expected}==expected
    print('Art lock:',len(expected),'original files match approved.json')
    for f in (JS,CS):assert sha(ROOT/f)==sha(out/'base'/f)
    if PATCH.exists():
        subprocess.run(['git','apply','--check','--whitespace=error',str(PATCH)],cwd=ROOT,check=True)
        print('git apply --check: clean; not applied in shared project')

if __name__=='__main__':
    out=check(sys.argv[2]);cmd=sys.argv[1]
    if cmd in ('copy','stage'):stage(out,cmd=='stage')
    elif cmd=='diff':diff(out)
    elif cmd=='verify':verify(out)
    else:raise ValueError(cmd)
