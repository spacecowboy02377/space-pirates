"""Offline sail impact regression. No engine, shared projects, packages or site builds."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/SailTarget'
for folder in ('Tests/Heraldry', 'Tests/CrestSafety', 'Art/Shipyard'):
    sys.path.insert(0, str(ROOT / folder))
from managed import installed
from clearance import point_dist2
from exchange import parse_fleet
import numpy as np


def run(args, env):
    p = subprocess.run(args, cwd=ROOT, env=env, capture_output=True, text=True)
    if p.returncode:
        raise SystemExit(p.stdout[-600:] + p.stderr[-1200:])
    return p.stdout


def shots(work, env):
    _, sdk = installed('sdks', '')
    version, runtime = installed('runtimes', r'Microsoft\.NETCore\.App ')
    scripts = ROOT / 'Unity/Assets/Scripts'
    canvas = ROOT / 'Tests/CanvasWind'
    managed = Path(os.environ.get('UNITY_MANAGED', 'C:/Program Files/Unity 2022.3.57f1/Editor/Data/Managed'))
    core = work / 'UnityEngine.CoreModule.dll'
    shutil.copyfile(managed / 'UnityEngine' / core.name, core)
    dll = work / 'Target.dll'
    dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': 'net' + version.rsplit('.', 1)[0], 'framework': {'name': 'Microsoft.NETCore.App', 'version': version}}}))
    refs = ('Private.CoreLib', 'Runtime', 'Collections', 'Console', 'Linq', 'Text.Json', 'Memory', 'netstandard')
    run(['dotnet', sdk / 'Roslyn/bincore/csc.dll', '-nologo', '-noconfig', '-nostdlib', '-main:Target',
         '-optimize+', '-out:' + str(dll), '-r:core=' + str(core),
         *['-r:' + str(runtime / ((f'System.{r}' if r != 'netstandard' else r) + '.dll')) for r in refs],
         *sorted((scripts / 'Simulation').glob('*.cs')), scripts / 'Client/CanvasWind.cs',
         scripts / 'Client/SailDamage.cs', canvas / 'Playback/Boundary.cs', canvas / 'Check.cs',
         canvas / 'Survey.cs', HERE / 'Target.cs'], env)
    return [json.loads(line) for line in run(['dotnet', dll], env).splitlines()]


def cloth(design, level):
    bank = 'Fleet' if level == 'near' else 'FleetLOD'
    _, meshes = parse_fleet((ROOT / f'Unity/Assets/Resources/{bank}/{design:02}.bytes').read_bytes())
    return {name: (zone, p[f].astype(float)) for zone, name, _, p, _, _, _, f in meshes if name.startswith('Curtain_')}


def check(rows):
    output = []
    for design in (2, 5, 10, 24):
        for level in ('near', 'far'):
            meshes = cloth(design, level)
            for row in rows:
                if row['design'] != design:
                    continue
                name, hit, shown = row['name'], row['hit'], row[level]
                zone, tri = meshes[name]
                aim = np.array([hit['at'][k] for k in 'xyz'])
                d = point_dist2(tri, aim)
                i = int(d.argmin())
                centre = tri[i].mean(0)
                pair = np.flatnonzero(np.linalg.norm(tri.mean(1) - centre, axis=1) < 1e-6)
                assert len(pair) == 2, (name, i, pair)
                count = len(set(pair).intersection(shown['cuts'].get(name, [])))
                offset = np.linalg.norm(aim - shown['anchor'])
                error = abs(offset - np.sqrt(d[i]))
                on_sheet = np.sqrt(point_dist2(tri, shown['anchor']).min())
                output.append(dict(design=design, level=level, name=name, trial=row['trial'], hit=aim.tolist(),
                                   loss=hit['loss'], anchor=shown['anchor'], panel_m=float(np.sqrt(d[i])),
                                   offset_m=float(offset), unity_sides=count, pair=pair.tolist(),
                                   unity_ok=bool(error < 2e-5 and on_sheet < 2e-5 and count == 2 and list(shown['cuts']) == [name])))
    return output


def main():
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT) as path:
        work = Path(path)
        env = dict(os.environ, TMP=path, TEMP=path, TMPDIR=path, DOTNET_CLI_TELEMETRY_OPTOUT='1')
        rows = shots(work, env)
        result = check(rows)
        by_id = {(r['design'], r['name'], r['trial']): r for r in rows}
        probes = [{**by_id[(r['design'], r['name'], r['trial'])], 'pair': r['pair'], 'level': r['level']} for r in result]
        file = work / 'shots.json'
        file.write_text(json.dumps(probes))
        overlay = ['--experimental-loader', (HERE / 'overlay.mjs').as_uri()] if '--proposal' in sys.argv else []
        web = json.loads(run(['node', '--no-warnings', *overlay, HERE / 'flight.mjs', file], env))
    assert len(rows) == len(by_id) == 57 and len(result) == 2*len(rows), 'incomplete firing coverage'
    new_anchors = {(r['design'],r['name'],r['trial'],r['level']): js['anchor'] for r,js in zip(result,web,strict=True)}
    for r, js in zip(result, web, strict=True):
        r['flight'] = js
        opposite = 'near' if r['level'] == 'far' else 'far'
        expected = new_anchors[r['design'], r['name'], r['trial'], opposite]
        r['flight_ok'] = (js['error'] < 2e-5 and js['worst'] < 0 and js['drift'] < 2e-5 and
                          js['scanner'] < 2e-5 and np.linalg.norm(np.array(js['switched']) - expected) < 2e-5)
        r['flight_ok'] = bool(r['flight_ok'])
        r['agreement_m'] = float(np.linalg.norm(np.array(js['anchor']) - r['anchor']))
        r['ok'] = r['unity_ok'] and r['flight_ok'] and r['agreement_m'] < 2e-5
    failed = [r for r in result if not r['ok']]
    print(len(rows), 'shots;', len(result), 'placements;', len(failed), 'failed;',
          sum(not r['unity_ok'] for r in result), 'Unity failures;',
          sum(r['unity_sides'] != 2 for r in result), 'missing paired cuts;',
          sum(not r['flight_ok'] for r in result), 'Flight failures;',
          sum(r['flight']['worst'] >= 0 for r in result), 'missed discards')
    for r in failed[:2]:
        print(r['level'], r['name'], r['trial'], 'offset', round(r['offset_m'], 6), 'nearest', round(r['panel_m'], 6),
              'sides', r['unity_sides'], 'flight error', round(r['flight']['error'], 6))
    dest = 'results.json' if overlay else 'integrated.json'
    (OUT / dest).write_text('[\n' + ',\n'.join(json.dumps(r) for r in result) + '\n]\n')
    (OUT / 'shots.json').write_text('[\n' + ',\n'.join(json.dumps({k:v for k,v in r.items() if k not in ('near','far')}) for r in rows) + '\n]\n')
    return bool(failed)


if __name__ == '__main__':
    sys.exit(main())