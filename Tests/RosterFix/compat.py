"""Check the companion selector changes without touching any shared tests, obj/bin or reports."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from run import ROOT, OUT, NET, SCRIPTS, digest, latest


def main():
    baseline = '--baseline' in sys.argv
    fixtures = '--fixtures' in sys.argv and not baseline
    output = OUT/('compat-source' if baseline else 'compat-fixtures' if fixtures else 'selectors')
    output.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='compat-',dir=OUT) as d:
        work = Path(d)
        env = dict(os.environ, TMP=d, TEMP=d, TMPDIR=d, DOTNET_CLI_HOME=d, DOTNET_PROCESSOR_COUNT='2',
                   DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_NOLOGO='1',
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
        status = {}
        def run(name,*cmd):
            p = subprocess.run(cmd, cwd=work, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                               encoding='utf8', timeout=360)
            (output/(name+'.log')).write_text(p.stdout,encoding='utf8')
            print(name,p.returncode,(p.stdout[:600] if p.returncode else ''),flush=True)
            status[name] = p.returncode
            return not p.returncode

        def copy(source):
            path = source.relative_to(ROOT)
            (work/path).parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(source,work/path)

        suites = ['Session','Convoy','WatchAudit','ClaimRace','BridgeDeck','RoutePlan','RouteAdvice','WorldSoak']
        for area in ['Session','Simulation','Network','Client']:
            for file in (ROOT/SCRIPTS/area).glob('*.cs'):copy(file)
        for name in suites+['KeyParity','Nameplates','NativeLayout','Parallax']:
            for file in (ROOT/'Tests'/name).iterdir():
                if file.suffix in {'.cs','.py','.mjs','.csproj','.json'}:copy(file)
        for item in ['Tests/HelmPause/Program.cs','Tests/RadioWatch/Lab.cs',
                     'Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs',
                     'Playtest/Host/Bridge.cs','Playtest/package.json','README.md','Docs/Field-guide.md']:
            copy(ROOT/item)
        for item in (ROOT/'Playtest/src').iterdir():
            if item.is_file():copy(item)
        for font in ('ibm-plex-mono','barlow-condensed','cinzel'):
            weight = 400 if font=='ibm-plex-mono' else 600
            copy(ROOT/f'Playtest/node_modules/@fontsource/{font}/files/{font}-latin-{weight}-normal.woff2')
        three=Path('Playtest/node_modules/three')
        for item in ['package.json','build/three.module.js','build/three.core.js']:copy(ROOT/three/item)
        shutil.copytree(ROOT/three/'examples/jsm',work/three/'examples/jsm')
        selectors=OUT/'selectors.patch'
        targets=[line[6:] for line in selectors.read_text('utf8').splitlines() if line.startswith('+++ b/')]
        for item in targets:copy(ROOT/item)
        for name in ([] if baseline else ['roster','selectors']+(['fixtures'] if fixtures else [])):
            patch=OUT/(name+'.patch')
            if subprocess.run(['git','apply','-R','--check',patch],cwd=work,stderr=subprocess.DEVNULL).returncode:
                if not run(name,'git','apply',patch):return 1
        for item in ([] if baseline or fixtures else targets):
            if item.endswith('.mjs'):run(item.replace('/','-'),'node','--check',item)
        refs = ['-r:'+str(p) for p in latest(NET/'packs/Microsoft.NETCore.App.Ref','ref/net8.0').glob('*.dll')]
        compiler = latest(NET/'sdk','Roslyn/bincore')/'csc.dll'
        rules = [p.relative_to(work) for area in ['Simulation','Session'] for p in (work/SCRIPTS/area).glob('*.cs') if p.name!='Direct.cs']
        rules.append(SCRIPTS/'Network/VoicePacket.cs')
        hashes={p.as_posix():digest(work/p) for p in rules+[Path(t) for t in targets+['Tests/Convoy/Match.cs','Tests/Nameplates/check.py']]}
        for suite in (['Convoy'] if baseline or fixtures else suites):
            files=[p.relative_to(work) for p in (work/'Tests'/suite).glob('*.cs')]
            if not run(suite+'-compile','dotnet',compiler,'-nologo','-noconfig','-nostdlib+','-optimize+',
                       '-warnaserror+','-out:'+suite+'.dll',*refs,*rules,*files):continue
            if suite=='WorldSoak':continue # Full single-CPU soak is a separate parent gate.
            (work/(suite+'.runtimeconfig.json')).write_text(json.dumps({'runtimeOptions':{'tfm':'net8.0',
                'framework':{'name':'Microsoft.NETCore.App','version':'8.0.0'}}}),encoding='ascii')
            run(suite,'dotnet',suite+'.dll',*(['fleet-bot','fleet-human'] if suite=='WatchAudit' else []))
        if fixtures:
            if run('NativeLayout',sys.executable,'-B','Tests/NativeLayout/check.py'):
                shutil.copyfile(work/'Evidence/NativeLayout/actual.json',output/'NativeLayout.json')
                run('typefit',sys.executable,'-B','Tests/NativeLayout/typefit.py')
        else:
            run('Nameplates',sys.executable,'-B','Tests/Nameplates/check.py')
        if not baseline and not fixtures:
            run('KeyParity','node','Tests/KeyParity/run.mjs')
            run('Parallax','node','Tests/Parallax/run.mjs')
        (output/'summary.json').write_text(json.dumps({'sha256':hashes,'results':status},indent=2)+'\n', encoding='utf8')
        return int(any(status.values()))


if __name__=='__main__':
    raise SystemExit(main())
