"""Compare Flight 04.3 against the complete, reviewed Flight 04.2 release.

Use --staged before copying ZIPs to Milestones; --host also checks a prior EXE
rebuild. The separate strict notices and clean kit checks still apply.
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
from release import ROOT, HOST, JS, SCRIPTS, SHARED, edition, delta, sha, need, paths, web, host

REFERENCE = ROOT/'Evidence/Release042/Release.json'
DIGEST = 'e74ffaa555df03bd79fb0666f2320149fc543a59b5556e32c5aa376224ac760e'
WEB = {'Playtest/src/flight.js', 'Playtest/src/hud.js'}
NATIVE = SHARED | {SCRIPTS+'Client/CanvasHud.cs'}
GUIDE = {'Docs/Field-guide.md'}
ADDED = {'Tests/TriggerGuard/'+n for n in (
    'README.md','Trial.cs','TriggerGuard.csproj','check.py','click.mjs','trace.py')}


def rebuild(work, kits, inventories, reference, exe):
    previous, current = inventories
    modules = 'Playtest/node_modules/three'
    shutil.copytree(ROOT/modules,work/modules)
    with ZipFile(kits[1]) as kit:
        for name in current[2]:
            if (name.startswith(('Playtest/src/','Playtest/Host/','Unity/Assets/Resources/HullPortraits/',
                                 SCRIPTS+'Session/',SCRIPTS+'Simulation/',SCRIPTS+'Network/')) or
                    name in {'Playtest/package.json','Playtest/package-lock.json','Art/Insignia/SolarCutthroats.ico',
                             'Tools/Heraldry/catalog.mjs','Art/Anchors/fleet.json'}):
                kit.extract(name,work)
    fresh = web(work,current[0])
    with ZipFile(kits[0]) as kit:
        for name in WEB | SHARED:
            kit.extract(name,work)
    prior = web(work,previous[0])
    graph, restored = fresh.pop('graph'), prior.pop('graph')
    need(prior == reference['current'] and restored == reference['graph'], 'Rollback graph, compiler or builds differ')
    need(graph.keys() == restored.keys(), 'Changed module inventory')
    for name in graph:
        need(graph[name]['imports'] == restored[name]['imports'], 'Changed import edges: '+name)
    changed = {name for name in graph if graph[name] != restored[name]}
    need(changed == {s.removeprefix('Playtest/') for s in WEB}, ('Unexpected source changes',changed))
    need(prior['esbuild'] == fresh['esbuild'], 'Compiler changed')
    for build in ('retail','readable'):
        need(fresh[build]['pcm.js'] == prior[build]['pcm.js'], 'Voice worklet changed')
    print('PASS',len(graph),'modules, all import edges, retail bundles and readable rollback. Changed:',sorted(changed))
    print('Rebuilt 04.3 flight.js:',fresh['retail']['flight.js'])
    if exe:
        prior['host'] = host(work,previous[0])
        print('PASS restoring only Instruments and Panels rebuilt the 04.2 Windows host')
    return dict(prior=prior,current=fresh,graph=graph,reviewedGraph=DIGEST)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--host',action='store_true')
    cli.add_argument('--staged',action='store_true')
    cli.add_argument('--report',type=Path,help='new JSON file, never overwrite')
    opt = cli.parse_args()
    need(sha(REFERENCE) == DIGEST, 'Unapproved baseline')
    reference = json.loads(REFERENCE.read_bytes())
    previous = paths('04-2')
    need(list(map(sha,previous)) == reference['archives'], '04.2 archives differ')
    current = paths('04-3') if not opt.staged else [ROOT/n for n in (
        'Evidence/Packages/Release043/SolarCutthroats-Flight.zip','Evidence/Packages/Release043/SolarCutthroats-Unity.zip',
        'Evidence/Release043/Source/Solar-Cutthroats-developer.zip')]
    a,b = edition(previous),edition(current)
    diffs = {'flight':delta(a[0],b[0],GUIDE|{HOST,JS}),
             'unity':delta(a[1],b[1],GUIDE|NATIVE),
             'kit':delta(a[2],b[2],GUIDE|NATIVE|WEB|{'START-HERE.md','Tools/developer_kit.py'},ADDED)}
    with tempfile.TemporaryDirectory(dir=HERE,prefix='rollback-') as scratch:
        report = rebuild(Path(scratch),(previous[2],current[2]),(a,b),reference,opt.host)
    report.update(diffs=diffs,archives=list(map(sha,current)))
    if opt.report:
        with opt.report.open('x',encoding='utf8',newline='\n') as target:
            json.dump(report,target,indent=2,sort_keys=True)
            target.write('\n')
    print('PASS six archives; unchanged simulation, network, artwork, audio and notices')


if __name__=='__main__':
    main()
