"""Offline Flight replica. Output, SDK home and the extracted runtime live only in work."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from xml.etree import ElementTree as ET
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/Portability'
STAGE = ROOT / 'Evidence/Builds/Stage-O'
EXE = 'SolarCutthroats.exe'
CMD = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
sys.path.insert(0, str(ROOT / 'Tools'))
import package


def environment(work):
    assert work.parent == OUT and work.resolve() == work
    env = {k: v for k, v in os.environ.items() if k.upper() in {
        'SYSTEMROOT', 'WINDIR', 'COMSPEC', 'PROGRAMFILES', 'PROGRAMFILES(X86)',
        'PROGRAMW6432', 'PROCESSOR_ARCHITECTURE', 'NUMBER_OF_PROCESSORS', 'PATHEXT', 'PATH', 'OS'}}
    for key, name in {'TEMP':'tmp', 'TMP':'tmp', 'TMPDIR':'tmp', 'APPDATA':'roam',
                      'LOCALAPPDATA':'local', 'USERPROFILE':'home', 'HOME':'home',
                      'DOTNET_CLI_HOME':'cli', 'DOTNET_BUNDLE_EXTRACT_BASE_DIR':'native',
                      'NUGET_PACKAGES':'packages', 'NUGET_SCRATCH':'nuget',
                      'NUGET_HTTP_CACHE_PATH':'http', 'NUGET_PLUGINS_CACHE_PATH':'plugins',
                      'PSModuleAnalysisCachePath':'ps/cache'}.items():
        p = work / name
        (p.parent if key == 'PSModuleAnalysisCachePath' else p).mkdir(exist_ok=True)
        env[key] = str(p)
    env.update(DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
               DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',
               DOTNET_MULTILEVEL_LOOKUP='0', MSBUILDDISABLENODEREUSE='1',
               NUGET_CERT_REVOCATION_MODE='offline', PYTHONDONTWRITEBYTECODE='1',
               POWERSHELL_TELEMETRY_OPTOUT='1', PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD='1')
    return env


def snapshot(work):
    files = set((*package.DOCS, *package.NOTICES, 'PLAY.cmd', 'Tools/Preflight/CHECK.cmd',
                 'Art/Insignia/SolarCutthroats.ico', 'Art/Locked/approved.json',
                 'Art/ShipLOD/metrics.json', 'Playtest/Host/Cutthroats.csproj'))
    for hull in json.loads((ROOT / 'Art/Locked/approved.json').read_bytes()).values():
        files.update('Art/Locked/' + name for name in hull['files'])
    for subdir in ['Playtest/Host', *['Unity/Assets/Scripts/' + key for key in ('Session', 'Simulation', 'Network')]]:
        files.update(f.relative_to(ROOT).as_posix() for f in (ROOT / subdir).glob('*.cs') if f.name != 'ProximityVoice.cs')
    for name in files:
        src = ROOT / name
        assert src.resolve() == src and src.is_relative_to(ROOT) and '..' not in src.parts
        (work / name).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, work / name)
    return {n: package.sha(work / n) for n in sorted(files) if n.endswith(('.cs', '.csproj', '.cmd'))}


def publish(work, env):
    assert work.parent == OUT and work.resolve() == work
    src = snapshot(work)
    cache = Path.home() / '.nuget/packages'
    assert cache.is_dir() and not cache.resolve().drive.startswith('\\\\')
    conf = ET.Element('configuration')
    ET.SubElement(ET.SubElement(conf, 'packageSources'), 'clear')
    fallbacks = ET.SubElement(conf, 'fallbackPackageFolders')
    ET.SubElement(fallbacks, 'clear')
    ET.SubElement(fallbacks, 'add', key='offline', value=str(cache))
    config = work / 'NuGet.Config'
    ET.ElementTree(conf).write(config)
    app = work / 'pub'
    artifacts = work / 'art'
    args = ['dotnet', 'publish', 'Playtest/Host', '-c', 'Release', '-r', 'win-x64',
            '--self-contained', 'true', '-p:PublishSingleFile=true', '-p:EnableCompressionInSingleFile=true',
            '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:DebugType=None', '-p:IsTransformWebConfigDisabled=true',
            '--artifacts-path', str(artifacts), '-p:RestoreConfigFile=' + str(config), '-p:NuGetAudit=false',
            '-p:UseSharedCompilation=false', '--disable-build-servers', '-m:1', '-o', str(app), '-nologo']
    subprocess.run(args, cwd=work, env=env, check=True, timeout=180)
    assets, = (artifacts / 'obj').rglob('project.assets.json')
    restore = json.loads(assets.read_bytes())
    assert not restore['project']['restore'].get('sources')
    # package.runtime_notices expects this layout; only the private snapshot sees the copy.
    obj = work / 'Playtest/Host/obj'
    obj.mkdir(exist_ok=True)
    shutil.copyfile(assets, obj / assets.name)
    for source in package.flight_assets(STAGE) + [STAGE / 'flight-build.json']:
        to = app / source.relative_to(STAGE)
        to.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, to)
    dest = work / 'Flight.zip'
    package.ROOT = work
    try:
        files = package.contents('Flight', app)
        package.archive(dest, files)
    finally:
        package.ROOT = ROOT
    extracted = work / 'Jeu de Zoë 海港'
    with ZipFile(dest) as archive:
        archive.extractall(extracted)
    sums = (extracted / 'SHA256SUMS.txt').read_text().splitlines()
    assert len(sums) == len(files)
    for row in sums:
        digest, name = row.split('  ', 1)
        assert digest == package.sha(extracted / name), name
    info = {'publish': 'Release win-x64 self-contained compressed single-file, native extraction',
            'restoreSources': restore['project']['restore'].get('sources', {}),
            'packages': restore['project']['frameworks']['net8.0']['downloadDependencies'],
            'archiveFilesChecked': len(sums), 'sha256': {'archive': package.sha(dest),
            'exe': package.sha(app / EXE), 'stageOManifest': package.sha(app / 'flight-build.json'),
            'flight.js': package.sha(app / 'Flight/flight.js'), **src}}
    return extracted, info
