"""Offline sightline acceptance. No project build, package restore, player, server or save."""
import argparse
import gzip
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import tempfile
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Sightline'
SRC = ROOT/'Unity/Assets/Scripts'
CLIENT = SRC/'Client'
PLAY = ROOT/'Playtest/src'
PATCH = HERE/'sightline.patch'
RECORDERS = HERE/'recorders.patch'
PARALLAX = ROOT/'Tests/Parallax'
LAYOUT = ROOT/'Tests/NativeLayout'
LEGACY = [ROOT/'Tests'/name for name in ('ArcSafety/Program.cs','ArcSafety/Combat.cs',
    'GunDirector/Program.cs','Session/DeckChecks.cs','Parallax/Packets.cs','Parallax/NativeHud.cs',
    'NativeLayout/Lens.cs','NativeLayout/Surface.cs','NativeLayout/Dial.cs','NativeLayout/Scenarios.cs','NativeLayout/Audit.cs')]
UNITY = Path(os.getenv('UnityData') or ElementTree.parse(
    ROOT/'Tests/UnityCompile/References/Directory.Build.props').findtext('.//UnityData'))/'Managed/UnityEngine'
CORE = [p for group in ('Session','Simulation') for p in sorted((SRC/group).glob('*.cs'))
        if p.name not in {'Direct.cs','SoloSlot.cs','VoyageFile.cs'}]
CLIENTS = [CLIENT/(n+'.cs') for n in ('OrbitalStage','TacticalDisplay','StageKit','CanvasHud','Placards','Manometer','GlobePose','Flight')]
INPUTS = CORE + CLIENTS + sorted(PLAY.glob('*.js')) + [ROOT/'Tests/Parallax/sink.mjs',
    ROOT/'Art/Anchors/fleet.json',ROOT/'Tools/Heraldry/catalog.mjs',
    ROOT/'Playtest/node_modules/three/build/three.module.js', ROOT/'Playtest/node_modules/three/build/three.core.js']


def digest(paths):
    h = hashlib.sha256()
    for p in sorted(paths):
        h.update(p.relative_to(ROOT).as_posix().encode()+b'\0'+hashlib.sha256(p.read_bytes()).digest())
    return h.hexdigest()


def preview(source,patch):
    """Consume the actual unified diff. Never apply to production, even for a dry run."""
    diff = patch.read_text(encoding='utf-8').splitlines(keepends=True)
    count = 0
    while diff:
        name = re.fullmatch(r'--- a/(.+)\n',diff.pop(0))[1]
        assert diff.pop(0) == '+++ b/'+name+'\n'
        path = ROOT/name
        text = source[path]
        delta = 0
        while diff and diff[0].startswith('@@'):
            loc,n,dest,m = map(int,re.fullmatch(r'@@ -(\d+),(\d+) \+(\d+),(\d+) @@\n',diff.pop(0)).groups())
            before,after = [],[]
            while diff and not diff[0].startswith(('@@','--- ')):
                row = diff.pop(0)
                assert row[0] in ' +-'
                if row[0]!='+': before.append(row[1:])
                if row[0]!='-': after.append(row[1:])
            assert (len(before),len(after),dest)==(n,m,loc+delta),name
            old = ''.join(before)
            if text.count(old)!=1: raise ValueError(f'{name}:{loc}: candidate context drifted')
            text = text.replace(old,''.join(after))
            delta += m-n
            count += 1
        source[path] = text
    assert count > 0


def method(text, name):
    return re.search(r'^        (?:static |internal )?(?:void|Vector3) '+name+r'\(.*?^        }',text,re.M|re.S)[0]


def link(src):
    """Keep the production bodies verbatim; supply only the Unity native boundary in Platform.cs."""
    stage = src[CLIENT/'OrbitalStage.cs']
    tactical = src[CLIENT/'TacticalDisplay.cs']
    hud = src[CLIENT/'CanvasHud.cs']
    def region(text, start, end):
        i = text.index(start)
        return text[i:text.index(end,i)]
    function = re.search(r'public static Vector3 P\(V v\).*?;',src[CLIENT/'StageKit.cs'])[0]
    return '''using System; using UnityEngine; using Solar; using static UnityEngine.Mathf;
using static StageKit; using Quaternion=Rotation; using Transform=PoseNode; using Color=System.Int32;
static class StageKit { '''+function+''' }
partial class Capture {
'''+region(stage,'        float azimuth=', '        public OrbitalStage(')+method(stage,'Pose')+'\n'+method(stage,'DuelFrame')+'\n'+method(stage,'FrameCamera')+'\n'+method(tactical,'Tracked')+'\n'+method(tactical,'Radar')+'\n'+region(hud,'        void Tag(', '        void Tray(')+'''
    void Card(Readout u) {
        const float y=22;
'''+region(hud,'            Box(w-323,y,','            if(!u.recovering&&Button("T   Cycle"')+'''
    }
}
'''


def latest(base, suffix):
    return max((d for d in base.glob('8.*') if (d/suffix).is_dir()),
               key=lambda p:tuple(map(int,p.name.split('.'))))/suffix


