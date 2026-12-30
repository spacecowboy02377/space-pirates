"""Private copy only. No restore, ordinary player, remote TCP, Unity launch or shared output."""
from pathlib import Path
import argparse, difflib, hashlib, json, os, re, shutil, subprocess, tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/BerthRepair'
SRC = Path('Unity/Assets/Scripts')
SUITES = {'Session':[], 'PrizeAudit':[], 'PayAudit':['--strict','resume-before','resume-after'],
          'PopulationFix':[], 'PopulationFinal':['rules']}
TARGETS = ('Playtest/src/index.html', 'Playtest/src/flight.js', 'Playtest/Host/Bridge.cs',
           'Unity/Assets/Scripts/Session/GameSession.cs', 'Unity/Assets/Scripts/Client/Flight.cs',
           'Unity/Assets/Scripts/Client/CanvasHud.cs')


def sha(data): return hashlib.sha256(data).hexdigest()


def snapshot():
    paths = [ROOT/'Art/Anchors/fleet.json', ROOT/'Tools/Heraldry/catalog.mjs',
             ROOT/'Playtest/Host/Bridge.cs', ROOT/'Tests/RadioWatch/Lab.cs',
             ROOT/'Tests/NativeLayout/Lens.cs', ROOT/'Tests/NativeLayout/Surface.cs',
             ROOT/'Tests/BerthChoice/check.mjs', ROOT/'Evidence/BerthChoice/Report.md']
    for d in ('Client','Session','Network','Simulation','Art','Rendering'):
        paths += list((ROOT/SRC/d).glob('*.cs'))
    paths += [p for p in (ROOT/'Playtest/src').iterdir() if p.is_file()]
    for d in SUITES:
        paths += list((ROOT/'Tests'/d).glob('*.cs'))
    paths += [p for p in HERE.iterdir() if p.suffix in ('.cs','.py','.mjs')]
    return {p.relative_to(ROOT).as_posix(): p.read_bytes() for p in sorted(paths)}


def latest(base, tail):
    return max((p for p in base.glob('8.*') if (p/tail).exists()),
               key=lambda p: tuple(map(int,p.name.split('.')))) / tail


def one(s, old, new):
    if s.count(old)!=1: raise ValueError('Fixture seam changed: '+old)
    return s.replace(old,new)


