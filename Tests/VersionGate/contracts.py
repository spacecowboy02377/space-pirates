"""Exercise existing operator, station, voice and reconnect tests off-tree."""
from hashlib import sha256
from pathlib import Path
import json
import shutil
import sys
import tempfile

from run import HERE, ROOT, OUT, build, command, crossplay

PROJECTS = ('Session', 'SeatIntent', 'MountLock', 'AuthorityShift', 'HandoverFix', 'Flotilla')
SUPPORT = ('PayAudit', 'StationRace', 'RadioWatch', 'Direct', 'Wire', 'Wire/Library')
SCRIPTS = 'Unity/Assets/Scripts/'


def capture():
    files = {SCRIPTS + k: v for k, v in crossplay.sources().items()}
    # RadioWatch substitutes stage.js: only the modules its VM loads are game inputs here.
    for name in ('flight', 'audio', 'hud', 'pcm', 'sampler'):
        key = 'Playtest/src/' + name + '.js'
        files[key] = (ROOT / key).read_bytes()
    for pattern in ('Playtest/package.json', 'Playtest/Host/Bridge.cs', SCRIPTS + 'Client/Flight.cs',
                    SCRIPTS + 'Network/ProximityVoice.cs', 'Tests/LongWire/global.json', 'Tests/LongWire/NuGet.Config'):
        for path in ROOT.glob(pattern):
            files[path.relative_to(ROOT).as_posix()] = path.read_bytes()
    for name in PROJECTS + SUPPORT:
        for path in (HERE.parent / name).iterdir():
            if path.suffix in ('.cs', '.csproj', '.props', '.mjs') or path.name in ('global.json', 'NuGet.Config', 'run.py'):
                files[path.relative_to(ROOT).as_posix()] = path.read_bytes()
    return files


def contracts(work, env, data):
    for name, body in data.items():
        target = work / name
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(body)
    tests = work / 'Tests'
    for name in ('global.json', 'NuGet.Config'):
        shutil.copyfile(tests / 'LongWire' / name, work / name)
    # SeatIntent's direct C# cases have the same C# 9 / no Direct.cs inputs as Session.
    shutil.copyfile(tests / 'Session/Session.csproj', tests / 'SeatIntent/SeatIntent.csproj')
    results = {}

    def run(name, *args, project=None):
        dll = build(work, env, name, project)
        results[name] = 1 if dll is None else command(name, ['dotnet', dll, *args], work, env)
        if name == 'Flotilla' and dll:
            results['ResumeSteering'] = command('ResumeSteering', ['dotnet', dll, '--resume-steering'], work, env)

    for name in PROJECTS:
        run(name)
    for name, cmd in [('RadioWatch', ['node', 'run.mjs']), ('StationRace', [sys.executable, '-B', 'run.py'])]:
        results[name] = command(name, cmd, tests / name, env)
    # Direct and Wire's stock Listen binds Any even if its caller passes 127.0.0.1.
    # Change only the disposable listener's bind address. These tests select ephemeral ports.
    wire = work / SCRIPTS / 'Network/Wire.cs'
    raw = wire.read_bytes()
    any_ip = b'Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any'
    if raw.count(any_ip) != 1:
        raise SystemExit('Unknown listener; refusing to run socket fixtures')
    wire.write_bytes(raw.replace(any_ip, b'IPAddress.Loopback'))
    run('Direct')
    run('Wire', 'TwoClients', 'Snapshot', 'FrameBoundaries', 'SendQueue', 'VoiceCodec', 'CapturePacing',
        'VoiceRouting', 'Reconnect', 'ReentrantDrop', 'Pressure', 'BadFrames', 'BadWelcome',
        'IdleAndHandshakeTimeouts', project='Wire.Tests')
    return results


def main():
    OUT.mkdir(exist_ok=True, parents=True)
    data = capture()
    with tempfile.TemporaryDirectory(prefix='contracts-', dir=OUT) as tmp:
        work = Path(tmp)
        results = contracts(work, crossplay.environment(work), data)
    after = capture()
    changed = [k for k in sorted(data.keys() | after.keys()) if data.get(k) != after.get(k)]
    summary = {'exit': results, 'changedDuringReplay': changed,
               'sourceSha256': {k: sha256(v).hexdigest() for k, v in sorted(data.items())}}
    (OUT / 'contracts.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
    if changed:
        print('Source changes during replay:', changed)
    return int(any(results.values()) or bool(changed))


if __name__ == '__main__':
    sys.exit(main())
