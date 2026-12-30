"""Check Flight 04.2 against the approved 04.1 client graph and all six archives.

The strict notices audit is independent. No network install, Unity or player launch.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MILESTONES = ROOT/'Builds/Milestones'
sys.path.insert(0, str(ROOT/'Tests/SourceKit'))
from check import compare, inspect, verify_art

GRAPH = ROOT/'Evidence/Fairlead/graph.json'
GRAPH_SHA = 'd9eef269fe4839bfe3c6e556283f74e09f04234a7642c8927b37bf15871483b9'
PRIOR = ('c3a98d1229168e6dafa2d84e4b14c08c75ff4001a4f6cf7fb944b48bf83767df',
         'a931fad7e2c82d87e7f8b458508e39ba61aca53c67538bb269a675b3576d2ce3',
         '8c9fb6347506eaa351ff40b9405c1370a7bf3708bfce8cc36d9dc144981da3a2')
APP = 'Builds/Playtest/'
HOST = APP+'SolarCutthroats.exe'
JS = APP+'Flight/flight.js'
SCRIPTS = 'Unity/Assets/Scripts/'
WEB = {'Playtest/src/flight.js','Playtest/src/berth.js'}
SHARED = {SCRIPTS+'Session/Instruments.cs', SCRIPTS+'Session/Panels.cs'}
C_SHARP = SHARED | {SCRIPTS+'Client/Berth.cs'}
GUIDES = {'Docs/Field-guide.md','Docs/Private-match.html'}
ADDED = ({'Tests/BattleRead/'+n for n in ('README.md','observe.mjs','check.py')} |
         {'Tests/BroadsideCrew/Battle.cs'} |
         {'Tests/GunSignal/'+n for n in ('GunSignal.csproj','README.md','Trial.cs','crew.mjs','check.py')})


def need(ok, detail):
    if not ok:
        raise ValueError(detail)


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def paths(version):
    return [MILESTONES/n.format(version) for n in ('Flight-{}.zip','Unity-{}-source.zip','Solar-Cutthroats-{}-developer.zip')]


def edition(archives):
    f,u,k = map(inspect,archives)
    compare(k,f,u)
    verify_art(k)
    return f,u,k


def delta(a,b,changed,added=frozenset()):
    need(not a.keys()-b.keys(),('removed',a.keys()-b.keys()))
    extra=b.keys()-a.keys()
    need(extra==added,('added',extra^added))
    diff={k for k in a if a[k]!=b[k]}
    need(diff==changed,('changed',diff^changed))
    return {'count':len(b),'changed':sorted(diff),'added':sorted(extra)}


def web(work,inventory):
    raw=subprocess.check_output(['node',HERE/'graph.mjs',work],cwd=ROOT,timeout=80)
    report=json.loads(raw)
    for name,digest in report['retail'].items():
        need(inventory[APP+'Flight/'+name]==digest,'Web release mismatch: '+name)
    return report


def host(work,inventory):
    out=work/'build'
    # Use only locally available SDK packs and cached NuGet files. No new sources.
    feed=work/'empty'
    feed.mkdir()
    args=['dotnet','publish','Playtest/Host','-c','Release','-r','win-x64','--self-contained','true',
          '-p:PublishSingleFile=true','-p:EnableCompressionInSingleFile=true',
          '-p:IncludeNativeLibrariesForSelfExtract=true','-p:DebugType=None',
          '-p:IsTransformWebConfigDisabled=true','-o',str(out),'-nologo','-v:q',
          '-p:NuGetAudit=false','-p:RestoreSources='+str(feed)]
    subprocess.run(args,cwd=work,check=True,timeout=180)
    digest=sha(out/'SolarCutthroats.exe')
    need(digest==inventory[HOST],'Host rebuild differs from reviewed Windows EXE')
    return digest


def rebuild(work,archives,baseline,old,new,exe):
    modules='Playtest/node_modules/three'
    shutil.copytree(ROOT/modules,work/modules)
    with ZipFile(archives[2]) as source:
        for name in new[2]:
            if (name.startswith(('Playtest/src/','Playtest/Host/','Unity/Assets/Resources/HullPortraits/',
                                 SCRIPTS+'Session/',SCRIPTS+'Simulation/',SCRIPTS+'Network/')) or
                    name in {'Playtest/package.json','Playtest/package-lock.json','Art/Insignia/SolarCutthroats.ico',
                             'Tools/Heraldry/catalog.mjs','Art/Anchors/fleet.json'}):
                source.extract(name,work)
    current=web(work,new[0])
    with ZipFile(baseline[2]) as previous:
        for name in WEB | SHARED:
            previous.extract(name,work)
    prior=web(work,old[0])
    need(sha(GRAPH)==GRAPH_SHA,'Unapproved reference graph')
    reference=json.loads(GRAPH.read_bytes())
    need(prior['graph']==reference['current'],'Rollback graph differs from reviewed inputs')
    need(prior['readable']['flight.js']==reference['current_unminified'],'Unminified rollback mismatch')
    left,right=prior.pop('graph'),current.pop('graph')
    need(left.keys()==right.keys(),'Module inventory changed')
    for name in left:
        need(left[name]['imports']==right[name]['imports'],'Import edge changed for '+name)
    changed={name for name in left if left[name]!=right[name]}
    need(changed=={p.removeprefix('Playtest/') for p in WEB},('Changed web sources',changed))
    need(prior['readable']['pcm.js']==current['readable']['pcm.js'],'Worklet changed')
    print('PASS both retail bundles, reviewed rollback graph and unminified rollback; exact PCM worklet')
    print('PASS',len(right),'modules,',len(reference['dependencies']),'external inputs. Only changes:',', '.join(sorted(changed)))
    print('Rebuilt 04.2 flight.js:',current['retail']['flight.js'])
    if exe:
        prior['host']=host(work,old[0])
        print('PASS restoring only the two shared presentation files reproduced the 04.1 EXE')
    return {'prior':prior,'current':current,'graph':right,'reviewedGraph':GRAPH_SHA}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--staged',action='store_true',help='check 04.2 before promotion')
    parser.add_argument('--host',action='store_true',help='also rebuild the Windows 04.1 host with the reference SDK and cache')
    parser.add_argument('--report',type=Path,help='new output file; never overwrite an existing audit')
    args=parser.parse_args()
    baseline=paths('04-1')
    selected=paths('04-2') if not args.staged else [ROOT/n for n in (
        'Evidence/Packages/Release042/SolarCutthroats-Flight.zip','Evidence/Packages/Release042/SolarCutthroats-Unity.zip',
        'Evidence/Release042/Source/Solar-Cutthroats-developer.zip')]
    need(tuple(map(sha,baseline))==PRIOR,'Baseline differs from 04.1')
    old,new=edition(baseline),edition(selected)
    diffs={'flight':delta(old[0],new[0],GUIDES|{HOST,JS}),
           'unity':delta(old[1],new[1],GUIDES|C_SHARP),
           'kit':delta(old[2],new[2],GUIDES|C_SHARP|WEB|{'START-HERE.md','Tools/developer_kit.py'},ADDED)}
    with tempfile.TemporaryDirectory(dir=HERE,prefix='rollback-') as scratch:
        report=rebuild(Path(scratch),selected,baseline,old,new,args.host)
    report.update(diffs=diffs,archives=list(map(sha,selected)))
    if args.report:
        with args.report.open('x',encoding='utf8',newline='\n') as stream:
            json.dump(report,stream,indent=2,sort_keys=True)
            stream.write('\n')
    print('PASS six verified archives; simulation, network, artwork, audio and notices unchanged')


if __name__=='__main__':
    main()
