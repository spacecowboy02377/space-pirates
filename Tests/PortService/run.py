"""python -B Tests/PortService/run.py [PortService TradeAudit ShipLog Receipts]. No feeds or live services."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import shutil
import subprocess as sp
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'Unity/Assets/Scripts'
OUT = ROOT / 'Evidence/PortService'
SUITES = ('PortService', 'TradeAudit', 'ShipLog', 'Receipts')


def run(args):
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUT, prefix='offline-') as folder:
        work = Path(folder)
        env = dict(os.environ, TMP=folder, TEMP=folder, TMPDIR=folder, DOTNET_CLI_HOME=folder,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_PROCESSOR_COUNT='2',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', MSBuildEnableWorkloadResolver='false',
                   NUGET_PACKAGES=str(work/'packages'), NUGET_HTTP_CACHE_PATH=str(work/'cache'))
        suites = args.suite or SUITES
        files = [p for group in ('Simulation','Session') for p in (SRC/group).glob('*.cs') if p.name!='Direct.cs']
        if 'TradeAudit' in suites:
            files.append(ROOT/'Playtest/Host/Bridge.cs')
        files.extend(p for suite in suites for p in (HERE.parent/suite).glob('*.cs'))
        files.append(HERE.parent/'Mooring/NuGet.Config')
        for suite in suites:
            files.extend(p for p in (HERE.parent/suite).iterdir() if p.suffix in ('.csproj','.json','.Config'))
        if args.preview:
            files.append(HERE/'integration.patch')
        hashes = {p:sha256(p.read_bytes()).hexdigest() for p in files}
        lines = ['Exchange.cs SHA256: '+hashes[SRC/'Simulation/Exchange.cs']]
        if args.preview:
            for path in files:
                copy = work/path.relative_to(ROOT)
                copy.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(path,copy)
            sp.run(['git','apply','--no-index','--whitespace=error',HERE/'integration.patch'],
                   cwd=work,env=env,check=True)
            lines.append('integration.patch SHA256: '+hashes[HERE/'integration.patch'])
        failed = False
        for suite in suites:
            project = (work if args.preview else ROOT)/'Tests'/suite
            print(suite, flush=True)
            sp.run(['dotnet','build',suite+'.csproj','-c','Release','--disable-build-servers',
                    '--artifacts-path',work/'artifacts','--nologo','-v:q'], cwd=project, env=env, check=True)
            dll = work/'artifacts/bin'/suite/'release'/(suite+'.dll')
            flags = ['--ui'] if (args.ui or args.preview) and suite=='PortService' else []
            result = sp.run(['dotnet',dll,*flags], cwd=work, env=env, stdout=sp.PIPE, stderr=sp.STDOUT, encoding='utf-8')
            print(result.stdout.encode('ascii','replace').decode(),end='',flush=True)
            lines.extend(['',suite+f' (exit {result.returncode})',result.stdout.rstrip()])
            failed |= result.returncode != 0
        for path,digest in hashes.items():
            if sha256(path.read_bytes()).hexdigest()!=digest:
                raise RuntimeError('Source changed during run: '+str(path))
        name = '-'.join(suites) if args.suite else 'results'
        if args.preview:
            name = 'preview-'+name
        elif args.ui:
            name = 'ui-'+name
        if failed:
            name += '-failed'
        (OUT/(name+'.txt')).write_text('\n'.join(lines)+'\n',encoding='utf-8')
        return int(failed)


if __name__=='__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('suite',nargs='*')
    parser.add_argument('--ui',action='store_true',help='check Session integration in project source')
    parser.add_argument('--preview',action='store_true',help='apply integration.patch to private copies only, including --ui')
    args = parser.parse_args()
    if set(args.suite)-set(SUITES)-{'PayAudit'}:
        parser.error('Unknown suite')
    raise SystemExit(run(args))
