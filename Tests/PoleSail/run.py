"""Frozen 04.5 A/B. No restore, port, stage, save, or production write. Run with python -B."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/PoleSail'
KIT = ROOT/'Evidence/Release045/Source/Build 04.5'
REFS = ROOT/'Tests/UnityCompile'
ENGINE = Path(os.getenv('UnityData') or ElementTree.parse(REFS/'References/Directory.Build.props').findtext('.//UnityData'))/'Managed/UnityEngine'
SCRIPTS = 'Unity/Assets/Scripts/'
TELEMETRY = SCRIPTS+'Session/Telemetry.cs'
PATCH = HERE/'candidate.diff'


def sha(path):
    with path.open('rb') as src:
        return hashlib.file_digest(src,'sha256').hexdigest()


def read(p): return p.read_text('utf-8-sig')
def save(p,obj): p.write_text(json.dumps(obj,indent=2,allow_nan=False)+'\n',encoding='utf8')


def run(where,*args,timeout=240):
    env = dict(os.environ, TMP=str(where),TEMP=str(where),TMPDIR=str(where),DOTNET_CLI_HOME=str(where),
               DOTNET_NOLOGO='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',DOTNET_EnableDiagnostics='0',DOTNET_PROCESSOR_COUNT='2')
    result = subprocess.run(args,cwd=where,env=env,capture_output=True,timeout=timeout)
    if result.returncode or result.stderr:
        raise RuntimeError(f'{args[:2]} exit {result.returncode}: '+(result.stderr+result.stdout)[:4900].decode('utf8','replace'))
    return result.stdout


def historical():
    files = ['SkyRelease/release/StaticSea/Final/pole-report.json','StaticSea/Final/pole-report.json']
    result=[]
    for rel in files:
        p=ROOT/'Evidence'/rel
        data=json.loads(p.read_bytes());gates=data['tests']
        failed=[t['name'] for t in gates if not t['pass']]
        assert len(gates)==88 and all(t['pass']==(t['value']<=t['limit']) for t in gates)
        result.append(dict(archive=rel,sha256=sha(p),total=len(gates),passed=len(gates)-len(failed),failed=failed,
                           pole=[{k:t[k] for k in ('name','value','unit','limit')} for t in gates if 'near-pole' in t['name']]))
    assert result[0]['passed']==84 and result[1]['passed']==88
    assert {t['name'] for t in result[0]['pole'] if t['value']>t['limit']}==set(result[0]['failed'])
    return result


def freeze(work,which):
    manifest={name:sha for sha,name in (line.split('  ',1) for line in read(KIT/'SHA256SUMS.txt').splitlines())}
    names=[n for n in manifest if n.startswith((SCRIPTS,'Playtest/src/')) or n in
           ['Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs','Playtest/package.json','Playtest/Host/Bridge.cs']]
    if which==ROOT:
        names=[str(p.relative_to(ROOT).as_posix()) for pat in (SCRIPTS+'**/*.cs','Playtest/src/*') for p in ROOT.glob(pat) if p.is_file()]+[n for n in names if not n.startswith((SCRIPTS,'Playtest/src/'))]
    tests=['StaticSea/'+x for x in ['Link.cs','Boundary.cs','Bindings.cs']]+['KeyParity/Replay.cs','KeyParity/web.mjs','Parallax/sink.mjs','HelmPause/Program.cs','RadioWatch/Lab.cs']
    paths={n:which/n for n in names}
    paths.update({'Tests/'+t:ROOT/'Tests'/t for t in tests})
    paths.update({'Tests/PoleSail/'+p.name:p for p in HERE.iterdir() if p.suffix in ('.cs','.mjs','.py')})
    hashes={}
    for n,p in sorted(paths.items()):
        copy=work/n;copy.parent.mkdir(exist_ok=True,parents=True);shutil.copyfile(p,copy)
        hashes[n]=sha(copy)
        if which==KIT and n in names: assert hashes[n]==manifest[n],n
    modules='Playtest/node_modules/three'
    shutil.copytree(ROOT/modules,work/modules)
    for fn in ['build/three.module.js','build/three.core.js','package.json']:
        key=modules+'/'+fn;hashes[key]=sha(work/key);paths[key]=ROOT/key
    assert json.loads(read(work/modules/'package.json'))['version']=='0.174.0'
    return hashes,paths


def latest(where,key):
    return max((p for p in where.glob('8.*') if (p/key).exists()), key=lambda p:tuple(map(int,p.name.split('.'))))


def compile_arm(work):
    test=work/'Tests';src=work/SCRIPTS;out=work/'cpu';out.mkdir()
    net=Path(shutil.which('dotnet')).parent
    sdk=latest(net/'sdk','Roslyn/bincore/csc.dll');ros=sdk/'Roslyn/bincore'
    refs=latest(net/'packs/Microsoft.NETCore.App.Ref','ref/net8.0')/'ref/net8.0'
    tools=[ros/('Microsoft.CodeAnalysis'+part+'.dll') for part in ['', '.CSharp']]
    core=ENGINE/'UnityEngine.CoreModule.dll'
    for path in [*tools,core]:shutil.copyfile(path,out/path.name)
    def build(name,files,more,*flags):
        opts=['/nologo','/nostdlib+','/warnaserror+','/optimize+','/out:'+name+'.dll',*flags]
        opts+=[f'/r:"{p}"' for p in sorted(refs.glob('*.dll'))+more]+[f'"{p}"' for p in files]
        (out/'args.rsp').write_text('\n'.join(opts),encoding='utf-8-sig')
        run(out,'dotnet',ros/'csc.dll','/noconfig','@args.rsp')
        save(out/(name+'.runtimeconfig.json'),{'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}})
    def emit(name,code):
        p=out/(name+'.cs');p.write_text(code,encoding='utf8');return p
    def once(code,old,new):
        assert code.count(old)==1,old
        return code.replace(old,new)
    def section(code,start,end):return code[code.index(start):code.index(end,code.index(start))]
    # StaticSea's 04.3 recorder drops the *entire* fleet loop when it sees 04.5 gallery art.
    # Remove only that art call in the test linker, not the pose/observer logic around it.
    linker=read(test/'StaticSea/Link.cs')
    linker=once(linker,'var drawn=d.Body.RemoveNodes(traces,SyntaxRemoveOptions.KeepNoTrivia);',
                'var drawn=d.Body.RemoveNodes(traces,SyntaxRemoveOptions.KeepNoTrivia);\n'
                '                    drawn=drawn.RemoveNodes(drawn.DescendantNodes().OfType<ExpressionStatementSyntax>().Where(e=>Uses(e,"gallery")),SyntaxRemoveOptions.KeepNoTrivia);')
    build('Link',[emit('Link',linker)],tools,'/langversion:9')
    run(out,'dotnet','Link.dll',src)
    boundary=read(test/'StaticSea/Boundary.cs')
    boundary=once(boundary,'public bool allowHDR,allowMSAA;', 'public bool allowHDR,allowMSAA,enabled;public string tag;public static Camera main;')
    boundary=once(boundary,'public static string warning;', 'public static string warning;public static void LogException(Exception ex)=>throw ex;')
    emit('Boundary',boundary)
    code=read(test/'HelmPause/Program.cs');keys=section(code,'namespace Solar {','static class CheckHelm')
    keys=once(keys,'static class Input {','''static class Input {
        public static Vector3 mousePosition=>Vector3.zero;public static Vector2 mouseScrollDelta=>Vector2.zero;
        public static bool GetMouseButtonDown(int b)=>false;public static bool GetMouseButton(int b)=>false;''')
    enum=section(read(test/'RadioWatch/Lab.cs'),'public enum KeyCode','    public static class Input')
    emit('Keys','using UnityEngine;namespace UnityEngine {'+enum+'}\n'+keys)
    emit('Sink','using System.Net.WebSockets;using System.Text;using System.Text.Json;using Solar;\n'+section(read(test/'KeyParity/Replay.cs'),'sealed class FrameSink','sealed class Request'))
    emit('Usings',''.join('global using System'+s+';\n' for s in ['', '.Collections.Generic','.IO','.Linq','.Threading','.Threading.Tasks']))
    files=[p for p in sorted(out.glob('*.cs')) if p.name!='Link.cs']+sorted((src/'Simulation').glob('*.cs'))+[p for p in sorted((src/'Session').glob('*.cs')) if p.name!='Direct.cs']
    files += [src/'Client/Flight.cs',src/'Client/GlobePose.cs',test/'StaticSea/Bindings.cs',work/'Playtest/Host/Bridge.cs',test/'PoleSail/Lab.cs',test/'PoleSail/Pilot.cs']
    build('Pilot',files,[core],'/nowarn:0436','/main:Pair','/langversion:10')
    return sdk.name


def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--baseline',action='store_true');cli.add_argument('--workspace',action='store_true')
    cli.add_argument('--short',action='store_true');cli.add_argument('--compile',action='store_true')
    args=cli.parse_args();source=ROOT if args.workspace else KIT
    OUT.mkdir(exist_ok=True,parents=True)
    report=dict(source='workspace' if args.workspace else '04.5',historical=historical())
    print('Archived StaticSea:',[r['passed'] for r in report['historical']],'of 88; temporal checks are separate.',flush=True)
    with tempfile.TemporaryDirectory(dir=OUT,prefix='private-') as scratch:
        work=Path(scratch);hashes,paths=freeze(work,source);report['sha256']=hashes
        if not args.baseline:
            run(work,'git','apply','--no-index','--check',PATCH);run(work,'git','apply','--no-index',PATCH)
            report['diff']=sha(PATCH)
        report['productionChanges']={n:sha(work/n) for n,v in hashes.items() if v!=sha(work/n)}
        report['sdk']=compile_arm(work)
        if args.compile:print('Compiled',report['sdk']);return 0
        sample=run(work,'node','--disable-warning=ExperimentalWarning','Tests/PoleSail/measure.mjs',*(['--short'] if args.short else []))
        report.update(json.loads(sample))
        assert all(sha(paths[n])==v for n,v in hashes.items()),'source changed during replay'
        print('Tracks:',len(report['tracks']),'frames:',report['frames'],'failed:',len(report['failures']))
        print(*report['failures'][:6],sep='\n')
        if not args.short:
            name=('workspace-' if args.workspace else '')+('baseline' if args.baseline else 'candidate')
            save(OUT/(name+'.json'),report)
        else:
            for t in report['tracks']:print(t['id'],[round(a.get('roll',0),3) for a in t['peaks'].values()],t.get('trigger',''))
    return int(bool(report['failures']))


if __name__=='__main__':sys.exit(main())
