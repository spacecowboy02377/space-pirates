"""Offline resource ownership gate. All writes under Evidence/LifeFix; no Unity, restore or save."""
import argparse
import difflib
import hashlib
import json
from pathlib import Path
import re
import shutil
import sys
from tempfile import TemporaryDirectory
import zipfile

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BASE = ROOT / 'Evidence/NativeLifetime'
OUT = ROOT / 'Evidence/LifeFix'
SRC = ROOT / 'Unity/Assets/Scripts'
NATIVE = ROOT / 'Tests/NativeLifetime'
sys.path.insert(0, str(NATIVE))
import run as native

OWNED = ('Art/FleetMesh.cs', 'Art/Harbor.cs', 'Art/StallSigns.cs', 'Rendering/Finish.cs',
         'Art/Lodes.cs', 'Art/Livery.cs', 'Client/Berth.cs', 'Client/IonWake.cs', 'Client/SailDamage.cs')
WIRING = ('Client/OrbitalStage.cs', 'Client/CombatArt.cs')
EXTRA = ('malformed', 'owners', 'cost')
CASES = [*EXTRA, *native.CASES]


def save(path, obj):
    path.write_text(json.dumps(obj, indent=2) + '\n', encoding='utf-8')
    assert json.loads(path.read_bytes()) == obj


def check_baseline():
    receipt = json.loads((BASE / 'verification.json').read_bytes())
    assert native.sha(BASE / 'inputs.json') == receipt['inputsSha256']
    assert native.sha(BASE / 'candidate.diff') == receipt['candidateDiffSha256']
    manifest = json.loads((BASE / 'inputs.json').read_bytes())
    prefix = 'Unity/Assets/Scripts/'
    with zipfile.ZipFile(OUT / 'before.zip') as z:
        assert set(z.namelist()) == {k[len(prefix):] for k in manifest if k.startswith(prefix)}
        for path, digest in manifest.items():
            got = (hashlib.sha256(z.read(path[len(prefix):])).hexdigest()
                   if path.startswith(prefix) else native.sha(ROOT / path))
            assert got == digest, 'Baseline drift: ' + path


def wiring(path, old, patch):
    # Apply only the two verified integration sections, to a private snapshot only.
    diff = patch.read_text(encoding='utf-8')
    block = diff.split('+++ b/Unity/Assets/Scripts/' + path + '\n')[1].split('--- a/')[0]
    for hunk in re.split(r'^@@.*?@@\n', block, flags=re.M)[1:]:
        lines = hunk.splitlines(keepends=True)
        a = ''.join(line[1:] for line in lines if line[0] in ' -')
        b = ''.join(line[1:] for line in lines if line[0] in ' +')
        assert old.count(a) == 1, path
        old = old.replace(a, b)
    return old


def snapshot(work, mode, folder):
    files, delta = [], []
    live = mode in ('current', 'handoff')
    with zipfile.ZipFile(OUT / 'before.zip') as z, zipfile.ZipFile(OUT / 'pre-wiring.zip') as bridge:
        for path in sorted(z.namelist()):
            dst = work / path
            dst.parent.mkdir(exist_ok=True)
            original = z.read(path)
            if mode in ('unwired','bridge') and path in WIRING:
                original = bridge.read(path)
            if live:
                original = (SRC / path).read_bytes()
            if not live and mode != 'before' and path in OWNED:
                shutil.copyfile(SRC / path, dst)
            elif mode in ('paired','bridge','handoff') and path in WIRING:
                patch = BASE / 'candidate.diff' if mode == 'paired' else OUT / 'integration.diff'
                dst.write_text(wiring(path, original.decode('utf-8-sig').replace('\r\n', '\n'), patch), encoding='utf-8')
            else:
                dst.write_bytes(original)
            files.append(dst)
            if dst.read_bytes() != original and mode != 'current':
                name = 'Unity/Assets/Scripts/' + path
                delta.extend(difflib.unified_diff(original.decode('utf-8-sig').splitlines(True),
                             dst.read_text(encoding='utf-8-sig').splitlines(True), 'a/'+name, 'b/'+name, n=2))
    if live:
        for p in sorted(SRC.glob('*/*.cs')):
            dst = work / p.relative_to(SRC)
            if dst not in files:
                dst.parent.mkdir(exist_ok=True)
                shutil.copyfile(p, dst)
                files.append(dst)
    hashes = {p.relative_to(work).as_posix():native.sha(p) for p in files}
    if mode == 'handoff':
        prior = json.loads((OUT/'current/inputs.json').read_bytes())
        assert prior.keys()==hashes.keys() and {k for k,v in hashes.items() if prior[k]!=v}==set(WIRING), 'Current sources drifted'
    save(folder / 'inputs.json', hashes)
    (folder / 'delta.diff').write_bytes(''.join(delta).replace('\r\n','\n').encode())
    return files


