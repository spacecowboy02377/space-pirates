"""Prove the two art handoffs from a clean tree. Does not install packages or launch a game."""
import argparse
from hashlib import file_digest
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
ART = Path('Art/FittedFleet')
EVIDENCE = ROOT / 'Evidence/FittedFleet'
KEYS = ('02','05','10','24')
sys.path.insert(0,str(ROOT / 'Tests/SourceKit'))
from check import inspect as verify_members


def digest(path):
    with path.open('rb') as f:
        return file_digest(f, 'sha256').hexdigest()


def check(path, wanted):
    files = verify_members(path)
    if set(files) != set(wanted):
        raise ValueError('Unexpected or missing entries: '+str(set(files) ^ set(wanted)))
    for name, sha in files.items():
        if digest(wanted[name]) != sha:
            raise ValueError('Different input: '+name)
    print('Verified',path.name,len(files),'members',digest(path),flush=True)


def dependencies(work):
    # No network, shell links, .bin tree, tool bootstrap or unbounded package traversal.
    target = work / 'Playtest/node_modules'
    lock = json.loads((work / 'Playtest/package-lock.json').read_bytes())['packages']
    for name in ('@fontsource/barlow-condensed','@fontsource/cinzel','@fontsource/ibm-plex-mono',
                 'esbuild','@esbuild/win32-x64','playwright-core','three'):
        src = ROOT / 'Playtest/node_modules' / name
        if src.resolve() != src.absolute() or any(p.is_symlink() or p.resolve()!=p.absolute() for p in src.rglob('*')):
            raise ValueError('Use a real cached package, not a redirected dependency: '+name)
        pkg = json.loads((src / 'package.json').read_bytes())
        if pkg['name'] != name or pkg['version'] != lock['node_modules/'+name]['version']:
            raise ValueError('Wrong cached version: '+name)
        shutil.copytree(src,target / name)


def exercise(folder, blender):
    def run(*args):
        subprocess.run(args, cwd=folder, check=True, timeout=240)
    py = sys.executable
    for recipe in ('light','build','page','plates'):
        run(py,'-B','Tools/FittedFleet/'+recipe+'.py')
    files = ['Fleet.html','Light/Rig.hdr','Plates/Fleet.jpg','Plates/Castings.jpg',
             'Plates/Breakup.jpg','Plates/Sources.json']
    files += [mode+'/'+code+'.glb' for code in KEYS for mode in ('Near','Far')]
    for name in files:
        if digest(folder/ART/name) != digest(ROOT/ART/name):
            raise ValueError('Not reproduced: '+name)
    print('Exact clean-tree reproductions:',len(files),flush=True)
    run(py,'-B','Tests/FittedFleet/check.py')
    run(py,'-B','Tests/FittedFleet/plates.py')
    run('node','Tests/FittedFleet/replay.mjs')
    if blender:
        base = [blender,'-b','--factory-startup','--disable-autoexec','--offline-mode','--python-exit-code','1','-t','8','--python']
        # Verify the actual packed studio delivery before separately testing the reconstruction recipe.
        for key in KEYS:
            shutil.copyfile(folder.parent/'Studios/Studio'/(key+'.blend'), folder/ART/'Studio'/(key+'.blend'))
        run(*base, 'Tests/FittedFleet/cold.py')
        run(*base, 'Tools/FittedFleet/studio.py', '--', '--assemble')
        run(*base, 'Tests/FittedFleet/cold.py')
    run(py,'-B','Tools/FittedFleet/archive.py','--workshop-only')
    if digest(folder/ART/'Workshop.zip')!=digest(ROOT/ART/'Workshop.zip'):
        raise ValueError('Workshop ZIP did not round-trip')
    print('Workshop ZIP round-trip passed',flush=True)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--rebuild',action='store_true',help='Windows; copy installed locked dependencies, then execute local recipes')
    p.add_argument('--blender',type=Path,help='offline Blender binary to check delivered and rebuilt scenes with --rebuild')
    args=p.parse_args()
    for name in ('Workshop.zip','Studios.zip'):
        if not (ROOT/ART/name).is_file():
            p.error('Expected package: '+str(ART/name))
    if args.blender and (not args.rebuild or not args.blender.is_absolute() or not args.blender.is_file()):
        p.error('Use an absolute, existing Blender binary with --rebuild')
    sys.path.insert(0,str(ROOT/'Tools/FittedFleet'))
    from archive import workshop
    source = workshop()
    if not {'Playtest/src/ships.js', 'Tests/FittedFleet/cold.py','Art/FittedFleet/Renders/24_transom.png'} <= set(source):
        raise ValueError('Missing proof inputs')
    if any('node_modules' in p or p.startswith(('Builds/', 'Evidence/')) or p.endswith(('.exe','.dll','.zip')) for p in source):
        raise ValueError('Unexpected build product')
    check(ROOT/ART/'Workshop.zip',source)
    studios = {p: ROOT/ART/p for p in ['Studio-guide.md', *['Studio/'+k+'.blend' for k in KEYS]]}
    check(ROOT/ART/'Studios.zip',studios)
    if not args.rebuild:
        return
    EVIDENCE.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=EVIDENCE,prefix='Workshop check ') as tmp:
        root = Path(tmp)
        for name in ('Workshop','Studios'):
            with ZipFile(ROOT/ART/(name+'.zip')) as z:
                z.extractall(root / name)
        work = root / 'Workshop'
        (work / ART / 'Studio').mkdir(parents=True)
        dependencies(work)
        exercise(work,args.blender)
    print('PASS isolated extract and removal')


if __name__ == '__main__':
    main()
