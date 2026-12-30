"""Offline isolated replay. No restore, build server, system key import or original listener launch."""
import difflib
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import mkdtemp

TEST = Path(__file__).resolve().parent
ROOT = TEST.parents[1]
SRC = ROOT / 'Unity/Assets/Scripts'
EVIDENCE = ROOT / 'Evidence' / 'SecureSail'
DOTNET = Path('C:/Program Files/dotnet')
CSC = DOTNET / 'sdk/8.0.408/Roslyn/bincore/csc.dll'
NET = DOTNET / 'packs/Microsoft.NETCore.App.Ref/8.0.15/ref/net8.0'
UNITY = Path('C:/Program Files/Unity 2022.3.57f1/Editor/Data')
BASE = [SRC/'Network/Wire.cs', SRC/'Session/Direct.cs']
MODES = ('control', 'unity', 'double', 'legacy', 'lifecycle', 'platform', 'native', 'fixture')


def command(out, name, args, limit=40):
    env = dict(SystemRoot=os.environ['SystemRoot'], TEMP=str(out), TMP=str(out), TMPDIR=str(out),
               DOTNET_CLI_HOME=str(out), DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_EnableDiagnostics='0')
    result = subprocess.run([str(DOTNET/'dotnet.exe'), *args], env=env, cwd=out,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=limit)
    text = result.stdout.decode('utf-8', 'replace').replace('\r', '')
    (out / (name+'.log')).write_text(text, encoding='utf8', newline='\n')
    print(name, 'exit', result.returncode, text, flush=True)
    if result.returncode:
        raise SystemExit(result.returncode)


def build(out, name, files, unity=False, entry=None, opt_in=True):
    flags = ['/nostdlib+', '/langversion:9', '/warnaserror+', '/optimize+', '/utf8output', '/deterministic+']
    if unity:
        refs = [UNITY/'NetStandard/ref/2.1.0/netstandard.dll']
        refs.extend(sorted((UNITY/'Managed/UnityEngine').glob('UnityEngine.*Module.dll')))
        flags += ['/target:library', '/define:UNITY_5_3_OR_NEWER;UNITY_2022_3;UNITY_STANDALONE_WIN']
    else:
        refs = sorted(NET.glob('*.dll'))
        flags += ['/target:exe', '/define:NET8_0_OR_GREATER;NET8_0;DIRECT']
        if entry:
            flags.append('/main:'+entry)
        config = {'runtimeOptions': {'tfm':'net8.0', 'framework': {'name':'Microsoft.NETCore.App','version':'8.0.0'}}}
        (out / (name+'.runtimeconfig.json')).write_text(json.dumps(config), encoding='utf8')
    if opt_in:
        flags.append('/define:SOLAR_SECURE_SAIL')
    rsp = out / (name+'.rsp')
    flags += ['/out:'+name+'.dll'] + [f'/r:"{f}"' for f in refs] + [f'"{f}"' for f in files]
    rsp.write_text('\n'.join(flags), encoding='utf-8-sig')
    command(out, name+'-build', [CSC, '/noconfig', '/nologo', '@'+rsp.name])


def once(text, old, new):
    if text.count(old) != 1:
        raise RuntimeError('Source has changed; refusing test substitution: '+old)
    return text.replace(old, new)


def variant(out, wire, mode):
    original = wire.read_text(encoding='utf8')
    if mode == 'legacy':
        text = once(original, 'Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any', 'IPAddress.Loopback')
    else:
        # No test policy/configuration hook exists in the candidate. Keep this separate from the patch.
        text = once(original, 'CertificateRevocationCheckMode = X509RevocationMode.Online,',
                    'CertificateChainPolicy = Relay.Trusted.Policy(),')
        if mode == 'fixture':
            server = '            if (IsServer)\n'
            text = once(text, server, '            if (IsServer && Relay.ReverseAcceptedSocket)\n'
                        '                return Client("localhost").Authenticate(stream, stop);\n' + server)
            shutil.copyfile(TEST/'relay.mjs', out/'relay.mjs')
    (out/'TestWire.cs').write_text(text, encoding='utf8', newline='\n')
    delta = difflib.unified_diff(original.splitlines(True), text.splitlines(True), 'Wire.cs', 'TestWire.cs')
    (out/'test-only.diff').write_text(''.join(delta), encoding='utf8', newline='\n')
    return out/'TestWire.cs'


