"""Supplementary geometry-only check for the optional emission API. Never edit the old tests."""
import difflib
import os
import shutil
import subprocess
import tempfile
from pathlib import Path
from run import HERE, OUT, PY, ROOT, sha

# Old standalone geometry tests define their own Finish and Material rather than linking Finish.cs.
# Generate augmented boundaries in a separate private tree, retaining all assertions, fixtures and clients.
GET = '''
        public static Material GetLinear(string key,Color tint,float m,float s,Color light){
            if(light.r<0||light.g<0||light.b<0)throw new Exception("negative radiance");
            return Get(key,tint,m,s,light);
        }'''
FLOAT = '''
        public void SetFloat(string key,float value){
            if(key!="_AlbedoAffectEmissive"||value!=1f)throw new Exception("unexpected canvas setting");
        }'''


def supplement(work):
    for directory in ['Tests/LodLoad','Playtest/src','Playtest/node_modules/three','Playtest/node_modules/esbuild',
                      'Playtest/node_modules/@esbuild/win32-x64','Art/Shipyard/Web','Art/ShipLOD/Web',
                      'Unity/Assets/Resources/Fleet','Unity/Assets/Resources/FleetLOD','Unity/Assets/Resources/Heraldry',
                      'Art/ShipLOD/Fleet','Unity/Assets/Scripts','Tools/Heraldry',
                      'Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1',
                      'Tests/PoseRig','Art/Harbor/Web','Unity/Assets/Resources/Harbor']:
        shutil.copytree(ROOT/directory,work/directory,ignore=shutil.ignore_patterns('__pycache__'))
    for path in ['Playtest/package.json','Art/ShipLOD/metrics.json']:
        shutil.copyfile(ROOT/path,work/path)
    shutil.copytree(ROOT/'Tests/Heraldry',work/'Tests/Heraldry',ignore=shutil.ignore_patterns('__pycache__','Contract.cs'))
    env = dict(os.environ,TEMP=str(work),TMP=str(work),TMPDIR=str(work),DOTNET_CLI_HOME=str(work),
               DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false')
    delta=[]
    for name in ['Art/Shipyard/Tests/LoaderContract.cs','Tests/Heraldry/Contract.cs']:
        original=(ROOT/name).read_text(encoding='utf8')
        source=original
        for marker,block in [('public class Material:Object {',FLOAT),('public static class Finish {',GET)]:
            assert source.count(marker)==1
            source=source.replace(marker,marker+block)
        target=work/name
        assert not target.exists()
        target.parent.mkdir(exist_ok=True,parents=True)
        target.write_text(source,encoding='utf8')
        delta.extend(difflib.unified_diff(original.splitlines(True),source.splitlines(True),'a/'+name,'b/'+name))
    logs=['Stock clients and actor assets. No edited pose tests.']
    def record(cmd):
        p=subprocess.run(cmd,cwd=work,env=env,capture_output=True,text=True)
        text=(p.stdout+p.stderr).strip().replace(str(work),'<private>')
        print(text,flush=True)
        if p.returncode:raise SystemExit(p.returncode)
        logs.append('$ '+('python' if cmd[0]==PY[0] else cmd[0])+' '+' '.join(cmd[1:])+'\n'+text)
    record([*PY,'Tests/PoseRig/native.py'])
    record(['node','--no-warnings','--test','Tests/PoseRig/pose.test.mjs'])
    patch=HERE/'emission.diff'
    subprocess.run(['git','apply','--no-index',patch],cwd=work,check=True,env=env)
    logs.append('Optional emission.diff SHA256 '+sha(patch)+'; generated stand-ins only. Stock near/far assets.')
    for suite in ['LodLoad','Heraldry']:
        record([*PY,'-m','unittest','discover','-s','Tests/'+suite,'-v'])
    (OUT/'standin-boundaries.diff').write_text(''.join(delta),encoding='utf8',newline='\n')
    (OUT/'standin.log').write_text('\n\n'.join(logs)+'\n',encoding='utf8')


if __name__=='__main__':
    if not __debug__:raise SystemExit('Assertions required')
    OUT.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='private-',dir=OUT) as d:supplement(Path(d))
