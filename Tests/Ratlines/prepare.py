"""Prepare an isolated copy; neither builder may see a public destination."""
from pathlib import Path
import json, hashlib, shutil, sys, difflib, subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Ratlines'
LAB = OUT/'bench'
RIG = Path('Art/Shipyard/rig.py')
PATCH = HERE/'rig.patch'
SHA = lambda x:hashlib.sha256(x.read_bytes()).hexdigest()


def prepare():
    paths = [*ROOT.glob('Art/Shipyard/*.py'),*ROOT.glob('Tools/ShipLOD/*.py'),
             *ROOT.glob('Tests/ShipLOD/*.py'),*ROOT.glob('Tools/Anchors/*.py'),
             ROOT/'Art/Anchors/fleet.json',ROOT/'Art/Locked/approved.json']
    assert not LAB.exists(),f'Refusing to replace {LAB}'
    assert (ROOT/'Art/Shipyard/build.py').is_file()
    for item in paths:
        dest=LAB/item.relative_to(ROOT); dest.parent.mkdir(exist_ok=True,parents=True)
        shutil.copyfile(item,dest)
    for row in json.loads((ROOT/'Art/Locked/approved.json').read_bytes()).values():
        for name,sha in row['files'].items():
            assert SHA(ROOT/'Art/Locked'/name)==sha,name
    (LAB/'ratlines-inputs.json').write_text(json.dumps({p.relative_to(ROOT).as_posix():SHA(p) for p in paths},indent=1)+'\n')
    print('Isolated sources:',len(paths),'in',LAB)
    if PATCH.exists():
        subprocess.run(['git','apply','--check',PATCH],check=True,cwd=LAB)
        subprocess.run(['git','apply',PATCH],check=True,cwd=LAB)


def emit():
    checks=json.loads((LAB/'ratlines-inputs.json').read_bytes())
    for filename,digest in checks.items():
        assert SHA(ROOT/filename)==digest,filename+': public input drift; review and rebase'
        if filename!=RIG.as_posix(): assert SHA(LAB/filename)==digest,filename
    content=''.join(difflib.unified_diff((ROOT/RIG).read_text().splitlines(True),(LAB/RIG).read_text().splitlines(True),
                                        'a/'+RIG.as_posix(),'b/'+RIG.as_posix(),n=3))
    assert content
    PATCH.write_text(content,newline='\n')
    subprocess.run(['git','apply','--check',PATCH],cwd=ROOT,check=True)
    subprocess.run(['git','apply','-R','--check',PATCH],cwd=LAB,check=True)
    print('Isolated change:',PATCH,SHA(PATCH))


if __name__=='__main__':
    if sys.argv[1:]==['--diff']: emit()
    else: prepare()
