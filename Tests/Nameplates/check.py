"""Offline .NET 8, no restore or Unity. Only compile disposable private copies."""
import argparse
import difflib
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
from widths import measure

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT/'Unity/Assets/Scripts'
OUT = ROOT/'Evidence/Nameplates'
NET = Path(shutil.which('dotnet')).parent


def latest(directory, suffix):
    return max((p for p in directory.glob('8.*') if (p/suffix).exists()),
               key=lambda p: tuple(map(int,p.name.split('.'))))/suffix


def sources():
    files = [p for area in ['Session','Simulation'] for p in (SRC/area).glob('*.cs') if p.name != 'Direct.cs']
    files += [SRC/'Client'/f for f in ['CanvasHud.cs','TacticalDisplay.cs','Placards.cs','OrbitalStage.cs','GlobePose.cs']]
    files += [HERE.parent/'NativeLayout'/f for f in ['Lens.cs','Surface.cs']]
    files += list(HERE.glob('*.cs'))
    files += [ROOT/'Playtest/src'/f for f in ['stage.js','hud.js','ships.js','style.css','globe-pose.js','placards.js','wreckage.js']]
    files += [HERE/f for f in ['check.py','scope.mjs','widths.py','wiring.py']]
    return {p:p.read_text(encoding='utf-8-sig') for p in sorted(files)}


def camera(name, text):
    # As in Tests/NativeLayout: real camera method, only the lens/GUI are CPU recording surfaces.
    if name == 'OrbitalStage.cs':
        method = '\n'.join(re.findall(r'^        (?:static void DuelFrame|void FrameCamera)\(.*?^        }', text, re.S|re.M))
        return ('using UnityEngine;using static Solar.StageKit;using static UnityEngine.Mathf;\n'
                'namespace Solar {public sealed partial class OrbitalStage {\n'+method+'\n}}')
    if name == 'Lens.cs':
        if 'wasInTray' not in text:
            text=text.replace('bool dragging,','bool wasInTray,dragging,')
        if 'float aspect' not in text:
            text=text.replace('public float fieldOfView;', 'public float fieldOfView;public float aspect=>(float)Screen.width/Screen.height;')
    if name == 'GlobePose.cs':
        return text[:text.index('static Quaternion Axis')] + text[text.index('const float EyeRadius='):]
    return text


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--trial',action='store_true',help='wire the helper in memory, never write shared sources')
    trial = parser.parse_args().trial
    stem = 'trial' if trial else 'actual'
    files = sources()
    OUT.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=stem+'-',dir=OUT) as folder:
        tmp=Path(folder)
        env = dict(os.environ, TMP=folder,TEMP=folder,TMPDIR=folder, DOTNET_CLI_HOME=folder,
                   DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_PROCESSOR_COUNT='2',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_EnableDiagnostics='0',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false')
        diff=[]
        for path,text in files.items():
            if trial:
                from wiring import wire
                wired=wire(path.name,text)
                key=path.relative_to(ROOT).as_posix()
                diff.extend(difflib.unified_diff(text.splitlines(True),wired.splitlines(True),'a/'+key,'b/'+key))
                text=wired
            (tmp/path.name).write_text(camera(path.name,text),encoding='utf8')
        if trial:
            (OUT/'integration.diff').write_text(''.join(diff),encoding='utf8',newline='\n')
        (tmp/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
              'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}),encoding='ascii')
        compiler=latest(NET/'sdk','Roslyn/bincore/csc.dll')
        refs=latest(NET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll')
        build=subprocess.run(['dotnet',compiler,'-nologo','-noconfig','-nostdlib+','-optimize-',
            '-langversion:9','-warnaserror+','-out:Probe.dll',*['-r:'+str(p) for p in refs],
            *[p.name for p in sorted(tmp.glob('*.cs'))]],cwd=tmp,env=env)
        if build.returncode:
            raise SystemExit('Isolated compile failed')
        run=subprocess.run(['dotnet','Probe.dll'],cwd=tmp,env=env,stdout=subprocess.PIPE,encoding='utf8')
        print(run.stdout if run.returncode not in (0,1) else '\n'.join(run.stdout.splitlines()[:9]),flush=True)
        if run.returncode not in [0,1] or not (tmp/'report.json').exists():
            raise SystemExit('Scenario did not finish')
        report=json.loads((tmp/'report.json').read_text('utf8'))
        summary=f"{report['checks']} identity checks; "+measure(report,tmp,env)
        report['stateSHA256']=hashlib.sha256((tmp/'state.jsonl').read_bytes()).hexdigest()
        details='\n'.join(f'{k}: {v}' for k,v in report['issues'].items())
        print(summary,details,sep='\n')
        report['sources']={p.relative_to(ROOT).as_posix():hashlib.sha256(data.encode('utf8')).hexdigest() for p,data in files.items()}
        report['mode']=stem
        if files != sources():
            raise RuntimeError('Inputs changed during replay. Run again on a stable source snapshot.')
        (OUT/(stem+'.txt')).write_text(run.stdout+summary+'\n'+details+'\n',encoding='utf8')
        (OUT/(stem+'.json')).write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n',encoding='utf8')
        return int(bool(report['issues']))


if __name__=='__main__':
    raise SystemExit(main())
