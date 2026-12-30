"""Logged offline acceptance from the project root, with all generated output under Evidence/Ratlines."""
from prepare import HERE,ROOT,OUT,LAB,RIG,PATCH,SHA,prepare
import argparse,subprocess,json,sys,os


def run(cwd,argv,tag,negative=False):
    cmd=[str(x) for x in argv];path=OUT/'logs'/(tag+'.log')
    result=subprocess.run(cmd,cwd=cwd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    path.write_bytes(result.stdout)
    print(tag,result.returncode,'(expected RED)' if negative else '',flush=True)
    if negative:
        assert result.returncode!=0 and b'load-bearing cores miss' in result.stdout,path
    else:
        if result.returncode:print(result.stdout.decode('utf-8',errors='replace'))
        result.check_returncode()


def check_sources():
    manifest=json.loads((LAB/'ratlines-inputs.json').read_bytes())
    for path,hash in manifest.items():
        assert SHA(ROOT/path)==hash, f'Integration drift: {path}. Recreate a fresh isolated baseline first.'
        if path!=RIG.as_posix():assert SHA(LAB/path)==hash,path
    for row in json.loads((ROOT/'Art/Locked/approved.json').read_bytes()).values():
        for name,sha in row['files'].items(): assert SHA(ROOT/'Art/Locked'/name)==sha,name
    run(ROOT,['git','apply','--check',PATCH],'patch-forward')
    run(LAB,['git','apply','--check','-R',PATCH],'patch-reverse')


def run_all(args):
    assert PATCH.is_file()
    if not LAB.exists():
        if not args.build: raise SystemExit('No private bench; run with --build.')
        prepare()
    assert LAB.resolve()==ROOT.resolve()/'Evidence/Ratlines/bench'
    (OUT/'logs').mkdir(exist_ok=True)
    envroot=str(OUT);os.environ.update(TMPDIR=envroot,TEMP=envroot,TMP=envroot,PYTHONDONTWRITEBYTECODE='1')
    check_sources();py=[sys.executable,'-B']
    def lab(tag,*argv):run(LAB,py+list(argv),tag)
    def local(tag,name,*extra,negative=False):run(ROOT,[*py,HERE/(name+'.py'),*extra],tag,negative)
    if args.build:
        lab('near-build','Art/Shipyard/build.py');lab('far-build','Tools/ShipLOD/build.py')
        lab('lod-proof','Tests/ShipLOD/proof.py');lab('private-stage','Tools/ShipLOD/Stage.py')
    lab('anchors','Tools/Anchors/export.py','--check')
    for name in ('art','forge','delivery'):
        lab(name,'-m','unittest','discover','-s','Art/Shipyard','-p',f'test_{name}.py','-v')
    lab('lod','-m','unittest','discover','-s','Tests/ShipLOD','-v')
    lab('private-stage-check','Tools/ShipLOD/Stage.py','--check')
    local('loader','loader')
    if args.build or not (OUT/'traces.json.gz').is_file():local('trace','trace')
    for name,opts in [('near',[]),('far',['--far'])]:
        local(name+'-control','study','--before',*opts,negative=True)
        local(name+'-proposal','study',*opts)
        local(name+'-safety','safety',*opts)
    local('joints','joints');local('aim','aim')
    run(ROOT,['node','--no-warnings',HERE/'replay.mjs'],'flight')
    if args.build or args.images:
        local('distance','distance');local('render','render');local('paths','paths')
    local('receipt','receipt')
    check_sources()
    print('Offline acceptance passed',SHA(PATCH))


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--build',action='store_true',help='Bake private near/far, stage there, refresh physical shots and all plates.')
    cli.add_argument('--images',action='store_true',help='Repeat the direct comparisons and 3x3 study plates, without rebaking.')
    run_all(cli.parse_args())
