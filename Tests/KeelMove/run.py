"""Replay live walking inputs, or a deliberately reversed private control."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/KeelMove'  # Historical paired proof, read by proof.py.
INTEGRATED = OUT / 'integrated'
SRC = Path('Unity/Assets/Scripts')
SESSION = SRC / 'Session/GameSession.cs'
K = Path('Tests/KeyParity')


def replace(text, old, new):
    assert text.count(old) == 1, 'Changed source seam: ' + old
    return text.replace(old, new)


def sub(text, begin, end):
    at = text.index(begin)
    return text[at:text.index(end, at)]


def write(path, text):
    path.write_text(text, encoding='utf-8', newline='\n')


def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def stage(dest):
    # Use private copies for the existing SDK 8 / csc-only, in-memory controller lab.
    files = [Path(p) for p in ('Docs/Field-guide.md', 'README.md', 'Playtest/Host/Bridge.cs',
             'Tests/HelmPause/Program.cs', 'Tests/RadioWatch/Lab.cs')]
    for rel in [SRC / d for d in ('Simulation', 'Session', 'Network', 'Client')] + [K, Path('Playtest/src')]:
        files.extend(p.relative_to(ROOT) for p in (ROOT/rel).iterdir() if p.suffix in {'.cs','.js','.html','.mjs'})
    for rel in files:
        (dest/rel).parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(ROOT/rel, dest/rel)
    hashes = {p.as_posix():digest(dest/p) for p in files}
    # Resolve Three and the renderer graph from the existing Playtest install, not a copy of node_modules.
    web = dest/K/'web.mjs'
    write(web, web.read_text('utf-8').replace("from '../../Playtest/", "from '"+(ROOT/'Playtest').as_uri()+'/'))
    return hashes


def reverse(dest, mode):
    # Change one sign decision in the disposable session, never the game or the tests.
    old,new = {
        'keel': ('k=o.k,x=-o.x,y=o.y,z=o.z', 'k=o.k,x=o.x,y=o.y,z=o.z'),
        'cabin': ('o.x==0||h.room!=Room.Underbelly',
                  'o.x==0||(h.room!=Room.Underbelly&&h.room!=Room.Cabin)'),
        'guest': ('State.Act(seat.id,ShipAxes(seat.hand,o))', 'State.Act(seat.id,o)'),
    }[mode]
    path = dest/SESSION
    write(path, replace(path.read_bytes().decode('utf-8'),old,new))


def link_walk(dest):
    lab = dest/K
    camera = (dest/SRC/'Client/OrbitalStage.cs').read_text('utf-8')
    assert 'Quaternion.LookRotation(at-position,up)' in camera
    walk = sub(camera, 'var pivot=p.room==Room.Market?', '}else if((p.room==Room.Gun')
    local = sub(camera, 'var local=new Vector3(p.x,inside||port?', 'var actor=item.transform;')
    duel = sub(camera, 'static void DuelFrame(', 'void FrameCamera(')
    # UnityEngine.Vector3 -> the game's V. The adapter only translates equivalent vector operations.
    walk = replace(walk, '-pivot.up', 'pivot.up*(-1)')
    duel = duel.replace('.normalized', '.Unit()')
    template = (HERE/'Camera.cs.in').read_text('utf-8')
    write(lab/'WalkLens.cs', template.replace('/*WALK*/',walk).replace('/*LOCAL*/',local).replace('/*DUEL*/',duel))
    fixtures = lab/'Fixtures.cs'
    write(fixtures, replace(fixtures.read_text('utf-8'), 'case "combat":case "broadside":break;', '''case "combat":case "broadside":break;
            case "left":case "right":
                Require(w.Hit(s,Area.Keel,10,0,new V(kind=="left"?3.2f:-3.2f,-4,0))!=null,"keel hit");break;'''))
    replay = lab/'Replay.cs'
    # Project the player's displayed snapshot, not host truth during the guest delay.
    write(replay, replace(replay.read_text('utf-8'), 'press=string.Join', '''
            screen=flight==null?null:WalkLens.Measure(player.State,player.Self,u),
            cabin=WalkLens.Cabin(W,h,s),handId=h.id,hullHp=s.hull,
            site=W.holes.FirstOrDefault(b=>b.ship==s.id&&b.zone==Area.Keel),
            press=string.Join'''))
    web = lab/'web.mjs'
    source = replace(web.read_text('utf-8'), 'local(){return {hidden:',
                     'local(){return {screen:observeWalk(scene,camera,T,RealOcean),hidden:')
    write(web, "import {observeWalk} from './lens.mjs';\n" + source)
    runner = lab/'run.mjs'
    source = replace(runner.read_text('utf-8'), 'view.feed(prev.packet);',
                     "if(id.startsWith('camera.manual.'))c.tape=[prev.packet];view.feed(prev.packet);")
    write(runner,replace(source,'if(feed)view.feed(response.packet);',
                         'if(c.tape)c.tape.push(response.packet);if(feed)view.feed(response.packet);'))
    for file in ('lens.mjs','contracts.mjs'):
        shutil.copyfile(HERE/file, lab/file)


def main():
    args = argparse.ArgumentParser(description=__doc__)
    variant = args.add_mutually_exclusive_group()
    variant.add_argument('--patch',action='store_true',help='apply candidate only to disposable copy')
    variant.add_argument('--reverse',choices=('keel','cabin','guest'),help='negative control; expect exit 1')
    args.add_argument('--suite',action='store_true',help='run unmodified KeyParity contracts in the same private lab')
    args.add_argument('--name',choices=('before','after','current','parity','parity-base'))
    opt = args.parse_args()
    if opt.reverse and (opt.name or opt.suite):
        args.error('--reverse is a named KeelMove control, not a suite or custom result')
    INTEGRATED.mkdir(parents=True,exist_ok=True)
    name = 'reverse-'+opt.reverse if opt.reverse else opt.name or ('parity' if opt.suite else 'after' if opt.patch else 'current')
    with tempfile.TemporaryDirectory(prefix='lab-',dir=INTEGRATED) as folder:
        dest = Path(folder)
        env = dict(os.environ,TMP=folder,TEMP=folder,TMPDIR=folder,DOTNET_CLI_HOME=folder,
                   DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',GIT_CEILING_DIRECTORIES=str(dest.parent))
        hashes = stage(dest)
        patch = HERE/'candidate.patch'
        if opt.patch:
            for flags in (['--check'],[]):
                subprocess.run(['git','apply',*flags,str(patch)],cwd=dest,env=env,check=True)
        if opt.reverse:
            reverse(dest,opt.reverse)
        if not opt.suite:
            link_walk(dest)
        proc = subprocess.run(['node','run.mjs'],cwd=dest/K,env=env)
        result = dest/'Evidence/KeyParity/results.json'
        if not result.exists():
            raise RuntimeError('Replay did not finish')
        data = json.loads(result.read_text('utf-8'))
        for p in hashes.keys() & data['hashes'].keys():
            if not opt.suite and p==(K/'contracts.mjs').as_posix():
                continue  # This source is replaced by the KeelMove contracts, not run.
            assert hashes[p]==digest(ROOT/p), f'{p} changed during replay; rerun'
        data['baseSession'] = hashes[SESSION.as_posix()]
        data['reverse'] = opt.reverse
        data['patch'] = digest(patch) if opt.patch else None
        assert data['hashes'][SESSION.as_posix()] == digest(dest/SESSION)
        assert proc.returncode == int(bool(data['failures']))
        write(INTEGRATED/(name+'.json'),json.dumps(data,separators=(',',':'),ensure_ascii=False)+'\n')
        for failure in data['failures'][:4]:
            print(str(failure)[:400])
        return proc.returncode


if __name__ == '__main__':
    raise SystemExit(main())
