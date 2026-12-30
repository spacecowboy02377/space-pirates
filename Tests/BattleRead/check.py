"""Compare every drawn duel placard with the DOM on an isolated real Flight run."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import shutil
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE.parent / 'PortProof'))
from run import ORIGIN, Proof, snapshot


def audit(rows, designs):
    counts = Counter()
    failed = Counter()
    first = {}
    for r in rows:
        shot = r['duel']
        def check(test, name):
            counts[name] += 1
            if not test:
                failed[name] += 1
                first.setdefault(name, r)
        check(r['bar'] == r['self'], 'self HP')
        if shot:
            assert r['foe'] and f" / {r['enemy']} HP / " in shot, ('packet conflict', r)
            check(r['display'] == f"{shot} · {r['clock']}", 'duel line')
            check(r['display'].endswith(' · '+r['clock']), 'duel cooldown')
        else:
            check(' HP / ' not in r['display'], 'clear duel')
        if r['action']=='Review terms' or r['button']=='Space·Review terms':
            check(r['button']=='Space·'+r['action'], 'terms action')
        if r['marker']:
            name, sep, hp = r['marker'].rpartition(' ')
            assert sep and hp=='HP' and shot and name.endswith(' '+str(r['enemy'])), ('incorrect marker',r)
            check(r['display'].startswith(name.rsplit(' ',1)[0]+' / '+str(r['enemy'])+' HP / '), 'marker vs HUD')
    views = {}
    assert set(r['design'] for r in rows)==set(designs), 'missing ship'
    for design in designs:
        clip = [r for r in rows if r['design']==design]
        duel = [r for r in clip if r['duel']]
        views[design] = dict(draws=len(clip), duelDraws=len(duel),
                             frames=len({r['tick'] for r in duel}),
                             hp=sorted({r['enemy'] for r in duel if r['marker']}, reverse=True))
        assert len(views[design]['hp'])>=3 and len(duel)>=20, ('no visible fire', views)
        assert any(r['action']=='Review terms' for r in clip), ('no surrender', design)
    return dict(checks=counts,errors=failed,first=first,ships=views)


def play(proof, stage, full):
    snapshot(stage, proof.app)
    target = proof.work/'Playtest'
    qa = target/'qa'
    qa.mkdir(parents=True)
    shutil.copytree(ROOT/'Playtest/node_modules/playwright-core', target/'node_modules/playwright-core')
    for p in (ROOT/'Playtest/qa/prize.mjs', HERE/'observe.mjs'):
        shutil.copyfile(p, qa/p.name)
    chrome = Path('C:/Program Files/Google/Chrome/Application/chrome.exe')
    if chrome.is_file():
        proof.env['GAME_BROWSER'] = str(chrome)
    with proof.host('duel', proof.work/'disposable'):
        proof.probe('browser', ['node','--import','./Playtest/qa/observe.mjs',qa/'prize.mjs',
                                *(['all'] if full else []), ORIGIN+'/'], 160)
    data = (proof.work/'frames.json').read_bytes()
    (proof.out/'frames.json').write_bytes(data)
    proof.report['traceSHA256'] = hashlib.sha256(data).hexdigest()
    return audit(json.loads(data), [2,5,10,24] if full else [24,2])


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--stage', type=Path, required=True, help='fresh build or clean extraction')
    cli.add_argument('--all', action='store_true', help='all four ships instead of two')
    args = cli.parse_args()
    folder = ROOT/'Evidence/BattleRead'
    folder.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix='run-',dir=folder))
    print(out, flush=True)
    report = dict(stage=str(args.stage), hosts=[], ok=False)
    try:
        with tempfile.TemporaryDirectory(prefix='owned-', dir=out) as temp:
            work = Path(temp)
            try:
                result = play(Proof(out, work, report), args.stage, args.all)
            finally:
                captures = work/'Evidence/QA'
                if captures.is_dir():
                    captures.rename(out/'shots')
        report.update(result, ok=not result['errors'])
        print(result['ships'], result['checks'], result['errors'])
        return 0 if report['ok'] else 1
    finally:
        (out/'report.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8',newline='\n')


if __name__ == '__main__':
    sys.exit(main())
