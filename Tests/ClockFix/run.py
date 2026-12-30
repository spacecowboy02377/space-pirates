"""Windows, Python 3.11+, websockets 15, installed .NET 8 SDK. All players, ports and ledgers are private."""
import argparse
import asyncio
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/ClockFix'
SCRIPTS = Path('Unity/Assets/Scripts')
HOST = Path('Playtest/Host')
QA = Path('Evidence/BridgeFix')


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def copy_inputs(tmp):
    for folder, pattern in [(HOST, '*.cs'), (HOST, 'Cutthroats.csproj'), ('Art/Insignia', 'SolarCutthroats.ico'),
                            (SCRIPTS / 'Session', '*.cs'), (SCRIPTS / 'Simulation', '*.cs'),
                            (SCRIPTS / 'Network', '*.cs'), ('Tests/FrameTime', '*.cs'),
                            ('Tests/BridgeFix', '*.cs'), ('Tests/BridgeFix', 'check.py'),
                            ('Tests/Flight', 'loopback.py'), ('Tests/Recovery', 'recovery.py')]:
        dest = tmp / folder
        dest.mkdir(parents=True, exist_ok=True)
        for f in (ROOT / folder).glob(pattern):
            shutil.copyfile(f, dest / f.name)
    (tmp / 'local').mkdir()
    (tmp / QA / 'Flight').mkdir(parents=True)
    shutil.copyfile(ROOT / 'Playtest/src/index.html', tmp / QA / 'Flight/index.html')


def run(tmp, *cmd, timeout=120):
    return subprocess.run([str(x) for x in cmd], cwd=tmp, timeout=timeout, check=True,
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors='replace').stdout


def probe(tmp, out, suite):
    # Reuse the actual FrameTime wall contracts, without running unrelated JS/suit-kit suites.
    version, sdk = re.findall(r'^(8\.\S+) \[([^\]]+)\]', run(tmp, 'dotnet', '--list-sdks'), re.M)[-1]
    sdk = Path(sdk)
    ref = next((sdk.parent / 'packs/Microsoft.NETCore.App.Ref').glob('8.*/ref/net8.0'))
    scripts = tmp / SCRIPTS
    files = [*sorted((scripts / 'Simulation').glob('*.cs')),
             *(p for p in sorted((scripts / 'Session').glob('*.cs')) if p.name != 'Direct.cs'),
             scripts / 'Network/VoicePacket.cs', tmp / HOST / 'Bridge.cs', *sorted((tmp / 'Tests/FrameTime').glob('*.cs')),
             HERE / 'Probe.cs']
    run(tmp, 'dotnet', sdk / version / 'Roslyn/bincore/csc.dll', '-nologo', '-langversion:12', '-optimize+',
        '-define:DIRECT', '-main:Probe', '-out:Probe.dll', *(f'-r:{p}' for p in ref.glob('*.dll')), *files)
    (tmp / 'Probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': 'net8.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': '8.0.0'}}}))
    print(run(tmp, 'dotnet', 'Probe.dll', out, tmp / 'saves', suite, timeout=55), flush=True)


def build(tmp, name, offline=False):
    dest = tmp / QA / name
    version = re.findall(r'^(8\.\S+) \[', run(tmp, 'dotnet', '--list-sdks'), re.M)[-1]
    (tmp / 'global.json').write_text(json.dumps({'sdk': {'version': version, 'rollForward': 'disable'}}))
    print(run(tmp, 'dotnet', 'build', HOST / 'Cutthroats.csproj', '-c', 'Release', '--nologo',
              '--source', tmp / 'local', '--artifacts-path', tmp / f'obj-{name}', '-o', dest,
              '-p:NuGetAudit=false', '-p:UseSharedCompilation=false', '-nodeReuse:false',
              f'-p:Offline={str(offline).lower()}'), flush=True)
    return dest / 'SolarCutthroats.exe'


def loopback_only(tmp):
    # Never invoke production Wire.Listen on Any. Change just the binding in the disposable clone.
    wire = tmp / SCRIPTS / 'Network/Wire.cs'
    source = wire.read_text(encoding='utf-8')
    for old, new in [('Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any', 'IPAddress.Loopback'),
                     ('new IPEndPoint(address, port)', 'new IPEndPoint(address, 0)'),
                     ('listener.Listen(MaxLinks);', 'listener.Listen(MaxLinks); Console.WriteLine($"TEST {listener.LocalEndPoint}");')]:
        if source.count(old) != 1:
            raise RuntimeError('Unexpected Wire.Listen; refusing to open multiplayer')
        source = source.replace(old, new)
    wire.write_text(source, encoding='utf-8')


