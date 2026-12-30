"""Replay the linked Solar rules offline, with a disposable copy of every build input."""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence' / HERE.name
RULES = ROOT / 'Unity/Assets/Scripts'


def inputs():
    files = [HERE / 'BroadsideCrew.csproj', HERE / 'run.py', *HERE.glob('*.cs'), ROOT / 'Art/Anchors/fleet.json']
    files.extend((RULES / 'Simulation').glob('*.cs'))
    files.extend(p for p in (RULES / 'Session').glob('*.cs')
                 if p.name not in {'Direct.cs', 'SoloSlot.cs', 'VoyageFile.cs'})
    return {p.relative_to(ROOT).as_posix(): p.read_bytes() for p in sorted(files)}


def run(work, files, once):
    for name, data in files.items():
        local = work / name
        local.parent.mkdir(parents=True, exist_ok=True)
        local.write_bytes(data)
    (work / 'global.json').write_text(json.dumps({'sdk': {
        'version': '8.0.100', 'rollForward': 'latestFeature', 'allowPrerelease': False}}))
    (work / 'NuGet.Config').write_text('<configuration><packageSources><clear/></packageSources>'
                                      '<auditSources><clear/></auditSources></configuration>')
    env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_CLI_USE_MSBUILD_SERVER='0',
               DOTNET_PROCESSOR_COUNT='2', MSBUILDDISABLENODEREUSE='1')
    for key in ('DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'NUGET_SCRATCH',
                'HOME', 'USERPROFILE', 'APPDATA', 'LOCALAPPDATA', 'TEMP', 'TMP', 'TMPDIR'):
        (work / key).mkdir()
        env[key] = str(work / key)

    def dotnet(*args):
        result = subprocess.run(['dotnet', *args], cwd=work, env=env, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, timeout=120)
        text = result.stdout.decode('utf-8-sig', errors='replace').strip()
        if result.returncode:
            raise SystemExit(text or f'dotnet failed: {result.returncode}')
        return text

    sdk = dotnet('--version')
    folder = work / 'Tests' / HERE.name
    print('SDK', sdk, dotnet('build', folder, '--disable-build-servers', '-m:1', '-c', 'Release', '-v:q'), flush=True)
    exe = folder / 'bin/Release/net8.0/BroadsideCrew.dll'
    first = dotnet(exe)
    if not once and first != dotnet(exe):
        raise SystemExit('Non-reproducible results; did not replace evidence')
    if inputs() != files:
        raise SystemExit('Inputs changed during run; rerun on current files')
    result = json.loads(first)
    anchors = json.loads(files['Art/Anchors/fleet.json'])
    errors = []
    for row in result['busy']:
        rig = anchors[f"{row['design']:02}"]
        for shot in row['opening']:
            index = shot['index']
            reference = (rig['guns'][index]['center'] if index < 8 else
                         rig['deck']['lookouts'][index-8]['seat'])
            errors.append(math.dist(reference, shot['muzzleM']))
    if len(errors) != 96 or max(errors) > .001:
        raise SystemExit('Not all busy salvo launch positions match Art/Anchors/fleet.json within 1 mm')
    return dict(sdk=sdk, sha256={name: hashlib.sha256(b).hexdigest() for name, b in files.items()},
                maxAnchorErrorM=max(errors), **result)


def summary(report):
    sizes = (3, 4, 6, 12)
    designs = (2, 5, 10, 24)
    lines = ['# Broadside Crew · measured hull loss', '',
             'Helm staffed, lance withheld. Cannon hits only; fixed stations. Both beams total two targets.', '',
             '| Opening | 3 | 4 | 6 | 12 | Received |', '|---|---:|---:|---:|---:|---:|']
    for label in ['starboard', 'starboard+L', 'both', 'both+L', 'underway']:
        moving = label == 'underway'
        rows = report['underway'] if moving else [r for r in report['openings'] if r['assignment'] == label]
        if len(rows) != len(designs)*len(sizes):
            raise SystemExit('Incomplete matrix: ' + label)
        values = []
        for n in sizes:
            cells = {r['design']: r['hullLoss' if moving else 'dealt'] for r in rows if r['crew'] == n}
            if sorted(cells) != list(designs):
                raise SystemExit(f'Missing design for {label}/{n}')
            values.append('/'.join(map(str, sorted(set(cells.values())))))
        taken = 'no counterfire' if moving else '/'.join(map(str, sorted({r['taken'] for r in rows})))
        lines.append('| ' + ' | '.join([label, *values, taken]) + ' |')
    captain = report['captain']
    hired, manual = report['order']
    sample = next(r for r in report['busy'] if r['protect'])
    ranges = [r['range'] for r in report['underway']]
    lines += ['', f"All four hulls. Static beams {sample['portM']:.1f} m; underway {min(ranges):.1f}–{max(ranges):.1f} m.",
              '+L reserves one lookout to intercept; remaining hands serve guns.', '',
              f"**{sample['humans']}-player crossfire:** eight gunners, two officers, captain and one hand. "
              f"All twelve posts fired; nobody steering. One shared screen stopped {sample['stopped']} rounds. "
              f"After enemy screens fell, {sample['hits']} hits dealt {sample['dealt']} across two hulls.", '',
              f"Cannon/lookout reload: {sample['opening'][0]['readyIn']}/{sample['opening'][8]['readyIn']} ticks at 30 Hz. "
              f"Helm Space: {captain['lance']} damage. After taking a gun: +{captain['cannon']}. "
              f"F alone over 3 s: {hired['hullLossBeforeManual']} with two hired hands; {manual['hullLossBeforeManual']} all-human.", '',
              *['- ' + note for note in report['wording']], '',
              'See `report.json` for shot records, controls, timings, arcs and input hashes.']
    return '\n'.join(lines) + '\n'


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument('--once', action='store_true', help='Debug once; do not publish results')
    args.add_argument('--strict-ui', action='store_true', help='Exit 2 for recorded misleading controls')
    opt = args.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT, prefix='private-') as folder:
        report = run(Path(folder), inputs(), opt.once)
        text = summary(report)
        if not opt.once:
            contents = {'report.json': json.dumps({'identicalRuns': 2, **report}, indent=2) + '\n',
                        'summary.md': text}
            for name, content in contents.items():
                tmp = Path(folder) / name
                tmp.write_text(content, encoding='utf-8')
                tmp.replace(OUT / name)
    print(text.replace('·', '-').replace('–', '-'))
    print('checks per run:', report['checks'], 'runs:', 1 if opt.once else 2)
    if opt.strict_ui and report['wording']:
        raise SystemExit(2)


if __name__ == '__main__':
    main()
