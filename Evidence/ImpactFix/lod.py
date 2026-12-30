"""Run FarTears live swaps, allowing a private CPU sink for the new cache API only."""
from pathlib import Path
import os, sys, json, unittest, shutil, tempfile, subprocess

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parents[1] / 'Tests/FarTears'))
import capture, math

dest = here / 'lod-live'
dest.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=dest) as temp:
    os.environ.update({k: temp for k in ('TEMP','TMP','TMPDIR','DOTNET_CLI_HOME')})
    os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', FAR_TEARS_RUN='handoff')
    out = Path(temp) / 'handoff'
    capture.freeze(out)
    source = capture.HERE
    private = '--compat' in sys.argv
    if private:
        fixture = Path(temp) / 'Tests/FarTears'
        fixture.mkdir(parents=True)
        for name in ['StaticScene.cs','Handoff.cs','Probe.cs','test_placement.py']:
            shutil.copyfile(source/name, fixture/name)
        subprocess.run(['git','-c','core.autocrlf=false','apply','--no-index','--whitespace=error',
                        '--include=Tests/FarTears/*',here/'compat.patch'],check=True,cwd=temp)
        sys.path.insert(0,str(fixture))
        managed = capture.managed
        def adapted(path):
            try:
                capture.HERE = fixture
                managed(path)
            finally:
                capture.HERE = source
        capture.managed = adapted
    import test_placement
    try:
        capture.capture(out,(capture.ROOT/'Art/Shipyard/Web',capture.ROOT/'Art/ShipLOD/Web'))
    except subprocess.CalledProcessError as exc:
        raise SystemExit(exc.returncode) from None
    test_placement.EVIDENCE = Path(temp)
    result = unittest.TextTestRunner(verbosity=2).run(unittest.defaultTestLoader.loadTestsFromModule(test_placement))
    def hits(path): return {h['key']:h for h in json.loads((path/'hits.json').read_bytes())['tape']}
    old, current = hits(capture.BASELINE), hits(out)
    changed = {k:{'before':old.get(k),'after':current.get(k)} for k in old.keys() | current.keys() if old.get(k)!=current.get(k)}
    print('Changed shots:',len(changed),'added/lost:',len(old.keys()^current.keys()))
    for item in changed.values():
        order=(item['before'] or item['after'])['order']
        assert math.hypot(order['x'],order['y']) > 1, order
    if private:
        assert len(changed)==5 and len(old.keys()^current.keys())==2
        (dest/'fixture.json').write_text(json.dumps({f.name:capture.digest(f) for f in [fixture/'StaticScene.cs',fixture/'test_placement.py',here/'compat.patch']},indent=2))
    (dest/'input-deltas.json').write_text(json.dumps(changed,indent=2,sort_keys=True))
    for code in capture.DESIGNS:
        for tier in ['near','far']:
            for ext in ['scf','glb']:
                file=f'{code}-{tier}-{ext}.json'
                latest=json.loads((out/file).read_bytes()); base=json.loads((capture.BASELINE/file).read_bytes())
                assert latest['panels']==base['panels']
                assert latest['cuts'].keys()=={k for k,h in current.items() if h['design']==int(code)}
    print('Clean tier streams and capture coverage unchanged')
    for name in ('handoff.json','native-handoff.json','sha256.json'):
        shutil.copyfile(out/name, dest/name)
    print('Private CPU cache sink:', private, json.loads((out/'handoff.json').read_bytes()))
    assert result.wasSuccessful()
