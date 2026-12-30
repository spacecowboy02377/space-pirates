"""Offline compiler/runner. From the project root: python -B Tests/Boardblade/lab.py all
Uses existing stock/trial snapshots; replays and evidence stay under Evidence/Boardblade.
No restore, project outputs, Unity Editor, service or install.
"""
import os, json, shutil, sys, tempfile, difflib, hashlib
from pathlib import Path
from subprocess import run, check_output

TEST=Path(__file__).resolve().parent
ROOT=TEST.parents[1]
SOURCE=ROOT/'Unity/Assets/Scripts'
OUT=ROOT/'Evidence/Boardblade'
OUT.mkdir(parents=True,exist_ok=True)
FILES=('Playtest/src/fencing.js','Playtest/src/PoseRig.js','Unity/Assets/Scripts/Client/Fencing.cs')
CORE=Path(os.environ.get('UNITY_MANAGED','C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))/'UnityEngine/UnityEngine.CoreModule.dll'
HDRP=ROOT/'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1'
os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
version, directory=check_output(['dotnet','--list-sdks'],text=True).strip().splitlines()[-1].split(' [')
sdk=Path(directory.rstrip(']'))
compiler=sdk/version/'Roslyn/bincore/csc.dll'
packs=sdk.parent/'packs'
standard=packs/'NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll'
net=max((packs/'Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda x:tuple(map(int,x.name.split('.'))))/'ref/net8.0'
sim=sorted((SOURCE/'Simulation').glob('*.cs'))
session=[f for f in sorted((SOURCE/'Session').glob('*.cs')) if f.name!='Direct.cs']
art=[SOURCE/'Art/Harbor.cs',SOURCE/'Art/Livery.cs']
config={'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}

def compile_run(entry,sources,args,engine=False):
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work=Path(tmp); env=dict(os.environ,TMPDIR=tmp,TEMP=tmp,TMP=tmp)
        refs=[f'-r:{p}' for p in net.glob('*.dll')]
        if engine:
            refs.append(f'-r:engine={CORE}');shutil.copyfile(CORE,work/CORE.name)
        run(['dotnet',compiler,'-nologo','-nostdlib+','-target:exe','-langversion:10','-warnaserror+',*refs,*sources,entry,'-out:probe.dll'],cwd=work,env=env,check=True)
        (work/'probe.runtimeconfig.json').write_text(json.dumps(config))
        run(['dotnet',work/'probe.dll',*args],env=env,cwd=ROOT,check=True)

def api(fence):
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        refs=[f'-r:{p}' for p in [standard,CORE,*sorted(HDRP.glob('Unity.*.dll'))]]
        deps=[SOURCE/'Art/Compartment.cs', SOURCE/'Rendering/Finish.cs', SOURCE/'Client/StageKit.cs']
        run(['dotnet',compiler,'-nologo','-nostdlib+','-target:library','-langversion:9','-warnaserror+','-define:UNITY_2022_3;UNITY_5_3_OR_NEWER',*refs,*sim,*deps,*art,fence,'-out:Fencing.dll'],cwd=tmp,env=dict(os.environ,TMPDIR=tmp,TEMP=tmp,TMP=tmp),check=True)
        print('PASS C# 9 managed API compilation with Harbor/Livery and local HDRP references.',flush=True)

def copy_source(where):
    for name in FILES:
        f=where/name; f.parent.mkdir(parents=True,exist_ok=True); shutil.copyfile(ROOT/name,f)

def verify():
    command=['node','--no-warnings','--experimental-loader','./Tests/Boardblade/loader.mjs']
    checks=[*sorted(TEST.glob('*.test.mjs')),ROOT/'Tests/Fencing/motion.test.mjs',ROOT/'Tests/PoseRig/pose.test.mjs']
    for tag in ['stock','trial']:
        env=dict(os.environ,BLADE=tag)
        tested=run(command+['--test','--test-reporter=tap',*checks],cwd=ROOT,env=env,capture_output=True)
        (OUT/tag/'tests.tap').write_bytes(tested.stdout+tested.stderr)
        log=tested.stdout.decode('utf8').splitlines()
        totals={x.split()[1]:int(x.split()[2]) for x in log if x.startswith(('# pass ','# fail ','# tests ','# skipped '))}
        print(tag,totals,flush=True)
        assert totals['skipped']==0 and totals['tests']==41 and totals['fail']==(20 if tag=='stock' else 0)
        assert tested.returncode==int(tag=='stock')
        run(command+[TEST/'parity.mjs'],cwd=ROOT,env=env,check=True)

def diff():
    result=[]
    for name in FILES:
        a=(OUT/'stock'/name).read_text(encoding='utf-8');b=(OUT/'trial'/name).read_text(encoding='utf-8')
        assert a==(ROOT/name).read_text(encoding='utf-8'), 'live source moved: '+name
        result.extend(difflib.unified_diff(a.splitlines(keepends=True),b.splitlines(keepends=True),'a/'+name,'b/'+name,n=3))
    assert result
    f=OUT/'boardblade.diff';f.write_text(''.join(result),encoding='utf-8',newline='\n')
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        work=Path(tmp);copy_source(work)
        run(['git','-c','core.autocrlf=false','apply','--no-index','--whitespace=error',f],cwd=work,check=True)
        for name in FILES:assert (work/name).read_bytes()==(OUT/'trial'/name).read_bytes(),name
    print('PASS dry application and byte match of private copies; sha256',hashlib.sha256(f.read_bytes()).hexdigest())

if __name__=='__main__':
    steps=['emit','stock','trial','axis','verify','rig','diff','capture','sequence'] if sys.argv[1:]==['all'] else sys.argv[1:]
    for arg in steps:
        if arg=='init':
            for tag in ['stock','trial']:
                assert not (OUT/tag).exists(),tag
                copy_source(OUT/tag)
        elif arg=='emit':compile_run(TEST/'Emit.cs',sim+session,[OUT/'takes.jsonl'])
        elif arg=='axis':
            compile_run(TEST/'Emit.cs',sim+session,[OUT/'axis.jsonl','axis'])
            for tag in ['stock','trial']:
                dest=OUT/tag
                compile_run(TEST/'Replay.cs',sim+session+art+[dest/FILES[-1],ROOT/'Tests/PoseRig/Engine.cs'],[OUT/'axis.jsonl',dest/'axis-native.jsonl'],True)
                run(['node','--no-warnings','--experimental-loader','./Tests/Boardblade/loader.mjs',TEST/'parity.mjs'],cwd=ROOT,env=dict(os.environ,BLADE=tag,BOARD_AXIS='1'),check=True)
            examined=run(['node','--no-warnings','--experimental-loader','./Tests/Boardblade/loader.mjs','--test','--test-reporter=tap',TEST/'post.test.mjs',TEST/'blade.test.mjs'],cwd=ROOT,env=dict(os.environ,BLADE='trial',BOARD_AXIS='1'),capture_output=True)
            (OUT/'trial/axis-tests.tap').write_bytes(examined.stdout+examined.stderr)
            examined.check_returncode()
        elif arg=='diff':diff()
        elif arg=='verify':verify()
        elif arg=='capture':
            for tag in ['stock','trial']:run(['node',TEST/'render.mjs',tag],cwd=ROOT,check=True)
            run([sys.executable,'-B',TEST/'measure.py'],cwd=ROOT,check=True)
        elif arg=='sequence':run([sys.executable,'-B',TEST/'sequence.py'],cwd=ROOT,check=True)
        elif arg=='rig':
            dest=OUT/'trial';record=ROOT/'Tests/PoseRig';fence=dest/FILES[-1]
            with tempfile.TemporaryDirectory(dir=dest) as tmp:
                compile_run(record/'Record.cs',sim+session+art+[fence,record/'Engine.cs'],[tmp],True)
                run(['node','--no-warnings','--experimental-loader','./Tests/Boardblade/loader.mjs',record/'compare.mjs',tmp],cwd=ROOT,env=dict(os.environ,BLADE='trial'),check=True)
        elif arg in ('stock','trial','live'):
            dest=OUT/arg;dest.mkdir(exist_ok=True);fence=(ROOT if arg=='live' else dest)/FILES[-1]
            api(fence)
            compile_run(TEST/'Replay.cs',sim+session+art+[fence,ROOT/'Tests/PoseRig/Engine.cs'],[OUT/'takes.jsonl',dest/'native.jsonl'],True)
        else:raise ValueError(arg)
