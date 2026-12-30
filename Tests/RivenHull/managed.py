"""Use existing NativeLifetime C# 9 API refs, handle ledger and Aftermath casualty checks privately."""
from base import ROOT,HERE,CS,NEW,check,sha
import base64, json, sys, shutil, tempfile
sys.path.insert(0,str(ROOT/'Tests/NativeLifetime'))
import production as harness
import run as native

out=check(sys.argv[1]);branch=sys.argv[2]
assert branch in ('base','trial')
trial=out/branch
original=native.probe

def extras(work,files):
    p=native.HERE
    for f in (HERE/'Probe.cs',ROOT/'Tests/Aftermath/Casualty.cs'):shutil.copyfile(f,p/f.name)
    harness.replace(p/'Contract.cs',('Run(scenario,cycles);','if(scenario=="riven")return OrbitalStage.RivenCheck();\n        if(scenario=="casualty")return OrbitalStage.Casualty();\n        Run(scenario,cycles);'))
    original(work,files)

native.probe=extras
with tempfile.TemporaryDirectory(dir=out) as directory:
    work=type(out)(directory);files=[];src=native.SRC
    for f in sorted(src.glob('*/*.cs')):
        name=f.relative_to(ROOT).as_posix()
        target=work/f.relative_to(src);target.parent.mkdir(exist_ok=True)
        if name==NEW[1]:continue
        shutil.copyfile(trial/name if name==CS else f,target);files.append(target)
    if (trial/NEW[1]).exists():
        files.append(work/'Client/Riven.cs');shutil.copyfile(trial/NEW[1],files[-1])
    manifest={p.relative_to(work).as_posix():sha(p) for p in files}
    native.compile_cs(work,files,api=True)
    print('PASS offline API compile C# 9 -warnaserror+',len(files),'files',flush=True)
    harness.recorder(work,files)
    data=json.loads(native.run(['Probe.dll',ROOT,'riven','1'],work))
    hits=json.loads((out/'hits.json').read_text())
    for row in data['rows']:
        hit=hits[str(row['design'])]
        assert abs(row['loss']-hit['loss'])<1e-6 and max(abs(u-v) for u,v in zip(row['at'],hit['at']))<1e-5, (row['design'],row['at'],hit['at'])
    data['manifest']=manifest
    records={}
    for f in work.glob('skin-*.bin'):
        if not f.stat().st_size:continue
        shutil.copyfile(f,out/(branch+'-'+f.name))
        records[f.stem.split('-')[-1]]=base64.b64encode(f.read_bytes()).decode('ascii')
    if records:(out/(branch+'-frame.json')).write_bytes(json.dumps(records).encode('ascii'))
    (out/(branch+'-managed.json')).write_text(json.dumps(data,indent=2)+'\n')
    print('Current C# orders match four Fairlead hits; exposed ends:',[(r['design'],r['depths']) for r in data['rows']],flush=True)
    assert len(data['rows'])==4 and all(len(r['depths'])==4 and min(r['depths'])>.85 for r in data['rows']), 'Craft.Draw: the four exposed ends of each wreck still have flush iron lids'
    assert all(len(r['exposed'])==4 and min(r['exposed'])>=24 for r in data['rows']), 'No exposed ribs in managed cavities'
    if '--quick' not in sys.argv:
        catalog=json.loads((ROOT/'Art/Shipyard/catalog.json').read_text(encoding='utf-8-sig'))
        for case in ('casualty','normal','marathon','swap','rootFirst','reset'):
            result=json.loads(native.run(['Probe.dll',ROOT,case,'1'],work))
            if case=='casualty':print(case,result['motions'],'motion checks',result['cuts'],'cut checks')
            else:print(case,harness.check(case,result,catalog))
            assert result['clean'];(out/(branch+'-'+case+'.json')).write_text(json.dumps(result,indent=2)+'\n')
