"""Integrated CPU-only StaticSea regression gate. From project root: python -B Tests/StaticSea/check.py --strict"""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import re
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/StaticSea/Final'
UNITY = ROOT/'Unity'
ASSETS = UNITY/'Assets'
EDITOR = ASSETS/'Editor'
SCRIPTS = ASSETS/'Scripts'
CLIENT = SCRIPTS/'Client'
RESOURCES = ASSETS/'Resources'
REFS = ROOT/'Tests/UnityCompile'
HD = 'com.unity.render-pipelines.high-definition'


def read(path):
    return path.read_text(encoding='utf-8-sig')


# Tests/SunMatch imports these two legacy helpers. StaticSea never uses them as evidence.
def one(text, pattern):
    value, = re.findall(pattern, text)
    return value


def guard(text, *snippets):
    flat = ''.join(text.split())
    for snippet in snippets:
        if ''.join(snippet.split()) not in flat:
            raise ValueError(f'SunMatch legacy input changed: {snippet}')


def api(data):
    version = json.loads(read(UNITY/'Packages/manifest.json'))['dependencies'][HD]
    hd = data/'Resources/PackageManager/BuiltInPackages'/HD
    editor = dict(line.split(': ',1) for line in read(UNITY/'ProjectSettings/ProjectVersion.txt').splitlines() if ': ' in line)['m_EditorVersion']
    if json.loads(read(hd/'package.json'))['version'] != version:
        raise ValueError('HDRP version differs from project')
    return {'editor':editor,'hdrp':version}


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def inputs(sky):
    from managed import session_sources
    files = [RESOURCES/'Surface/Sky.hdr',sky,RESOURCES/'OrbitalHaze.shader',EDITOR/'SurfaceImporter.cs',EDITOR/'RenderAssets.cs',
             *[SCRIPTS/'Rendering'/f'{x}.cs' for x in ('Finish','LightRig')], *sorted((SCRIPTS/'Simulation').glob('*.cs')),
             *[CLIENT/f'{x}.cs' for x in ('Flight','OrbitalStage','StageKit','GlobePose','TacticalDisplay')],
             *session_sources(), *[ROOT/'Playtest/src'/f'{x}.js' for x in ('stage','ships','assets','orrery','earthshine','firmament','globe-pose')],
             *[RESOURCES/'Surface'/f'{k}.png' for k in ('Earth','Night','Moon','Clouds')],
             *[p for p in HERE.iterdir() if p.suffix in ('.cs','.py','.mjs')],HERE.parent/'GlobeFit/reflection.mjs',
             ROOT/'Evidence/SunMatch/reorient.py',ROOT/'Tools/Rendering/check_shaders.py',
             HERE.parent/'Rendering/ImportContract.cs', HERE.parent/'Rendering/RuntimeContract.cs']
    return {p.relative_to(ROOT).as_posix():sha(p) for p in sorted(files)}


def perform(work, candidate, pole_sweep=False):
    # Imported here so SunMatch can continue importing its old helpers without a managed.py name collision.
    import managed
    from gates import evaluate
    from radiance import atlas,haze,panorama as sky_taps
    from PIL import Image
    live = RESOURCES/'Surface/SkyFlight.hdr'
    panorama = ROOT/'Evidence/SunMatch/SkyFlight.hdr' if candidate else live
    if not panorama.is_file():
        raise FileNotFoundError(f'{panorama} missing. Use --candidate only for an explicitly isolated preview.')
    baseline = inputs(panorama)
    config = managed.capture(work,panorama,pole_sweep)
    config['poleSweep']=pole_sweep
    config.update(api=api(managed.DATA),skySource=panorama.relative_to(ROOT).as_posix(),staged=live.is_file(),
                  mode='private candidate' if candidate else 'staged file',dimensions={})
    for key in ('Earth','Clouds','Moon','Night'):
        with Image.open(RESOURCES/'Surface'/f'{key}.png') as image:
            config['dimensions'][key]=image.size
            if image.size!=(4096,2048) or (key=='Clouds' and 'A' not in image.getbands()):
                raise ValueError(f'Invalid globe texture {key}')
            image.verify()
    (work/'config.json').write_text(json.dumps(config,allow_nan=False),encoding='utf8')
    managed.run(work,'node','--disable-warning=ExperimentalWarning','--import',(HERE/'offline.mjs').as_uri(),HERE/'probe.mjs',work)
    report = json.loads(read(work/'result.json'))
    with (work/'lap.csv').open(encoding='utf8',newline='') as f:
        rows=list(csv.DictReader(f))
    if len(rows)!=37 or int(rows[0]['frame'])!=0 or int(rows[-1]['frame'])!=report['orbit']['poses']-1:
        raise ValueError('incomplete sampled lap')
    report['atlas']=atlas(report,work/'cubes/Surface/Sky.hdr',work/'cubes/Surface/SkyFlight.hdr')
    sky_taps(report,managed.DATA)
    haze(report,managed.DATA)
    failed=evaluate(report)
    report['sourceSHA256']=baseline
    report['lapSHA256']=sha(work/'lap.csv')
    if baseline!=inputs(panorama):
        raise ValueError('Inputs changed during the run. Rerun on a stable set; no result published.')
    return report,failed


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--strict',action='store_true',help='retained for compatibility; failure is now nonzero by default')
    parser.add_argument('--candidate',action='store_true',help='use the private evidence copy, writing candidate-* instead')
    parser.add_argument('--negative-control',action='store_true',help='apply the historical faults; expected exit 1, no report writes')
    parser.add_argument('--pole-sweep',action='store_true',help='add the near-vertical roll reproducer; write pole-* evidence')
    args=parser.parse_args()
    if args.pole_sweep and args.negative_control:
        parser.error('run the live pole sweep separately from the historical fault injection')
    OUT.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT,prefix='sea-') as path:
        work=Path(path)
        report,failed=perform(work,args.candidate,args.pole_sweep)
        tests,controls=report['tests'],report['controls']
        print(f"{report['settings']['mode']}: {report['orbit']['poses']} poses; "
              f"{sum(t['pass'] for t in tests)}/{len(tests)} checks passed, "
              f"{sum(not t['pass'] for t in controls)}/{len(controls)} negative controls rejected.")
        if args.negative_control:
            failed=[t for t in controls if not t['pass']]
        else:
            prefix=('candidate-' if args.candidate else '')+('pole-' if args.pole_sweep else '')
            (work/'report.json').write_text(json.dumps(report,indent=2,allow_nan=False)+'\n',encoding='utf8')
            for name in ('lap.csv','report.json'):
                (work/name).replace(OUT/(prefix+name))
            print((OUT/(prefix+'report.json')).relative_to(ROOT))
        for t in failed:
            print(f"{'UNDETECTED' if t['pass'] else 'FAIL'} {t['name']}: {t['value']:.9g} {t['unit']} (max {t['limit']})")
        return int(bool(failed))


if __name__=='__main__':
    raise SystemExit(main())
