"""Frozen offline Solar 04.3 regression. Do not run StaticSea directly in the live tree."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/PolarWatch'
KIT = ROOT / 'Builds/Milestones/Solar-Cutthroats-04-3-developer.zip'
OLD = ['Evidence/StaticSea/Final/pole-report.json', 'Evidence/SkyRelease/release/StaticSea/Final/pole-report.json']


def sha(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def read(path):
    return json.loads(path.read_bytes())


def save(name, obj):
    (OUT / name).write_text(json.dumps(obj, indent=2, allow_nan=False)+'\n', encoding='utf8')


def run(cwd, *cmd, allow=(0,), data=None):
    env = dict(os.environ, TMP=str(cwd), TEMP=str(cwd), TMPDIR=str(cwd), DOTNET_CLI_HOME=str(cwd),
               DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_EnableDiagnostics='0', DOTNET_PROCESSOR_COUNT='2')
    p = subprocess.run(cmd, cwd=cwd, env=env, capture_output=True, input=data, timeout=150)
    if p.returncode not in allow or p.stderr:
        raise RuntimeError(f'{cmd} exit {p.returncode}: '+(p.stderr or p.stdout)[:4800].decode('utf8', 'replace'))
    return p


def freeze(work, full, workspace):
    # Source bytes, surface assets and local dependencies are copied, not linked into a live tree.
    fixed = ['Art/Anchors/fleet.json', 'Tools/Heraldry/catalog.mjs', 'Playtest/package.json',
             'Tests/UnityCompile/References/Directory.Build.props', 'Tests/Parallax/sink.mjs',
             'Unity/Assets/Resources/OrbitalHaze.shader', 'Unity/Assets/Resources/Surface/Sky.hdr',
             'Unity/Assets/Resources/Surface/SkyFlight.hdr', *OLD]
    patterns = ['Unity/Assets/Scripts/**/*.cs', 'Playtest/src/*.js', 'Tests/StaticSea/*', 'Tests/PolarWatch/*']
    if full:
        fixed += ['Tests/GlobeFit/reflection.mjs', 'Unity/Packages/manifest.json', 'Unity/ProjectSettings/ProjectVersion.txt',
                  'Tests/Rendering/ImportContract.cs', 'Tests/Rendering/RuntimeContract.cs', 'Unity/Assets/Editor/SurfaceImporter.cs',
                  'Unity/Assets/Editor/RenderAssets.cs', 'Evidence/SunMatch/reorient.py', 'Tools/Rendering/check_shaders.py',
                  'Tools/Rendering/verify.py']
        patterns += ['Unity/Assets/Resources/Surface/*.png', 'Tests/UnityCompile/bin/Release/netstandard2.1/Unity*.dll']
    names = set(fixed) | {p.relative_to(ROOT).as_posix() for pat in patterns for p in ROOT.glob(pat) if p.is_file()}
    hashes, changed = {}, []
    with ZipFile(KIT) as kit:
        scripts = {n for n in kit.namelist() if n.startswith(('Unity/Assets/Scripts/', 'Playtest/src/')) and n.endswith(('.cs','.js'))}
        assert scripts
        extra = sorted(n for n in names-scripts if n.startswith(('Playtest/src/', 'Unity/Assets/Scripts/')))
        if not workspace:
            names.difference_update(extra)
            names.update(scripts)
        for name in sorted(names):
            dest = work/'archives'/name if name in OLD else work/name
            dest.parent.mkdir(parents=True, exist_ok=True)
            # Other jobs may already be integrating on the working tree. Default to the exact kit.
            if name in kit.namelist() and name.startswith(('Unity/', 'Playtest/', 'Art/Anchors/', 'Tools/Heraldry/')):
                source = kit.read(name)
                if not (ROOT/name).exists() or sha(ROOT/name) != hashlib.sha256(source).hexdigest():
                    changed.append(name)
                if not workspace:
                    dest.write_bytes(source)
                else:
                    shutil.copyfile(ROOT/name, dest)
            else:
                shutil.copyfile(ROOT/name, dest)
            hashes[name] = sha(dest)
    modules = 'Playtest/node_modules/'
    for dep in ['three'] + (['playwright-core'] if full else []):
        pkg = modules+dep
        shutil.copytree(ROOT/pkg, work/pkg)
        hashes[pkg+'/package.json'] = sha(work/pkg/'package.json')
    assert read(work/modules/'three/package.json')['version'] == '0.174.0'
    for name in ['build/three.module.js', 'build/three.core.js', 'examples/jsm/loaders/RGBELoader.js']:
        key = modules+'three/'+name
        hashes[key] = sha(work/key)
    return dict(source='workspace' if workspace else '04.3', archive=KIT.name, archiveSHA256=sha(KIT),
                archiveRuntimeScripts=len(scripts), changedWorkspaceInputs=changed, extraWorkspaceScripts=extra, sha256=hashes)


def verify(work, manifest):
    for key, expected in manifest['sha256'].items():
        frozen = work/'archives'/key if key in OLD else work/key
        assert sha(frozen) == expected, f'frozen input changed: {key}'
        if key in OLD or key.startswith('Tests/PolarWatch/') or manifest['source']=='workspace':
            assert expected == sha(ROOT/key), f'input changed: {key}'
    assert sha(KIT) == manifest['archiveSHA256']


def paired(old, new):
    assert len(old) == len(new)
    result = []
    for a, b in zip(old, new):
        assert all(a[k] == b[k] for k in ('name','unit','limit'))
        assert all(g['pass'] == (g['value'] <= g['limit']) for g in [a,b])
        result.append(dict(name=a['name'],unit=a['unit'],limit=a['limit'],before=a['value'],after=b['value'],
                           beforePass=a['pass'],afterPass=b['pass']))
    return result


def historical(work):
    # Unmodified suite: its own managed runtimes and offline one-pixel SwiftShader checks.
    outputs = work/'Evidence/StaticSea/Final'
    archives = [read(work/'archives'/n) for n in OLD]
    # The earlier README is stale; its neighbouring JSON was regenerated after SkyRelease.
    for key in ('tests','controls'):
        paired(archives[0][key],archives[1][key])
    old = archives[1]
    cmd = [sys.executable, '-B', 'Tests/StaticSea/check.py', '--strict']
    logs = []
    for args in ([], ['--pole-sweep']):
        p = run(work, *cmd, *args, allow=(0,1))
        text = p.stdout.decode('utf8').strip().splitlines()[0]
        print(text, flush=True)
        logs.append(dict(args=cmd[1:]+args, exit=p.returncode, summary=text))
    normal, latest = [read(outputs/n) for n in ('report.json','pole-report.json')]
    assert len(normal['tests']) == 80 and len(latest['tests']) == 88 and len(latest['controls']) == 20
    assert normal['tests'] == [t for t in latest['tests'] if ' near-pole ' not in t['name']]
    assert normal['controls'] == latest['controls']
    assert old['sourceSHA256']['Tests/StaticSea/gates.py'] == latest['sourceSHA256']['Tests/StaticSea/gates.py']
    assert all(not t['pass'] for t in latest['controls'])
    # The explicit negative invocation must trip the unchanged limits without replacing either result.
    def hashes():
        return {p.name:sha(p) for p in outputs.iterdir() if p.is_file()}
    baseline = hashes()
    control = run(work, *cmd, '--negative-control', allow=(1,))
    faults = [s for s in control.stdout.decode('utf8').splitlines() if s.startswith('FAIL ')]
    assert len(faults)==20 and baseline == hashes()
    print('StaticSea --negative-control: expected exit 1, 20/20 rejected; previous outputs unchanged',flush=True)
    result = dict(runs=logs, archivedBefore=OLD[1], priorRerun=OLD[0],
                  explicitNegative=dict(exit=control.returncode,rejected=len(faults),reportsUnchanged=True),
                  priorRerunSameGates=archives[0]['tests']==latest['tests'], tests=paired(old['tests'], latest['tests']),
                  controls=paired(old['controls'], latest['controls']), poses=latest['orbit']['poses'],
                  poleSweep=latest['poleSweep'], three=latest['three'], sights=latest['sightlines'])
    return result, any(log['exit'] for log in logs)


def crossings(work):
    capture = runpy.run_path(str(work/'Tests/PolarWatch/managed8.py'))['capture']
    data = capture(work, run)
    # The old paired contract concerns settled poses. Do not treat different smoothing rates as parity errors.
    old = read(work/'archives'/OLD[1])
    limits = {t['name']:t['limit'] for t in old['tests']}
    poles = []
    for mode, count in [('focus',200),('watch',9)]:
        bad, live = [data['poles'][n][mode] for n in ['Negative','Current']]
        assert bad['samples'] == live['samples'] == count
        for field, key in [('eyeM','eye'),('basisDeg','basis'),('sunPx','projected sun')]:
            name = mode+' near-pole '+key
            limit = limits[name]
            before, after = bad['max'][field], live['max'][field]
            assert (before > limit) == (field != 'eyeM') and after <= limit, name
            historical = next(g for g in old['tests'] if g['name'] == name)
            assert historical['pass'] == (before <= limit)
            poles.append(dict(name=name,limit=limit,sharedOff=before,current=after,unit=historical['unit'],
                              sharedOffPass=before<=limit,currentPass=after<=limit))
    data['net8Gates'] = poles
    print('NET8 poles:',[(g['name'],round(g['current'],7)) for g in poles])
    # An uncommanded hemisphere swap in a single tick under sub-degree input is an inversion.
    # This is a separate discontinuity test; not a replacement for a StaticSea threshold.
    cases = data['tracks']
    def high(key):return max(t['settled'][key] for t in cases)
    gates = []
    for field, gate in [('eyeM','eyeErrorM'), ('basisDeg','basisErrorDeg'), ('fovDeg','fovErrorDeg'),
                        ('trackedM','trackedErrorM'),('goalPx','screenErrorPx'),('markPx','screenErrorPx')]:
        limit = limits['Settled sight geometry: '+gate]
        gates.append(dict(name=field,limit=limit,value=high(field),passed=high(field)<=limit))
    limit = limits['Three actual projection vs independent pinhole']
    gates.append(dict(name='pinholePx',limit=limit,value=high('pinholePx'),passed=high('pinholePx')<=limit))
    assert len(cases)==len({t['id'] for t in cases})==48 and sum(t['frames'] for t in cases)==data['frames']==8640
    for t in cases:
        assert t['minAlong'] < 0 < t['maxAlong'], t['id']+' did not cross'
        assert t['inputDeg'] < 1 and t['vertical']==0, t['id']+' large turn or gameplay vertical flag'
        assert max(t['input100ms'],t['filteredManagedForward100ms'],t['filteredFlightForward100ms']) < 3, t['id']+' fast pan'
        assert t['control'] == ('miss' in t['id'])
        for key in ('settledManaged','settledFlight'):
            peak = t['peak'][key]
            assert peak['inputDeg'] < 1 and peak['forwardDeg'] < 1, t['id']+' large turn'
    for mode in ('port','port-miss','watch','watch-graze','watch-spawn','watch-miss'):
        selected = [t for t in cases if t['id'].split('/')[1]==mode]
        assert {t['id'] for t in selected} == {f'{d}/{mode}/{sign}' for d in [2,5,10,24] for sign in ['up','down']}
        for lens in ('settledManaged','settledFlight'):
            count = sum(max(t['peak'][lens]['upDeg'],t['peak'][lens]['imageDeg']) >= 90 for t in selected)
            gates.append(dict(name=mode+'/'+lens+' inversions',limit=0,value=count,passed=count==0))
        for lens in ('filteredManaged','filteredFlight'):
            count = sum(max(t[lens+'Up100ms'],t[lens+'Image100ms']) >= 90 for t in selected)
            gates.append(dict(name=mode+'/'+lens+' inversions (100 ms)',limit=0,value=count,passed=count==0))
        sample = selected[0]
        print(mode,'peak up, 02/up:',{k:round(v['upDeg'],3) for k,v in sample['peak'].items()})
    data['tests'] = gates
    print('Managed/Three frames:',data['frames'],'failed gates:',sum(not g['passed'] for g in gates),'of',len(gates))
    return data, any(not g['passed'] for g in gates)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--workspace', action='store_true', help='use the local working tree instead of the 04.3 kit')
    group = cli.add_mutually_exclusive_group()
    group.add_argument('--only-static', action='store_true', help='historical gates only; no report writes')
    group.add_argument('--only-crossings', action='store_true', help='NET8 controls and continuity only; no report writes')
    args = cli.parse_args()
    OUT.mkdir(exist_ok=True, parents=True)
    failed = False
    with tempfile.TemporaryDirectory(prefix='run-', dir=OUT) as path:
        work = Path(path)
        prefix = 'workspace-' if args.workspace else ''
        manifest = freeze(work, not args.only_crossings, args.workspace)
        if not args.only_crossings:
            static, failed = historical(work)
        if not args.only_static:
            result, red = crossings(work)
            failed |= red
        verify(work, manifest)
        if not (args.only_crossings or args.only_static):
            for gate in result['net8Gates']:
                original = next(t for t in static['tests'] if t['name']==gate['name'])
                assert original['afterPass']==gate['currentPass'] and original['beforePass']==gate['sharedOffPass']
            save(prefix+'static.json',static)
            save(prefix+'crossings.json',result)
            save(prefix+'inputs.json',manifest)
    return int(failed)


if __name__ == '__main__':
    raise SystemExit(main())
