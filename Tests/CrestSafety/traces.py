"""Run the live Simulation sources in an isolated, disposable directory. No project build."""
import json
import math
import os
from pathlib import Path
import subprocess
import sys
import tempfile

from models import ROOT, ART, EVIDENCE, HERE, require

sys.path.insert(0, str(ROOT / 'Tests/Heraldry'))
from managed import installed
sys.path.insert(0, str(ROOT / 'Tests'))
from SailTarget import check as target


def traces(artifacts=None):
    artifacts = artifacts or EVIDENCE
    artifacts.mkdir(exist_ok=True, parents=True)
    _, sdk = installed('sdks', '')
    version, runtime = installed('runtimes', r'Microsoft\.NETCore\.App ')
    refs = ('Private.CoreLib', 'Runtime', 'Collections', 'Console', 'Linq', 'Text.Json', 'Memory')
    with tempfile.TemporaryDirectory(dir=artifacts) as work:
        env = dict(os.environ, TEMP=work, TMP=work, TMPDIR=work, DOTNET_CLI_TELEMETRY_OPTOUT='1')
        (Path(work) / 'Trace.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
            'tfm': 'net' + version.rsplit('.', 1)[0],
            'framework': {'name': 'Microsoft.NETCore.App', 'version': version}}}))
        subprocess.run(['dotnet', sdk / 'Roslyn/bincore/csc.dll', '-nologo', '-noconfig', '-nostdlib',
                        '-langversion:9', '-out:Trace.dll', *['-r:' + str(runtime / f'System.{r}.dll') for r in refs],
                        *sorted((ROOT / 'Unity/Assets/Scripts/Simulation').glob('*.cs')), HERE / 'Trace.cs'],
                       check=True, cwd=work, env=env)
        trace = subprocess.check_output(['dotnet', 'Trace.dll', ART / 'Anchors/fleet.json'], cwd=work, env=env)
    return [json.loads(line) for line in trace.splitlines()]


def cut_probes(artifacts):
    """Run the two SailTarget clients, never its evidence writer or proposal loader."""
    def identity(row):
        return row['design'], row['name'], row['trial']

    with tempfile.TemporaryDirectory(dir=artifacts) as work:
        env = dict(os.environ, TEMP=work, TMP=work, TMPDIR=work, DOTNET_CLI_TELEMETRY_OPTOUT='1')
        rows = target.shots(Path(work), env)
        source = {identity(row): row for row in rows}
        require(len(rows) == len(source) == 57, 'incomplete SailTarget command matrix')
        cuts = target.check(rows)
        require({(*identity(c), c['level']) for c in cuts} ==
                {(*key, level) for key in source for level in ('near', 'far')}, 'missing tier')
        probes = [{**source[identity(c)], 'pair': c['pair'], 'level': c['level']} for c in cuts]
        path = Path(work) / 'probes.json'
        path.write_text(json.dumps(probes, allow_nan=False), encoding='utf8')
        flight = json.loads(target.run(['node', target.HERE / 'flight.mjs', path], env))
    anchors = {(*identity(c), c['level']): js['anchor'] for c, js in zip(cuts, flight, strict=True)}
    for cut, js in zip(cuts, flight, strict=True):
        record = source[identity(cut)]
        other = 'far' if cut['level'] == 'near' else 'near'
        switched = math.dist(js['switched'], anchors[(*identity(cut), other)])
        agreement = math.dist(cut['anchor'], js['anchor'])
        flight_ok = js['worst'] < 0 and max(js['error'], js['drift'], js['scanner'], switched) < 2e-5
        removed = record[cut['level']]['cuts'].get(cut['name'], [])
        cut.update(area={5:'ForeSail', 6:'AftSail'}[record['hit']['zone']], removed=removed,
                   flight=js, agreement_m=agreement, flight_ok=flight_ok,
                   ok=cut['unity_ok'] and flight_ok and agreement < 2e-5)
    return cuts
