"""Verify a local source kit against two frozen releases and an optional clean rebuild."""
import argparse
import hashlib
from pathlib import Path, PurePosixPath
from zipfile import ZipFile


def digest(stream):
    return hashlib.file_digest(stream, 'sha256').hexdigest()


def inspect(path):
    with ZipFile(path) as z:
        names = z.namelist()
        if len({s.casefold() for s in names}) != len(names):
            raise ValueError('Archive has duplicate names')
        records = {}
        for line in z.read('SHA256SUMS.txt').decode('utf8').splitlines():
            checksum, name = line.split('  ', 1)
            if name in records or name == 'SHA256SUMS.txt':
                raise ValueError('Duplicate or recursive checksum: ' + name)
            records[name] = checksum
        if set(names) != set(records) | {'SHA256SUMS.txt'}:
            raise ValueError('Inventory mismatch: ' + path.name)
        for name, expected in records.items():
            parts = name.split('/')
            if ':' in name or chr(92) in name or any(part in ('', '.', '..') for part in parts):
                raise ValueError('Nonportable path: ' + name)
            with z.open(name) as member:
                if digest(member) != expected:
                    raise ValueError('Digest mismatch: ' + name)
        return records


def verify_art(kit):
    required = {'Tools/FleetProof/rebuild.py','Tools/Heraldry/compile.py','Tools/ShipLOD/build.py',
                'Tools/ShipLOD/Stage.py','Tools/ShipLOD/raster.py','Art/HullPortraits/engrave.py',
                'Art/Heraldry/05/check.py','Art/Heraldry/10/fit.py','Art/Heraldry/24/test_fit.py',
                'Art/Locked/approved.json','Art/Anchors/fleet.json','Art/ShipLOD/metrics.json',
                'Tests/Heraldry/test_heraldry.py','Tests/HullPortraits/parity.py'}
    for folder, names in {
        'Art/Shipyard': 'catalog.json studio.py check_source.py',
        'Art/Harbor': 'forge.py raiders.py anchorage.py market.py verify.py',
        'Art/Foley': 'build_foley.py check_foley.py',
        'Tools': 'developer_kit.py',
        'Tools/ShipLOD': 'atlas.py canvas.py fleet.py reduce.py',
        'Tests/SourceKit': 'check.py test_rebuild.py',
        'Tests/Heraldry': 'Contract.cs fixture.py managed.py web.mjs',
        'Tests/HullPortraits': 'check.py sheet.py',
        'Tests/PortProof': 'voyages.py test_voyages.py',
        'Playtest/qa': 'menu.mjs voyage.mjs prize.mjs private.mjs',
    }.items():
        required.update(folder+'/'+name for name in names.split())
    for name in ('build','hull','forge','carving','paint','rig','exchange','quarter'):
        required.add('Art/Shipyard/'+name+'.py')
    for code in ('02','05','10','24'):
        required.update((f'Art/Heraldry/{code}/generate.py', f'Art/Heraldry/{code}/{code}.glb',
                         f'Art/HullPortraits/{code}-broadside.png', f'Art/HullPortraits/{code}-oblique.png'))
    if missing := sorted(required-kit.keys()):
        raise ValueError(f'Missing {len(missing)} fleet-authoring inputs including {missing[0]}')
    for code in ('02','05','10','24'):
        if kit[f'Art/HullPortraits/{code}-broadside.png'] != kit[f'Unity/Assets/Resources/HullPortraits/{code}.png']:
            raise ValueError('Portrait does not match runtime input: '+code)
    print(f'PASS {len(required)} fleet sources and outputs present; four matching runtime portraits')


