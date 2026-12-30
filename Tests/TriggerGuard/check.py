"""One held trigger and two rivals in a temporary, non-public Flight match. Use a trusted network."""
import argparse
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


def play(proof, stage, gesture):
    snapshot(stage, proof.app)
    page = proof.work/'click.mjs'
    shutil.copytree(ROOT/'Playtest/node_modules/playwright-core', proof.work/'node_modules/playwright-core')
    shutil.copyfile(HERE/page.name, page)
    chrome = Path('C:/Program Files/Google/Chrome/Application/chrome.exe')
    if chrome.is_file():
        proof.env['GAME_BROWSER'] = str(chrome)
    proof.env['TRIGGER_GUARD_OWNED'] = 'yes'
    with proof.host('crew', proof.work/'disposable'):
        print(proof.probe('browser', ['node',page,ORIGIN+'/',gesture], 160), flush=True)
    raw = (proof.work/'Evidence/QA/watch.json').read_bytes()
    proof.report['traceSHA256'] = hashlib.sha256(raw).hexdigest()
    trace = json.loads(raw)
    if trace['errors'] or len(trace['stages'])<3:
        raise RuntimeError('Missing or failed crew observation')
    return dict(players=list(trace['orders']), outcome=trace['outcome'], checks=[s['step'] for s in trace['stages']])


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--stage', type=Path, required=True, help='fresh build or clean extraction')
    cli.add_argument('--private', required=True, action='store_true', help='allow a temporary host on an ephemeral crew port')
    cli.add_argument('gesture', choices=['click','row'])
    args = cli.parse_args()
    folder = ROOT/'Evidence/TriggerGuard'
    folder.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix=args.gesture+'-',dir=folder))
    print(out, flush=True)
    report = dict(stage=str(args.stage), hosts=[], ok=False)
    try:
        with tempfile.TemporaryDirectory(prefix='owned-', dir=out) as temp:
            work = Path(temp)
            try:
                result = play(Proof(out, work, report), args.stage, args.gesture)
            finally:
                captures = work/'Evidence/QA'
                if captures.is_dir():
                    captures.rename(out/'shots')
        report.update(result, ok=result['outcome']=='pass',clean=not work.exists())
        return 0 if report['ok'] else 1
    finally:
        (out/'report.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8',newline='\n')


if __name__ == '__main__':
    sys.exit(main())
