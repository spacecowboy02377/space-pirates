"""Offline by default. --stage-q additionally drives a disposable loopback-only solo voyage."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
from wire import wire
from proof import check,stage_check

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
SRC=ROOT/'Unity/Assets/Scripts'
OUT=ROOT/'Evidence/Placards'
NET=Path(shutil.which('dotnet')).parent


def latest(base, child):
    return max((v for v in base.glob('8.*') if (v/child).exists()),key=lambda v:tuple(map(int,v.name.split('.'))))/child


def prepare(tmp):
    sources=[p for d in ['Simulation','Session'] for p in (SRC/d).glob('*.cs') if p.name!='Direct.cs']
    sources += [SRC/'Client'/name for name in ['OrbitalStage.cs','GlobePose.cs','CanvasHud.cs','TacticalDisplay.cs','Placards.cs']]
    sources += [HERE.parent/'NativeLayout'/name for name in ['Lens.cs','Surface.cs']]
    sources += [HERE/'Probe.cs']
    for path in sources:
        s=path.read_text('utf-8-sig')
        t=wire(path.name,s)
        (tmp/path.name).write_text(t,'utf8')
    (tmp/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}),'ascii')


def main():
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument('--render',action='store_true',help='also run local Chrome with CPU SwiftShader')
    args.add_argument('--stage-q',action='store_true',help='exercise the frozen Stage-Q build on its own port 39512')
    options=args.parse_args()
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='isolated-',dir=OUT) as folder:
        tmp=Path(folder)
        env=dict(os.environ,TMP=folder,TEMP=folder,TMPDIR=folder,DOTNET_CLI_HOME=folder,DOTNET_CLI_TELEMETRY_OPTOUT='1',
                 DOTNET_NOLOGO='1',DOTNET_EnableDiagnostics='0',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_PROCESSOR_COUNT='2')
        logs=[]
        def run(*cmd):
            result=subprocess.run(cmd,cwd=tmp,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
            text=result.stdout.decode('utf8',errors='replace').replace('\r\n','\n')
            print(text,end='',flush=True);logs.append(text)
            if result.returncode:raise SystemExit(f'{cmd[0]} failed: {result.returncode}')
        prepare(tmp)
        compiler=latest(NET/'sdk','Roslyn/bincore/csc.dll')
        refs=latest(NET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll')
        run('dotnet',compiler,'-nologo','-noconfig','-nostdlib+','-langversion:9','-warnaserror+','-optimize-',
            '-out:Probe.dll',*['-r:'+str(p) for p in refs],*[p.name for p in tmp.glob('*.cs')])
        run('dotnet','Probe.dll')
        run('node','--test',HERE/'check.mjs')
        if options.render:
            run('node',HERE/'render.mjs')
            check()
        if options.stage_q:
            run('node',HERE/'stage-q.mjs')
            stage_check()
        if options.render or options.stage_q:
            logfile='test-run.txt' if options.render and options.stage_q else 'render-run.txt' if options.render else 'stage-q/test-run.txt'
            (OUT/logfile).write_text(''.join(logs),'utf8',newline='\n')


if __name__=='__main__':main()
