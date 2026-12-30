"""Current-source managed gate. Never apply candidate.diff or overwrite the original audit."""
import argparse
import json
import re
import shutil
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

sys.dont_write_bytecode = True
import run as native

HERE = Path(__file__).resolve().parent
ROOT = native.ROOT
OUT = native.OUT / 'production'
OWNERS = HERE.parent / 'LifeFix/Owners.cs'
EXTRA = ('malformed', 'owners', 'uploads', 'stale', 'dispose', 'cost')
CASES = [*native.CASES, 'stations', 'manometer', 'lamps', 'gallery', *EXTRA]


def replace(path, *pairs):
    text = path.read_text(encoding='utf-8-sig')
    for before, after in pairs:
        if text.count(before) != 1:
            raise ValueError(f'Check private recorder anchor in {path.name}: {before}')
        text = text.replace(before, after)
    path.write_text(text, encoding='utf-8')


def recorder(work, files):
    # LifeFix authenticates the old recorder files. Adapt only our disposable copies.
    private = work / 'recorder'
    private.mkdir()
    for source in [*HERE.glob('*.cs'), *HERE.glob('production/*.cs'), OWNERS]:
        shutil.copyfile(source, private / source.name)
    replace(private / 'Contract.cs',
            ('static class Contract {', 'static partial class Contract {'),
            ('else if(scenario=="yard")Yard(i);',
             'else if(scenario=="lamps")CabinTest(flight,i);else if(scenario=="gallery")GalleryTest(flight,i);else if(scenario=="yard")Yard(i);'),
            ('Run(scenario,cycles);', 'if (Extra(scenario, out int code)) return code;\n        Run(scenario,cycles);'),
            ('"stage" or "finish" or "berth"', '"stage" or "finish" or "berth" or "stations" or "manometer"'))
    replace(private / 'Owners.cs',
            ('details=rejections, allocated,', 'details=rejections, witnesses, allocated,'),
            ('case "owners": IsolatedOwners(); break;', 'case "owners": IsolatedOwners(); break;\n'
             '            case "uploads": UploadFailures(); break;\n'
             '            case "stale": Stale(); break;\n'
             '            case "dispose": DisposeTwice(); break;'))
    replace(private / 'Scene.cs', ('static void Retire(Obj o)', 'internal static void Retire(Obj o)'))
    replace(private / 'Assets.cs',
            ('"wake"=>"IonWake"', '"stations"=>"Stations", "manometer"=>"Manometer", "wake"=>"IonWake"'),
            ('Check();isReadable=!release;', 'Check();FailUpload(this);isReadable=!release;'),
            ('public void RecalculateBounds()=>Check();',
             'public void RecalculateBounds(){Check();if(key.Contains("FleetMesh.cs"))FailUpload(this);}'),
            ('public void Apply(bool mip,bool release)=>Check();',
             'public void Apply(bool mip,bool release){Check();FailUpload(this);}'),
            ('public static void SetEmissiveColor(Material mat,Color c)=>mat.Check();',
             'public static void SetEmissiveColor(Material mat,Color c){mat.Check();FailUpload(mat);}'))
    # Wreck art keeps its static cuts until expiry, never animated copies or detached tears.
    replace(private / 'Battle.cs',
            ('others.All(a=>Wind(a).Length==0)&&Torn()==0,"Wreck retained animated copies"',
             'Torn()==others.Length&&others.All(a=>Wind(a).Length==0&&Curtains(a).Count(f=>f.sharedMesh.key.Contains("SailDamage.cs"))==1),"Expected one static cut per wreck and no animated copies"'),
            ('others.All(a=>!Root(a)),"Expired wreck retained"',
             'others.All(a=>!Root(a))&&Torn()==0,"Expired wreck retained"'))
    templates = re.findall(r'SaveMaterial\("(\w+)",', (ROOT/'Unity/Assets/Editor/RenderAssets.cs').read_text(encoding='utf-8-sig'))
    assert {'Lit', 'UnlitEmissive', 'UnlitAlphaEmissive'} <= set(templates)
    (work / 'templates.txt').write_text('\n'.join(templates))
    native.HERE = private
    # Placards is an IMGUI-only helper. Keep it in the API pass, not the headless runtime.
    native.probe(work, [p for p in files if p.name != 'Placards.cs'])


