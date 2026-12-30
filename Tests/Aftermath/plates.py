"""Run both original Wreckage contracts in a private tree, using installed references only."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=ROOT/'Evidence/Aftermath'
sys.path.insert(0,str(ROOT/'Tests/NativeLifetime'))
import run as native


def main():
    OUT.mkdir(exist_ok=True)
    target = ROOT/'Tests/Wreckage'
    src = native.SRC
    with tempfile.TemporaryDirectory(dir=OUT) as temp:
        work=Path(temp)
        sdk, home = native.run(['--list-sdks'],work).splitlines()[-1].rstrip(']').split(' [')
        csc = Path(home)/sdk/'Roslyn/bincore/csc.dll'
        packs = Path(home).parent/'packs/Microsoft.NETCore.App.Ref'
        refs = max(packs.glob('8.*'),key=lambda p:tuple(map(int,p.name.split('.'))))/'ref/net8.0'
        files = [*sorted((src/'Simulation').glob('*.cs')),src/'Art/Compartment.cs',src/'Rendering/Finish.cs',
                 src/'Client/StageKit.cs',src/'Client/Wreckage.cs',target/'Contract.cs']
        libs = [*sorted(refs.glob('*.dll')),*sorted(native.LIBS.glob('Unity*.dll'))]
        rsp=['-nologo','-nostdlib+','-optimize+','-warnaserror+','-out:Wreckage.dll',
             *[f'-r:"{x}"' for x in libs],*[f'"{x}"' for x in files]]
        (work/'compile.rsp').write_text('\n'.join(rsp))
        native.run([csc,'-noconfig','@compile.rsp'],work)
        shutil.copyfile(native.CORE,work/native.CORE.name)
        config={'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
        (work/'Wreckage.runtimeconfig.json').write_text(json.dumps(config))
        js=work/'Tests/Wreckage';(js/'obj').mkdir(parents=True)
        result=native.run(['Wreckage.dll'],work);print(result,flush=True)
        code=(target/'lifecycle.mjs').read_text().replace('../../Playtest/',(ROOT/'Playtest').as_uri()+'/')
        (js/'lifecycle.mjs').write_text(code,encoding='utf-8')
        subprocess.run(['node',js/'lifecycle.mjs'],cwd=work,check=True,env=dict(os.environ,TMP=temp,TEMP=temp,TMPDIR=temp))
        for label in ('managed','lifecycle'):
            shutil.copyfile(work/'Evidence/Wreckage'/(label+'.json'),OUT/('plates-'+label+'.json'))


if __name__=='__main__':main()
