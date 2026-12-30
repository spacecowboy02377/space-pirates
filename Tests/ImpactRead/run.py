"""Replay authoritative battery commands in both CPU presentations, without a package restore."""
import argparse
import gzip
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/ImpactRead'
SRC = ROOT/'Unity/Assets/Scripts'
FLIGHT = ROOT/'Playtest/src'
CORE = ROOT/'Tests/Wreckage/bin/Release/net8.0/UnityEngine.CoreModule.dll'
CLIENT = ('Salvos','InterceptField','CombatArt','Soundings','CanvasHud','StageKit','BreachFX')
JS = ('salvos','intercept-field','ships','audio','hud','assets','breach-fx','sampler')


def inputs():
    files = [*sorted((SRC/'Simulation').glob('*.cs'))]
    files += [f for f in sorted((SRC/'Session').glob('*.cs'))
              if f.stem not in {'Direct','SoloSlot','VoyageFile'}]
    files += [SRC/'Client'/f'{name}.cs' for name in CLIENT]
    files += [FLIGHT/f'{name}.js' for name in JS]
    files += [CORE, *sorted(p for p in HERE.iterdir() if p.suffix in {'.cs','.mjs','.py','.patch'})]
    return {f.relative_to(ROOT).as_posix(): hashlib.sha256(f.read_bytes()).hexdigest() for f in files}


def run(work,*args):
    env=os.environ.copy()
    for var in ('TEMP','TMP','TMPDIR','DOTNET_CLI_HOME','NUGET_PACKAGES','HOME','USERPROFILE','APPDATA','LOCALAPPDATA'):
        env[var]=str(work)
    env.update(DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_EnableDiagnostics='0',DOTNET_PROCESSOR_COUNT='2')
    p=subprocess.run(args,cwd=work,env=env,capture_output=True)
    if p.returncode:
        raise SystemExit(p.stdout[-1900:].decode('utf-8','replace')+'\n'+p.stderr.decode('utf-8','replace'))
    return p.stdout.decode('utf-8-sig')


def between(text,start,end):
    if text.count(start)!=1: raise ValueError('source boundary changed: '+start)
    tail=text[text.index(start):]
    if tail.count(end)!=1: raise ValueError('source boundary changed: '+end)
    return tail[:tail.index(end)]


def stage(work,manifest,patch):
    for name in manifest:
        if not name.startswith(('Unity/','Playtest/')):continue
        dest=work/name;dest.parent.mkdir(exist_ok=True,parents=True);shutil.copyfile(ROOT/name,dest)
    if patch:
        run(work,'git','-c','core.autocrlf=false','apply','--no-index','--whitespace=error',HERE/'impact.patch')
    client=work/'Unity/Assets/Scripts/Client'
    def load(stem):return (client/(stem+'.cs')).read_text(encoding='utf-8-sig')
    def save(name,text):(work/(name+'.cs')).write_text(text,encoding='utf-8')
    # Stage unchanged CPU paths; replace only view/device dependencies with local recorders.
    for name in ['Salvos','InterceptField','BreachFX']:
        boundary='        readonly StageKit kit;' if name=='BreachFX' else '        readonly Batch batch=new Batch();'
        src=between(load(name),'namespace Solar {',boundary)
        save(name,'using System;using System.Collections.Generic;using System.Runtime.InteropServices;\n'
             'using UnityEngine;using static System.MathF;using static Solar.StageKit;\n'
             'using Transform=Solar.StageKit.Transform;using GameObject=Solar.StageKit.Transform;\n'+src+'    }\n}\n')
    effects=load('CombatArt');effects=effects[effects.index('        sealed class Spark '):]
    save('Effects','using System.Collections.Generic;using UnityEngine;using static UnityEngine.Mathf;using static Solar.StageKit;\n'
         'using Quaternion=Solar.StageKit.Quaternion;using Transform=Solar.StageKit.Transform;using Renderer=Solar.StageKit.Renderer;\n'
         'namespace Solar { partial class Particles {\n'+effects)
    sound=between(load('Soundings'),'        static int Danger(','        public void Dispose()')
    save('Cues','using System;using UnityEngine;namespace Solar { partial class Cues {\n'+sound+'}}\n')
    hud=between(load('CanvasHud'),'        void Sail(){','        void Tag(Readout u)')
    save('Labels','using System;using static UnityEngine.Mathf;namespace Solar { partial class Labels {\n'+hud+'}}\n')
    shutil.copyfile(CORE,work/CORE.name)


