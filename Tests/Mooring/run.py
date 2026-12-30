"""Offline only. Use an intact staged player by default, or compare two private source snapshots."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess as sp
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/Mooring'
BUILDS = ROOT / 'Evidence/Builds'
SRC = ROOT / 'Unity/Assets/Scripts'
TRADE = ['dock-permissions-and-neutrality','fire-refreshes-both-locks','no-dock-with-boarding-party',
         'dock-explains-missing-away-team','bounty-renews-port-lock','boarding-ends-port-immunity',
         'spotter-cannot-instantly-dock','empty-bot-escort-can-rearm-at-port','three-stalls-proximity-and-stock',
         'upgrades-price-owner-and-caps','equipment-stays-with-hand-or-hull','gold-quest','iron-quest']


def adjacent(suite,dll,work,env,label):
    commands=[(['dotnet',dll],work)]
    if suite=='TradeAudit':
        commands[0][0].extend(TRADE)  # explicit whitelist: no persistence or transport
    if suite=='Berth':
        commands[0][0].append(str(work))
        commands.append((['node',HERE.parent/'Berth/test.mjs',work],ROOT))
    output=[]
    for cmd,cwd in commands:
        res=sp.run(cmd,cwd=cwd,env=env,stdout=sp.PIPE,stderr=sp.STDOUT)
        message=res.stdout.decode('utf8',errors='replace')
        print(message.encode('ascii','replace').decode(),flush=True)
        output.append(dict(exit=res.returncode,output=message))
        if res.returncode:
            break
    return dict(label=label,summary=dict(findings=int(res.returncode!=0)),runs=output)


def execute(args):
    OUT.mkdir(exist_ok=True, parents=True)
    with TemporaryDirectory(dir=OUT, prefix='offline-') as folder:
        work = Path(folder)
        stage = None
        if not (args.source or args.candidate):
            stages = [p for p in BUILDS.glob('Stage-*') if (p/'SolarCutthroats.dll').is_file()
                      and (p/'flight-build.json').is_file() and re.fullmatch(r'Stage-[A-Za-z0-9_-]+', p.name)]
            if args.stage:
                stages = [p for p in stages if p.name==args.stage]
            if not stages:
                raise RuntimeError('No matching staged player with a Flight manifest')
            stage = max(stages, key=lambda p: (p/'SolarCutthroats.dll').stat().st_mtime_ns)
        label = stage.name if stage else ('candidate' if args.candidate else 'source')
        inputs = {}
        def copy(p, dest):
            data = p.read_bytes()
            inputs[p] = sha256(data).hexdigest()
            (work/dest).parent.mkdir(parents=True,exist_ok=True)
            (work/dest).write_bytes(data)
        for name in ['Client/Berth.cs','Rendering/Finish.cs']:
            copy(SRC/name,name)
        if stage:
            copy(stage/'SolarCutthroats.dll','SolarCutthroats.dll')
            copy(stage/'Flight/flight.js','flight.js')
            expected = json.loads((stage/'flight-build.json').read_bytes())['flight.js']
            if expected != inputs[stage/'Flight/flight.js']:
                raise RuntimeError('Staged client does not match its manifest')
        else:
            for group in ['Session','Simulation']:
                for p in sorted((SRC/group).glob('*.cs')):
                    if p.name!='Direct.cs':
                        copy(p,p.relative_to(SRC))
            copy(ROOT/'Playtest/Host/Bridge.cs','Bridge.cs')
            copy(ROOT/'Playtest/src/hud.js','hud.mjs')
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                   MSBuildEnableWorkloadResolver='false', DOTNET_PROCESSOR_COUNT='2',
                   NUGET_PACKAGES=str(work/'packages'), NUGET_HTTP_CACHE_PATH=str(work/'cache'),
                   TMP=folder,TEMP=folder,TMPDIR=folder,GIT_CEILING_DIRECTORIES=str(OUT))
        if args.candidate:
            copy(HERE/'preview.patch','preview.patch')
            sp.run(['git','apply','--no-index','--whitespace=error','preview.patch'],cwd=work,env=env,check=True)
        for p in [*HERE.glob('*.cs'), HERE/'Mooring.csproj', HERE/'inspect.mjs', HERE/'run.py',
                  HERE/'NuGet.Config', HERE/'global.json', ROOT/'Playtest/src/berth.js']:
            inputs[p]=sha256(p.read_bytes()).hexdigest()
        cmd = ['dotnet','build','Mooring.csproj','--artifacts-path',work/'artifacts','-c','Release',
               '--nologo','--disable-build-servers','--configfile','NuGet.Config',f'-p:Work={work}']
        if args.suite:
            label+='-'+args.suite
            for p in (HERE.parent/args.suite).glob('*.cs'):
                copy(p,'checks/'+p.name)
            if args.suite=='Berth':
                for p in [HERE.parent/'Berth/test.mjs',ROOT/'Art/Anchors/fleet.json']:
                    inputs[p]=sha256(p.read_bytes()).hexdigest()
            cmd.append('-p:Adjacent=true')
        if stage:
            cmd.append(f'-p:Player={work / "SolarCutthroats.dll"}')
        if 'UNITY_MANAGED' in env:
            cmd.append('-p:UnityManaged='+env['UNITY_MANAGED'])
        print('Mooring:',label,flush=True)
        sp.run(cmd,cwd=HERE,env=env,check=True)
        dll=work/'artifacts/bin/Mooring/release/Mooring.dll'
        if args.suite:
            data=adjacent(args.suite,dll,work,env,label)
        else:
            with (work/'frames.ndjson').open('wb') as f:
                sp.run(['dotnet',dll],cwd=work,env=env,stdout=f,check=True)
            data=json.loads(sp.check_output(['node',HERE/'inspect.mjs',label],cwd=work,env=env))
        for p,sha in inputs.items():
            if sha256(p.read_bytes()).hexdigest()!=sha:
                raise RuntimeError(f'Concurrent edit during run: {p}')
        data['inputs']={p.relative_to(ROOT).as_posix():sha for p,sha in inputs.items()}
        path=OUT/(label+'.json')
        path.write_text(json.dumps(data,ensure_ascii=False,indent=1)+'\n',encoding='utf-8')
        print(path, json.dumps(data['summary']))
        return 2 if data['summary']['findings'] else 0


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    mode=ap.add_mutually_exclusive_group()
    mode.add_argument('--stage',help='e.g. Stage-O, default newest staged player')
    mode.add_argument('--source',action='store_true',help='unmodified shared code and Flight source')
    mode.add_argument('--candidate',action='store_true',help='apply preview.patch to disposable copies')
    ap.add_argument('--suite',choices=['Berth','TradeAudit','ShopActions','FirstWatch'],
                    help='run existing offline checks on --source or --candidate instead')
    args=ap.parse_args()
    if args.suite and not (args.source or args.candidate):
        ap.error('--suite needs --source or --candidate')
    raise SystemExit(execute(args))
