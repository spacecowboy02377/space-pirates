"""D3D11/managed checks on private copies, no Unity process, import, project build or downloads."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import os
import re
import subprocess as sp
import sys
import numpy as np
from fixture import TEST, ROOT, OUT, UNITY, archive, sha

sys.path.insert(0,str(ROOT/'Tools/Rendering'))
import check_shaders as dx

DATA=dx.EDITOR/'Data'
SDK=DATA/'Resources/PackageManager/BuiltInPackages'
LIB=ROOT/'Tests/UnityCompile/bin/Release/netstandard2.1'
STAGE='Unity/Assets/Scripts/Client/OrbitalStage.cs'
SHADER='Unity/Assets/Resources/OceanGlass.shader'
FLIGHT='Playtest/src/orrery.js'
PATCH=TEST/'OceanGlass.diff'


def one(pattern, text):
    val,=re.findall(pattern,text,re.S)
    return val


def inspect(code):
    asm=dx.disassemble(code)
    return {'bytes':len(code),'samples':len(re.findall(r'^\s*sample\w*\(',asm,re.M)),
            'slots':int(one(r'Approximately (\d+) instruction slots',asm)),'sha256':sha(code)}


def probe(program, vector):
    name,=re.findall(r'#pragma fragment (\w+)',program)
    def f(x):return f'{float(x):.11f}'
    def v(vec):return 'float3('+','.join(map(f,vec))+')'
    if program:
        args=','.join([v(vector['base']),f(vector['city']),v(vector['normal']),v(vector['eye']),v(vector['key']),f(vector['rough'])])
        program=program.replace('#pragma fragment '+name,'#pragma fragment ReadFinish')+f'\nfloat4 ReadFinish():SV_Target {{ return float4(OceanFinish({args}),0.,1.); }}\n'
        binary=dx._compile(program,'fold',SDK,('DECALS_OFF','PROBE_VOLUMES_OFF'))['ReadFinish']
        asm=dx.disassemble(binary)
        return list(map(float,one(r'mov o0.xyzw, l\(([^)]+)\)',asm).split(',')))[:2]


def prepare(tmp, control, live=False):
    with archive('Unity',UNITY) as pack:
        names=[p.relative_to(ROOT).as_posix() for p in (ROOT/'Unity/Assets/Scripts').rglob('*.cs')] if live else pack.namelist()
        for n in names:
            if not re.fullmatch(r'Unity/Assets/Scripts/(?:[a-zA-Z0-9_]+/)*[a-zA-Z0-9_]+\.cs',n):continue
            p=tmp/n;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes((ROOT/n).read_bytes() if live else pack.read(n))
    before=(tmp/STAGE).read_bytes()
    if not control:
        assert re.findall(r'^\+\+\+ b/(.*)$',PATCH.read_text(),re.M)==[FLIGHT,STAGE,SHADER]
        (tmp/FLIGHT).parent.mkdir(parents=True)
        (tmp/FLIGHT).write_bytes((ROOT/FLIGHT).read_bytes())
        cmd=['git','apply','--no-index','--whitespace=error']
        sp.run(cmd+['--check',PATCH],cwd=tmp,check=True)
        sp.run(cmd+[PATCH],cwd=tmp,check=True)
        assert (tmp/SHADER).is_file() and (tmp/STAGE).read_bytes()!=before
        return one(r'HLSLPROGRAM(.*?)ENDHLSL',(tmp/SHADER).read_text())
    return None


def check_finish(program, tests):
    rows=[]
    for row in tests:
        q=row['input']
        val=probe(program,q) if program else [q['rough'],1.0]
        rows.append(dict(row,dx=val))
        np.testing.assert_allclose(val,row['gl'],atol=3e-5,rtol=0,err_msg=row['name'])
    return rows


def managed(tmp,editor,live=False):
    managed=DATA/('Managed/UnityEngine' if editor else 'PlaybackEngines/windowsstandalonesupport/Variations/win64_player_nondevelopment_mono/Data/Managed')
    refs=sorted((DATA/'NetStandard').rglob('*.dll'))+sorted(managed.glob('Unity*.dll'))+sorted(LIB.glob('Unity*.dll'))
    files=sorted((tmp/'Unity/Assets/Scripts').rglob('*.cs'))
    if live:
        expected=sorted((ROOT/'Unity/Assets/Scripts').rglob('*.cs'))
        assert [p.relative_to(tmp) for p in files]==[p.relative_to(ROOT) for p in expected]
    else:assert len(files)==64
    defines='UNITY_2022_3;UNITY_STANDALONE_WIN;UNITY_5_3_OR_NEWER;UNITY_STANDALONE;UNITY_64;ENABLE_MONO;ENABLE_LEGACY_INPUT_MANAGER'
    if editor:defines+=';UNITY_EDITOR;UNITY_EDITOR_WIN'
    target='Assembly-CSharp.dll'
    flags=['/nologo','/nostdlib+','/target:library','/langversion:9.0','/warnaserror+','/deterministic+',f'/define:{defines}',f'/out:{target}']
    rsp=tmp/'test.rsp'
    rsp.write_text('\n'.join(flags+[f'/r:"{p}"' for p in refs]+[f'"{p}"' for p in files]),encoding='utf-8-sig')
    sp.run([DATA/'NetCoreRuntime/dotnet.exe',DATA/'DotNetSdkRoslyn/csc.dll','/noconfig','@test.rsp'],cwd=tmp,check=True,timeout=60)
    return {'files':len(files),'references':len(refs),'bytes':(tmp/target).stat().st_size,'target':'editor' if editor else 'standalone'}


def main():
    control='--control' in sys.argv
    tests=[{'name':'wet-mirror','input':dict(base=[.0027,.02,.09],city=0,normal=[0,1,0],eye=[-.8,.6,0],key=[.8,.6,0],rough=.7112941),'gl':[.41,0]}]
    if len(sys.argv)>1 and not control:
        label=sys.argv[1];assert re.fullmatch(r'[\w-]+',label)
        ref=OUT/label;tests=json.loads((ref/'probes.json').read_text())
        receipt=json.loads((ref/'receipt.json').read_text());assert receipt['patch']==sha(PATCH.read_bytes())
    with TemporaryDirectory(dir=OUT,prefix='dx-') as folder:
        tmp=Path(folder)
        for k in ('TMP','TEMP','TMPDIR','USERPROFILE','LOCALAPPDATA','APPDATA','HOME','DOTNET_CLI_HOME'):os.environ[k]=folder
        os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',GIT_CONFIG_NOSYSTEM='1',GIT_CONFIG_GLOBAL='NUL')
        program=prepare(tmp,control)
        before=dx.compile_lit('GBuffer','_EMISSIVE_COLOR_MAP')
        report={'baseline':inspect(before['Frag']),'unityZip':UNITY,'programs':{},'targets':[]}
        print('Original HDRP/Lit',report['baseline'])
        if program:
            report['patch']=sha(PATCH.read_bytes());report['shader']=sha((tmp/SHADER).read_bytes())
            report['stage']=sha((tmp/STAGE).read_bytes());report['trial']=sha((tmp/FLIGHT).read_bytes())
            if len(sys.argv)>1:assert report['trial']==receipt['trial']
            report['hdrp']=json.loads((SDK/dx.HDRP/'package.json').read_text(encoding='utf-8-sig'))['version']
            assert report['hdrp']=='14.0.11'
            for keywords in [(),('SHADOWS_SHADOWMASK',),('LIGHT_LAYERS',),('LIGHT_LAYERS','SHADOWS_SHADOWMASK')]:
                codes=dx._compile(program,'glass',SDK,keywords)
                report['programs']['GBuffer '+' '.join(keywords)]={k:inspect(v) for k,v in codes.items()}
            report['litByteIdentical']={}
            for name in ['DepthOnly','MotionVectors','ShadowCaster']:
                stock=dx.compile_lit(name,'_EMISSIVE_COLOR_MAP')
                proposed=dx.compile_lit(name,'_EMISSIVE_COLOR_MAP _DISABLE_SSR')
                assert stock==proposed, name+' shader code changed when disabling SSR'
                report['litByteIdentical'][name]=sorted(proposed)
                report['programs'][name]={k:inspect(v) for k,v in proposed.items()}
            print('Candidate HDRP/Lit',report['programs']['GBuffer ']['Frag'])
            for editor in (False,True): report['targets'].append(managed(tmp,editor))
            live=tmp/'live';assert prepare(live,False,True)==program
            report['liveStage']=sha((live/STAGE).read_bytes())
            report['liveTargets']=[managed(live,editor,True) for editor in (False,True)]
            report['liveSource']={p.relative_to(live).as_posix():sha(p.read_bytes()) for p in sorted((live/'Unity/Assets/Scripts').rglob('*.cs'))}
            print(report['targets'])
        report['probes']=check_finish(program,tests)
        report['maxError']=max(abs(d-g) for a in report['probes'] for d,g in zip(a['dx'],a['gl']))
        print('OK',len(tests),'roughness/night probes, max abs diff',report['maxError'])
        if len(sys.argv)>1 and not control:(ref/'unity.json').write_text(json.dumps(report,indent=2)+'\n')


if __name__=='__main__':main()