def stubs(tmp):
    # Keep actual Flight, CanvasHud, Bridge, Direct, GameSession and World. Combine the existing
    # managed device/GUI surfaces in private copies; substitute only transport and presentation edges.
    lab=(tmp/'Tests/RadioWatch/Lab.cs').read_text('utf-8-sig')
    surface=(tmp/'Tests/NativeLayout/Surface.cs').read_text('utf-8-sig')
    lens=(tmp/'Tests/NativeLayout/Lens.cs').read_text('utf-8-sig')
    lab=one(lab,'    public class Transform {}','')
    lab=one(lab,'    public class CanvasHud {public CanvasHud(Flight f){} public void Paint(){} public void Dispose(){}}','')
    lab=one(lab,'public static bool isFocused=true,runInBackground;', 'public static bool isFocused=true,runInBackground; public static void Quit()=>throw new Exception();')
    lab=one(lab,'public static void LogException(Exception e)=>throw new InvalidOperationException("Flight exception",e);', 'public static int Exceptions; public static void LogException(Exception e)=>Exceptions++;')
    lab=one(lab,'    public class Object {','    public class Object { public static void Destroy(Font f){}')
    lab=lab[:lab.index('    public static class Mathf')]+lab[lab.index('    public static class Debug'):]
    lab=one(lab,'public class OrbitalStage {','public class OrbitalStage { public Vector3 Tracked(Readout r,bool precision)=>default;')
    lab=one(lab,'internal static bool WaitForPoll;', 'internal static bool WaitForPoll=true;')
    # Non-network test ingress. Failed-address attempts end before Wire.Request, exactly like Direct.
    lab=one(lab,'PeerId=++next;', 'if(address=="bad")throw new ArgumentException("Invalid test address"); PeerId=++next;')
    surface=surface[:surface.index('namespace Solar')]+surface[surface.index('namespace UnityEngine'):]
    surface=one(surface,'    static class Object {public static void Destroy(Font font){}}','')
    surface=one(surface,'    static class Application {public static void Quit()=>throw new NotSupportedException();}','')
    surface=one(surface,'sealed class Font {','public sealed class Font {')
    surface=one(surface,'public static GUIContent none=new();public string text;', 'public static GUIContent none=new();public string text=null;')
    surface=one(surface,'Kind,Owner,Text,Key,Font,Anchor;','Kind,Owner,Text,Key=null,Font,Anchor;')
    surface=one(surface,'public static string PasswordField(Rect r,string value,char c,int length,GUIStyle s)=>throw new NotSupportedException();',
                'public static string PasswordField(Rect r,string value,char c,int length,GUIStyle s)=>value;')
    surface=one(surface,'public static string TextField(Rect r,string value,int length,GUIStyle s)=>throw new NotSupportedException();',
        '''public static string ShipText;
        public static string TextField(Rect r,string value,int length,GUIStyle s){
            if(recording && Ops.Last(o=>o.Kind=="text").Text.Contains("SHIP") && ShipText!=null){
                value=ShipText[..Math.Min(ShipText.Length,length)]; ShipText=null;
            }
            return value;
        }''')
    lens=lens[:lens.index('    static class Input {')]+lens[lens.index('    public sealed class Camera {'):lens.index('namespace Solar {')]
    lens=one(lens,'public sealed class Camera {','public sealed class Camera : MonoBehaviour { public static Camera main=new();public string tag;public bool allowHDR;')
    lens=one(lens,'nearClipPlane=>.1f;', 'nearClipPlane=.1f;')
    lens=one(lens,'farClipPlane=>12000;', 'farClipPlane=12000;')
    lens=one(lens,'public Transform transform=new();public float fieldOfView;', 'public float fieldOfView;')
    lens=one(lens,'public static float Clamp(float v,float a,float b)', 'public static int Clamp(int x,int a,int b)=>Math.Clamp(x,a,b); public static float Clamp(float v,float a,float b)')
    lens=one(lens,'public static Vector2 operator *(Vector2 a,float k)', 'public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.x+b.x,a.y+b.y);public static Vector2 operator *(Vector2 a,float k)')
    tactical=(tmp/SRC/'Client/TacticalDisplay.cs').read_text('utf-8-sig')
    face='namespace Solar { public sealed partial class CanvasHud {\n'+tactical[tactical.index('static readonly string[] postKeys'):tactical.index('        void Radar(')]+'''
        void Radar(World w,Ship s,Readout u){} void DeckMarkers(World w,Hand p,Ship s,Readout r,int notices,float guideBottom){} void Activity(Readout u){} } }'''
    for name,text in {'Lab':lab,'Surface':surface,'Lens':lens,'Face':face}.items():
        (tmp/(name+'.cs')).write_text(text,'utf-8')


def verify():
    files={r:sha(data) for r,data in snapshot().items()}
    for mode,expected in [('baseline',2),('candidate',0)]:
        data=json.loads((OUT/(mode+'.json')).read_bytes())
        assert data['mode']==mode and data['result']==expected and not data['quick'] and not data['managedOnly']
        assert data['original']==files, 'Current inputs differ from recorded '+mode+': '+str([r for r in set(data['original'])|set(files) if data['original'].get(r)!=files.get(r)])
        assert set(data['tested'])==set(TARGETS) and all((data['tested'][r]!=files[r])==(expected==0) for r in TARGETS)
        if mode=='candidate':assert data['patch']==sha((OUT/'BerthRepair.patch').read_bytes())
        log=(OUT/(mode+'.txt')).read_bytes();assert data['log']==sha(log)
        raw=(OUT/(mode+'-browser.json')).read_bytes();assert data['browser']==sha(raw)
        info=json.loads(raw);assert info['mode']==mode and info['rebound'] and info['sockets']==['ws://127.0.0.1:39493/flight']
        assert not info['blocked'] and not info['errors'] and not info['binary']
        assert set(info['shots'])=={'denial','correction','returned','options','fresh','wreck'}
        assert all(sha((OUT/p['file']).read_bytes())==p['sha256'] for p in info['shots'].values())
        verdicts=[v['ok'] for v in info['checks']];assert all(verdicts)==(expected==0)
        tests=log.decode().split('PASS build Probe')[1].split('Managed failed:')[0]
        n=len(re.findall(r'^(?:PASS|FAIL) ',tests,re.M));fails=len(re.findall('^FAIL ',tests,re.M))
        assert (fails==0)==(expected==0)
        regression=log.decode().split('PASS build Session')[1];assert 'FAIL ' not in regression
        extra=len(re.findall(r'^PASS (?!build |original inputs |verified screenshots )',regression,re.M))
        print(f'{mode}: managed {n-fails}/{n}, browser {sum(verdicts)}/{len(verdicts)}, existing {extra} passed. Verified {len(info["shots"])} images.')
    print('PASS matching source fingerprints:',len(files),'/ candidate patch:',data['patch'])
    return 0


