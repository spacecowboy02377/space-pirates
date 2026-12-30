"""Offline compiler for game sessions and the independent mesh-parity probe. No Editor or package restore."""
import json, os, shutil, subprocess, sys, tempfile
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parents[1]
base=root/'Evidence/Release045/Source/Build 04.5'
scripts=base/'Unity/Assets/Scripts'
out=root/'Evidence/Nameboard'
net=Path(shutil.which('dotnet')).parent

def latest(p,sub):
    return max((n for n in (net/p).glob('8.*') if (n/sub).is_dir() or (n/sub).is_file()),key=lambda v:tuple(map(int,v.name.split('.'))))/sub

def main():
    out.mkdir(exist_ok=True)
    src=[p for group in ['Simulation','Session'] for p in (scripts/group).glob('*.cs') if p.name!='Direct.cs']
    native='--mesh' in sys.argv
    if native:src += [here/'Probe.cs',out/'Applied/Unity/Assets/Scripts/Client/Nameboard.cs']
    else:src += [here/'Sail.cs']
    with tempfile.TemporaryDirectory(dir=out) as d:
        env=dict(os.environ,TMPDIR=d,TEMP=d,TMP=d,DOTNET_CLI_HOME=d,DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_EnableDiagnostics='0',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
        csc=latest('sdk','Roslyn/bincore/csc.dll');refs=latest('packs/Microsoft.NETCore.App.Ref','ref/net8.0')
        (Path(d)/'Proof.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}),'ascii')
        def run(*args):
            code=subprocess.run(['dotnet',*args],cwd=d,env=env).returncode
            if code:raise SystemExit(code)
        run(csc,'-nologo','-noconfig','-nostdlib+','-langversion:9','-warnaserror+','-out:Proof.dll',*['-r:'+str(p) for p in refs.glob('*.dll')],*src)
        run('Proof.dll',out/'tape.json',out/'managed.json')
if __name__=='__main__':main()
