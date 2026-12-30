"""Run the offline Solar settings probe using the project's own private HDRP reference build."""
import csv
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/OpticsPolicy'
sys.path.insert(0, str(ROOT / 'Tools/Rendering'))
import verify

DATA = verify.EDITOR / 'Data'
SRC = verify.ASSETS / 'Scripts'
EDITOR = verify.ASSETS / 'Editor'
CACHE = Path(os.environ['LOCALAPPDATA']) / 'Unity/cache/packages/packages.unity.com'
MODULES = {'editor': DATA / 'Managed/UnityEngine',
           'player': DATA / 'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Managed'}


def env(work):
    os.environ.update(TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_HOME=str(work),
                      DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_PROCESSOR_COUNT='2', DOTNET_EnableDiagnostics='0',
                      DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1')


def player_sources():
    return [HERE / name for name in ('Managed.cs', 'Boundary.cs', 'Buttons.cs', 'Policy.cs', 'Scenarios.cs')] + [
        SRC / 'Rendering/LightRig.cs', SRC / 'Client/Flight.cs', SRC / 'Client/CanvasHud.cs', SRC / 'Client/TacticalDisplay.cs',
        *sorted((SRC / 'Simulation').glob('*.cs')),
        *(p for p in sorted((SRC / 'Session').glob('*.cs')) if p.name not in ('Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs'))]


def startup_sources():
    return [HERE / 'Managed.cs', HERE / 'Startup.cs', EDITOR / 'RenderAssets.cs', EDITOR / 'SurfaceImporter.cs',
            SRC / 'Rendering/Finish.cs']


def build(work):
    env(work)
    verify.check_package(verify.EDITOR)
    for target in MODULES:
        verify.compile_check(verify.EDITOR, CACHE, work / target, editor_mode=target == 'editor', full_project=True)


def probe(work, target, sources, name, *args):
    private = work / target
    env(private)
    # Same defines, references and language version as the real build. Link by path, never paste methods.
    rsp = (private / 'Assembly-CSharp.rsp').read_text(encoding='utf-8-sig').splitlines()
    flags = [x for x in rsp if x.startswith('/') and not x.startswith(('/out:', '/target:'))]
    flags += ['/target:exe', f'/out:{name}.exe', *(f'"{p}"' for p in sources)]
    (private / 'probe.rsp').write_text('\n'.join(flags), encoding='utf-8-sig')
    subprocess.run([DATA / 'NetCoreRuntime/dotnet.exe', DATA / 'DotNetSdkRoslyn/csc.dll', '/noconfig', '@probe.rsp'],
                   cwd=private, check=True, timeout=60)
    cmd = [DATA / 'MonoBleedingEdge/bin/mono-sgen.exe', '--optimize=-inline', name + '.exe', *args]
    result = subprocess.run(cmd, cwd=private, env=dict(os.environ, MONO_PATH=str(MODULES[target])),
                            text=True, capture_output=True, timeout=60, errors='replace')
    if result.returncode or result.stderr or 'cant resolve internal call' in result.stdout:
        raise RuntimeError(f'{name} exit {result.returncode}: {result.stdout[:350]}...{result.stdout[-650:]}\n{result.stderr[:2600]}')
    return result.stdout


def fingerprint():
    inputs = set(startup_sources()+player_sources()+[Path(__file__).resolve(), Path(verify.__file__),
                 verify.TESTS/'ImportContract.cs', EDITOR/'RenderChecks.cs', SRC/'Client/OrbitalStage.cs',
                 verify.HERE/'README.md', ROOT/'Docs/Architecture.md', ROOT/'Docs/Field-guide.md'])
    return {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(inputs)}


def parse(csv_text):
    def convert(x):
        if x in ('True', 'False'):
            return x=='True'
        if x and x.lstrip('-').isdigit():
            return int(x)
        return x or None
    return [{k: convert(v) for k, v in row.items()} for row in csv.DictReader(csv_text.splitlines())]


def require(test, message):
    if not test:
        raise ValueError(message)


def summarize(trace, controls, raw):
    rows = parse(trace)
    counts = Counter(r['phase'] for r in rows)
    starts = [r for r in rows if r['phase']=='start']
    require(counts['awake']==counts['restart']==counts['esc-resume']==6 and len(starts)==counts['title']==30,'incomplete voyages')
    require({r['tier'] for r in starts if r['online']}=={0,1,2}, 'missing host tiers')
    require({r['design'] for r in starts}=={2,5,10,24}, 'missing hulls')
    require(all(r['tier']==r['lastDraw'] for r in rows if r['phase'] in ('start','resume','esc-resume')), 'stage quality')
    require(all(r['preference'] in (r['tier'],r['seed']) for r in rows), 'preference mismatch')
    by_tier = {}
    for tier, label in enumerate(('Lean', 'High', 'Cinema')):
        runs = [r for r in rows if r['tier']==tier]
        require(set(counts)=={r['phase'] for r in runs}, f'{label} misses phases')
        names = list(runs[0]); names = names[names.index('taa'):]
        observed = {tuple(r[k] for k in names) for r in runs}
        require(len(observed)==1, f'{label}: settings drift across transitions')
        by_tier[label] = dict(checkpoints=len(runs), settings=dict(zip(names, observed.pop())))
    gates = parse(controls)
    require(len(gates)==8 and all((r['contactMask']!=0)==r['contactFrame']==r['contactVolume'] for r in gates),
            'incomplete or inconsistent negative controls')
    require(dict(gates[-1], case='prepared')==gates[0], 'Cinema gates not restored')
    return dict(result='PASS', hdrp=verify.VERSION, scope='Standalone managed policy only. No Unity process, native import, GPU, player storage or transport.',
                startup={r['field']: dict(stock=r['stock'], prepared=r['prepared'])
                         for r in parse('field,stock,prepared\n'+raw)},
                checkpoints=len(rows), phases=counts, voyages=len(starts), hosted=sum(r['online'] for r in starts),
                tiers=by_tier, controls=gates)


def check(work):
    capture = probe(work, 'editor', startup_sources(), 'Startup')
    assignments, raw = capture.split('\n', 1)
    level = parse('stage,colorSpace,antiAliasing,shadows,shadowmaskMode,inheritsPreparedAsset\n'+assignments)[0]
    require(level.pop('stage')=='assignment' and level['inheritsPreparedAsset'], 'quality assignment missing')
    (work/'startup.csv').write_text(raw, encoding='utf-8')
    trace = probe(work, 'player', player_sources(), 'Transitions', '../startup.csv')
    controls = (work/'player/controls.csv').read_text(encoding='utf-8-sig')
    report = summarize(trace, controls, raw)
    report['syntheticLevelAfterProductionCallback'] = level
    return report, trace


def main():
    OUT.mkdir(exist_ok=True)
    before = fingerprint()
    with tempfile.TemporaryDirectory(dir=OUT) as sandbox:
        work=Path(sandbox)
        build(work)
        report, trace = check(work)
        require(before==fingerprint(), 'inputs changed during replay; repeat on stable sources')
        report['inputsSHA256'] = before
        for filename, data in [('trace.csv', trace), ('report.json', json.dumps(report, indent=2)+'\n')]:
            (work/filename).write_text(data, encoding='utf-8', newline='\n')
            (work/filename).replace(OUT/filename)
    print(f"PASS {report['checkpoints']} managed checkpoints in {report['voyages']} voyages; {len(report['controls'])} controls.")


if __name__=='__main__':
    main()
