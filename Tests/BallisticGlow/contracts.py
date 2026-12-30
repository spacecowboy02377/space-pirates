"""Run the existing Salvos contract in scratch. No writes to Tests/Salvos, art or stages."""
import hashlib
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
src = root/'Tests/Salvos'
scratch = Path(os.environ['TMPDIR']).resolve()
assert ('SalvoSight' in str(scratch) or 'BallisticGlow' in str(scratch)) and not scratch.is_relative_to(root)
run = scratch/sys.argv[1]
assert run.parent == scratch and run.name not in ('.','..')
work = run/'Tests/Salvos'
play = root/'Playtest'
refs = src/'bin/Release/net8.0'

def command(*args):
    print('>',*args,flush=True)
    subprocess.run(args,check=True,cwd=run)

def cpu():
    work.mkdir(exist_ok=False,parents=True)
    (work/'obj').mkdir()
    (run/'Art/Anchors').mkdir(parents=True)
    shutil.copyfile(root/'Art/Anchors/fleet.json',run/'Art/Anchors/fleet.json')
    engine=run/'managed/UnityEngine'
    engine.mkdir(parents=True)
    for dll in refs.glob('UnityEngine.*.dll'):
        shutil.copyfile(dll,engine/dll.name)
    shutil.copyfile(src/'Check.csproj',work/'Check.csproj')
    check=(src/'Check.cs').read_text()
    # The old stress fixture accelerated only the personal cooldown, before postReady existed.
    # Accelerate the mount timer too, *only* in this disposable 96-shot fixture. No gate edits.
    if 's.postReady' not in check:
        old='gun.delay=s.special=0;s.ammo=70;'
        assert check.count(old)==1
        check=check.replace(old,old+'s.postReady[slot]=0;')
        print('Scratch Stress() only: clear the per-mount cooldown alongside hand delay and ammo.',flush=True)
    (work/'Check.cs').write_text(check)
    command('dotnet','build','Tests/Salvos/Check.csproj','-c','Release','--disable-build-servers',
            '--artifacts-path',str(run/'artifacts'),'-v:q','-p:UseAppHost=false','-p:UseSharedCompilation=false',
            '-p:Managed='+str(engine.parent),'-p:Refs='+str(refs),'-p:Scripts='+str(root/'Unity/Assets/Scripts'))
    command('dotnet','artifacts/bin/Check/release_net8.0/Check.dll')
    (work/'check.mjs').write_text((src/'check.mjs').read_text().replace('../../Playtest/',play.as_uri()+'/'))
    command('node','Tests/Salvos/check.mjs')

def render():
    # The historical colour gate used Chrome's default WebGL adapter. The software
    # rasteriser is optional for diagnosis; do not relax the strict pixel threshold.
    text=(src/'render.mjs').read_text().replace('../../Playtest/', play.as_uri()+'/')
    text=text.replace("join(root,'Playtest/node_modules')",repr((play/'node_modules').as_posix()))
    text=text.replace('join(root,dir,file)',f'join({root.as_posix()!r},dir,file)')
    flags=['--host-resolver-rules=MAP * ~NOTFOUND','--disable-component-update','--disable-gpu-shader-disk-cache']
    if '--software' in sys.argv:
        flags.extend(['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'])
    text=text.replace("args:['--enable-webgl'",f"args:[{','.join(map(repr,flags))},'--enable-webgl'")
    text=text.replace("serviceWorkers:'block'", "serviceWorkers:'block',offline:true,permissions:[]")
    assert 'offline:true' in text and '--host-resolver-rules' in text
    (work/'render.mjs').write_text(text)
    studio=(src/'studio.js').read_text().replace('../../Playtest/',play.as_posix()+'/')
    if '--reference' in sys.argv:
        saved=root/'Evidence/FleetPerf/reference-src/salvos.js'
        baseline=json.loads((root/'Evidence/SalvoSight/capture.json').read_bytes())['inputs']['src/salvos.js']
        assert hashlib.sha256(saved.read_bytes()).hexdigest()==baseline
        current=(play/'src/salvos.js').as_posix()
        assert studio.count(current)==1
        studio=studio.replace(current,saved.as_posix())
    (work/'studio.js').write_text(studio)
    shutil.copyfile(src/'pixels.py',work/'pixels.py')
    command('node','Tests/Salvos/render.mjs')
    command(sys.executable,'-B','Tests/Salvos/pixels.py')

if __name__=='__main__':
    if '--render-only' not in sys.argv:cpu()
    if '--cpu-only' not in sys.argv:render()
