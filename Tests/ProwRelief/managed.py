"""No restore, project files, network or editor. Roslyn + recording mesh doubles."""
import gzip, json, re, subprocess, os, sys
from pathlib import Path
from bench import INPUT, OUT, emit, fresh, invoke

def installed(kind,match):
    for row in reversed(subprocess.check_output(['dotnet','--list-'+kind],text=True).splitlines()):
        hit=re.fullmatch(match+r'(8\.0\.\d+) \[(.+)\]',row)
        if hit:return hit[1],Path(hit[2])/hit[1]
    raise RuntimeError('missing local .NET 8 '+kind)

def compile_app(folder,sources,key):
    sdk=installed('sdks','')[1];version,runtime=installed('runtimes',r'Microsoft\.NETCore\.App ')
    config={'runtimeOptions':{'tfm':'net8.0','framework':{'name':'Microsoft.NETCore.App','version':version}}}
    emit(folder/(key+'.runtimeconfig.json'),json.dumps(config).encode())
    refs=['-r:'+str(runtime/f'System.{name}.dll') for name in ('Private.CoreLib','Runtime','Collections','Console','Linq','Text.Json','Memory')]
    invoke(folder,'dotnet',sdk/'Roslyn/bincore/csc.dll','-nologo','-noconfig','-nostdlib','-langversion:9','-out:'+key+'.dll',*refs,*sources)

def execute(folder,key,*args,cwd=None):
    env=dict(os.environ,TEMP=str(folder),TMP=str(folder),TMPDIR=str(folder),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    return subprocess.check_output(['dotnet',folder/(key+'.dll'),*args],cwd=cwd or folder,env=env)

def traces():
    # Keep the production tracer's Fire(), including its actual wound/receipt test.
    # 24 has no bow crest; its original CLI therefore skips the bow. Include it here.
    dest=OUT/'trace';dest.mkdir()
    base=(INPUT/'Tests/CrestSafety/Trace.cs').read_text(encoding='utf-8')
    orig=base.replace('foreach(int id in new[]{2,5,10,24})','foreach(int id in new[]{24})').replace(' || (end>0 && id==24)','')
    marker='    static void Main('
    grid='''    static void Main(){
        foreach (int side in new[]{0,-38,38})
            for(int i=0;i<64;i++) for(int j=0;j<48;j++) {
                var goal=new V(-5+(i+.5f)*10/64,(j+.5f)*7.5f/48,19);
                Fire(24,"grid",new V(side,0,110),Room.Helm,-1,4,Area.Bow,goal);
            }
    }
}
'''
    sim=sorted((INPUT/'Unity/Assets/Scripts/Simulation').glob('*.cs'))
    for key,src in [('ordinary',orig),('held',base[:base.index(marker)]+grid)]:
        cs=dest/(key+'.cs');emit(cs,src.encode());compile_app(dest,[*sim,cs],key)
        rows=execute(dest,key,INPUT/'Art/Anchors/fleet.json')
        emit(dest/(key+'.jsonl.gz'),gzip.compress(rows,mtime=0));print(key,len(rows.splitlines()),flush=True)

def load(label,both=False):
    dst=fresh(label);folder=dst/('managed-both' if both else 'managed');folder.mkdir()
    code=(INPUT/'Art/Shipyard/Tests/LoaderContract.cs').read_text(encoding='utf-8')
    # Pin the one hull under test, but keep the production cache, hierarchy and UV checks.
    code=code.replace('new[]{2,5,10,24}','new[]{24}').replace('Resources.reads==4','Resources.reads==1')
    if both:
        # Only stage this design in the private Build's Resources mirror. No
        # file is ever written into the real Assets or global Resources tree.
        far=(dst/'Art/ShipLOD/Fleet/24.bytes').read_bytes()
        emit(dst/'Unity/Assets/Resources/FleetLOD/24.bytes',far)
        code=code.replace('foreach(int d in new[]{24})','foreach(bool far in new[]{false,true}) foreach(int d in new[]{24})')
        code=code.replace('FleetMesh.Create(d)','FleetMesh.Create(d,far)').replace('Resources.reads==1','Resources.reads==2')
        code=code.replace('faces>50000 && renderers<65','(far ? (faces==11880 && renderers==16) : (faces>50000 && renderers==45))')
    cs=folder/'LoaderContract.cs';emit(cs,code.encode());compile_app(folder,[INPUT/'Unity/Assets/Scripts/Art/FleetMesh.cs',cs],'Contract')
    out=execute(folder,'Contract',cwd=dst);emit(folder/'result.txt',out);print(out.decode())
if __name__=='__main__':
    if sys.argv[1]=='traces':traces()
    else:load(sys.argv[1],'--both' in sys.argv)