def exercise(mode, out, candidate):
    wire, direct = candidate
    simulation = sorted((SRC/'Simulation').glob('*.cs'))
    files = simulation + [SRC/'Session'/f for f in ('GameSession.cs', 'Codec.cs', 'Explain.cs')]
    files += [SRC/'Network/VoicePacket.cs']
    if mode == 'platform':
        build(out, 'Platform', [TEST/'Fixture.cs', TEST/'Platform.cs'])
        command(out, 'Platform', ['Platform.dll'])
    elif mode == 'unity':
        managed = simulation + sorted(f for area in ('Session','Network') for f in (SRC/area).glob('*.cs') if f not in BASE)
        build(out, 'UnityApi', managed + candidate + [ROOT/'Tests/Wire/UnityCheck/Api.cs', TEST/'UnityApi.cs'], unity=True)
    elif mode == 'double':
        # RadioWatch and related offline client probes substitute Wire. No new dependency in their default build.
        lab = (ROOT/'Tests/RadioWatch/Lab.cs').read_text(encoding='utf8')
        body = lab[lab.index('    public sealed class Wire : IDisposable'):]
        stub = 'using System; using System.Collections.Generic; using System.Linq; namespace Solar {\n'+body
        stub += '\ninternal static class TestSetup { public static void Setup() { Solar.Wire.WaitForPoll=true; } }\n'
        (out/'Double.cs').write_text(stub, encoding='utf8')
        build(out, 'Double', files+[direct, out/'Double.cs', TEST/'Baseline.cs'], opt_in=False)
    elif mode in ('baseline','control'):
        build(out, 'Control', files+(BASE if mode == 'baseline' else candidate)+[TEST/'Baseline.cs'])
        command(out, 'Control', ['Control.dll'])
    elif mode == 'legacy':
        private = variant(out, wire, mode)
        build(out, 'DirectLegacy', files+[direct, private, ROOT/'Tests/Direct/Program.cs'], opt_in=False)
        command(out, 'DirectLegacy', ['DirectLegacy.dll'])
        cases = sorted(p for p in (ROOT/'Tests/Wire').glob('*.cs') if p.name != 'Program.cs')
        original = (ROOT/'Tests/Wire/Program.cs').read_text(encoding='utf8')
        code_line, = [s for s in original.splitlines() if 'private const string Code =' in s]
        fresh = once(original, code_line, '    private static readonly string Code = Guid.NewGuid().ToString("N");')
        (out/'LegacyProgram.cs').write_text(fresh, encoding='utf8')
        cases.append(out/'LegacyProgram.cs')
        build(out, 'WireLegacy', cases+[private, SRC/'Network/VoicePacket.cs', SRC/'Network/VoiceCapture.cs'], opt_in=False)
        command(out, 'WireLegacy', ['WireLegacy.dll','TwoClients','Snapshot','FrameBoundaries','SendQueue','VoiceCodec','CapturePacing'])
    elif mode == 'lifecycle':
        build(out, 'Lifecycle', files+candidate+[TEST/f for f in ('Baseline.cs','Fixture.cs','Lifecycle.cs')], entry='Lifecycle')
        command(out, 'Lifecycle', ['Lifecycle.dll'])
    elif mode in ('native','fixture'):
        files += [direct, variant(out, wire, mode)] + [TEST/f for f in ('Baseline.cs','Fixture.cs','Relay.cs','Probe.cs')]
        build(out, 'Probe', files, entry='Probe')
        command(out, 'Probe', ['Probe.dll',mode])
    else:
        raise ValueError(mode)