def compatibility(work,call,csc,source,build):
    """No shared projects or runners. Link existing assertions to the same candidate."""
    def put(name,text):
        (work/name).write_text(text,encoding='utf-8')
    stage=source[CLIENT/'OrbitalStage.cs']
    put('Parallax.cs','using Solar;using Vector3=Solar.V;using static System.MathF;\npartial class NativeHud {\n'+
        method(source[CLIENT/'TacticalDisplay.cs'],'Radar')+'\n'+method(source[CLIENT/'CanvasHud.cs'],'Tag')+'\n}\n')
    # Compile both full native HUD partials against the existing CPU-only layout surface.
    put('Lens.cs',source[LAYOUT/'Lens.cs'])
    put('Surface.cs','#pragma warning disable 0649\n'+source[LAYOUT/'Surface.cs'])
    globe=source[CLIENT/'GlobePose.cs']
    put('Eye.cs',globe[:globe.index('static Quaternion Axis')]+globe[globe.index('const float EyeRadius='):])
    put('Camera.cs',runpy.run_path(str(LAYOUT/'check.py'))['camera'](stage))
    toast=re.search(r'void Show\(\).*?Announce\((".*?")\);',source[CLIENT/'Flight.cs'],re.S)[1]
    put('Launch.cs','static class Launch { public const string Toast='+toast+'; }')
    deps=CORE+[p for p in LEGACY if p.name not in ('Lens.cs','Surface.cs')]+[CLIENT/'CanvasHud.cs',CLIENT/'TacticalDisplay.cs',CLIENT/'Placards.cs',CLIENT/'Manometer.cs']
    # NativeLayout uses StackFrame(2) to identify draw owners; match its non-inlining build.
    result=call(*csc,'-optimize-','-out:Regression.dll','-main:Regression',*[build[p] for p in deps],
                'Parallax.cs','Surface.cs','Lens.cs','Camera.cs','Eye.cs','Launch.cs',HERE/'Regression.cs')
    if result: raise RuntimeError(result.decode(errors='replace'))
    shutil.copyfile(work/'Sight.runtimeconfig.json',work/'Regression.runtimeconfig.json')
    lines=call('dotnet','Regression.dll').decode('utf-8').splitlines()
    frames=call('dotnet','Regression.dll','frames')
    old=json.loads(call('node','--disable-warning=ExperimentalWarning',HERE/'regression.mjs',feed=frames))
    print('Regression:',lines[-1],'; Parallax',old['checks'],'checks,',len(old['failures']),'failed contracts')
    if old['failures']: print(json.dumps(old['failures'])[:800])
    call('dotnet','Regression.dll','layout')
    layout=json.loads((work/'summary.json').read_text(encoding='utf-8-sig'))
    # Track the exact failing frames, not just counts: a new regression cannot cancel an old one.
    bad=hashlib.sha256()
    if layout['problems']:
        with gzip.open(work/'draws.jsonl.gz','rt',encoding='utf-8-sig') as stream:
            for line in stream:
                record=json.loads(line)
                if record['problems']:
                    bad.update(json.dumps([record['id'],sorted(record['problems'])]).encode())
    layout['failedFramesSHA256']=bad.hexdigest()
    print('NativeLayout:',layout['frames'],'repaints;',layout['problems'])
    if layout['problems']: print(json.dumps(layout['examples'])[:1200])
    return {'gunneryAndStations':lines,'parallax':old,
            'nativeLayout':{k:layout[k] for k in ('frames','centres','checks','coverage','problems','examples','failedFramesSHA256')}}


def probe_inputs():
    return sorted(p for p in HERE.iterdir() if p.suffix in {'.py','.cs','.mjs'})+LEGACY+[PARALLAX/'verify.mjs',LAYOUT/'check.py']


def compare():
    """Validate the paired reports, including the current source, stimulus and actual fire results."""
    before,after=[json.loads((OUT/(name+'.json')).read_text(encoding='utf-8')) for name in ('actual','preview')]
    assert before['mode']=='actual' and after['mode']=='preview'
    for key in ('productionSHA256','testsSHA256','stimulusSHA256','fireOrderSHA256','frames','hulls'):
        if before[key]!=after[key]: raise ValueError('different '+key+' between runs; retry on stable input')
    for report in before,after:
        assert report['replays']==2 and report['frames']==sum(h['frames'] for h in report['hulls'].values())
        assert report['checks']==sum(report['totals'].values())
        assert report['failed']==sum(x['count'] for x in report['failures'].values())
        assert not report['regressions']['parallax']['failures']
    assert after['testsSHA256']==digest(probe_inputs()),'test inputs changed'
    assert after['productionSHA256']==digest(INPUTS),'game inputs changed'
    assert after['patchSHA256']==hashlib.sha256(PATCH.read_bytes()).hexdigest()
    assert after['recordersSHA256']==hashlib.sha256(RECORDERS.read_bytes()).hexdigest()
    aa,bb=[d['regressions'] for d in (before,after)]
    assert aa['gunneryAndStations']==bb['gunneryAndStations'] and aa['parallax']['frames']==bb['parallax']['frames']
    for key in ('frames','centres','problems','failedFramesSHA256'):
        assert aa['nativeLayout'][key]==bb['nativeLayout'][key], 'NativeLayout difference: '+key
    print('Same sources, cases, fire decisions, bolt data and regression outcomes.')
    if bb['nativeLayout']['problems']:
        print('Unchanged NativeLayout failures (not a clean legacy suite):',bb['nativeLayout']['problems'])
    print(f"Sightline: {before['frames']} paired frames; failures {before['failed']} -> {after['failed']}.")
    return int(bool(after['failed']))


