"""Offline FrameTime launcher. Uses installed Roslyn directly; no restore, shared builds or live sockets."""
from pathlib import Path
import argparse, json, os, re, subprocess, sys, tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / 'FrameTime'
SCRIPTS = ROOT / 'Unity' / 'Assets' / 'Scripts'

def run(*args, **kwargs):
    result=subprocess.run([str(a) for a in args], **kwargs)
    if result.returncode:raise SystemExit(result.returncode)
    return result

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--quick', action='store_true', help='skip wall-clock integration')
    parser.add_argument('--proposal',action='store_true',help='test suggested changes only in a disposable copy')
    args=parser.parse_args()
    target=OUT/'proposal' if args.proposal else OUT
    target.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='offline-',dir=OUT) as tmp:
        tmp=Path(tmp)
        os.environ.update(TEMP=str(tmp),TMP=str(tmp),TMPDIR=str(tmp),DOTNET_CLI_HOME=str(tmp),
            DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
            DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true')
        available=run('dotnet','--list-sdks',capture_output=True,text=True).stdout
        sdks=re.findall(r'^(8\.\S+) \[([^\]]+)\]',available,re.M)
        if not sdks:raise SystemExit('Requires the installed .NET 8 SDK and Node, no restore performed')
        sdk,folder=sdks[-1]
        compiler=Path(folder)/sdk/'Roslyn/bincore/csc.dll'
        ref=max((Path(folder).parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'),
                key=lambda x:tuple(map(int,x.parents[1].name.split('.'))))
        bridge=ROOT/'Playtest/Host/Bridge.cs'
        flight=ROOT/'Playtest/src/flight.js'
        files=[*sorted((SCRIPTS/'Simulation').glob('*.cs')),
            *(f for f in sorted((SCRIPTS/'Session').glob('*.cs')) if f.name!='Direct.cs'),
            HERE/'Checks.cs']
        if not args.quick:files.extend([SCRIPTS/'Network/VoicePacket.cs',bridge,HERE/'Wall.cs'])
        if args.proposal:
            from proposal import stage
            replacements=stage(ROOT,tmp,target)
            flight=replacements[flight]
            files=[replacements.get(f,f) for f in files]
        run('node',HERE/'input.mjs',flight,tmp/'traces.json')
        dll=tmp/'Checks.dll'
        dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{
            'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}),encoding='utf8')
        run('dotnet',compiler,'-nologo','-target:exe','-optimize+','-langversion:12','-define:QUICK' if args.quick else '-define:DIRECT',
            '-out:'+str(dll),*('-r:'+str(f) for f in sorted(ref.glob('*.dll'))),*files,cwd=tmp)
        result=subprocess.run(['dotnet',str(dll),str(tmp/'traces.json'),str(target),
             '--saves',str(tmp/'saves'),'quick' if args.quick else 'all'],cwd=tmp)
        return result.returncode

if __name__=='__main__':
    sys.exit(main())
