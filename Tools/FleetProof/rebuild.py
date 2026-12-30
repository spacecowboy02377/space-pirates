"""Rebuild both clients’ ships from art recipes, not an existing GLB or binary mesh.

Run from the kit root with python -B Tools/FleetProof/rebuild.py. This never writes
to the art tree, the Unity project or an existing build. No editor or network.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
CODES = ('02','05','10','24')
SOURCE = {
    'Art': 'Anchors/fleet.json Locked/approved.json ShipLOD/metrics.json',
    'Art/Shipyard': 'build.py carving.py exchange.py forge.py hull.py paint.py quarter.py rig.py',
    'Art/Heraldry': '05/check.py 10/fit.py 24/test_fit.py',
    'Art/HullPortraits': 'engrave.py',
    'Tools/Heraldry': 'compile.py',
    'Tools/ShipLOD': 'atlas.py build.py canvas.py fleet.py raster.py reduce.py Stage.py',
}


EXTRA = {
    'Art/Harbor': 'forge.py raiders.py anchorage.py market.py verify.py',
    'Art/Foley': 'build_foley.py check_foley.py',
}


def recipes(world=False):
    for folder, names in (SOURCE | EXTRA if world else SOURCE).items():
        for name in names.split():
            yield folder+'/'+name
    for code in CODES:
        yield f'Art/Heraldry/{code}/generate.py'


def outputs(world=False):
    equal = ['Playtest/src/crests.js','Tools/Heraldry/catalog.mjs']
    mapped = {}
    for code in CODES:
        for folder in ('Shipyard', 'ShipLOD'):
            equal.append(f'Art/{folder}/Web/{code}.glb')
        equal.append(f'Art/Heraldry/{code}/{code}.glb')
        for folder in ('Fleet','FleetLOD','Heraldry'):
            equal.append(f'Unity/Assets/Resources/{folder}/{code}.bytes')
        for view in ('broadside','oblique'):
            equal.append(f'Art/HullPortraits/{code}-{view}.png')
        mapped[f'Unity/Assets/Resources/HullPortraits/{code}.png'] = f'Art/HullPortraits/{code}-broadside.png'
    if world:
        for name in ('Captain','Officer','Crew','Port','Market'):
            equal += [f'Art/Harbor/Web/{name}.glb', f'Unity/Assets/Resources/Harbor/{name}.bytes']
        cues = ('alarm breach bullet buy cannon click cutlass dock engine explosion '
                'flare hurt impact laser missile ore patch seal tear wind').split()
        equal.extend(f'Unity/Assets/Resources/Foley/{name}.wav' for name in cues)
    return {**{name:name for name in equal}, **mapped}


def digest(path):
    with path.open('rb') as file:
        return hashlib.file_digest(file,'sha256').hexdigest()


def compare(src, dest, entries):
    failures = []
    report = {}
    for name, path in entries.items():
        a,b = src/name,dest/path
        if not (a.is_file() and b.is_file() and a.stat().st_size>0 and a.resolve()!=b.resolve()):
            failures.append(name+' (missing, empty or not independent)')
            continue
        report[name] = digest(b)
        if report[name]!=digest(a):
            failures.append(name+' (different bytes)')
    if failures:
        raise ValueError('Rebuild mismatch: '+'; '.join(failures))
    return report


def build(stage, world=False):
    files = list(recipes(world))
    for name in files:
        dst = stage/name
        dst.parent.mkdir(parents=True,exist_ok=True)
        if (ROOT/name).resolve() != (ROOT/name).absolute():
            raise ValueError('Redirected generator input: '+name)
        shutil.copyfile(ROOT/name,dst)
    # No old output is present in the private tree. Keep any import caches and
    # subprocess scratch under it as well. Py -O would disable artist assertions.
    assert not any((stage/path).exists() for path in outputs(world).values())
    env = dict(os.environ,TEMP=str(stage),TMP=str(stage),TMPDIR=str(stage),
               OPENBLAS_NUM_THREADS='1',OMP_NUM_THREADS='1',PYTHONDONTWRITEBYTECODE='1')
    for var in ('PYTHONPATH','PYTHONOPTIMIZE'):
        env.pop(var,None)
    def run(name,*args):
        print('Building',name,*args,flush=True)
        subprocess.run([sys.executable,'-B',name,*args],cwd=stage,env=env,check=True)
    run('Art/Shipyard/build.py')
    run('Tools/ShipLOD/build.py')
    run('Tools/ShipLOD/Stage.py')
    run('Tools/ShipLOD/Stage.py','--check')
    for code in CODES:
        run(f'Art/Heraldry/{code}/generate.py')
    run('Art/Heraldry/24/test_fit.py')
    run('Tools/Heraldry/compile.py')
    run('Tools/Heraldry/compile.py','--check')
    run('Art/HullPortraits/engrave.py')
    if world:
        for part in ('raiders','anchorage','market'):
            run('Art/Harbor/'+part+'.py')
        # Renders are not geometry inputs. Do not copy the historic beauty shots.
        run('Art/Harbor/verify.py', 'Check.test_closed_sections', 'Check.test_raiders',
            'Check.test_coat_fasteners', 'Check.test_port', 'Check.test_shop_mounts',
            'Check.test_market', 'Check.test_export')
        run('Art/Foley/build_foley.py')
        run('Art/Foley/check_foley.py')
    records = compare(ROOT,stage,outputs(world))
    print(f'PASS: {len(files)} source inputs; {len(records)} independent comparisons, all byte-identical.')
    return dict(python=sys.version,inputs={p:digest(stage/p) for p in files},outputs=records)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--keep',action='store_true',help='retain the generated scratch fleet and receipt for review')
    parser.add_argument('--world',action='store_true',help='also rebuild crew, port, market and sound effects')
    args = parser.parse_args()
    if not __debug__:
        parser.error('Do not disable generator checks with -O')
    folder = ROOT/'Evidence/FleetProof'
    folder.mkdir(exist_ok=True,parents=True)
    if folder.resolve()!=folder.absolute():
        parser.error('Use a local, non-redirected scratch directory')
    stage = Path(tempfile.mkdtemp(dir=folder,prefix='source-'))
    print('Isolated fleet:',stage,flush=True)
    try:
        report = build(stage,args.world)
        (stage/'result.json').write_text(json.dumps(report,indent=2,sort_keys=True)+'\n',encoding='utf8')
    finally:
        if not args.keep:
            shutil.rmtree(stage)


if __name__=='__main__':
    main()