def compare(kit, flight, unity):
    required = {'START-HERE.md', 'PLAY.cmd', 'Tools/Build-Flight.cmd', 'Playtest/build.mjs',
                'Playtest/stage-paths.mjs', 'Playtest/package.json', 'Playtest/package-lock.json',
                'Playtest/src/flight.js', 'Playtest/src/pcm.js', 'Playtest/src/ships.js',
                'Playtest/Host/Program.cs', 'Playtest/Host/Bridge.cs', 'Playtest/Host/Cutthroats.csproj',
                'Tools/Fitout/Fitout.csproj', 'Tools/Fitout/Export.cs', 'Tools/UnityReady/READY.cmd',
                'Tools/PlayerSmoke/run.py', 'Tools/package.py', 'Tests/PortProof/run.py'}
    for n in ('02', '05', '10', '24'):
        required.update((f'Art/Shipyard/Source/{n}.blend', f'Art/Shipyard/Web/{n}.glb', f'Art/ShipLOD/Web/{n}.glb'))
    if 'HOST.cmd' in flight:
        required.update({'Tools/Harbour/HOST.cmd', 'Playtest/Host/Harbour.cs', 'Tests/Harbour/Harbour.csproj'})
    if 'Unity/Assets/Scripts/Client/Gallery.cs' in unity:
        required.update({'Playtest/src/gallery.js', 'Playtest/src/eclipse.js', 'Art/Shipyard/cutaway.py',
                         'Tests/Umbra/Circuit.csproj', 'Tests/Umbra/sun.mjs', 'Tests/Umbra/voyage.mjs',
                         'Tests/Binnacle/Party.csproj', 'Tests/Binnacle/deck.mjs', 'Tests/DeckShade/bench.mjs',
                         'Tests/Sextant/scope.mjs', 'Tests/Sextant/visibility.mjs', 'Tests/Sextant/twins.mjs',
                         'Tests/Fitout/FitoutChecks.csproj', 'Tests/Fitout/Weather.cs'})
    if missing := sorted(required - kit.keys()):
        raise ValueError(f'Not a two-client developer kit: missing {len(missing)} inputs including {missing[0]}')
    private = {'temp', 'obj', 'bin', 'library', 'saves', 'builds', 'evidence', 'nodes', 'node_modules',
               'usersettings', 'logs', 'cache', 'auth', 'credentials', 'tokens', 'secrets', 'keys'}
    for n in kit:
        p = PurePosixPath(n.casefold())
        if any(s in private or s.startswith(('.', 'captain-', 'solar.flight.')) for s in p.parts):
            raise ValueError('Machine or player data: ' + n)
        if p.suffix in {'.bak', '.exe', '.pfx', '.pem', '.dll', '.log', '.zip', '.env', '.tmp'}:
            raise ValueError('Non-source payload: ' + n)
    for n, sha in unity.items():
        if kit.get(n) != sha:
            raise ValueError('Unity snapshot differs: ' + n)
    sources = {'Art/Insignia/framed.svg': 'mark.svg', 'Playtest/src/index.html': 'index.html',
               'Playtest/src/style.css': 'style.css'}
    for n in ('02', '05', '10', '24'):
        sources[f'Art/Shipyard/Web/{n}.glb'] = f'hull/{n}.glb'
        sources[f'Art/ShipLOD/Web/{n}.glb'] = f'hull/lod/{n}.glb'
    for n in ('Officer', 'Captain', 'Crew', 'Port', 'Market'):
        sources[f'Art/Harbor/Web/{n}.glb'] = f'hull/{n}.glb'
    for source, name in sources.items():
        if kit.get(source) != flight['Builds/Playtest/Flight/' + name]:
            raise ValueError('Flight asset differs: ' + source)
    if 'HOST.cmd' in flight and kit['Tools/Harbour/HOST.cmd'] != flight['HOST.cmd']:
        raise ValueError('Standalone launchers differ')
    for n in ('PLAY.cmd', 'Docs/Notices.txt', 'Docs/Handbook.html'):
        if kit[n] != flight[n]:
            raise ValueError('Distribution input differs: ' + n)
    print(f'PASS {len(kit)} portable inputs, including {len(unity)} unchanged Unity payloads and {len(sources)} exact Flight assets')


def rebuilt(path, target, *, require_exe):
    prefix = 'Builds/Playtest/Flight/'
    want = {n[len(prefix):]: checksum for n, checksum in target.items() if n.startswith(prefix)}
    got = {p.relative_to(path / 'Flight').as_posix(): p for p in (path / 'Flight').rglob('*') if p.is_file()}
    if not want or got.keys() != want.keys():
        raise ValueError('Rebuilt site file set differs: ' + str(set(got) ^ set(want)))
    for name, p in got.items():
        with p.open('rb') as f:
            if digest(f) != want[name]:
                raise ValueError('Rebuilt resource differs: ' + name)
    with (path / 'SolarCutthroats.exe').open('rb') as f:
        exe = digest(f)
    identical = exe == target['Builds/Playtest/SolarCutthroats.exe']
    print(f'PASS {len(want)} exact rebuilt resources. EXE {exe} (matched: {identical})')
    if require_exe and not identical:
        raise ValueError('Rebuilt host bytes differ')


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    for name in ('kit', 'flight', 'unity'):
        cli.add_argument(name, type=Path)
    cli.add_argument('--rebuilt', type=Path, help='fresh directory containing Flight/ and SolarCutthroats.exe')
    cli.add_argument('--exact-host', action='store_true')
    cli.add_argument('--art', action='store_true', help='require parametric shipbuilding and paired fitting sources')
    args = cli.parse_args()
    if args.exact_host and not args.rebuilt:
        cli.error('--exact-host needs --rebuilt')
    try:
        flight = inspect(args.flight)
        contents = inspect(args.kit)
        compare(contents, flight, inspect(args.unity))
        if args.art:
            verify_art(contents)
        if args.rebuilt:
            rebuilt(args.rebuilt, flight, require_exe=args.exact_host)
    except (OSError, ValueError, KeyError) as problem:
        cli.exit(1, f'FAIL: {problem}\n')
