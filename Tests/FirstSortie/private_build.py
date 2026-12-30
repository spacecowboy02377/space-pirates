"""Snapshot the current Flight code into this run, build offline, never edit shared inputs."""
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PATCH = HERE / 'FirstSortie.patch'


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def command(args, directory, env, log, data=None):
    run = subprocess.run(args, cwd=directory, env=env, input=data, stdout=subprocess.PIPE,
                         stderr=subprocess.STDOUT, timeout=110)
    with log.open('ab') as stream:
        stream.write(run.stdout)
    if run.returncode:
        print(run.stdout.decode('utf-8', errors='replace')[-2800:])
        run.check_returncode()


def prepare(work, app, env, report, version):
    assert version in ('current','candidate') and work.parent.parent == ROOT / 'Evidence/FirstSortie'
    code = work / 'clone'
    patterns = ['Playtest/Host/*.cs', 'Playtest/Host/*.csproj', 'Playtest/src/*.js',
                'Playtest/src/index.html', 'Playtest/src/style.css', 'Art/Insignia/SolarCutthroats.ico',
                'Unity/Assets/Scripts/Simulation/*.cs', 'Unity/Assets/Scripts/Session/*.cs',
                'Art/Anchors/fleet.json', 'Tools/Heraldry/catalog.mjs', 'Unity/Assets/Resources/HullPortraits/*.png']
    files = [p.relative_to(ROOT) for pat in patterns for p in ROOT.glob(pat)]
    for rel in files:
        (code / rel).parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(ROOT / rel, code / rel)
    before = {p.as_posix():digest(code/p) for p in sorted(files)}
    report['inputSha256'] = before
    for name in ['global.json','NuGet.Config']:
        shutil.copyfile(HERE.parent / 'RouteAdvice' / name, code / name)
    env.update(DOTNET_CLI_HOME=str(work / 'home'), DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_NOLOGO='1',
               NUGET_PACKAGES=str(work / 'packages'), NUGET_HTTP_CACHE_PATH=str(work / 'tmp/http'),
               NUGET_SCRATCH=str(work / 'tmp'), MSBUILDDISABLENODEREUSE='1')
    log = work.parent / 'build.log'
    if version == 'candidate':
        report['patchSha256'] = digest(PATCH)
        command([shutil.which('patch'), '-p1', '--fuzz=0', '--batch', '--forward'],code,env,log,PATCH.read_bytes())
    report['changed'] = {f:digest(code/f) for f,b in before.items() if b!=digest(code/f)}
    if version == 'candidate':
        assert report['changed']
    command(['dotnet', 'build', 'Playtest/Host/Cutthroats.csproj', '-c', 'Release',
             '--configfile', 'NuGet.Config', '--disable-build-servers', '-p:Offline=true',
             '-p:UseSharedCompilation=false', '-p:NuGetAudit=false', '-o', str(app)], code,env,log)
    stock = work / 'stock/Flight'
    shutil.copytree(stock, app/'Flight', ignore=shutil.ignore_patterns('index.html','style.css','flight.js','pcm.js'))
    for name in ('index.html','style.css'):
        shutil.copyfile(code / 'Playtest/src' / name, app / 'Flight' / name)
    command(['node',str(HERE / 'bundle.mjs')],code,env,log)
    report['dllSha256'] = digest(app / 'SolarCutthroats.dll')
    report['snapshotStable'] = before == {f:digest(ROOT/f) for f in before}
    print(version, 'build; edits:', ', '.join(report['changed']) or 'none', flush=True)
