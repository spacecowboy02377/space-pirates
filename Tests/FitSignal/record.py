"""Cold offline replay in fresh private copies; never edit a shipping tree or prior run."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/FitSignal'
NATIVE = Path('Tests/NativeLayout')
SCRIPTS = Path('Unity/Assets/Scripts')
HUD = SCRIPTS / 'Client/CanvasHud.cs'
VERSIONS = ('current', '04.3', '04.2', '04.1', '04')
# Pre-04.3 had a literal primary key and no held-trigger binding. Restore its
# ORIGINAL recorder byte-for-byte or fail. Never do this to the current audit.
LEGACY = {'Audit.cs':'f125ac92f995773e158938a3070b88a6b3aa73e6279621884055e9f8225bae50',
          'Scenarios.cs':'376ab0034e673d9a416eae59198d71ba9d378bb99ee8a3082e5efe57c1625dc2'}


def need(ok, why):
    if not ok:
        raise AssertionError(why)


def load(path):
    return json.loads(path.read_bytes())


def save(path, data):
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False)+'\n', encoding='utf-8', newline='\n')


def digest(data):
    return sha256(data).hexdigest()


def snapshot(version):
    root = ROOT if version=='current' else ROOT/'Evidence'/('Release'+version.replace('.', ''))/'Source'/('Build '+version)
    paths = [p for d in ('Simulation','Session') for p in (root/SCRIPTS/d).glob('*.cs') if p.name!='Direct.cs']
    paths += [root/SCRIPTS/'Client'/(name+'.cs') for name in ('CanvasHud','TacticalDisplay','Placards','Manometer','OrbitalStage','Flight','GlobePose')]
    data = {p.relative_to(root):p.read_bytes() for p in paths}
    data.update({p.relative_to(ROOT):p.read_bytes() for p in (ROOT/NATIVE).glob('*') if p.suffix in ('.cs','.py')})
    if version in ('04','04.1','04.2'):
        a, s = NATIVE/'Audit.cs', NATIVE/'Scenarios.cs'
        data[a] = data[a][:data[a].index(b'else if(b.Text==')]+data[a][data[a].index(b'else {b.Key=key;top.Add(key);'):]
        data[s] = data[s][:data[s].index(b'    // Real CanvasHud mouse phases')]+data[s][data[s].index(b'    public static void Run(){'):].replace(b'HeldTrigger();',b'')
        for name, expected in LEGACY.items():
            need(digest(data[NATIVE/name])==expected, 'not the release-era recorder: '+name)
    return data


def run(tmp, cmd):
    env = dict(os.environ, TMP=str(tmp), TEMP=str(tmp), TMPDIR=str(tmp), PYTHONDONTWRITEBYTECODE='1',
               DOTNET_CLI_HOME=str(tmp), DOTNET_EnableDiagnostics='0', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_USE_MSBUILD_SERVER='0', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_NOLOGO='1',
               PYTHONUTF8='1', PYTHONIOENCODING='utf-8')
    p = subprocess.run(cmd, cwd=tmp, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', errors='replace')
    print('\n'.join(p.stdout.strip().splitlines()[:3]) if not p.returncode else p.stdout, flush=True)
    p.check_returncode()
    return p.stdout


def fallback(inputs, body):
    # A second, separate font-selection test; primary Surface and typefit remain stock.
    src, table = NATIVE/'Surface.cs', NATIVE/'typefit.py'
    def sub(path, old, new):
        need(inputs[path].count(old)==1,'fallback site changed')
        inputs[path]=inputs[path].replace(old,new)
    index={'Segoe UI':1,'Arial':2}[body]
    sub(src,b'name=names[0]',f'name=names[names[0]=="Bahnschrift"?{index}:names[0]=="Consolas"?2:0]'.encode())
    sub(table,b"FACES = {",b"FACES = {'Segoe UI':'segoeui.ttf','Arial':'arial.ttf','Courier New':'cour.ttf',")


def layout_gates(a, fit, version, log):
    # Different release families have different scroll pages and command bindings.
    # Preserve the complete cold baseline for each, including any integrated rerun.
    early=version in ('04','04.1')
    floors={'frames':3536 if early else 3600,'centres':74129 if early else 75345,
            'checks':2372545 if early else 2410081 if version=='04.2' else 2413974,
            'buttons':99893 if early else 101237,'scenes':206,'trayRows':9040}
    need(all(a[k]>=n for k,n in floors.items()) and fit['labels']>=(176752 if early else 179624),'cold baseline deficit')
    need(not a['problems'] and a['failedFrames']==0 and len(a['views'])==10,'geometry or scenario deficit')
    need(a['centres']==a['hiddenCentres']==sum(a['actions'].values()),'probe deficit')
    need(all(f'tab:{k}' in a['actions'] for k in range(9)), 'panel deficit')
    need(all(any(v==k or v.startswith(k+':') for v in a['actions']) for k in ('next','course','primary','relaunch','repair','secondary','board','quest:1','mine','accept','execute')), 'action deficit')
    need(a['coverage']['foreignCabin']>=60 and a['coverage']['focusWithTray']>=58 and a['coverage']['deckWithTray']>=181,'interaction deficit')
    if version in ('04.3','current'):
        need('stale cancelled 16/16, fresh lance 16/16' in log, 'held trigger')


def record(inputs, dest, version, matrix=False, body=None):
    if matrix:
        inputs = {p:b for p,b in inputs.items() if p not in (NATIVE/'Audit.cs', NATIVE/'Scenarios.cs')}
        inputs[NATIVE/'Matrix.cs'] = (HERE/'Matrix.cs').read_bytes()
    if body:
        need(matrix, 'font fallback is supplemental only')
        fallback(inputs,body)
    dest.mkdir(parents=True, exist_ok=False)
    with tempfile.TemporaryDirectory(prefix='private-',dir=dest) as td:
        tmp = Path(td)
        for rel, raw in inputs.items():
            (tmp/rel).parent.mkdir(parents=True, exist_ok=True)
            (tmp/rel).write_bytes(raw)
        log = ''.join(run(tmp, [sys.executable,'-B',str(NATIVE/name)]) for name in ('check.py','typefit.py'))
        (dest/'run.txt').write_text(log,encoding='utf-8')
        for name in ('actual.json','actual.draws.jsonl.gz','typefit.json'):
            (tmp/'Evidence/NativeLayout'/name).replace(dest/name)
    a, fit = load(dest/'actual.json'), load(dest/'typefit.json')
    need(a['sources']=={p.as_posix():digest(b) for p,b in inputs.items()}, 'input drift')
    need(all(a['sources'][str((SCRIPTS/'Client'/n).as_posix())]==h for n,h in a['compiledHud'].items()),'compiled HUD mismatch')
    need(fit['frames']==a['frames'] and fit['traceSHA256']==digest((dest/'actual.draws.jsonl.gz').read_bytes()),'unpaired typefit')
    if matrix:
        need(a['boards']>=564 and a['receipts']>=12 and a['roles']==a['frames'] and a['roles']+a['events']==fit['labels'],'incomplete matrix')
        need(a['centres']==a['hiddenCentres']>=206186,'incomplete matrix interactions')
        if body:need({body,'Courier New'}==fit['fontSHA256'].keys(),'fallback not exercised')
        return fit
    layout_gates(a,fit,version,log)
    return fit


if __name__=='__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('name')
    parser.add_argument('--version', choices=VERSIONS, default='current')
    parser.add_argument('--matrix', action='store_true')
    args=parser.parse_args()
    need(args.name.isalnum(),'use an unused alphanumeric run name')
    raw=snapshot(args.version)
    fit=record(raw,OUT/args.name/args.version/('before-matrix' if args.matrix else 'before'),args.version,args.matrix)
    need(raw==snapshot(args.version),'source drift')
    raise SystemExit(int(bool(fit['wrapRisks'])))
