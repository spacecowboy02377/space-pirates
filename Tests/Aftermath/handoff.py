"""Create the two one-line stage handoffs; test private copies only."""
import difflib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Evidence/Aftermath'
STAGE='Playtest/src/stage.js'
ORBITAL='Unity/Assets/Scripts/Client/OrbitalStage.cs'
WIRES={STAGE:[('new Vessel(this.scene,this.yard,a,metres>290)',
               'new Vessel(this.scene,this.yard,a,metres>290,this.wreckage.witness(a))')],
       ORBITAL:[('new Craft(kit,a,eye>290)','new Craft(kit,a,eye>290,wreckage.WitnessFor(a))')]}


def wire(name,source):
    for old,new in WIRES[name]:
        if new in source:continue
        assert source.count(old)==1, (name,old)
        source=source.replace(old,new)
    return source


def main():
    OUT.mkdir(parents=True,exist_ok=True)
    change=[]
    for name in WIRES:
        src=(ROOT/name).read_text(encoding='utf-8-sig')
        change.extend(difflib.unified_diff(src.splitlines(True),wire(name,src).splitlines(True),'a/'+name,'b/'+name,n=2))
    if change:(OUT/'stage-handoff.diff').write_bytes(''.join(change).encode())
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work = Path(tmp)
        for f in (ROOT/'Playtest/src').iterdir():
            if f.suffix in ['.js','.html','.svg','.css']:shutil.copyfile(f,work/f.name)
        path=work/'stage.js'
        path.write_bytes(wire(STAGE,path.read_text(encoding='utf-8-sig')).encode())
        env=dict(os.environ,TMP=tmp,TEMP=tmp,TMPDIR=tmp)
        subprocess.run(['node','Tests/Aftermath/cull.mjs',work.relative_to(ROOT).as_posix()],cwd=ROOT,env=env,check=True)


if __name__=='__main__':main()
