"""Run from the project root. Evidence stays under a new, non-overwritten label."""
from base import ROOT, HERE, check,stage,verify
import os,sys,subprocess,json

def run(out,tag,command,expected=None,branch='trial'):
    env=dict(os.environ,PYTHONUTF8='1',RIVEN_RUN=out.name,RIVEN_BRANCH=branch)
    proc=subprocess.run(command,cwd=ROOT,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    text=proc.stdout.decode('utf-8',errors='replace');(out/(tag+'.log')).write_bytes(proc.stdout)
    if expected is not None:
        assert proc.returncode!=0 and expected in text, text
        print('RED',tag,expected,flush=True)
    else:
        if proc.returncode:raise SystemExit(text)
        print('PASS',tag,flush=True)

if __name__=='__main__':
    out=check(sys.argv[1]);plan=sys.argv[2:] or ['stage','red','green','regress','verify']
    node=['node','--no-warnings','--experimental-loader=./Tests/RivenHull/overlay.mjs']
    py=[sys.executable,'-B'];test=[*node,'Tests/RivenHull/contract.mjs']
    managed=[*py,'Tests/RivenHull/managed.py',out.name]
    if 'stage' in plan:stage(out,True)
    if 'red' in plan:
        run(out,'01-flat-web',test,'A split should reveal a real cavity',branch='base')
        run(out,'02-flat-managed',[*managed,'base','--quick'],'Craft.Draw: the four exposed ends',branch='base')
    if 'green' in plan:
        run(out,'03-web',test)
        run(out,'04-managed',[*managed,'trial'])
        run(out,'04b-registration',[*node,'Tests/RivenHull/register.mjs'])
    if 'regress' in plan:
        run(out,'05-pivots',[*node,'--test','Tests/LeanScene/current.test.mjs','Tests/Aftermath/flight.mjs'])
        run(out,'06-tiers',[*node,'Tests/SceneShift/flight.mjs'])
        run(out,'07-fit',[*node,'Tests/FittedFleet/replay.mjs'])
    if 'verify' in plan:verify(out)
