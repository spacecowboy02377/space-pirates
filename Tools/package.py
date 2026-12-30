"""Ship only the required player files or the self-bootstrapping Unity project."""
import argparse
import hashlib
import json
import os
import shutil
import tempfile
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
FLEET = ('02','05','10','24')
NOTICES = ('Art/Observatory/README.md','Art/Observatory/inputs.json','Art/Observatory/citations.json',
           'Art/Observatory/verified.json','Art/Observatory/Proof.png')
DOCS = ('README.md','Docs/Field-guide.md','Docs/Architecture.md','Docs/Stations.html',
        'Docs/Shipyard.html', 'Docs/Damage-control.html', 'Docs/Private-match.html', 'Docs/First-voyage.html', 'Docs/Notices.txt', 'Docs/Fire-control.html', 'Docs/Handbook.html')
UNITY_TYPES = {'.meta', '.cs', '.mat', '.asset', '.unity', '.shader', '.bytes', '.jpg', '.png',
               '.hdr', '.wav', '.shadervariants', '.hlsl', '.asmdef', '.preset', '.mixer',
               '.physicmaterial', '.prefab'}
LOCAL_ONLY = {'bin', 'obj', 'library', 'logs', 'temp', 'usersettings', 'playerdata', 'playerprefs',
              'save', 'saves', 'keys', 'auth', 'credentials', 'secrets', 'secret', 'tokens', 'passwords'}


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def expected():
    names = {'index.html','style.css','flight.js','pcm.js','mark.svg','licenses/three.txt'}
    for n in ('cinzel','barlow-condensed','ibm-plex-mono'):
        names.update([f'fonts/{n}.woff2',f'licenses/{n}.txt'])
    names.update(f'cards/{n}.jpg' for n in FLEET)
    names.update(f'hull/{n}.glb' for n in (*FLEET,'Crew','Officer','Captain','Port','Market'))
    names.update(f'hull/lod/{n}.glb' for n in FLEET)
    names.update(f'hull/{n}.json' for n in ('cabin','deck','robot'))
    names.update(f'surface/{n}' for n in ('Earth.png','Night.png','Clouds.png','Moon.png','Sky.hdr'))
    for family in ('metal','gold','wood','cloth','rock','glass'):
        names.update(f'surface/{family}{suffix}.png' for suffix in ('','_M','_N'))
    effects = 'cannon missile laser bullet impact tear explosion breach alarm patch seal dock cutlass hurt flare ore buy click wind engine'
    names.update(f'fx/{n}.wav' for n in effects.split())
    return names


def unique_records(pairs):
    records = dict(pairs)
    if len(records) != len(pairs):
        raise ValueError('Duplicate file in build manifest')
    return records


def flight_assets(app, required=None):
    manifest = app / 'flight-build.json'
    if not manifest.is_file():
        raise ValueError('No full build manifest. Run Tools/Build-Flight.cmd; UI-only builds cannot ship.')
    contents = json.loads(manifest.read_text(encoding='utf-8'), object_pairs_hook=unique_records)
    if not isinstance(contents, dict):
        raise ValueError('Invalid flight-build.json: expected file digests')
    required = expected() if required is None else required
    if set(contents) != required:
        raise ValueError(f'Unexpected or missing resources: {sorted(required ^ set(contents))}')
    site = app / 'Flight'
    assets = []
    for name in sorted(contents):
        p = site / name
        if (not p.resolve().is_relative_to(site.resolve()) or not p.is_file()
                or not p.stat().st_size or sha(p) != contents[name]):
            raise ValueError(f'Unpublished or stale web asset: {name}')
        assets.append(p)
    return assets


def runtime_notices():
    restore = ROOT / 'Playtest/Host/obj/project.assets.json'
    hint = 'Publish the self-contained win-x64 Flight host again before packaging.'
    if not restore.is_file():
        raise ValueError('Missing Flight restore metadata. ' + hint)
    spec = json.loads(restore.read_text(encoding='utf-8-sig'))
    packages = spec['project']['frameworks']['net8.0'].get('downloadDependencies', [])
    output = {}
    for name in ('Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.AspNetCore.App.Runtime.win-x64'):
        item = next((p for p in packages if p['name'] == name), None)
        if item is None:
            raise ValueError(f'Missing {name} in {restore.name}. ' + hint)
        version = item['version'].strip('[]').split(',')[0]
        locations = (Path(p) / name.lower() / version for p in spec['packageFolders'])
        location = next((p for p in locations if p.is_dir()), None)
        if location is None or not (location/'THIRD-PARTY-NOTICES.TXT').is_file():
            raise ValueError(f'Missing runtime notices: {name}-{version}. ' + hint)
        for n in ('LICENSE.TXT', 'LICENSE', 'THIRD-PARTY-NOTICES.TXT'):
            if (location/n).is_file():
                output[f'Notices/{name}-{version}/{n}'] = location/n
    return output


def unity_sources(folder):
    # Prune private trees before descent, including their sidecar .meta files.
    for path in folder.iterdir():
        name = path.name.casefold().removesuffix('.meta')
        if name.startswith(('.', 'captain-', 'solar.flight.')) or name.split('.')[0] in LOCAL_ONLY:
            continue
        rel = path.relative_to(ROOT).as_posix()
        if path.is_symlink() or path.resolve() != path:
            raise ValueError('Redirected Unity source: ' + rel)
        if path.is_dir():
            yield from unity_sources(path)
        elif path.suffix.lower() in UNITY_TYPES or rel == 'Unity/ProjectSettings/ProjectVersion.txt':
            yield rel, path
        else:
            raise ValueError('Review before inclusion: ' + rel)