def bridgefix(tmp, out):
    # Unmodified BridgeFix scripts expect these relative paths. Copy their old private fixtures,
    # not a published site or a live save. The green player is built directly from the new sources.
    for name in ('red', 'Flight'):
        shutil.copytree(ROOT / QA / name, tmp / QA / name, dirs_exist_ok=True)
    if sha(tmp / QA / 'red/SolarCutthroats.dll') != 'fab466030a033fabfacb4faa74efd15868cda335c667349d6a8fbacf1a63b9ef':
        raise RuntimeError('Unexpected pre-recovery fixture')
    green = build(tmp, 'green')
    offline = build(tmp, 'offline', True)
    script = tmp / 'Tests/BridgeFix/check.py'
    dll = sha(green.with_suffix('.dll'))

    def check(suite):
        proc = subprocess.run([sys.executable, '-B', str(script), suite], cwd=tmp,
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors='replace')
        reports = list((tmp / QA).glob(f'green-{suite}-*/report.json'))
        if len(reports) != 1:
            raise RuntimeError(proc.stdout)
        result = json.loads(reports[0].read_text(encoding='utf-8'))
        events = result['events']
        starts = sorted(e['pid'] for e in events if e['event'] in ('boot', 'test peer'))
        exits = sorted(e['pid'] for e in events if e['event'] in ('child exited', 'test peer exited'))
        checks = [e['event'] for e in events if e['event'].startswith('PASS ')]
        ok = (proc.returncode == 0 and result['completed'] and not result['failures'] and bool(checks)
              and events[0]['dll_sha256'] == dll and starts == exits and bool(starts)
              and not list(reports[0].parent.rglob('*.lock')))
        print(suite, len(checks), 'PASS' if ok else proc.stdout, flush=True)
        return dict(suite=suite, passed=ok, completed=result['completed'], failures=result['failures'],
                    churn=[e['attempts'] for e in events if 'attempts' in e],
                    checks=checks, started=starts, exited=exits, exit_code=proc.returncode)

    with ThreadPoolExecutor(max_workers=3) as pool:
        rows = list(pool.map(check, 'recovery repro transport leases storage io multiplayer upgrade'.split()))
    summary = dict(bridge=sha(tmp / HOST / 'Bridge.cs'), direct=dll, offline=sha(offline.with_suffix('.dll')),
                   script=sha(script), total=sum(len(row['checks']) for row in rows), suites=rows)
    (out / 'bridgefix.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
    if not all(row['passed'] for row in rows):
        raise SystemExit(1)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('suite', choices=['wall', 'slow', 'solo', 'bridgefix', 'faults', 'churn'])
    cli.add_argument('--out', default='latest')
    args = cli.parse_args()
    if not re.fullmatch('[a-zA-Z0-9_-]+', args.out):
        cli.error('use a simple evidence name')
    out = OUT / args.out
    out.mkdir(parents=True, exist_ok=True)
    if out.resolve() != out:
        raise RuntimeError('redirected evidence folder')
    with tempfile.TemporaryDirectory(dir=os.environ.get('TMPDIR') or OUT, prefix='cf-') as work:
        tmp = Path(work)
        os.environ.update(TEMP=work, TMP=work, TMPDIR=work, DOTNET_CLI_HOME=work, DOTNET_NOLOGO='1',
                          DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false',
                          DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true', NO_PROXY='*', no_proxy='*')
        copy_inputs(tmp)
        print(f'{args.suite}: Bridge.cs {sha(tmp / HOST / "Bridge.cs")}', flush=True)
        if args.suite in ('wall', 'faults'):
            probe(tmp, out, args.suite)
        elif args.suite == 'bridgefix':
            bridgefix(tmp, out)
        else:
            sys.path.insert(0, str(tmp / 'Tests/Recovery'))
            from sockets import exercise
            if args.suite == 'slow':
                loopback_only(tmp)
            exe = build(tmp, 'private')
            asyncio.run(exercise(tmp, out, exe, args.suite))


if __name__ == '__main__':
    try:
        main()
    except subprocess.CalledProcessError as e:
        print(e.stdout, file=sys.stderr)
        raise SystemExit(e.returncode)