def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def inputs():
    refs = [ROOT/'Tests/RadioWatch/Lab.cs', ROOT/'Tests/Wire/UnityCheck/Api.cs', ROOT/'Tests/Direct/Program.cs',
            ROOT/'Unity/ProjectSettings/ProjectVersion.txt']
    refs += list((ROOT/'Tests/Wire').glob('*.cs'))
    refs += [p for area in ('Session','Network','Simulation') for p in (SRC/area).glob('*.cs')]
    refs += [p for p in TEST.iterdir() if p.suffix in ('.patch','.mjs','.cs','.py')]
    return {p.relative_to(ROOT).as_posix():digest(p) for p in sorted(refs)}


def replay_patch(out):
    work = out / 'replay'
    files = [work/p.relative_to(ROOT) for p in BASE]
    for src, dst in zip(BASE, files):
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
    env = dict(SystemRoot=os.environ['SystemRoot'], GIT_CONFIG_NOSYSTEM='1', GIT_CONFIG_GLOBAL='NUL',
               TMP=str(out), TEMP=str(out), HOME=str(out), GIT_CEILING_DIRECTORIES=str(work.parent))
    for flags in (['--check'], []):
        subprocess.run([shutil.which('git'), '-c', 'core.autocrlf=false', 'apply', '--whitespace=error', *flags,
                        TEST/'secure-sail.patch'], cwd=work, env=env, check=True, timeout=10)
    if not all(digest(f) == digest(TEST/f.name) for f in files):
        raise RuntimeError('The replayed patch differs from the candidate')
    print('Patch replay byte-identical:', [f.name for f in files], flush=True)
    return files


def report(out):
    before = inputs()
    candidate = replay_patch(out)
    results = {}
    for mode in MODES:
        dest = out/mode
        dest.mkdir()
        print('---', mode, flush=True)
        try:
            exercise(mode, dest, candidate)
            results[mode] = 0
        except SystemExit as failure:
            results[mode] = failure.code
    stable = before == inputs()
    status = 0 if stable and all(n == 0 for n in results.values()) else 1
    if stable and {k for k,v in results.items() if v} == {'platform','native'}:
        native = (out/'native/Probe.log').read_text(encoding='utf8')
        platform = (out/'platform/Platform.log').read_text(encoding='utf8')
        if ('0x8009030E' in platform and 'ephemeral keys' in platform and 'game admission: TLS authentication failed.' in native
                and 'listener handles closed=1/1' in native and 'no guest seat, ticket or snapshot' in native):
            status = 2
    data = {'exit':status, 'outcome':{0:'verified',1:'unexpected failure',2:'partial: native ephemeral server blocked by Schannel'}[status],
            'checks':results, 'sourceUnchanged':stable, 'patchReplayByteIdentical':True,
            'fixture':'two TLS legs through a temporary memory-only fixture, not direct server proof',
            'sourceSha256':before, 'artifactsSha256':{p.relative_to(out).as_posix():digest(p) for p in sorted(out.rglob('*')) if p.is_file()}}
    (out/'index.json').write_text(json.dumps(data,indent=2)+'\n',encoding='utf8',newline='\n')
    print(out, data['outcome'], results, flush=True)
    return status


def main():
    if len(sys.argv) != 2 or sys.argv[1] not in MODES+('baseline','report'):
        raise SystemExit('usage: run.py report|baseline|'+'|'.join(MODES))
    mode = sys.argv[1]
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    out = Path(mkdtemp(prefix=mode+'-', dir=EVIDENCE))
    print('Evidence:', out, flush=True)
    if mode == 'report':
        return report(out)
    exercise(mode, out, [TEST/'Wire.cs', TEST/'Direct.cs'])
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
