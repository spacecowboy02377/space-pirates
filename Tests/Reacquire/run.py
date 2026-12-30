"""Exercise the isolated display candidate. No projects, files or packages staged in either client."""
from pathlib import Path
import csv
import json
import os
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
GAME = HERE.parents[1]
LONG = HERE.parent / 'LongWire'
OUT = GAME / 'Evidence' / 'Reacquire'


def lens():
    # Execute the source alpha expressions and deck boom, not guessed camera damping or a fixed eye.
    source = (GAME / 'Unity/Assets/Scripts/Client/OrbitalStage.cs').read_text(encoding='utf-8')
    body = source.split('static void Pose(', 1)[1].split('float alpha=', 1)[1].split(';', 1)[0]
    body = body.replace('(t.position-goal).sqrMagnitude', 'distance2')
    camera = source.split('void FrameCamera(', 1)[1]
    eye = camera.split('float k=', 1)[1].split(';', 1)[0]
    boom = camera.split('}else if(walk){', 1)[1].split('}else if(', 1)[0]
    return f'''using System.Numerics;
using Solar;
using static System.MathF;
partial class UnityDeck {{
    static float BodyAlpha(float distance2,float dt) => {body};
    static float EyeAlpha(bool changed,float dt) => {eye};
    void Aim(Hand p,out Vector3 at,out Vector3 position) {{
        UnityDeck ship=this, market=null, cabin=null; Vector3 up;
        {boom}
    }}
}}
'''


def publish(stage):
    checks = json.loads((stage/'checks.json').read_text(encoding='utf-8'))
    with (stage/'runs.csv').open(encoding='utf-8', newline='') as f:
        rows = list(csv.DictReader(f))
    keys = [(r['client'], int(r['hz']), int(r['rtt']), int(r['seed']), int(r['ms'])) for r in rows]
    assert len(keys) == len(set(keys)) == checks['pairs'] * 3 * 2 * 4
    data = dict(zip(keys, rows))
    summary = []
    for (client, hz, ms) in sorted({(k[0], k[1], k[4]) for k in keys}):
        subset = [k for k in keys if (k[0], k[1], k[4]) == (client, hz, ms)]
        assert len(subset) == checks['pairs']
        totals = dict(client=client, hz=hz, ms=ms,
                      clipped=sum(int(data[k]['out']) > 0 for k in subset))
        for field in ('release', 'peak', 'peakEye', 'half', 'settle', 'eyeSettle', 'hostPeak', 'behind', 'added', 'worstEdge'):
            totals[field] = max(float(data[k][field]) for k in subset)
        for field in ('half', 'peak', 'peakEye', 'settle'):
            totals['maxDelta_' + field] = round(max(float(data[k][field]) - float(data[(*k[:4], 0)][field]) for k in subset), 3)
        summary.append(totals)
    with (stage/'summary.csv').open('w', encoding='utf-8', newline='') as f:
        out = csv.DictWriter(f, fieldnames=summary[0].keys(), lineterminator='\n')
        out.writeheader()
        out.writerows(summary)
    for name in ('checks.json', 'release.csv', 'runs.csv', 'summary.csv'):
        shutil.copyfile(stage/name, OUT/name)


def run():
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT, prefix='.work-') as work:
        stage = Path(work)
        env = dict(os.environ, TEMP=work, TMP=work, TMPDIR=work, DOTNET_CLI_HOME=work,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                   DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                   MSBUILDDISABLENODEREUSE='1', NUGET_PACKAGES=str(stage / 'packages'),
                   NUGET_HTTP_CACHE_PATH=str(stage / 'http'), NUGET_SCRATCH=str(stage / 'scratch'),
                   NUGET_PLUGINS_CACHE_PATH=str(stage / 'plugins'))
        # Observe LongWire's actual arrivals, including the ordered drain. No changes to the trial or link.
        source = (LONG / 'Motion.cs').read_text(encoding='utf-8')
        hook = 'var link = new Link(p, true);'
        if source.count(hook) != 1:
            raise ValueError('LongWire sail fixture changed')
        battle = (LONG / 'Battle.cs').read_text(encoding='utf-8')
        sample = '}, f => {'
        if battle.count(sample) != 1:
            raise ValueError('LongWire duel fixture changed')
        (stage / 'Battle.cs').write_text(battle.replace(sample, sample + ' Gunnery.CheckFrame(link);'), encoding='utf-8')
        (stage / 'Lens.cs').write_text(lens(), encoding='utf-8')
        (stage / 'Motion.cs').write_text(source.replace(hook, hook + ' Tape.Observe(link);'), encoding='utf-8')
        # Resolve SDK and package sources from LongWire's existing offline pin and empty feed list.
        subprocess.run(['dotnet', 'build', str(HERE / 'Reacquire.csproj'), '-c', 'Release', '-v:q',
                        '--disable-build-servers', '--artifacts-path', work, '-p:UseSharedCompilation=false', '-m:1'],
                       cwd=LONG, check=True, env=env)
        dll = stage / 'bin' / 'Reacquire' / 'release' / 'Reacquire.dll'
        subprocess.run(['dotnet', str(dll), work, *sys.argv[1:]], cwd=HERE, env=env, check=True)
        subprocess.run(['node', '--disable-warning=ExperimentalWarning', 'verify.mjs', work, *sys.argv[1:]],
                       cwd=HERE, env=env, check=True)
        if not sys.argv[1:]:
            publish(stage)


if __name__ == '__main__':
    try:
        run()
    except subprocess.CalledProcessError as e:
        sys.exit(e.returncode)
