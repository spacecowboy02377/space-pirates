"""Offline A/B against the 04.5 developer snapshot. Never build inside the source tree."""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/BellWatch'
BASE = ROOT/'Evidence/Release045/Source/Build 04.5'
SCRIPTS = Path('Unity/Assets/Scripts')
DOTNET = Path(shutil.which('dotnet')).parent
sys.path.insert(0,str(HERE.parent/'Placards'))
from wire import wire


def latest(base, part):
    return max((d for d in base.glob('8.*') if (d/part).exists()), key=lambda d:tuple(map(int,d.name.split('.'))))/part


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def files():
    for part in ['Simulation','Session']:
        for src in (BASE/SCRIPTS/part).glob('*.cs'):
            if src.name!='Direct.cs':yield src.relative_to(BASE)
    for name in ['CanvasHud','GlobePose','OrbitalStage','TacticalDisplay','Placards']:
        yield SCRIPTS/'Client'/(name+'.cs')
    for src in (BASE/'Playtest/src').iterdir():
        if src.is_file():yield src.relative_to(BASE)
    yield Path('Art/Anchors/fleet.json')
    yield Path('Tools/Heraldry/catalog.mjs')


def execute(dest,kind,web):
    dest.mkdir(parents=True)
    inputs={p.as_posix():sha(BASE/p) for p in files()}
    with TemporaryDirectory(prefix='private-',dir=dest) as work:
        tmp=Path(work)
        env=dict(os.environ,TMP=work,TEMP=work,TMPDIR=work,DOTNET_CLI_HOME=work,DOTNET_CLI_TELEMETRY_OPTOUT='1',
                 DOTNET_NOLOGO='1',DOTNET_EnableDiagnostics='0',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_PROCESSOR_COUNT='2')
        def run(*cmd):
            result=subprocess.run(cmd,cwd=tmp,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
            text=result.stdout.decode('utf8',errors='replace').replace('\r\n','\n')
            print(text,end='',flush=True)
            with (dest/'run.txt').open('a',encoding='utf8') as log:log.write(text)
            if result.returncode:raise SystemExit(f'{cmd[0]} failed: {result.returncode}')
        for rel in inputs:
            file=tmp/rel;file.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(BASE/rel,file)
        if kind=='after':
            run('git','apply','--check','--whitespace=error',HERE/'integration.patch')
            run('git','apply','--whitespace=error',HERE/'integration.patch')
        changes={rel:sha(tmp/rel) for rel,old in inputs.items() if sha(tmp/rel)!=old}
        sources=[tmp/rel for rel in inputs if rel.endswith('.cs')]
        sources += [HERE.parent/'NativeLayout'/n for n in ['Lens.cs','Surface.cs']]
        for src in sources:
            data=wire(src.name,src.read_text('utf-8-sig'))
            (tmp/src.name).write_text(data,'utf8')
        (tmp/'Party.cs').write_text((HERE.parent/'Binnacle/Party.cs').read_text('utf8'),'utf8')
        (tmp/'Bell.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}),'ascii')
        csc=latest(DOTNET/'sdk','Roslyn/bincore/csc.dll');refs=latest(DOTNET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0')
        run('dotnet',csc,'-nologo','-nostdlib+','-noconfig','-langversion:9','-warnaserror+','-optimize-',
            '-out:Bell.dll','-main:Bell',*['-r:'+str(p) for p in refs.glob('*.dll')],*[p.name for p in tmp.glob('*.cs')],*HERE.glob('*.cs'))
        run('dotnet','Bell.dll',dest,kind)
        if web:run('node',HERE/'flight.mjs',dest,BASE/'Builds/Playtest/Flight',kind)
        assert inputs=={p.as_posix():sha(BASE/p) for p in files()},'source changed during run'
        (dest/'inputs.json').write_text(json.dumps(dict(source=BASE.name,hashes=inputs,changes=changes,
            patch=sha(HERE/'integration.patch') if changes else None,compiler=str(csc),
            harness={p.name:sha(p) for p in HERE.iterdir() if p.is_file()}),indent=1),'utf8')


if __name__=='__main__':
    if not __debug__:raise SystemExit('enable assertions')
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('label');parser.add_argument('kind',choices=['before','after','red','pair'])
    parser.add_argument('--managed-only',action='store_true')
    args=parser.parse_args()
    assert args.label.isalnum(),'use a fresh alphanumeric evidence label'
    for kind in ['before','after'] if args.kind=='pair' else [args.kind]:
        execute(OUT/args.label/kind,kind,not args.managed_only)