def native(work):
    version,base=run(work,'dotnet','--list-sdks').strip().splitlines()[-1].split(' [')
    sdk=Path(base.rstrip(']'))
    compiler=sdk/version/'Roslyn/bincore/csc.dll'
    pack=max((sdk.parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'),key=lambda x:tuple(map(int,x.name.split('.'))))
    refs=[*sorted((pack/'ref/net8.0').glob('*.dll')),work/CORE.name]
    scripts=work/'Unity/Assets/Scripts'
    sources=[*sorted((scripts/'Simulation').glob('*.cs')),*sorted((scripts/'Session').glob('*.cs')),
             *sorted(work.glob('*.cs')),*sorted(HERE.glob('*.cs'))]
    opts=['-nologo','-nostdlib+','-langversion:12','-warnaserror+','-optimize+','-target:exe','-out:Probe.dll']
    (work/'args.rsp').write_text('\n'.join(opts+[f'-r:"{x}"' for x in refs]+[f'"{x}"' for x in sources]),encoding='utf-8')
    run(work,'dotnet',compiler,'-noconfig','@args.rsp')
    (work/'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
            'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}))
    trace=run(work,'dotnet','Probe.dll')
    (work/'tape.jsonl').write_bytes(trace.replace('\r\n','\n').encode('utf-8'))
    return [json.loads(row) for row in trace.splitlines()]


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--baseline',action='store_true',help='run unpatched gate only (fails on a finding)')
    parser.add_argument('--native',action='store_true',help='debug command and event diagnostics only')
    parser.add_argument('--verify',action='store_true',help='re-evaluate the stored native and Flight records offline')
    args=parser.parse_args();OUT.mkdir(parents=True,exist_ok=True)
    manifest=inputs()
    if args.verify:
        from check import audit,compare
        if manifest!=json.loads((OUT/'inputs.json').read_text(encoding='utf-8')):
            raise SystemExit('Source or harness differs from recorded evidence.')
        results={}
        for name in ('before','after'):
            raw=gzip.decompress((OUT/(name+'.jsonl.gz')).read_bytes())
            flight=json.loads(gzip.decompress((OUT/(name+'.flight.json.gz')).read_bytes()))
            results[name]=audit([json.loads(line) for line in raw.splitlines()],flight)
        compare(results)
        if json.loads(json.dumps(results))!=json.loads((OUT/'report.json').read_text(encoding='utf-8')):
            raise SystemExit('Stored report disagrees with captures.')
        print('Source hashes, native and Flight tapes and report agree.')
        return 0
    with tempfile.TemporaryDirectory(dir=OUT,prefix='cpu-') as folder:
        root=Path(folder)
        results={}
        for name in (['before'] if args.baseline or args.native else ['before','after']):
            work=root/name;work.mkdir();stage(work,manifest,name=='after')
            tape=native(work)
            if args.native:
                for r in tape:
                    if r['type']=='end':print(r['test'],r['frame'],r['id'],r['kind'],r['zones'],[(e['kind'],e['text']) for e in r['news']]);
                return 0
            flight=json.loads(run(work,'node',HERE/'flight.mjs'))
            from check import audit
            results[name]=audit(tape,flight)
            print(name,results[name]['summary'],flush=True)
            (root/(name+'.jsonl.gz')).write_bytes(gzip.compress((work/'tape.jsonl').read_bytes(),mtime=0))
            (root/(name+'.flight.json.gz')).write_bytes(gzip.compress(json.dumps(flight).encode(),mtime=0))
        if manifest!=inputs(): raise SystemExit('Inputs changed; run again.')
        if args.baseline:return 2 if results['before']['failures'] else 0
        from check import compare
        compare(results)
        (root/'report.json').write_text(json.dumps(results,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
        (root/'inputs.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
        for output in root.iterdir():
            if output.is_file():output.replace(OUT/output.name)
        return 0


if __name__=='__main__':raise SystemExit(main())
