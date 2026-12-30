"""Exercise the real 12 + 12 party and the production tactical layout in a disposable process."""
from pathlib import Path
from tempfile import TemporaryDirectory
from shutil import copyfile
import json
import math
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Placards'))
from check import NET, latest, prepare


def observe(dest):
    with TemporaryDirectory(dir=dest) as folder:
        tmp=Path(folder)
        prepare(tmp)
        compiler=latest(NET/'sdk','Roslyn/bincore/csc.dll')
        refs=latest(NET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll')
        src=[p.name for p in tmp.glob('*.cs') if p.name!='Probe.cs']
        subprocess.run(['dotnet',compiler,'-nologo','-noconfig','-nostdlib+','-langversion:9','-warnaserror+',
                        '-optimize-','-out:Probe.dll',*['-r:'+str(p) for p in refs],*src,
                        HERE.parent/'Binnacle/Party.cs',HERE/'Crew.cs'],cwd=tmp,check=True)
        subprocess.run(['dotnet','Probe.dll',dest/'session.json'],cwd=tmp,check=True)
        copyfile(tmp/'draw.jsonl',dest/'draw.jsonl')


def verify(dest, baseline=None):
    rows=[json.loads(line) for line in (dest/'draw.jsonl').read_text('utf8').splitlines()]
    if baseline:
        old=[json.loads(line) for line in (baseline/'draw.jsonl').read_text('utf8').splitlines()]
        assert (dest/'session.json').read_bytes()==(baseline/'session.json').read_bytes()
        assert [{**r,'bars':[]} for r in rows]==old, 'changed target, captions, layout, party or camera'
    assert len(rows)==len({(r['name'],r['width']) for r in rows})==192
    missed=[];total=0
    for r in rows:
        if r['name'][3:] not in ('cross','helm','defend','board','deck','below','cabin'):
            assert not r['bars'],r
            continue
        assert r['present'] and r['foe'] and r['hits']==0,r
        total+=1
        if not r['bars']:
            missed.append((r['name'],r['width']));continue
        bands=sorted(r['bars'],key=lambda p:-p[2]);x,y,w,h=bands[0]
        assert [round(b[2]) for b in bands]==[15,11,7,3],r
        tip=bands[-1];px,py=tip[0]+1.5,tip[1]+1
        assert min(math.dist((px,py),r[key]) for key in ('head','foot'))<9,r
    print(len(rows),'native layouts;',total-len(missed),'local marks of',total,'; absent:',missed[:10])
    assert total==112 and not missed,'missing local mark'


if __name__=='__main__':
    if not __debug__:raise SystemExit('Enable assertions')
    out=Path(sys.argv[1]).resolve();out.mkdir(parents=True)
    observe(out);verify(out,Path(sys.argv[2]) if len(sys.argv)>2 else None)
