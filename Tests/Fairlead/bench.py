"""Make an isolated art bench. Never write to the Fleet, Stage or running player."""
import hashlib
from pathlib import Path
import shutil
import zipfile

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / 'Evidence/Fairlead'
KIT = ROOT / 'Builds/Milestones/Solar-Cutthroats-04-developer.zip'
DIGEST = '76e052e6721998c5022afd8e858919a3dfc980f901a90b5c4dc8fcac518f740f'
ARCHIVE = EVIDENCE / 'Original.zip'
TARGET = EVIDENCE / 'Bench'
WORK = ('Tests/Heraldry', 'Tests/FirewakeFit', 'Tests/CrestSafety', 'Tests/SailTarget',
        'Tools/Anchors', 'Tools/ShipLOD', 'Tools/Heraldry')
DEPS = ('three', 'esbuild', '@esbuild/win32-x64', '@fontsource/cinzel',
        '@fontsource/barlow-condensed', '@fontsource/ibm-plex-mono', 'playwright-core')
HULLS = ('02', '05', '10', '24')


def inputs():
    for k in HULLS:
        yield from sorted((ROOT/'Art/Heraldry'/k).glob('*.py'))
        yield ROOT/'Art/Heraldry'/k/(k+'.glb')
        yield ROOT/'Unity/Assets/Resources/Heraldry'/(k+'.bytes')
    yield ROOT/'Playtest/src/crests.js'
    yield ROOT/'Tools/Heraldry/catalog.mjs'
    for card in ('02/proof.png', '10/proof.png', '24/composite.png'):
        yield ROOT/'Art/Heraldry'/card


def sha(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def copy(path):
    dest = TARGET/path.relative_to(ROOT)
    if dest.exists():
        assert sha(path) == sha(dest), path
        return
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, dest)


def main():
    assert sha(KIT)==DIGEST, 'wrong developer kit'
    TARGET.mkdir(parents=True)
    original = sorted(inputs())
    with zipfile.ZipFile(ARCHIVE,'x',zipfile.ZIP_DEFLATED) as z:
        for path in original:
            z.write(path, path.relative_to(ROOT).as_posix())
    with zipfile.ZipFile(ARCHIVE) as z:
        for path in original:
            assert sha(path) == hashlib.sha256(z.read(path.relative_to(ROOT).as_posix())).hexdigest()
    (EVIDENCE/'Original.sha256').write_text(sha(ARCHIVE)+'  Evidence/Fairlead/Original.zip\n', encoding='ascii', newline='\n')
    with zipfile.ZipFile(KIT) as z:
        z.extractall(TARGET)
    for path in original:
        copy(path)
    for folder in WORK:
        for path in (ROOT/folder).iterdir():
            if path.is_file() and path.suffix in ('.cs','.py','.json','.mjs','.md'):
                copy(path)
    for rel in ('Evidence/FirewakeFit/before.glb','Evidence/FirewakeFit/before.json',
                'Art/Shipyard/exchange.py','Art/Shipyard/forge.py','Art/Shipyard/hull.py',
                'Art/Fitout/robot.json','Tests/CanvasWind/Playback/Boundary.cs',
                'Tests/CanvasWind/Survey.cs','Tests/CanvasWind/Check.cs'):
        copy(ROOT/rel)
    for name in DEPS:
        local = Path('Playtest/node_modules') / name
        shutil.copytree(ROOT/local, TARGET/local)
    print('Saved',len(original),'sources and bakes:',sha(ARCHIVE))
    print('Isolated kit', TARGET)


if __name__ == '__main__':
    main()
