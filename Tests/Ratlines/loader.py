"""Exercise the installed C# mesh loader against both private SCF2 tiers, no engine or restore."""
from study import *
import subprocess, tempfile, hashlib
sys.path.insert(0,str(ROOT/'Tests/Heraldry'))
from managed import installed


def test():
    with tempfile.TemporaryDirectory(dir=OUT) as path:
        work=Path(path)
        for k in ('TMP','TEMP','TMPDIR','DOTNET_CLI_HOME','NUGET_PACKAGES'):
            os.environ[k]=str(work)
        os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1')
        _,sdk=installed('sdks','');version,runtime=installed('runtimes',r'Microsoft\.NETCore\.App ')
        refs=('Private.CoreLib','Runtime','Collections','Console','Linq','Memory')
        cfg={'runtimeOptions':{'tfm':'net'+version.rsplit('.',1)[0],'framework':{'name':'Microsoft.NETCore.App','version':version}}}
        (work/'Probe.runtimeconfig.json').write_text(json.dumps(cfg))
        source=ROOT/'Unity/Assets/Scripts/Art/FleetMesh.cs'; stubs=ROOT/'Art/Shipyard/Tests/LoaderContract.cs'
        subprocess.run(['dotnet',sdk/'Roslyn/bincore/csc.dll','-nologo','-noconfig','-nostdlib','-langversion:9',
                        '-main:RatlinesLoader','-out:Probe.dll',*['-r:'+str(runtime/f'System.{r}.dll') for r in refs],
                        source,stubs,HERE/'Loader.cs'],cwd=work,check=True)
        rows=subprocess.check_output(['dotnet',work/'Probe.dll'],cwd=LAB,text=True).splitlines()
    expected=[]
    for key in ANCHORS:
        for level in ('near','far'):
            parts=parts_at(LAB,key,level=='far'); tri=sum(len(r[-1]) for r in parts)
            expected.append(f'{key} {level} {len(parts)} {tri} {len(cloth(parts))}')
    assert rows==expected,(rows,expected)
    print(*rows,sep='\n')
    (OUT/'loader.json').write_text(json.dumps(dict(source=hashlib.sha256(source.read_bytes()).hexdigest(),rows=rows),indent=1)+'\n')


if __name__=='__main__':test()
