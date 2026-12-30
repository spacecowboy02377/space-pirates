"""Compile the experiment alone against the already staged managed assembly; no restore."""
import argparse, gzip, hashlib, json, os, shutil, subprocess, tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/Breakup'

def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def capture(stage):
    OUT.mkdir(exist_ok=True, parents=True)
    assembly = stage / 'SolarCutthroats.dll'
    manifest = json.loads((stage/'flight-build.json').read_bytes())
    assert sha(stage/'Flight/flight.js') == manifest['flight.js']
    with tempfile.TemporaryDirectory(dir=OUT) as temp:
        work = Path(temp)
        env = dict(os.environ, TEMP=temp, TMP=temp, TMPDIR=temp, DOTNET_CLI_HOME=temp,
                   DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_EnableDiagnostics='0',
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_PROCESSOR_COUNT='2')
        def run(*args):
            return subprocess.check_output(args, cwd=work, env=env, stderr=subprocess.STDOUT).decode('utf-8-sig')
        sdk, base = run('dotnet','--list-sdks').splitlines()[-1].split(' [')
        base = Path(base.rstrip(']'))
        csc = base / sdk / 'Roslyn/bincore/csc.dll'
        refs = max((base.parent/'packs/Microsoft.NETCore.App.Ref').glob('8.*'), key=lambda p: tuple(map(int,p.name.split('.'))))/'ref/net8.0'
        shutil.copyfile(assembly, work/assembly.name)
        rsp = ['-nologo','-target:exe','-out:Breakup.dll','-r:SolarCutthroats.dll',
               *(f'-r:"{p}"' for p in refs.glob('*.dll')), f'"{HERE / "Trace.cs"}"']
        (work/'probe.rsp').write_text('\n'.join(rsp),encoding='utf-8')
        try:
            run('dotnet',csc,'-noconfig','@probe.rsp')
            def record():
                log = run('dotnet','exec','--runtimeconfig',stage/'SolarCutthroats.runtimeconfig.json', 'Breakup.dll')
                return (work/'tape.jsonl').read_bytes(),log
            tape, log = record()
            assert record() == (tape,log), 'non-deterministic managed inputs'
        except subprocess.CalledProcessError as exc:
            raise SystemExit(exc.output.decode('utf-8','replace'))
        print(log)
        (OUT/'trace.txt').write_text(log,encoding='utf-8')
        assert sha(assembly) == sha(work/assembly.name)
        (OUT/'tape.jsonl.gz').write_bytes(gzip.compress(tape,mtime=0))
        metadata = {'stage':stage.relative_to(ROOT).as_posix(),'dll':sha(assembly),'js':manifest['flight.js'],
                    'fixture':sha(HERE/'Trace.cs'),'gzip':sha(OUT/'tape.jsonl.gz'),'rows':len(tape.splitlines())}
        (OUT/'managed.json').write_text(json.dumps(metadata,indent=2))
        print(metadata)

if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--stage',default='Stage-P')
    mode = p.add_mutually_exclusive_group()
    mode.add_argument('--managed',action='store_true')
    mode.add_argument('--audit',action='store_true',help='check captured evidence, no browser or recompilation')
    p.add_argument('--strict',action='store_true',help='enforce proposed continuity gates as well as capture integrity')
    p.add_argument('--current',action='store_true',help='replay the original tape with current Flight source in Evidence/Aftermath/WebGL')
    a = p.parse_args()
    if a.current and a.managed:
        p.error('--current reuses the original managed trace; do not regenerate it')
    assert Path(a.stage).name == a.stage and a.stage.startswith('Stage-')
    dest = ROOT/'Evidence/Aftermath/WebGL' if a.current else OUT
    env = dict(os.environ,BREAKUP_CURRENT=str(int(a.current)),BREAKUP_STRICT=str(int(a.strict)))
    if not a.audit and not a.current:
        capture(ROOT / 'Evidence/Builds' / a.stage)
    if not a.managed and not a.audit:
        for script in ['render.mjs','contacts.mjs','reentry.mjs']:
            subprocess.run(['node',HERE/script],cwd=ROOT,env=env,check=True)
    if not a.managed:
        audit = subprocess.run(['node','--test',HERE/'audit.test.mjs'],cwd=ROOT,env=env,
                               stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        (dest/('strict.tap' if a.strict else 'audit.tap')).write_bytes(audit.stdout)
        print(audit.stdout.decode('utf-8','replace'))
        raise SystemExit(audit.returncode)
