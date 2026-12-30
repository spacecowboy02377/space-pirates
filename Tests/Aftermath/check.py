"""Paired casualty verification. Test outputs stay under Evidence/Aftermath."""
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Aftermath'


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    py = [sys.executable, '-B']
    node = ['node', '--no-warnings']
    # The shared SailTarget entry point writes evidence; redirect before main().
    sail = ('import sys; from pathlib import Path; sys.path.insert(0,"Tests/SailTarget"); '
            'import check; check.OUT=Path.cwd()/"Evidence/Aftermath/SailTarget"; sys.exit(check.main())')
    jobs = {
        'flight': [*node, '--test', HERE/'flight.mjs'],
        'SceneShift': [*node, 'Tests/SceneShift/flight.mjs'],
        'CanvasWind': [*node, 'Tests/CanvasWind/flight.mjs'],
        'SailTarget': [*py, '-c', sail],
        'plates': [*py, HERE/'plates.py'],
        'tiers': [*py, HERE/'tiers.py'],
        'managed': [*py, HERE/'native.py'],
        'managed-handoff': [*py, HERE/'native.py','--handoff','--name','managed-handoff',
                            'normal','marathon','rootFirst','crest','swap'],
    }
    env = dict(os.environ, PYTHONUTF8='1', TMP=str(OUT), TEMP=str(OUT), TMPDIR=str(OUT))
    failed = []
    for name, command in jobs.items():
        run = subprocess.run(command, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, env=env)
        log = run.stdout.decode('utf-8', errors='replace')
        (OUT/(name+'.log')).write_text(log, encoding='utf-8')
        if run.returncode:
            failed.append(name)
        print(name, 'FAIL' if run.returncode else 'PASS', log.strip() if run.returncode else log.strip()[-300:],flush=True)
    if failed:
        raise SystemExit('Failed: '+', '.join(failed))


if __name__=='__main__':
    main()