def probe(work, files):
    private = work / 'harness'
    private.mkdir()
    for p in NATIVE.glob('*.cs'):
        shutil.copyfile(p, private / p.name)
    # Expose the same checks to our owner-only tests without editing the original gate.
    contract = private / 'Contract.cs'
    text = contract.read_text(encoding='utf-8').replace('static class Contract {', 'static partial class Contract {')
    entry = 'Run(scenario,cycles);'
    assert text.count(entry) == 1
    contract.write_text(text.replace(entry, 'if (Extra(scenario, out int code)) return code;\n        ' + entry), encoding='utf-8')
    shutil.copyfile(HERE / 'Owners.cs', private / 'Owners.cs')
    templates = re.findall(r'SaveMaterial\("(\w+)",', (ROOT / 'Unity/Assets/Editor/RenderAssets.cs').read_text(encoding='utf-8-sig'))
    assert {'Lit', 'UnlitEmissive', 'UnlitAlphaEmissive'} <= set(templates)
    (work / 'templates.txt').write_text('\n'.join(templates))
    native.HERE = private
    # The new Placards helper is solely a CanvasHud dependency, just like the excluded HUD.
    native.probe(work, [p for p in files if p.name != 'Placards.cs'])


def parity(case, data, before):
    assert native.sites(before) == native.sites(data), case + ': producer totals/peaks'
    for k in ['activity', 'gc', 'shipyard', 'cacheCount', 'residues', 'failures', 'stagedDebris']:
        assert data[k] == before[k], (case, k)
    assert {k:v for k,v in data['calls'].items() if k != 'sites'} == {
            k:v for k,v in before['calls'].items() if k != 'sites'}, case + ': call totals'


def run(mode, cases):
    check_baseline()
    folder = OUT / mode
    folder.mkdir(exist_ok=True)
    failed, results = [], {}
    with TemporaryDirectory(dir=OUT) as temp:
        work = Path(temp)
        files = snapshot(work, mode, folder)
        native.compile_cs(work, files, api=True)
        print(mode, 'C# 9 Unity/HDRP API compile passed (-warnaserror+).', flush=True)
        probe(work, files)
        for case in cases:
            n = {'normal':48, 'raid':4, 'rootFirst':1, 'swap':1, 'marathon':1}.get(case, 3)
            command = ['Probe.dll', ROOT, case, str(n)]
            data = native.run(command, work, gate=True)
            if case == 'cost':
                # Each process reserves a no-GC window for this test only. Require
                # reproducible samples rather than hiding drift in a tolerance.
                trials = [data, *(native.run(command, work, gate=True) for _ in range(4))]
                assert all(t['clean'] and t['calls'] == data['calls'] for t in trials)
                data['samples'] = [t['allocated'] for t in trials]
                if not all(s == data['allocated'] for s in data['samples']): failed.append('unstable allocation window')
            save(folder / (case+'.json'), data)
            assert data['scenario'] == case
            row = {'clean': data['clean']}
            if case == 'cost':
                row['allocated'] = data['allocated']
                if mode != 'before':
                    old = json.loads((OUT / 'before/cost.json').read_bytes())
                    assert native.sites(data) == native.sites(old)
                    assert {k:v for k,v in data['calls'].items() if k != 'sites'} == {
                            k:v for k,v in old['calls'].items() if k != 'sites'}
                    row['delta'] = {k:v-old['allocated'][k] for k,v in data['allocated'].items()}
                    if any(v>0 for v in row['delta'].values()): failed.append('managed allocation drift')
            elif case in EXTRA:
                row.update(rejections=data['rejections'], unowned=data['unowned'], errors=data['errors'])
            else:
                calls = data['calls']
                assert calls['created'] - calls['retired'] == data['cacheCount'] + data['gc']['afterGC']
                assert sum(s['live'] for s in calls['sites']) == calls['created'] - calls['retired']
                row.update(orphans=data['residues'][-3:], debris=data['stagedDebris'], created=calls['created'],
                           retired=calls['retired'], peak=calls['highIncludingBorrowed'], cache=data['cacheCount'])
                if case in native.HEALTHY and mode not in ('current', 'unwired'):
                    comparison = {'bridge':'unwired', 'handoff':'current'}.get(mode)
                    reference = OUT / comparison / (case+'.json') if comparison else BASE / ('original-'+case+'.json')
                    parity(case, data, json.loads(reference.read_bytes()))
                    row['matchesBaseline'] = reference.relative_to(ROOT).as_posix()
                if case == 'reset' and mode != 'before':
                    assert all(not x['cache'] for x in data['checkpoints'] if x['label'].startswith('exit '))
            if not data['clean']: failed.append(case)
            results[case] = row
            print(case, row, flush=True)
        save(folder / ('verification.json' if cases == CASES else 'spot.json'), {
            'mode':mode, 'passed':not failed, 'failures':failed, 'apiCompile':'C# 9 -warnaserror+',
            'inputsSha256':native.sha(folder / 'inputs.json'), 'baselineSha256':native.sha(OUT / 'before.zip'),
            'tests':{p.name:native.sha(p) for p in (HERE / 'check.py', HERE / 'Owners.cs', OUT/'pre-wiring.zip', OUT/'integration.diff')}, 'cases':results})
    if failed: raise SystemExit('Ownership gate failed: ' + ', '.join(failed))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('mode', choices=['before','owned','paired','unwired','bridge','current','handoff'])
    parser.add_argument('cases', nargs='*')
    args = parser.parse_args()
    if not set(args.cases) <= set(CASES): parser.error('Unknown case')
    run(args.mode, args.cases or CASES)
