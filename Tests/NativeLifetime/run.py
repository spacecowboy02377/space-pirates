"""Offline: python -B Tests/NativeLifetime/run.py. Only writes below Evidence/NativeLifetime."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
from tempfile import TemporaryDirectory
from candidate import apply

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/NativeLifetime'
SRC = ROOT / 'Unity/Assets/Scripts'
LIBS = ROOT / 'Tests/Wreckage/bin/Release/net8.0'
CORE = LIBS / 'UnityEngine.CoreModule.dll'
HEALTHY=['yard','normal','marathon','raid']
CASES=[*HEALTHY,'fleet','far','png','crest','stage','wake','berth','finish','livery','lode','swap','rootFirst','reset']


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def sites(data):
    # Candidate insertions move line numbers, but ownership totals per producer must not change.
    return sorted((row['site'].split(':')[0],row['created'],row['retired'],row['live'],row['peak'])
                  for row in data['calls']['sites'])


def run(args, cwd, gate=False, **kwargs):
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
               DOTNET_CLI_HOME=str(cwd), DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_EnableDiagnostics='0',
               TEMP=str(cwd), TMP=str(cwd), TMPDIR=str(cwd))
    p = subprocess.run(['dotnet', *args], check=False, cwd=cwd, env=env, text=True,
                       capture_output=True, **kwargs)
    if gate and p.returncode in (0,2):
        result=json.loads(p.stdout)
        assert result['clean']==(p.returncode==0)
        return result
    if p.returncode:
        raise SystemExit(p.stdout + p.stderr + f'\ndotnet {Path(args[0]).name}: {p.returncode}')
    return p.stdout


def compile_cs(work, sources, api=False):
    version, folder = run(['--list-sdks'], work).strip().splitlines()[-1].split(' [')
    sdk = Path(folder.rstrip(']'))
    compiler = sdk / version / 'Roslyn/bincore/csc.dll'
    packs = sdk.parent / 'packs'
    args = ['-nologo', '-nostdlib+', '-warnaserror+', '-optimize+', '-deterministic+']
    if api:
        refs = [packs / 'NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll',
                *sorted(LIBS.glob('Unity*.dll'))]
        args += ['-langversion:9', '-target:library', '-define:UNITY_5_3_OR_NEWER;UNITY_2022_3', '-out:Api.dll']
    else:
        net = max((packs / 'Microsoft.NETCore.App.Ref').glob('8.*'), key=lambda p: tuple(map(int,p.name.split('.'))))
        refs = [*sorted((net / 'ref/net8.0').glob('*.dll')), CORE]
        # Same-namespace test types take precedence for native calls. Keep real Unity vector/bounds math.
        args += ['-langversion:12', '-target:exe', '-nowarn:0436', '-out:Probe.dll']
    lines = args + [f'-r:"{x}"' for x in refs] + [f'"{x}"' for x in sources]
    (work / 'compile.rsp').write_text('\n'.join(lines), encoding='utf-8')
    run([compiler, '-noconfig', '@compile.rsp'], work)


def probe(work, files):
    # Only the first partial class belongs to the stage. Do not execute the IMGUI HUD.
    t = (work / 'Client/TacticalDisplay.cs').read_text(encoding='utf-8-sig')
    before, after = t.split('    public sealed partial class CanvasHud {')
    assert 'internal Vector3 Tracked(' in before and after
    (work / 'Tracked.cs').write_text(before + '}\n', encoding='utf-8')
    excluded = {'Direct.cs','SoloSlot.cs','CanvasHud.cs','TacticalDisplay.cs','FrameProbe.cs',
                'Soundings.cs','LightRig.cs'}
    inputs = [x for x in files if x.parent.name != 'Network' and x.name not in excluded]
    compile_cs(work, [*inputs, work / 'Tracked.cs', *sorted(HERE.glob('*.cs'))])
    shutil.copyfile(CORE, work / CORE.name)
    (work / 'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {'tfm': 'net8.0',
        'framework': {'name':'Microsoft.NETCore.App', 'version':'8.0.0'}}}))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--cycles', type=int, default=48)
    parser.add_argument('--case', choices=CASES)
    parser.add_argument('--original', action='store_true', help='Run the unmodified ownership gate only')
    options = parser.parse_args()
    if not 1 <= options.cycles <= 512: parser.error('cycles must be 1..512')
    OUT.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=OUT) as temp:
        work = Path(temp)
        src = sorted(SRC.glob('*/*.cs'))
        files = [work / p.relative_to(SRC) for p in src]
        for p, dest in zip(src, files):
            dest.parent.mkdir(exist_ok=True)
            shutil.copyfile(p, dest)
        manifest = {p.relative_to(ROOT).as_posix(): sha(dest) for p,dest in zip(src,files)}
        assets = sorted((ROOT / 'Unity/Assets/Resources').glob('*/*.bytes'))
        catalog = ROOT/'Art/Shipyard/catalog.json'
        manifest.update({p.relative_to(ROOT).as_posix(): sha(p) for p in [*assets, *sorted(LIBS.glob('Unity*.dll')), catalog, ROOT/'Unity/Assets/Editor/RenderAssets.cs',
                         *sorted(HERE.glob('*.cs')), *sorted(HERE.glob('*.py'))]})
        templates = re.findall(r'SaveMaterial\("(\w+)",', (ROOT / 'Unity/Assets/Editor/RenderAssets.cs').read_text(encoding='utf-8-sig'))
        assert {'Lit','UnlitEmissive','UnlitAlphaEmissive'} <= set(templates)
        (work / 'templates.txt').write_text('\n'.join(templates))
        results={}
        for version in ['original'] if options.original else ['original','candidate']:
            if version=='candidate':
                diff=apply(work)
                (OUT / 'candidate.diff').write_text(diff,encoding='utf-8')
            compile_cs(work, files, api=True)
            print(version,'C# 9 Unity API compile passed (cached assemblies).', flush=True)
            probe(work, files)
            dirty=[]
            for scenario in ([options.case] if options.case else CASES):
                n={'normal':options.cycles,'raid':4,'rootFirst':1,'swap':1,'marathon':1}.get(scenario,3)
                data=run(['Probe.dll',ROOT,scenario,str(n)],work,gate=True)
                print(version,scenario,data['calls']['created'],'created;',data['calls']['retired'],'retired;',
                      'orphan counts',data['residues'][-3:],data['orphanTypes'],'cached',data['cacheCount'],flush=True)
                (OUT / f'{version}-{scenario}.json').write_text(json.dumps(data,indent=2)+'\n', encoding='utf-8')
                results[version,scenario]=data
                if not data['clean']: dirty.append(scenario)
                if version=='candidate' and scenario=='reset':
                    assert all(not s['cache'] for s in data['checkpoints'] if s['label'].startswith('exit '))
                if scenario=='yard':
                    models=json.loads(catalog.read_text(encoding='utf-8-sig'))
                    near={x['design']:x for x in data['shipyard'] if not x['far']}
                    assert len(data['shipyard'])==8 and len(near)==len(models)==4
                    for model in models:
                        actual=near[model['design']]
                        assert (actual['batches'],actual['curtains'],actual['vertices'],actual['triangles'])==(
                            model['drawBatches'],len(model['curtains']),model['vertices'],model['triangles'])
                if scenario in HEALTHY and version=='candidate':
                    original=results['original',scenario]
                    if sites(original)!=sites(data): raise SystemExit('Per-site lifetime drift: '+scenario)
                    for key in ('activity','gc','shipyard','cacheCount'):
                        if original[key]!=data[key]: raise SystemExit('Normal path drift: '+key)
                    for key in ('direct','cascaded','created','retired','borrowed','duplicateRoots'):
                        if original['calls'][key]!=data['calls'][key]: raise SystemExit('Call drift: '+key)
            if version=='original' and set(dirty)&set(HEALTHY): raise SystemExit('Normal path has residue')
        (OUT / 'inputs.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
        if dirty: raise SystemExit('Ownership gate failed: '+', '.join(dirty))
        if not options.case and not options.original:
            for (version,case),data in results.items():
                saved=json.loads((OUT/f'{version}-{case}.json').read_text(encoding='utf-8'))
                assert data==saved and saved['scenario']==case
                calls=saved['calls']
                assert calls['created']-calls['retired']==saved['cacheCount']+saved['gc']['afterGC']
                assert sum(row['live'] for row in calls['sites'])==calls['created']-calls['retired']
            summary={'apiCompile':'original + candidate; C# 9 -warnaserror+', 'pairedCases':len(CASES),
                     'parity':HEALTHY,'cycles':options.cycles,'inputChangesDuringRun':[k for k,v in manifest.items() if sha(ROOT/k)!=v],
                     'inputsSha256':sha(OUT/'inputs.json'),'candidateDiffSha256':sha(OUT/'candidate.diff'),
                     'orphans':{s:{v:results[v,s]['residues'] for v in ('original','candidate')} for s in CASES}}
            (OUT/'verification.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf-8')
            print('Verified',len(results),'ledgers; input changes during execution:',summary['inputChangesDuringRun'])

if __name__ == '__main__':
    main()