def run(work, use_patch, once):
    env = dict(os.environ,TMP=str(work),TEMP=str(work),TMPDIR=str(work),DOTNET_CLI_HOME=str(work),
               DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_EnableDiagnostics='0',DOTNET_PROCESSOR_COUNT='2')
    def call(*args, feed=None):
        result = subprocess.run(args, cwd=work, env=env, input=feed, stdout=subprocess.PIPE,
                                stderr=subprocess.PIPE,timeout=90)
        if result.returncode or result.stderr:
            print((result.stdout[:3000]+result.stderr[:3000]).decode('utf-8','replace'))
            raise RuntimeError(f'{args[0]}: exit {result.returncode}')
        return result.stdout
    probes = probe_inputs()
    paths = INPUTS + probes + ([PATCH,RECORDERS] if use_patch else [])
    initial = digest(paths)
    source = {p:p.read_text(encoding='utf-8-sig') for p in CORE + CLIENTS + LEGACY + [PLAY/'stage.js',PLAY/'hud.js']}
    original = source.copy()
    if use_patch:
        preview(source,PATCH)
        preview(source,RECORDERS)
    paths_for_build = {p:p for p in source}
    changes = {}
    for p,text in source.items():
        if text == original[p]: continue
        if p.suffix == '.js': changes[p.as_uri()] = text
        else:
            paths_for_build[p] = work/p.name
            paths_for_build[p].write_text(text,encoding='utf-8')
    (work/'changes.json').write_text(json.dumps(changes),encoding='utf-8')
    (work/'Linked.cs').write_text(link(source),encoding='utf-8')
    (work/'Sight.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
        'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    dotnet = Path(shutil.which('dotnet')).parent
    compiler = latest(dotnet/'sdk','Roslyn/bincore')/'csc.dll'
    refs = list(latest(dotnet/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll'))
    csc = ['dotnet',compiler,'-nologo','-noconfig','-nostdlib+','-langversion:9','-optimize+',
           '-warnaserror+',*['-r:'+str(f) for f in refs]]
    managed = [UNITY/('UnityEngine.'+name+'Module.dll') for name in ('Core','TextRendering')]
    sources = [paths_for_build[p] for p in CORE+[CLIENT/'GlobePose.cs']]
    result = call(*csc,'-out:Sight.dll',*['-r:'+str(f) for f in managed],*sources,
                  'Linked.cs',HERE/'Platform.cs',HERE/'Scenarios.cs')
    if result: raise RuntimeError(result.decode(errors='replace'))
    def trial():
        tape = call('dotnet','Sight.dll',UNITY)
        raw = call('node','--disable-warning=ExperimentalWarning',HERE/'verify.mjs',feed=tape)
        return hashlib.sha256(tape).hexdigest(),raw
    tape,raw = trial()
    if not once and trial() != (tape,raw): raise RuntimeError('non-deterministic camera replay')
    legacy = compatibility(work,call,csc,source,paths_for_build)
    if initial != digest(paths): raise RuntimeError('inputs changed while running; rerun')
    data = json.loads(raw)
    data.update(mode='preview' if use_patch else 'actual',productionSHA256=digest(INPUTS),regressions=legacy,
                testsSHA256=digest(probes),tapeSHA256=tape,replays=1 if once else 2,
                recordersSHA256=hashlib.sha256(RECORDERS.read_bytes()).hexdigest() if use_patch else None,
                patchSHA256=hashlib.sha256(PATCH.read_bytes()).hexdigest() if use_patch else None)
    if not once:
        (work/'report.json').write_text(json.dumps(data,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
        (work/'report.json').replace(OUT/(data['mode']+'.json'))
    print(data['mode'],data['frames'],'paired frames;',data['checks'],'checks;',data['failed'],'failed')
    for key,issue in data['failures'].items():
        print(f"{key} ({issue['count']}): {json.dumps(issue['first'])[:310]}")
    return int(bool(data['failed'] or legacy['parallax']['failures'] or legacy['nativeLayout']['problems']))


if __name__=='__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--preview',action='store_true',help='test sightline.patch in private copies only')
    parser.add_argument('--once',action='store_true',help='debug only, do not publish a report')
    parser.add_argument('--compare',action='store_true',help='check the recorded A/B pair against current files')
    options = parser.parse_args()
    if options.compare:
        if options.preview or options.once: parser.error('--compare is read-only; use it separately')
        raise SystemExit(compare())
    OUT.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        raise SystemExit(run(Path(tmp),options.preview,options.once))
