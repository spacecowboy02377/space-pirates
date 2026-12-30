"""Run the two real assemblies without launching either client. No restore or downloads."""
import json
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]


def dotnet(kind,prefix=''):
    lines=subprocess.check_output(['dotnet','--list-'+kind],text=True).splitlines()
    for line in reversed(lines):
        found=re.fullmatch(prefix+r'(\d+\.\d+\.\d+) \[(.*)\]',line)
        if found:
            return Path(found[2])/found[1]
    raise RuntimeError('No installed .NET '+kind)


def run():
    source=ROOT/'Unity/Assets/Scripts/Art/StallSigns.cs'
    assert source.is_file(),'The market has no Unity trade signs'
    sdk=dotnet('sdks');runtime=dotnet('runtimes',r'Microsoft\.NETCore\.App ')
    with TemporaryDirectory(dir=HERE) as d:
        temp=Path(d)
        (temp/'Contract.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{
            'tfm':'net'+runtime.name.rsplit('.',1)[0],
            'framework':{'name':'Microsoft.NETCore.App','version':runtime.name}}}))
        references=['Private.CoreLib','Runtime','Collections','IO.Compression','Memory']
        subprocess.run(['dotnet',sdk/'Roslyn/bincore/csc.dll','-nologo','-nostdlib','-noconfig',
                        '-langversion:9','-warnaserror+','-out:Contract.dll',
                        *['-r:'+str(runtime/('System.'+s+'.dll')) for s in references],
                        source,HERE/'Contract.cs'],cwd=temp,check=True)
        recording=temp/'mesh.bin'
        subprocess.run(['dotnet','Contract.dll',recording],cwd=temp,check=True)
        subprocess.run(['node',HERE/'check.mjs',recording],cwd=temp,check=True)


if __name__=='__main__':
    run()
