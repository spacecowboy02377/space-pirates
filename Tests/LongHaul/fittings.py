"""Separate first-purse control: match incoming AI damage and repair location on a fresh bank."""
import argparse
import json
import shutil
import tempfile
from pathlib import Path
import run


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('phase', choices=['plate','crawl'])
    cli.add_argument('altitude', type=int, choices=range(305,590), metavar='ALT_METRES')
    cli.add_argument('yaw', type=int, choices=range(-160,161), metavar='YAW_TICKS')
    a=cli.parse_args()
    run.HERE=Path(__file__).resolve().parent/'Fittings'
    assert (run.HERE/'sail.mjs').exists()
    run.OUT.mkdir(exist_ok=True)
    out=Path(tempfile.mkdtemp(prefix=f'{a.phase}-{a.altitude}-{a.yaw}-',dir=run.OUT))
    work=out/'work'
    print(out,flush=True)
    info={'origin':run.owned.ORIGIN,'scenario':a.phase,'ok':False,'runs':[], 'altitude':a.altitude, 'yaw':a.yaw,
          'scripts':{p.name:run.digest(p) for p in (Path(__file__),run.HERE/'sail.mjs',run.HERE.parent/'run.py',run.HERE.parents[1]/'PortProof/owned.py')}}
    try:
        run.owned.free()
        work.mkdir(); (work/'bank').mkdir()
        info['freshBank']=not any((work/'bank').iterdir())
        app=run.extract(work,info)
        with (work/'trim.json').open('x') as fp:json.dump(vars(a),fp)
        run.launch(work,app,info,a.phase)
        info['ok']=True
    finally:
        if work.exists():shutil.rmtree(work)
        info['cleaned']=not work.exists()
        with (out/'release.json').open('x') as f:json.dump(info,f,indent=2)
        print(out/'release.json',flush=True)


if __name__=='__main__':
    main()