def run(args):
    if args.verify:return verify()
    DOTNET=Path(shutil.which('dotnet')).parent
    OUT.mkdir(exist_ok=True)
    assert OUT.resolve()==OUT and HERE.resolve()==HERE
    files=snapshot()
    trace=[]
    log=lambda text: (trace.append(text),print(text,flush=True))
    mode='integrated' if args.integrated else 'baseline' if args.baseline else 'candidate'
    with tempfile.TemporaryDirectory(dir=OUT,prefix='isolated-') as sandbox:
        tmp=Path(sandbox)
        env=dict(os.environ,DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',
                 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                 DOTNET_EnableDiagnostics='0',DOTNET_PROCESSOR_COUNT='2',ASPNETCORE_ENVIRONMENT='Production')
        for var in ('TEMP','TMP','TMPDIR','DOTNET_CLI_HOME','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','NUGET_SCRATCH'):
            env[var]=sandbox
        for rel,data in files.items():
            (tmp/rel).parent.mkdir(exist_ok=True,parents=True); (tmp/rel).write_bytes(data)
        def call(cmd,*,allow=(),data=None,timeout=120):
            r=subprocess.run(cmd,cwd=tmp,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,input=data,timeout=timeout)
            text=r.stdout.decode('utf-8','replace').replace('\r','').strip()
            if text:log(text.replace(str(tmp),'[private]'))
            if r.returncode not in (0,*allow):raise RuntimeError(f'{Path(cmd[0]).name} exited {r.returncode}')
            return r.returncode
        log('BerthRepair / '+mode+' / production snapshot + in-memory match transport')
        if mode=='candidate':
            diff=(OUT/'BerthRepair.patch').read_bytes()
            assert set(re.findall(r'^--- a/(.+)$',diff.decode(),re.M))==set(TARGETS)
            assert set(re.findall(r'^\+\+\+ b/(.+)$',diff.decode(),re.M))==set(TARGETS)
            for reverse in (False,True,False):
                call(['patch','-p1','--batch','--binary','--fuzz=0','--no-backup-if-mismatch','-R' if reverse else '-N'],data=diff)
                if reverse:
                    assert all((tmp/r).read_bytes()==files[r] for r in TARGETS)
                else:
                    actual=''.join(''.join(difflib.unified_diff(files[r].decode().splitlines(True),
                          (tmp/r).read_bytes().decode().splitlines(True),'a/'+r,'b/'+r)) for r in TARGETS)
                    assert actual.encode()==diff,'offset, fuzz or changed input'
            log('PASS exact forward / byte-identical reverse / exact reapply; sha256 '+sha(diff))
        sources=tmp/SRC
        compiler=latest(DOTNET/'sdk','Roslyn/bincore/csc.dll')
        refs=sorted(latest(DOTNET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll'))
        asp=sorted(latest(DOTNET/'packs/Microsoft.AspNetCore.App.Ref','ref/net8.0').glob('*.dll'))
        log('Compiler '+compiler.parents[2].name+' / reference pack '+refs[0].parents[2].name)
        usings=tmp/'Usings.cs';usings.write_text(''.join('global using System'+x+';\n' for x in ('','.Collections.Generic','.Linq','.IO','.Threading','.Threading.Tasks')))
        def build(name,cs,assemblies=refs,options=(),lib=False):
            dll=tmp/(name+'.dll'); response=tmp/(name+'.rsp')
            inputs=[*(('"'+str(p)+'"') for p in cs),*('-r:"'+str(p)+'"' for p in assemblies)]
            response.write_text('\n'.join(['-nostdlib+','-nologo','-warnaserror+','-optimize+','-out:"'+str(dll)+'"',*options,*inputs]),'utf-8')
            call(['dotnet',compiler,'-noconfig','@'+response.name])
            if not lib:
                framework='Microsoft.AspNetCore.App' if name=='Probe' else 'Microsoft.NETCore.App'
                dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0','framework':{'name':framework,'version':'8.0.0'}}}))
            log('PASS build '+name)
        shared=[*sorted((sources/'Simulation').glob('*.cs')),*sorted((sources/'Session').glob('*.cs'))]
        model=[p for p in shared if p.name!='Direct.cs']
        if not args.quick:
            urefs=[*sorted((DOTNET/'packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1').glob('*.dll')),
                *sorted(Path('C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed/UnityEngine').glob('UnityEngine.*Module.dll')),
                *sorted((ROOT/'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1').glob('*.dll'))]
            allcs=[p for d in ('Simulation','Session','Network','Art','Client','Rendering') for p in sorted((sources/d).glob('*.cs'))]
            build('Assembly-CSharp',allcs,urefs,['-target:library','-langversion:9','-define:UNITY_2022_3;UNITY_5_3_OR_NEWER;UNITY_STANDALONE_WIN;ENABLE_LEGACY_INPUT_MANAGER'],True)
            build('BridgeReal', [usings,*shared,*[p for p in (sources/'Network').glob('*.cs') if p.name!='ProximityVoice.cs'],tmp/'Playtest/Host/Bridge.cs'],refs,['-target:library','-define:DIRECT'],True)
            build('BridgeSolo', [usings,*model,tmp/'Playtest/Host/Bridge.cs'],refs,['-target:library'],True)
        stubs(tmp)
        build('Probe',[*tmp.glob('*.cs'),*shared,sources/'Client/Flight.cs',sources/'Client/CanvasHud.cs',
              *sorted((sources/'Network').glob('Voice*.cs')),sources/'Network/ProximityVoice.cs',tmp/'Playtest/Host/Bridge.cs',tmp/'Tests/BerthRepair/Probe.cs'],
              refs+asp,['-define:DIRECT;ENABLE_LEGACY_INPUT_MANAGER'])
        failed=call(['dotnet','Probe.dll'],allow=(2,))
        if not args.managed:
            failed|=call(['node',HERE/'browser.mjs',mode,*(['scratch'] if args.quick else [])],allow=(2,),timeout=160)
        if not args.quick:
            for suite,opts in SUITES.items():
                build(suite,[usings,*model,*sorted((tmp/'Tests'/suite).glob('*.cs'))])
                call(['dotnet',suite+'.dll',*opts])
        final=snapshot()
        changed=[r for r in sorted(files.keys()|final.keys()) if final.get(r)!=files.get(r)]
        assert not changed,'Sources changed during run; repeat on stable inputs: '+str(changed)
        log('PASS original inputs unchanged; test failures='+str(bool(failed)))
        evidence={'mode':mode,'quick':args.quick,'managedOnly':args.managed,'result':failed,
          'patch':sha(diff) if mode=='candidate' else None,
          'original':{r:sha(b) for r,b in files.items()},'tested':{r:sha((tmp/r).read_bytes()) for r in TARGETS}}
        if not args.managed and not args.quick:
            browser=(OUT/(mode+'-browser.json')).read_bytes()
            evidence['browser']=sha(browser)
            info=json.loads(browser);assert info['rebound'] and info['mode']==mode
            assert all(sha((OUT/p['file']).read_bytes())==p['sha256'] for p in info['shots'].values())
            log('PASS verified screenshots and browser transcript; sha256 '+sha(browser))
    if not args.quick and not args.managed:
        transcript=('\n'.join(trace)+'\n').encode();evidence['log']=sha(transcript)
        (OUT/(mode+'.txt')).write_bytes(transcript)
        (OUT/(mode+'.json')).write_text(json.dumps(evidence,indent=2)+'\n','utf-8')
    return failed

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--verify',action='store_true',help='offline check of source, logs, screenshots and candidate patch fingerprints')
    versions=parser.add_mutually_exclusive_group()
    versions.add_argument('--baseline',action='store_true',help='strict red test of current unmodified source')
    versions.add_argument('--integrated',action='store_true',help='exercise the current source as-is without altering historical results')
    parser.add_argument('--quick',action='store_true',help='skip full managed compiles and existing regression suites')
    parser.add_argument('--managed',action='store_true',help='skip browser and loopback sandbox')
    raise SystemExit(run(parser.parse_args()))