def verify_ships(edition, files):
    # An otherwise valid build manifest could still contain swapped tiers or designs.
    locked = ROOT / 'Art/Locked'
    approved = json.loads((locked / 'approved.json').read_bytes(), object_pairs_hook=unique_records)
    proof = json.loads((ROOT / 'Art/ShipLOD/metrics.json').read_bytes())['hulls']
    if set(approved) != set(FLEET) or set(proof) != set(FLEET):
        raise ValueError('Expected the four approved hulls and their LOD proofs')
    for key in FLEET:
        entry = approved[key]
        source = 'Ghost-v3' if key == '24' else 'Broadside-v2'
        if entry['source'] != source or entry['name'] != proof[key]['name'] or not entry['files']:
            raise ValueError(f'Unapproved design: {key} (expected {source})')
        for name, digest in entry['files'].items():
            path = locked / name
            if (not path.resolve().is_relative_to(locked) or not path.is_file() or sha(path) != digest):
                raise ValueError('Missing or changed approved reference: ' + name)
        if edition == 'Flight':
            field = 'glb_sha256'
            meshes = (f'Builds/Playtest/Flight/hull/{key}.glb', f'Builds/Playtest/Flight/hull/lod/{key}.glb')
        else:
            field = 'scf2_sha256'
            meshes = (f'Unity/Assets/Resources/Fleet/{key}.bytes', f'Unity/Assets/Resources/FleetLOD/{key}.bytes')
            crest = f'Unity/Assets/Resources/Heraldry/{key}.bytes'
            if crest not in files or not files[crest].read_bytes().startswith(b'HCR1' + int(key).to_bytes(4, 'little')):
                raise ValueError('Missing or incorrect Unity crest: ' + crest)
        for tier, name in zip(('near', 'far'), meshes):
            if name not in files or sha(files[name]) != proof[key][tier][field]:
                raise ValueError('Missing ship or stale LOD proof: ' + name)


def contents(edition, flight_dir=None):
    files = {n:ROOT/n for n in (*DOCS,*NOTICES)}
    if edition == 'Flight':
        app = flight_dir or ROOT/'Builds/Playtest'
        exe = app/'SolarCutthroats.exe'
        files['PLAY.cmd'] = ROOT/'PLAY.cmd'
        files['HOST.cmd'] = ROOT/'Tools/Harbour/HOST.cmd'
        files['CHECK.cmd'] = ROOT/'Tools/Preflight/CHECK.cmd'
        for f in [exe,*flight_assets(app)]:
            files['Builds/Playtest/' + f.relative_to(app).as_posix()] = f
        files.update(runtime_notices())
    elif edition == 'Unity':
        for name in ('Tools/Build-Unity.cmd','Tools/Rendering/README.md','Unity/Packages/manifest.json'):
            files[name] = ROOT/name
        for folder in ('Unity/Assets','Unity/ProjectSettings'):
            files.update(unity_sources(ROOT / folder))
    else:
        raise ValueError('Unknown edition')
    for name, path in files.items():
        if path.resolve() != path.absolute() or not path.is_file() or not path.stat().st_size:
            raise ValueError('Missing, empty or redirected release input: ' + name)
    verify_ships(edition, files)
    return files


def archive(dest, files):
    names = {'sha256sums.txt'}
    for name in files:
        if any(c in name for c in ':\\\r\n') or any(x in ('','.','..') for x in name.split('/')) or name.lower() in names:
            raise ValueError('Invalid zip entry: '+name)
        names.add(name.lower())
    dest.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=dest.parent, prefix=dest.name + '.', suffix='.partial', delete=False) as tmp:
        temp = Path(tmp.name)
    def entry(name):
        info = ZipInfo(name, (2000,1,1,0,0,0))
        info.compress_type = ZIP_DEFLATED
        info.create_system = 3
        info.external_attr = 0o100644 << 16
        return info
    try:
        checksums = []
        with ZipFile(temp,'w',ZIP_DEFLATED) as z:
            for name, path in sorted(files.items()):
                checksums.append(f'{sha(path)}  {name}')
                with path.open('rb') as src, z.open(entry(name),'w') as out:
                    shutil.copyfileobj(src,out,1024*1024)
            z.writestr(entry('SHA256SUMS.txt'), '\n'.join(checksums)+'\n')
        with ZipFile(temp) as z:
            if z.testzip() is not None:
                raise ValueError('Archive CRC mismatch')
            for line in z.read('SHA256SUMS.txt').decode().splitlines():
                checksum, name = line.split('  ',1)
                with z.open(name) as member:
                    if hashlib.file_digest(member,'sha256').hexdigest() != checksum:
                        raise ValueError(f'Archive differs from the build: {name}')
        os.replace(temp, dest)
    finally:
        temp.unlink(missing_ok=True)
    print(dest.name, len(files), 'payload files,', dest.stat().st_size, 'bytes, SHA-256', sha(dest))


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('edition',nargs='?',default='both',choices=['both','Flight','Unity'])
    cli.add_argument('--flight-dir', type=Path, help='published folder containing the EXE, Flight/ and flight-build.json')
    cli.add_argument('--output', type=Path, help='ZIP destination directory (default: Builds)')
    args = cli.parse_args()
    if args.flight_dir and (not args.output or args.edition == 'Unity'):
        cli.error('--flight-dir requires --output and the Flight or both edition')
    output = args.output or ROOT/'Builds'
    editions = ('Flight', 'Unity') if args.edition == 'both' else (args.edition,)
    # Never publish one edition before validating the other edition's inputs.
    releases = {e: contents(e, args.flight_dir) for e in editions}
    for e, files in releases.items():
        archive(output/f'SolarCutthroats-{e}.zip', files)
