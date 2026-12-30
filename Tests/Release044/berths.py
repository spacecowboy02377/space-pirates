"""Drive all launch counts in the ordinary player against a fresh private host each time."""
import argparse
import os
from pathlib import Path
import shutil
import sys
import tempfile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent/'PortProof'))
from owned import environment, owned


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('binaries', type=Path, help='extracted Builds/Playtest directory')
    cli.add_argument('output', type=Path, help='new evidence folder')
    cli.add_argument('--short', action='store_true', help='only both extremes on 02')
    args = cli.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    command = [shutil.which('node'), str(HERE/'berths.mjs'), str(args.binaries.resolve()), str(out)]
    if args.short:
        command.append('--short')
    log = out/'browser.log'
    with tempfile.TemporaryDirectory(dir=out, prefix='players-') as temp:
        work = Path(temp)
        env = environment(work)
        env['GAME_BROWSER'] = os.environ.get('GAME_BROWSER', 'C:/Program Files/Google/Chrome/Application/chrome.exe')
        with owned(command, work, env, log) as job:
            code = job.wait(timeout=900)
    print(log.read_text(encoding='utf-8', errors='replace')[-1500:])
    print(out/'berths.json')
    return code


if __name__ == '__main__':
    sys.exit(main())
