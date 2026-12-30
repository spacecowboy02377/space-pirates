"""Compare two complete releases. Roll the WebGL client back to 04.4 in a disposable build.

Use --staged before promotion; --host requires locally cached win-x64 packs.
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

REFERENCE = ROOT/'Evidence/Release044/Release.json'
DIGEST = '7849eff16b31b841eb38bdd5175fed5ed80261606616d203c797ecae587db697'
WEB = {'Playtest/src/'+s+'.js' for s in 'assets berth livery lodes placards ships stage stall-signs'.split()}
ADDED_JS = {'Playtest/src/eclipse.js', 'Playtest/src/gallery.js'}
NATIVE = {SCRIPTS+p+'.cs' for p in (
    'Art/Compartment','Art/FleetMesh','Client/CabinLighting','Client/CombatArt','Client/OrbitalStage',
    'Client/Placards','Client/StageKit','Client/TacticalDisplay','Rendering/LightRig')}
GALLERY = SCRIPTS+'Client/Gallery.cs'
DOCS = {'README.md','Docs/Architecture.md','Docs/Field-guide.md'}
BUILD = {'START-HERE.md','Art/Shipyard/quarter.py','Tests/SourceKit/check.py',
         'Tools/developer_kit.py','Tools/Rendering/verify.py','Tests/Heraldry/Contract.cs'}
TESTS = {
    'Umbra': 'Circuit.cs Circuit.csproj global.json NuGet.Config sun.mjs voyage.mjs',
    'Binnacle': 'Party.cs Party.csproj global.json NuGet.Config deck.mjs party.mjs range.mjs',
    'Sextant': 'scope.mjs visibility.mjs twins.mjs', 'DeckShade': 'bench.mjs',
    'Fitout': 'FitoutChecks.csproj Program.cs Battery.cs Cabin.cs Geometry.cs Views.cs Weather.cs',
}
NEW = ADDED_JS | {GALLERY,'Art/Shipyard/cutaway.py'} | {
    'Tests/'+key+'/'+file for key, files in TESTS.items() for file in files.split()}


def archives(staged):
    if not staged:
        return paths('04-5')
    dest = ROOT/'Evidence/Packages/Release045'
    kit = ROOT/'Evidence/Release045/Source/Solar-Cutthroats-developer.zip'
    return [dest/'SolarCutthroats-Flight.zip', dest/'SolarCutthroats-Unity.zip', kit]


def changes(before, after):
    f,u,k = after
    report = {
        'flight':delta(before[0], f, DOCS | {JS, APP+'Flight/hull/deck.json'}),
        'unity':delta(before[1], u, DOCS | NATIVE, {GALLERY}),
        'kit':delta(before[2], k, DOCS | WEB | NATIVE | BUILD, NEW),
    }
    for name in DOCS:
        need(k[name]==f[name]==u[name], 'Inconsistent documentation: '+name)
    for tool, name in [('Preflight','CHECK.cmd'), ('Harbour','HOST.cmd')]:
        need(k[f'Tools/{tool}/{name}']==f[name], 'Different launcher bytes: '+name)
    return report


def imports(graph, restored):
    # Prior dependencies and virtual portraits remain ordered and byte-identical.
    diff = {s.removeprefix('Playtest/') for s in WEB | ADDED_JS}
    need(graph.keys() == restored.keys() | {'src/gallery.js','src/eclipse.js'}, 'Module inventory')
    need(diff=={n for n,g in graph.items() if g!=restored.get(n)}, 'Changed bundled inputs')
    def edge(name):
        three = name=='three'
        return dict(kind='import-statement',original=name if three else './'+name,
                    path='node_modules/three/build/three.module.js' if three else 'src/'+name)
    expected = {name:list(record['imports']) for name,record in restored.items()}
    portraits = dict(path='<define:__HULL_PORTRAITS__>',kind='import-statement',external=True)
    expected['src/eclipse.js'] = [edge('three'),edge('firmament.js'),edge('globe-pose.js'),portraits]
    expected['src/gallery.js'] = [edge('three'),portraits]
    expected['src/stage.js'].insert(10,edge('gallery.js'))
    for name in ['assets','berth','livery','lodes','stall-signs']:
        expected[f'src/{name}.js'].insert(3 if name=='assets' else 1,edge('eclipse.js'))
    for name, edges in expected.items():
        need(graph[name]['imports']==edges, 'Changed import edges: '+name)
    print('PASS',len(graph),'JS inputs, all dependencies and edges, two local modules, rollback to 04.4')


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
        need(compiled['current']==before[0][HOST]==reference['executables']['current'], 'Host drift')
        print('PASS unchanged host, compiled from new kit and matched to both releases')
    with ZipFile(kits[0]) as kit:
        for name in WEB:
            kit.extract(name,work)
    for name in ADDED_JS:
        (work/name).unlink()
    prior = web(work,before[0])
    graph, restored = fresh.pop('graph'), prior.pop('graph')
    need(prior==reference['current'] and restored==reference['graph'], 'Baseline rollback')
    imports(graph, restored)
    need(prior['esbuild']==fresh['esbuild'], 'Compiler changed')
    for build in ('retail','readable'):
        need(fresh[build]['pcm.js']==prior[build]['pcm.js'], 'Voice worklet changed')
    print('Rebuilt 04.5 flight.js:',fresh['retail']['flight.js'])
    return dict(prior=prior,current=fresh,graph=graph,reviewedGraph=DIGEST,executables=compiled)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--host',action='store_true')
    cli.add_argument('--staged',action='store_true')
    cli.add_argument('--report',type=Path,help='unused report path')
    opt = cli.parse_args()
    need(sha(REFERENCE)==DIGEST, 'Unapproved baseline')
    reference = json.loads(REFERENCE.read_bytes())
    previous = paths('04-4')
    need(list(map(sha,previous)) == reference['archives'], '04.4 archives differ')
    current = archives(opt.staged)
    a,b = edition(previous),edition(current)
    diffs = changes(a,b)
    with tempfile.TemporaryDirectory(dir=HERE, prefix='audit-') as scratch:
        report = rebuild(Path(scratch),(previous[2], current[2]),a,b,reference,opt.host)
    report.update(diffs=diffs,archives=list(map(sha,current)))
    if opt.report:
        with opt.report.open('x', encoding='utf8', newline='\n') as dst:
            json.dump(report,dst,indent=2,sort_keys=True)
            dst.write('\n')
    print('PASS six archives: exact approved changes, unchanged fleet hulls, surfaces, third-party code and notices')


if __name__=='__main__':
    main()