def check(case, data, catalog):
    assert data['scenario'] == case
    calls = data['calls']
    live = calls['created'] - calls['retired']
    assert live == sum(row['live'] for row in calls['sites'])
    if case in EXTRA:
        assert live == data['unowned'] + sum(data['cache'].values())
        assert data['rejections']=={'malformed':34,'owners':6,'uploads':11}.get(case,0)
        if case=='cost':
            return {'clean':data['clean'],'managedBytes':data['allocated']}
        if case in ('stale','dispose') and data['clean']:
            assert len(data['witnesses']) == (11 if case=='stale' else 2)
        return {'clean':data['clean'], 'rejections':data['rejections'], 'unowned':data['unowned'], 'errors':data['errors']}
    assert live == data['cacheCount'] + data['gc']['afterGC']
    if case == 'yard':
        near = {m['design']:m for m in data['shipyard'] if not m['far']}
        assert len(data['shipyard']) == 8 and len(near) == len(catalog) == 4
        for model in catalog:
            actual = near[model['design']]
            assert (actual['batches'],actual['curtains'],actual['vertices'],actual['triangles']) == (
                model['drawBatches'],len(model['curtains']),model['vertices'],model['triangles'])
    if case == 'reset':
        exits = [x for x in data['checkpoints'] if x['label'].startswith('exit ')]
        assert len(exits) == data['cycles'] and all(not x['cache'] for x in exits)
    if case in ('normal','marathon','raid'):
        for owner, meshes in [('Manometer',3), ('Stations',2)]:
            for kind, each in [('Mesh',meshes), ('Material',1), ('Texture2D',1)]:
                rows = [r for r in calls['sites'] if r['site'].startswith(kind+' '+owner+'.cs:')]
                assert sum(r['created'] for r in rows) == each * data['gc']['stages']
                assert all(r['live']==0 for r in rows)
    return {'clean':data['clean'], 'created':calls['created'], 'retired':calls['retired'],
            'cache':data['cacheCount'], 'debris':data['stagedDebris'], 'duplicates':calls['duplicateAssets'],
            'unowned':data['gc']['afterGC']}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cases', nargs='*', help=', '.join(CASES))
    parser.add_argument('--cycles', type=int, default=48)
    opts = parser.parse_args()
    cases = opts.cases or CASES
    if len(set(cases))!=len(cases) or not set(cases)<=set(CASES): parser.error('Unknown or repeated case')
    if not 1 <= opts.cycles <= 512: parser.error('cycles must be 1..512')
    folder = OUT / ('spot' if opts.cases or opts.cycles != 48 else 'full')
    folder.mkdir(parents=True, exist_ok=True)
    catalog = ROOT / 'Art/Shipyard/catalog.json'
    manifest = {}
    results = {}
    with TemporaryDirectory(dir=OUT) as tmp:
        work = Path(tmp)
        files = []
        for src in sorted(native.SRC.glob('*/*.cs')):
            dest = work / src.relative_to(native.SRC)
            dest.parent.mkdir(exist_ok=True)
            shutil.copyfile(src, dest)
            files.append(dest)
            manifest[src.relative_to(ROOT).as_posix()] = native.sha(dest)
        for p in [*sorted((ROOT/'Unity/Assets/Resources').glob('*/*.bytes')), *sorted(native.LIBS.glob('Unity*.dll')),
                  catalog, ROOT/'Unity/Assets/Editor/RenderAssets.cs', OWNERS, *sorted(HERE.glob('*.cs')),
                  *sorted(HERE.glob('production/*.cs')), *sorted(HERE.glob('*.py'))]:
            manifest[p.relative_to(ROOT).as_posix()] = native.sha(p)
        native.compile_cs(work, files, api=True)
        print(len(files), 'production scripts passed C# 9 Unity/HDRP API compile (-warnaserror+).', flush=True)
        recorder(work, files)
        for case in cases:
            cycles = {'normal':opts.cycles,'raid':4,'lamps':4,'gallery':4,'rootFirst':1,'swap':1,'marathon':1}.get(case,3)
            command = ['Probe.dll',ROOT,case,str(cycles)]
            if case=='cost':
                # Tier promotion during cold loading shifts CLR cache allocations
                # between windows. Fix only this microbenchmark's JIT policy.
                config = json.loads((work/'Probe.runtimeconfig.json').read_bytes())
                props = config['runtimeOptions'].setdefault('configProperties', {})
                props['System.Runtime.TieredCompilation'] = False
                (work/'Cost.runtimeconfig.json').write_text(json.dumps(config), encoding='utf-8')
                command = ['exec','--runtimeconfig','Cost.runtimeconfig.json',*command]
            data = native.run(command, work, gate=True)
            if case=='cost':
                data['tieredCompilation'] = False
                data['samples'] = [data['allocated']]
                for _ in range(4):
                    repeat = native.run(command, work, gate=True)
                    assert repeat['clean'] and repeat['calls']==data['calls']
                    data['samples'].append(repeat['allocated'])
                assert all(sample==data['allocated'] for sample in data['samples']), data['samples']
            results[case] = check(case, data, json.loads(catalog.read_text(encoding='utf-8-sig')))
            print(case, results[case], flush=True)
            ledger = folder / (case+'.json')
            ledger.write_text(json.dumps(data, indent=2)+'\n', encoding='utf-8')
            assert json.loads(ledger.read_bytes()) == data
    changed = [p for p,h in manifest.items() if native.sha(ROOT/p)!=h]
    failed = [k for k,v in results.items() if not v['clean']]
    (folder/'inputs.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    report = {'passed':not failed, 'failures':failed, 'apiCompile':'C# 9 -warnaserror+', 'scripts':len(files),
              'inputChangesDuringRun':changed, 'inputsSha256':native.sha(folder/'inputs.json'), 'cases':results}
    (folder/'verification.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print('Verified',len(results),'production ledgers; changed inputs:',changed)
    if failed: raise SystemExit('Ownership gate failed: '+', '.join(failed))


if __name__ == '__main__':
    main()
