"""Compile current managed Flight sources privately against NativeLifetime's handle recorder."""
from pathlib import Path
import argparse
import json
import re
import shutil
import sys
import tempfile
from handoff import wire, ORBITAL

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Aftermath'
NATIVE = ROOT/'Tests/NativeLifetime'
sys.path.insert(0, str(NATIVE))
import run as native


def run(cases, label, handoff=False):
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as directory:
        work = Path(directory)
        files = []
        for src in sorted(native.SRC.glob('*/*.cs')):
            dest = work/src.relative_to(native.SRC)
            dest.parent.mkdir(exist_ok=True)
            shutil.copyfile(src, dest)
            files.append(dest)
        if handoff:
            path = work/'Client/OrbitalStage.cs'
            path.write_bytes(wire(ORBITAL,path.read_text(encoding='utf-8-sig')).encode())
        receipt = {'handoff':handoff, 'sources': {src.relative_to(work).as_posix():native.sha(src) for src in files}}
        native.compile_cs(work, files, api=True)
        print('Full C# 9 / Unity API compile passed (offline references, warnings as errors).', flush=True)
        probe = work/'fixture'
        probe.mkdir()
        for src in NATIVE.glob('*.cs'):
            shutil.copyfile(src, probe/src.name)
        templates = re.findall(r'SaveMaterial\("(\w+)",', (ROOT/'Unity/Assets/Editor/RenderAssets.cs').read_text(encoding='utf-8-sig'))
        (work/'templates.txt').write_text('\n'.join(templates))
        if 'casualty' in cases:
            shutil.copyfile(HERE/'Casualty.cs',probe/'Casualty.cs')
            path = probe/'Contract.cs'
            body = path.read_text()
            anchor = 'Run(scenario,cycles);'
            assert body.count(anchor) == 1
            path.write_text(body.replace(anchor,'if(scenario=="casualty")return OrbitalStage.Casualty();\n        '+anchor))
        # Old lifetime gate equates static tears with animated meshes. Keep its
        # handle, wind and retirement checks; require the four visible cuts too.
        path = probe/'Battle.cs'
        source = path.read_text(encoding='utf-8-sig')
        # Match the production NativeLifetime gate without editing its frozen input.
        prior='others.All(a=>Wind(a).Length==0)&&Torn()==0,"Wreck retained animated copies"'
        revised='Torn()==others.Length&&others.All(a=>Wind(a).Length==0&&Curtains(a).Count(f=>f.sharedMesh.key.Contains("SailDamage.cs"))==1),"Expected one static cut per wreck and no animated copies"'
        assert source.count(prior)==1
        body=source.replace(prior,revised).replace('others.All(a=>!Root(a)),"Expired wreck retained"',
             'others.All(a=>!Root(a))&&Torn()==0,"Expired wreck retained"')
        receipt['privateLifetimeExpectation'] = source!=body
        if handoff:
            shutil.copyfile(HERE/'CheckTools.cs',probe/'CheckTools.cs')
            contract = probe/'Contract.cs'
            data = contract.read_text(encoding='utf-8-sig')
            assert data.count('new {Battle.draws,')==1
            contract.write_text(data.replace('new {Battle.draws,','new {OrbitalStage.toolChecks,OrbitalStage.toolWorst,Battle.draws,'),encoding='utf-8')
            body=body.replace('w.frame++;Draw(f,quality);','w.frame++;Draw(f,quality);f.Stage.CheckTools(w);')
            body=body.replace('var tear=w.Hit(s,Area.ForeSail,8);','OrbitalStage.StartTools(w,others);var tear=w.Hit(s,Area.ForeSail,8);')
            body=body.replace('foreach(var h in w.holes)h.done=w.frame+1;',
                'foreach(var hand in w.people)if(hand.job!=0)w.StopJob(hand);foreach(var h in w.holes)h.done=w.frame+1;')
            anchor = '            w.people.RemoveAll(h=>h.ship!=s.id);foreach(var a in others)a.wreck=World.Dt;'
            assert body.count(anchor)==1
            body = body.replace(anchor,'''            At(550,0);Require(others.All(a=>!Root(a))&&Torn()==0,"Culled wreck held meshes");
            At(550,2);Require(others.All(a=>Wind(a).Length==0)&&Torn()==4,"Re-entered wreck lost cuts");
            At(120);Require(others.All(a=>Wind(a).Length==0)&&Torn()==4,"Returning to full lost cuts");
'''+anchor)
        path.write_text(body,encoding='utf-8')
        native.HERE = probe
        native.probe(work,[f for f in files if f.name!='Placards.cs'])
        results = {}
        for scenario in cases:
            args = ['Probe.dll',ROOT,scenario,'1']
            if scenario=='casualty':
                result = json.loads(native.run(args,work))
            else:
                r = native.run(args,work,gate=True)
                result = {k:r[k] for k in ('clean','stagedDebris','residues','failures','activity','gc','orphanTypes')}
                if handoff and scenario in ('normal','marathon'):
                    assert result['activity']['toolChecks']>0
                    print('Registered tools',result['activity']['toolChecks'],'worst error',result['activity']['toolWorst'],'m')
            results[scenario] = result
            if scenario=='casualty':
                print(scenario,result['motions'],'pivot/vertex checks,',result['cuts'],'static cuts, peak error',
                      max(row['worst'] for row in result['checks']),'m',flush=True)
            else:
                print(scenario,{k:result[k] for k in ('clean','stagedDebris','residues','failures')},flush=True)
        receipt['results'] = results
        (OUT/(label+'.json')).write_text(json.dumps(receipt,indent=2)+'\n')
        return all(item['clean'] for item in results.values())


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--handoff',action='store_true',help='insert the stage constructor handoff into a private source copy and exercise a true cull')
    p.add_argument('--name',default='managed')
    p.add_argument('cases', nargs='*', default=['casualty','crest','fleet','wake','png','far','rootFirst','swap','normal','marathon'])
    args=p.parse_args()
    assert Path(args.name).name==args.name
    sys.exit(not run(args.cases, args.name, args.handoff))
