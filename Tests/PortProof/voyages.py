"""Play the extracted Flight build with normal inputs, disposable saves and fresh browser profiles."""
import argparse
from hashlib import file_digest
import json
import os
from pathlib import Path
import shutil
import tempfile
import time

from PIL import Image, ImageChops, ImageStat

from run import EXE, ORIGIN, OUT, ROOT, Proof, snapshot


HULLS = (2, 5, 10, 24)


def digest(path):
    with path.open('rb') as stream:
        return file_digest(stream, 'sha256').hexdigest()


def receipt(folder, stem):
    data = json.loads((folder / (stem+'.json')).read_bytes())
    if data.get('errors') != []:
        raise ValueError(f'Invalid {stem} receipt: {data.get("errors")}')
    return data


def images(folder, private):
    # These are newly captured, HUD-free views. Counts alone cannot rule out a black renderer.
    views = []
    for hull in HULLS:
        for stem in ('Orbit-', 'Hull-'):
            name = f'{stem}{hull}.png'
            with Image.open(folder/name) as image:
                if image.size != (1920, 1080):
                    raise ValueError('Incorrect dimensions: '+name)
                if stem == 'Hull-':
                    thumb = image.convert('L').resize((80, 45))
                    if (ImageStat.Stat(thumb).stddev[0] < 5 or
                            any(ImageStat.Stat(ImageChops.difference(thumb, old)).mean[0] < 1 for old in views)):
                        raise ValueError('Blank or repeated ship: '+name)
                    views.append(thumb)
    needed = ('Launch-2-1600 Launch-5-1366 Launch-10-1280 Launch-24-1920 Launch-2-960 Launch-10-810 '
              'Broadside Battery Below Deck DamageControl Chart Mine Market Suit Delivered '
              'Prize-Boarding Prize-Terms Prize-Prize Prize-Fleet').split()
    if private:
        needed += ['Crew-'+name for name in ('Gunner','Tear','Deploy','Nanites','Manifest')]
    for name in needed:
        with Image.open(folder/(name+'.png')) as image:
            image.verify()


def audit(folder, private):
    flight = receipt(folder, 'Flight-High')
    stats = flight['stats']
    if [r['type'] for r in stats] != [f'Raid {d}' for d in HULLS]:
        raise ValueError('Incomplete raid measurements')
    for row in stats:
        if (row['resolution'] != [1920, 1080] or row['vessels'] != 2 or 'Helm' not in row['room'] or
                min(row[n] for n in ('p50','p95','fps','draws','triangles')) <= 0):
            raise ValueError('Unexpected raid rendering: '+row['type'])
    trials = receipt(folder, 'Prize')['trials']
    if [t['design'] for t in trials] != list(HULLS):
        raise ValueError('Incomplete prize drill')
    for t in trials:
        choice, hold = ('execute', '205') if t['design'] in (2, 10) else ('accept', '160')
        if (t['choice'] != choice or not t['hold'].endswith(hold+' hold') or not t['shots'] or
                not t['patrol'].startswith('Order ') or not t['command'].startswith('Recall ')):
            raise ValueError('Incomplete acceptance, payout or escort commands')
    checks = receipt(folder, 'Private')['results'] if private else []
    if private and (len(checks) != 7 or ', 0 outside the radius' not in checks[2]):
        raise ValueError('Incomplete private battle or voice outside range')
    images(folder, private)
    files = {p.name: digest(p) for p in sorted(folder.iterdir()) if p.suffix in ('.png', '.json')}
    return {'stats': stats, 'warnings': flight['messages'], 'prizes': trials, 'private': checks, 'files': files}


def play(proof, stage, private):
    snapshot(stage, proof.app)
    proof.report['exeSha256'] = digest(proof.app / EXE)
    chrome = Path('C:/Program Files/Google/Chrome/Application/chrome.exe')
    if chrome.is_file() and not os.environ.get('GAME_BROWSER'):
        proof.env['GAME_BROWSER'] = str(chrome)
    proof.report['browser'] = Path(proof.env['GAME_BROWSER']).name
    client = proof.work / 'Playtest'
    qa = client / 'qa'
    qa.mkdir(parents=True)
    module = 'node_modules/playwright-core'
    shutil.copytree(ROOT/'Playtest'/module, client/module)
    jobs = [('menu', []), ('voyage', ['wide']), ('prize', ['all'])]
    if private:
        jobs.append(('private', []))
    for name, options in jobs:
        script = name+'.mjs'
        shutil.copyfile(ROOT/'Playtest/qa'/script, qa/script)
        with proof.host('server-'+name, proof.work/('saves-'+name)):
            result = proof.probe(name, ['node', qa/script, *options, ORIGIN+'/'], 300)
            print(result, flush=True)
    if (proof.app/'Saves').exists() or (proof.work/'Saves').exists():
        raise RuntimeError('Unexpected default save path')


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--stage', required=True, type=Path, help='fresh extraction, no player data')
    cli.add_argument('--private', action='store_true', help='also open a short private crew listener on a random port; trusted networks only')
    args = cli.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix='voyages-', dir=OUT))
    report = {'stage': str(args.stage), 'url': ORIGIN, 'hosts': [], 'phase': 'snapshot', 'ok': False}
    started = time.monotonic()
    print(out, flush=True)
    try:
        with tempfile.TemporaryDirectory(dir=out, prefix='job-') as temp:
            work = Path(temp)
            try:
                play(Proof(out, work, report), args.stage, args.private)
            finally:
                frames = work/'Evidence/QA'
                if frames.is_dir():
                    frames.rename(out/'Frames')
        report['phase'] = 'audit'
        report.update(audit(out/'Frames', args.private))
        report.update(ok=True, phase='complete')
        print(f"PASS {len(report['hosts'])} owned hosts stopped; {len(report['files'])} evidence files verified")
    except (Exception, KeyboardInterrupt) as exc:
        report['error'] = str(exc) or type(exc).__name__
        raise
    finally:
        report.update(cleaned=not any(out.glob('job-*')), seconds=round(time.monotonic()-started, 2))
        (out/'summary.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')


if __name__ == '__main__':
    main()
