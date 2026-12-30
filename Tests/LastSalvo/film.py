"""Film a fresh solo raid. Only the unplayed versioned retail ZIP is accepted."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import sys
from tempfile import TemporaryDirectory, mkdtemp
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BASE = ROOT/'Evidence/LastSalvo'
ZIP = ROOT/'Builds/Milestones/Flight-04-2.zip'
PLAYER_SHA = '9cb4634036d72ac214ecd7b397b5ecffb931dca864de530a00a54c0a3ac2b090'
PREFIX = 'Builds/Playtest/'
LABEL = 'Flight-04.2'


def digest(path):
    with path.open('rb') as file:
        h = sha256()
        for chunk in iter(lambda: file.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def verify_game(destination=None):
    if digest(ZIP) != PLAYER_SHA:
        raise ValueError('04.2 flight archive changed')
    with ZipFile(ZIP) as z:
        sums = dict(row.split('  ', 1)[::-1] for row in z.read('SHA256SUMS.txt').decode().splitlines())
        assert len(sums) == 97 and set(z.namelist()) == set(sums) | {'SHA256SUMS.txt'}
        for filename, hexdigest in sums.items():
            data = z.read(filename)
            if sha256(data).hexdigest() != hexdigest:
                raise ValueError('Archive mismatch: ' + filename)
            if destination is None or not filename.startswith(PREFIX):
                continue
            part = filename[len(PREFIX):]
            if part != 'SolarCutthroats.exe' and not part.startswith('Flight/'):
                raise ValueError('Unrecognized player input')
            target = destination/part
            target.resolve().relative_to(destination.resolve())
            target.parent.mkdir(parents=True, exist_ok=True)
            with target.open('xb') as f:
                f.write(data)
            assert digest(target) == hexdigest
    playable = {k[len(PREFIX):]: v for k,v in sums.items() if k.startswith(PREFIX)}
    assert len(playable) == 76
    return dict(archive=PLAYER_SHA, verified=len(sums), player=playable)


def capture(proof, design, rehearse):
    source = verify_game(proof.app)
    proof.report['source'] = source
    page = proof.work/'helm.mjs'
    shutil.copytree(ROOT/'Playtest/node_modules/playwright-core', proof.work/'node_modules/playwright-core')
    shutil.copyfile(HERE/page.name, page)
    assert digest(page) == digest(HERE/page.name)
    proof.report['recorder'] = digest(page)
    proof.env['GAME_BROWSER'] = 'C:/Program Files/Google/Chrome/Application/chrome.exe'
    proof.env['OWNED_TAKE'] = LABEL
    args = ['node', str(page), str(design), 'practice' if rehearse else 'record']
    with proof.host('session', proof.work/'disposable'):
        for url,sha in proof.report['hosts'][0]['servedSha256'].items():
            assert source['player']['Flight/' + (url.lstrip('/') or 'index.html')] == sha
        proof.probe('browser', args, 180)
    assert not (proof.work/'disposable').exists() or not list((proof.work/'disposable').glob('*.json'))


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('design', type=int, choices=[2, 5, 10, 24])
    cli.add_argument('--scratch', type=Path, required=True)
    cli.add_argument('--practice', action='store_true', help='record frame samples only')
    args = cli.parse_args()
    sys.path.insert(0, str(HERE.parent/'PortProof'))
    from run import Proof
    if not args.scratch.is_dir():
        raise SystemExit('Supply a private scratch folder')
    BASE.mkdir(parents=True, exist_ok=True)
    name = 'practice-' if args.practice else 'take-'
    out = Path(mkdtemp(prefix=f'{name}{args.design:02}-', dir=BASE))
    print(out, flush=True)
    report = dict(stage=LABEL, hosts=[], ok=False, practice=args.practice)
    try:
        with TemporaryDirectory(prefix='salvo-', dir=args.scratch.resolve()) as tmp:
            work = Path(tmp)
            try:
                capture(Proof(out, work, report), args.design, args.practice)
            finally:
                if (work/'captures').is_dir():
                    for shot in (work/'captures').iterdir():
                        if shot.suffix.lower() in {'.jpg', '.json', '.mp4'}:
                            shutil.move(str(shot), str(out/shot.name))
        report['clean'] = not work.exists()
        take = json.loads((out/'take.json').read_bytes())
        assert not take['errors'] and report['clean'] and len(report['hosts']) == 1
        assert report['hosts'][0]['portReleased']
        if not args.practice:
            assert (out/'Last-Salvo.mp4').is_file()
        report['observations'] = digest(out/'take.json')
        report['ok'] = True
        print('Solo player closed, capture complete:', out.name)
    finally:
        with (out/'receipt.json').open('x', encoding='utf-8', newline='\n') as receipt:
            json.dump(report, receipt, indent=2)
            receipt.write('\n')


if __name__ == '__main__':
    main()
