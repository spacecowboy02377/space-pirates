"""From repo root: python -B Tests/WindVane/check.py. No restore, browser or Unity process."""
import json, os, re, shutil, subprocess, sys, tempfile
from pathlib import Path

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=ROOT/'Evidence/WindVane'
SRC=ROOT/'Unity/Assets/Scripts'
UNITY=Path('C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed/UnityEngine')
NET=Path(shutil.which('dotnet')).parent

def latest(base, child):
    return max((d for d in base.glob('8.*') if (d/child).exists()),key=lambda d:tuple(map(int,d.name.split('.'))))/child

def preview(path):
    """Apply only the proposed matching lines in memory; the source tree stays read-only."""
    text=path.read_text(encoding='utf-8')
    patch=(HERE/('forecast.patch' if path.name=='Telemetry.cs' else 'wind.patch')).read_text(encoding='utf-8')
    part=patch.split('+++ b/'+path.relative_to(ROOT).as_posix()+'\n')[1].split('--- a/')[0]
    for hunk in re.split(r'^@@ .*?@@\n',part,flags=re.M)[1:]:
        lines=hunk.splitlines(keepends=True)
        old=''.join(s[1:] for s in lines if s.startswith('-'))
        new=''.join(s[1:] for s in lines if s.startswith('+'))
        if new in text: continue
        if not old or text.count(old)!=1: raise ValueError('Patch no longer matches '+path.name)
        text=text.replace(old,new)
    return text

def main(tmp):
    env=dict(os.environ, DOTNET_CLI_HOME=str(tmp), DOTNET_CLI_TELEMETRY_OPTOUT='1',
             DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',DOTNET_EnableDiagnostics='0',
             TMP=str(tmp), TEMP=str(tmp), TMPDIR=str(tmp))
    csc=latest(NET/'sdk','Roslyn/bincore/csc.dll')
    refs=list(latest(NET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll'))
    refs.extend(UNITY/('UnityEngine.'+n+'Module.dll') for n in ('Core','TextRendering','IMGUI'))
    sources=[f for d in ('Simulation','Session') for f in (SRC/d).glob('*.cs') if f.name!='Direct.cs']
    proposed='--preview' in sys.argv
    load=preview if proposed else lambda f:f.read_text(encoding='utf-8')
    radar=load(SRC/'Client/TacticalDisplay.cs')
    canvas=load(SRC/'Client/CanvasHud.cs')
    flight=ROOT/'Playtest/src/hud.js'
    if proposed:
        (tmp/'hud.mjs').write_text(load(flight),encoding='utf-8')
        flight=tmp/'hud.mjs'
        telemetry=SRC/'Session/Telemetry.cs'
        (tmp/telemetry.name).write_text(load(telemetry),encoding='utf-8')
        sources[sources.index(telemetry)]=tmp/telemetry.name
    # Execute the managed Radar method and actual speed-strip statement; intercept only draw calls.
    body=re.search(r'        void Radar\(.*?^        }',radar,re.M|re.S)[0]
    speed='\n'.join(x for x in canvas.splitlines() if 'Text("SOL WIND' in x or 'Text("LOCK   /' in x or 'Text(u.advice,' in x)
    (tmp/'Capture.cs').write_text("""using System;using System.Linq;using Solar;using UnityEngine;using static UnityEngine.Mathf;
class Capture {
    const float h=780;
"""+re.search(r'static readonly Color ink=.*?;',canvas,re.S)[0]+"""
    string label,bearing,advice;readonly System.Collections.Generic.List<float[]> dots=new(),cover=new();
    float ox,oy;
    void Box(float x,float y,float w,float h,Color c){
        if(c==line&&h==1&&w>100){ox=x+w/2;oy=y;}
        if(c==aqua&&w==2&&h==2)dots.Add(new[]{x+w/2-ox,y+h/2-oy});
        if(c==white)cover.Add(new[]{x-ox,y-oy,x+w-ox,y+h-oy});
    }
    void Text(string text,params object[] unused){if(text.StartsWith("SOL"))label=text;if(text.StartsWith("LOCK"))bearing=text;if(text.Contains("Iron #"))advice=text;}
    public object Draw(World world,Ship s,Readout u){Radar(world,s,u);float cx=630,w=1260,y=22,guideY=74;
""" + speed + """
        return new{dots,cover,label,bearing,advice};}
""" + body + '\n}',encoding='utf-8')
    (tmp/'Wind.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    subprocess.run(['dotnet',csc,'-nologo','-noconfig','-nostdlib+','-langversion:9','-out:Wind.dll',
                    *['-r:'+str(f) for f in refs],*sources,HERE/'Check.cs','Capture.cs'],env=env,cwd=tmp,check=True)
    sim=subprocess.run(['dotnet','Wind.dll',UNITY],env=env,cwd=tmp,capture_output=True)
    print(sim.stderr.decode().strip(),flush=True);sim.check_returncode()
    hud=subprocess.run(['node',HERE/'hud.mjs',flight],input=sim.stdout,stdout=subprocess.PIPE,cwd=tmp,env=env)
    report=sim.stderr+hud.stdout
    (OUT/('preview.txt' if proposed else 'actual.txt')).write_bytes(report)
    print(hud.stdout.decode().strip());return hud.returncode

if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as folder:
        raise SystemExit(main(Path(folder)))
