"""Audit the two complete releases. Restoring just the listed inputs must recreate 04.3.

Use --trial for the first clean-room build, --staged for the release candidate,
and neither for the numbered archives. --host needs the cached Windows SDK packs.
"""
import argparse
import json
from pathlib import Path
import shutil
import sys
import tempfile
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent/'Release042'))
from release import ROOT, APP, HOST, JS, SCRIPTS, edition, delta, sha, need, paths, web, host

REFERENCE = ROOT/'Evidence/Release043/Release.json'
DIGEST = 'f01373924f9b772d718f17866c0c2398dae1a1dfb748fa500b6d6a4e706cebf0'
WEB = {'Playtest/src/flight.js', 'Playtest/src/stage.js'}
LAYOUT = {'index.html','style.css'}
GAME = {SCRIPTS+p+'.cs' for p in (
    'Session/Direct','Session/Explain','Session/GameSession','Session/Instruments','Session/Telemetry',
    'Simulation/Exchange','Simulation/Guns','Network/Wire')}
NATIVE = GAME | {SCRIPTS+'Client/CanvasHud.cs', SCRIPTS+'Client/OrbitalStage.cs'}
LAMPS = SCRIPTS+'Client/CabinLighting.cs'
SERVER = 'Playtest/Host/Harbour.cs'
HOST_PROGRAM = 'Playtest/Host/Program.cs'
DOCS = {'README.md','Docs/Architecture.md','Docs/Field-guide.md','Docs/Private-match.html'}
BUILD = {'START-HERE.md','Tests/Session/DeckChecks.cs','Tests/SourceKit/check.py','Tools/Preflight/CHECK.cmd',
         'Tools/developer_kit.py','Tools/package.py'}
NEW = ({SERVER, LAMPS, 'Tools/Harbour/HOST.cmd'} |
       {'Tests/Harbour/'+s for s in 'Harbour.csproj Match.cs Tcp.cs NuGet.Config global.json party.mjs'.split()} |
       {'Tests/RedWatch/'+s for s in 'Watch.cs Watch.csproj aa-test.mjs browser.mjs'.split()})


def archives(trial, staged):
    if trial:
        root = ROOT/'Evidence/Harbour/Preflight A'
        dest, kit = root/'Game/Builds', root/'Developer.zip'
    elif staged:
        dest = ROOT/'Evidence/Packages/Release044'
        kit = ROOT/'Evidence/Release044/Source/Solar-Cutthroats-developer.zip'
    else:
        return paths('04-4')
    return [dest/'SolarCutthroats-Flight.zip', dest/'SolarCutthroats-Unity.zip', kit]


def changes(before, after):
    f,u,k = after
    report = {
        'flight':delta(before[0], f, DOCS | {HOST, JS, 'CHECK.cmd'} | {APP+'Flight/'+s for s in LAYOUT}, {'HOST.cmd'}),
        'unity':delta(before[1], u, DOCS | NATIVE, {LAMPS}),
        'kit':delta(before[2], k, DOCS | WEB | NATIVE | BUILD | {HOST_PROGRAM} |
                    {'Playtest/src/'+s for s in LAYOUT}, NEW),
    }
    for name in DOCS:
        need(k[name]==f[name]==u[name], 'Inconsistent documentation: '+name)
    for tool, name in [('Preflight','CHECK.cmd'), ('Harbour','HOST.cmd')]:
        need(k[f'Tools/{tool}/{name}']==f[name], 'Different launcher bytes: '+name)
    return report


def rebuild(work, kits, before, after, reference, exe):
    compiled = {}
    modules = 'Playtest/node_modules/three'
    shutil.copytree(ROOT/modules,work/modules)
    with ZipFile(kits[1]) as kit:
        for name in after[2]:
            if (name.startswith(('Playtest/src/','Playtest/Host/','Unity/Assets/Resources/HullPortraits/',
                                 SCRIPTS+'Session/', SCRIPTS+'Simulation/', SCRIPTS+'Network/')) or
                    name in {'Playtest/package.json','Playtest/package-lock.json','Art/Insignia/SolarCutthroats.ico',
                             'Tools/Heraldry/catalog.mjs','Art/Anchors/fleet.json'}):
                kit.extract(name,work)
    fresh = web(work,after[0])
    if exe:
        compiled['current'] = host(work, after[0])
        # Never pick up an incremental compile or a leftover single-file bundle.
        for path in ('build','empty','Playtest/Host/obj','Playtest/Host/bin'):
            shutil.rmtree(work/path)
    with ZipFile(kits[0]) as kit:
        for name in WEB | GAME | {HOST_PROGRAM}:
            kit.extract(name,work)
    (work/SERVER).unlink()
    prior = web(work,before[0])
    graph, restored = fresh.pop('graph'), prior.pop('graph')
    need(prior == reference['current'] and restored == reference['graph'], 'Earlier JS, import graph or compiler changed')
    need(graph.keys() == restored.keys(), 'Changed module inventory')
    for name in graph:
        need(graph[name]['imports'] == restored[name]['imports'], 'Changed import edges: '+name)
    changed = {name for name in graph if graph[name] != restored[name]}
    need(changed == {s.removeprefix('Playtest/') for s in WEB}, ('Unexpected bundled changes',changed))
    need(prior['esbuild'] == fresh['esbuild'], 'Compiler changed')
    for build in ('retail','readable'):
        need(fresh[build]['pcm.js'] == prior[build]['pcm.js'], 'Voice worklet changed')
    print('PASS',len(graph),'JS inputs, every import edge, readable and retail rollback; changed:',sorted(changed))
    print('Rebuilt 04.4 flight.js:',fresh['retail']['flight.js'])
    if exe:
        compiled['prior'] = host(work, before[0])
        print('PASS rebuilt both Windows hosts from source; reverted only listed host inputs')
    return dict(prior=prior,current=fresh,graph=graph,reviewedGraph=DIGEST,executables=compiled)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--host',action='store_true')
    choice = cli.add_mutually_exclusive_group()
    choice.add_argument('--trial',action='store_true')
    choice.add_argument('--staged',action='store_true')
    cli.add_argument('--report',type=Path,help='unused report path')
    opt = cli.parse_args()
    need(sha(REFERENCE)==DIGEST, 'Unapproved baseline')
    reference = json.loads(REFERENCE.read_bytes())
    previous = paths('04-3')
    need(list(map(sha,previous)) == reference['archives'], '04.3 archives differ')
    current = archives(opt.trial, opt.staged)
    a,b = edition(previous),edition(current)
    diffs = changes(a,b)
    with tempfile.TemporaryDirectory(dir=HERE, prefix='audit-') as scratch:
        report = rebuild(Path(scratch),(previous[2], current[2]),a,b,reference,opt.host)
    report.update(diffs=diffs,archives=list(map(sha,current)))
    if opt.report:
        with opt.report.open('x', encoding='utf8', newline='\n') as dst:
            json.dump(report,dst,indent=2,sort_keys=True)
            dst.write('\n')
    print('PASS six archives: exact approved changes, unchanged ships, surfaces, third-party code and notices')


if __name__=='__main__':
    main()
