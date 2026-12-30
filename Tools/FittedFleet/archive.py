"""Create two independent, allowlisted art handoffs. Never archive a working directory recursively."""
import argparse
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT / 'Tools'))
from package import archive

OUT = ROOT / 'Art/FittedFleet'
DETAILS = {'02':'dial','05':'scroll','10':'crown','24':'transom'}
FIXED = {
    'Art': 'Anchors/fleet.json Locked/approved.json ShipLOD/metrics.json Shipyard/catalog.json Observatory/checks.py',
    'Art/FittedFleet': 'README.md Studio-guide.md',
    'Playtest': 'package.json package-lock.json',
    'Playtest/src': ('assets.js canvas-wind.js cloth-hit.js crests.js earthshine.js firmament.js globe-pose.js '
                     'heraldry.js ships.js wakes.js wreckage.js'),
    'Tests/FittedFleet': 'check.py clean.py cold.py page.mjs plates.py replay.mjs',
    'Tests/SourceKit': 'check.py',
    'Tests/Notices/licenses': 'earcut-2.2.4.txt fflate-0.8.2.txt',
    'Tools': 'package.py Heraldry/compile.py Heraldry/catalog.mjs',
    'Tools/FittedFleet': ('archive.py build.py frame.html light.py page.py plates.py README.md sheet.css '
                          'studio.py surfaces.py vendor.mjs viewer.js views.json'),
    'Unity/Assets/Resources/Surface': 'Sky.hdr'
}


def add(group, name, source):
    if name in group or source.absolute()!=source.resolve() or not source.is_file() or not source.stat().st_size:
        raise ValueError('Duplicate, empty, missing or redirected file: '+name)
    group[name] = source


def workshop():
    files = {}
    add(files,'START-HERE.md',ROOT/'Tools/FittedFleet/README.md')
    for folder, names in FIXED.items():
        for file in names.split():
            name = folder+'/'+file
            add(files,name,ROOT / name)
    for key,detail in DETAILS.items():
        for path in (f'Art/Shipyard/Source/{key}.blend',f'Art/Shipyard/Web/{key}.glb',f'Art/ShipLOD/Web/{key}.glb',
                     f'Art/Heraldry/{key}/{key}.glb',f'Unity/Assets/Resources/Heraldry/{key}.bytes',
                     f'Art/HullPortraits/{key}-oblique.png'):
            add(files,path,ROOT/path)
        for kind in ('beauty','split','casting',detail):
            path = f'Art/FittedFleet/Renders/{key}_{kind}.png'
            add(files,path,ROOT/path)
    for family in ('metal','gold','wood','cloth','glass'):
        for suffix in ('','_N','_M'):
            name = f'Unity/Assets/Resources/Surface/{family}{suffix}.png'
            add(files,name,ROOT/name)
    return files


def studios():
    files = {}
    add(files,'Studio-guide.md',OUT/'Studio-guide.md')
    for key in DETAILS:
        path = f'Studio/{key}.blend'
        add(files,path,OUT/path)
    return files


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    select = cli.add_mutually_exclusive_group()
    select.add_argument('--workshop-only',action='store_true')
    select.add_argument('--studios-only',action='store_true')
    args = cli.parse_args()
    exports = {}
    if not args.studios_only:
        exports[OUT / 'Workshop.zip'] = workshop()
    if not args.workshop_only:
        exports[OUT / 'Studios.zip'] = studios()
    for dest in exports:
        if dest.exists() or dest.is_symlink():
            cli.error('Choose a fresh workshop: refusing to overwrite '+str(dest))
    for dest,files in exports.items():
        archive(dest,files)


if __name__ == '__main__':
    main()
