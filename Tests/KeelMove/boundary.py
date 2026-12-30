"""Run the original AuthorityShift, raw-axis and real watch checks; no SDK restore or server."""
import json
import os
from pathlib import Path
import subprocess
import tempfile
from run import HERE, ROOT, INTEGRATED as OUT, SRC, SESSION, stage, write, digest, reverse


def both():
    OUT.mkdir(parents=True,exist_ok=True)
    results = {}
    with tempfile.TemporaryDirectory(prefix='bounds-',dir=OUT) as folder:
        work=Path(folder)
        env=dict(os.environ,TMP=folder,TEMP=folder,TMPDIR=folder,DOTNET_CLI_HOME=folder,
                 DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',GIT_CEILING_DIRECTORIES=str(work.parent))
        def call(*cmd):
            proc=subprocess.run(cmd,cwd=work,env=env,capture_output=True,text=True,encoding='utf-8',errors='replace')
            if proc.returncode:
                print(proc.stdout,proc.stderr)
                proc.check_returncode()
            return proc.stdout
        stage(work)
        version,base=[s for s in call('dotnet','--list-sdks').splitlines() if s.startswith('8.')][-1].split(' [')
        sdk=Path(base.rstrip(']'))/version
        packs=sdk.parents[1]/'packs/Microsoft.NETCore.App.Ref'
        refs=max(packs.glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.'))))/'ref/net8.0'
        files=[*(work/SRC/'Simulation').glob('*.cs'),*(work/SRC/'Session'/name for name in ['Codec.cs','GameSession.cs','Explain.cs']),
               *(ROOT/'Tests/AuthorityShift').glob('*.cs'),HERE/'Boundary.cs']
        rsp=['-nologo','-nostdlib+','-warnaserror+','-langversion:9','-main:Boundary','-out:Boundary.dll',
             *(f'-r:"{p}"' for p in refs.glob('*.dll')),*(f'"{p}"' for p in files)]
        write(work/'args.rsp','\n'.join(rsp)+'\n')
        write(work/'Boundary.runtimeconfig.json',json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
        for which,sign in [('current','-1'),('reverse-keel','1')]:
            if which=='reverse-keel':
                reverse(work,'keel')
            call('dotnet',str(sdk/'Roslyn/bincore/csc.dll'),'-noconfig','@args.rsp')
            lines=call('dotnet','Boundary.dll',sign).splitlines()
            assert lines and all(s.startswith('PASS ') for s in lines)
            print(which, *lines,sep='\n')
            results[which]={'session':digest(work/SESSION),'passes':lines}
        assert results['current']['session']==digest(ROOT/SESSION)
        assert results['current']['passes'][-2:]==results['reverse-keel']['passes'][-2:]
    write(OUT/'boundary.json',json.dumps(results,indent=2)+'\n')


if __name__=='__main__':
    both()
