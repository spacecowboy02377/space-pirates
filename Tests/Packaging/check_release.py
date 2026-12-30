"""Offline full-source smoke test. All stages, restores, archives and extractions are disposable."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from xml.etree import ElementTree as ET
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / 'Tools'))
import package


def snapshot(root):
    # Copy only source inputs, never an installed game, prior stage, executable or archive.
    unity = set(package.contents('Unity'))
    sources = unity | {'Tools/package.py', 'Tools/Preflight/CHECK.cmd', 'Tools/Harbour/HOST.cmd', 'PLAY.cmd',
                       'Playtest/build.mjs', 'Playtest/stage-paths.mjs', 'Playtest/package.json',
                       'Tools/Heraldry/catalog.mjs', 'Art/Insignia/framed.svg',
                       'Art/Insignia/SolarCutthroats.ico', 'Art/Anchors/fleet.json',
                       'Art/ShipLOD/metrics.json', 'Art/Locked/approved.json'}
    for pattern in ('Art/Locked/*/*.jpg', 'Art/ShipLOD/Web/*.glb', 'Art/Shipyard/Web/*.glb',
                    'Art/Harbor/Web/*.glb', 'Art/Fitout/*.json', 'Playtest/Host/*.cs',
                    'Playtest/Host/*.csproj', 'Playtest/src/*.js', 'Playtest/src/*.html',
                    'Playtest/src/*.css', 'Playtest/src/*.svg'):
        sources.update(p.relative_to(ROOT).as_posix() for p in ROOT.glob(pattern))
    for name in sources:
        target = root / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT / name, target)
    for name in ('three', 'esbuild', '@esbuild', '@fontsource'):
        folder = 'Playtest/node_modules/' + name
        shutil.copytree(ROOT / folder, root / folder)
    return unity


def publish(root, app):
    # Never restore from a configured feed or change the user's caches. The known package
    # directories are read-only fallbacks; all new intermediate files go into this copy.
    spec = json.loads((ROOT / 'Playtest/Host/obj/project.assets.json').read_bytes())
    config = ET.Element('configuration')
    ET.SubElement(ET.SubElement(config, 'packageSources'), 'clear')
    fallback = ET.SubElement(config, 'fallbackPackageFolders')
    ET.SubElement(fallback, 'clear')
    for i, folder in enumerate(spec['packageFolders']):
        ET.SubElement(fallback, 'add', key=f'local{i}', value=folder)
    ET.ElementTree(config).write(root / 'NuGet.Config')
    cache = root / 'scratch'
    cache.mkdir()
    env = dict(os.environ, DOTNET_CLI_HOME=str(cache), TMP=str(cache), TEMP=str(cache),
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_NOLOGO='1',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
               NUGET_SCRATCH=str(cache / 'nuget-tmp'),
               NUGET_PACKAGES=str(cache / 'packages'), NUGET_HTTP_CACHE_PATH=str(cache / 'http'))
    subprocess.run(['node', 'Playtest/build.mjs', '--stage=PackageQA'], cwd=root, env=env, check=True)
    subprocess.run(['dotnet', 'publish', 'Playtest/Host', '-c', 'Release', '-r', 'win-x64',
                    '--self-contained', 'true', '-p:PublishSingleFile=true',
                    '-p:EnableCompressionInSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
                    '-p:DebugType=None', '-p:IsTransformWebConfigDisabled=true', '-p:NuGetAudit=false',
                    '-p:UseSharedCompilation=false', '-p:RestoreConfigFile=' + str(root / 'NuGet.Config'),
                    '--disable-build-servers', '-o', app, '-nologo'], cwd=root, env=env, check=True)


def verify(root, app, unity):
    out = root / 'Archives'
    command = [sys.executable, '-B', 'Tools/package.py', 'both', '--flight-dir', app, '--output', out]
    subprocess.run(command, cwd=root, check=True)
    zips = {edition: out / f'SolarCutthroats-{edition}.zip' for edition in ('Flight', 'Unity')}
    first = {edition: package.sha(path) for edition, path in zips.items()}
    subprocess.run(command, cwd=root, check=True)
    for edition, path in zips.items():
        if first[edition] != package.sha(path):
            raise ValueError('Non-reproducible ZIP: ' + edition)
        with ZipFile(path) as archive:
            rows = archive.read('SHA256SUMS.txt').decode().splitlines()
            names = [row.split('  ', 1)[1] for row in rows]
            if archive.namelist() != sorted(set(names)) + ['SHA256SUMS.txt'] or len(names) != len(set(names)):
                raise ValueError('Duplicate, unsigned or unsorted entries: ' + edition)
            for row in rows:
                digest, name = row.split('  ', 1)
                with archive.open(name) as stream:
                    if digest != hashlib.file_digest(stream, 'sha256').hexdigest():
                        raise ValueError('Wrong checksum: ' + name)
            if edition == 'Unity':
                if set(names) != unity:
                    raise ValueError('Unexpected Unity source inventory: ' + str(set(names) ^ unity))
            else:
                web = 'Builds/Playtest/Flight/'
                assets = {name.removeprefix(web) for name in names if name.startswith(web)}
                if len(assets) != 75 or assets != package.expected():
                    raise ValueError('Incomplete Flight assets')
                if archive.read(web + 'mark.svg') != (root / 'Art/Insignia/framed.svg').read_bytes():
                    raise ValueError('Wrong Flight insignia')
                archive.extractall(root / 'Unpacked')
                cmd = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
                run = subprocess.run([cmd, '/d', '/c', r'.\CHECK.cmd', '/here'], cwd=root / 'Unpacked',
                                     text=True, capture_output=True, timeout=60)
                print(run.stdout, end='')
                if run.returncode not in (0, 4) or f'SHA-256: {len(names)} files match' not in run.stdout:
                    raise ValueError('Extracted Flight preflight failed: ' + run.stderr)


if __name__ == '__main__':
    if os.name != 'nt':
        raise SystemExit('Requires Windows x64 and the existing offline Flight toolchain')
    with tempfile.TemporaryDirectory(dir=HERE, prefix='Release smoke ') as temp:
        work = Path(temp)
        folder = work / 'Evidence/Builds/Stage-PackageQA'
        source = snapshot(work)
        publish(work, folder)
        verify(work, folder, source)
    print('PASS: both ZIPs reproduced, verified and removed. No player was launched.')
