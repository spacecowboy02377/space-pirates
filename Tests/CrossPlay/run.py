"""python -B Tests/CrossPlay/run.py [--strict] — isolated Flight-03/current join matrix."""
import argparse
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
from struct import unpack
import subprocess
import tempfile
import zlib

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
GAME = ROOT / 'Unity/Assets/Scripts'
OUT = ROOT / 'Evidence/CrossPlay'
EXE = ROOT / 'Builds/Milestones/Flight-03/Builds/Playtest/SolarCutthroats.exe'
PIN = 'f18e582699ca8749ed16afb08225796be5cd10e272fc2923d2e2cd34377858a3'
# .NET single-file v6 manifest signature; only load the original game assembly, never launch the app.
MARKER = bytes.fromhex('8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae')


def flight03():
    image = EXE.read_bytes()
    if sha256(image).hexdigest() != PIN:
        raise ValueError('Unexpected historical build; compare Flight-03/SHA256SUMS.txt')
    stream = BytesIO(image)

    def string():
        size = 0
        for shift in range(0, 35, 7):
            b = stream.read(1)[0]
            size |= (b & 127) << shift
            if b < 128:
                return stream.read(size).decode('utf-8')
        raise ValueError('Invalid manifest string')

    stream.seek(image.index(MARKER) - 8)
    stream.seek(unpack('<Q', stream.read(8))[0])
    major, minor, count = unpack('<III', stream.read(12))
    if (major, minor) != (6, 0):
        raise ValueError('Expected a v6 .NET bundle')
    string()  # Bundle identifier
    stream.seek(40, 1)  # deps/runtimeconfig locations and flags
    for _ in range(count):
        offset, size, packed, kind = unpack('<QQQB', stream.read(25))
        name = string()
        if kind == 1 and name == 'SolarCutthroats.dll':
            body = image[offset:offset + (packed or size)]
            dll = zlib.decompress(body, -15) if packed else body
            if len(dll) != size or not dll.startswith(b'MZ'):
                raise ValueError('Incomplete historical game assembly')
            return dll
    raise ValueError('Game assembly absent from Flight-03')


def environment(stage):
    env = dict(os.environ, DOTNET_NOLOGO='1', DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_CLI_USE_MSBUILD_SERVER='0',
               MSBuildEnableWorkloadResolver='false', MSBUILDDISABLENODEREUSE='1', DOTNET_EnableDiagnostics='0')
    for key in ('DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'NUGET_PLUGINS_CACHE_PATH',
                'NUGET_SCRATCH', 'HOME', 'USERPROFILE', 'APPDATA', 'LOCALAPPDATA', 'TEMP', 'TMP', 'TMPDIR'):
        (stage / key).mkdir()
        env[key] = str(stage / key)
    return env


def sources():
    return {p.relative_to(GAME).as_posix(): p.read_bytes()
            for folder in ('Simulation', 'Session', 'Network')
            for p in sorted((GAME / folder).glob('*.cs')) if p.name != 'ProximityVoice.cs'}


def matrix(work, env, data, dll):
    stage = work / 'current'
    stage.mkdir()
    for name in ('Program.cs', 'CrossPlay.csproj'):
        shutil.copyfile(HERE / name, stage / name)
    for name in ('global.json', 'NuGet.Config'):
        shutil.copyfile(HERE.parent / 'LongWire' / name, stage / name)
    (stage / 'SolarCutthroats.dll').write_bytes(dll)
    for name, body in data.items():
        (stage / name).parent.mkdir(exist_ok=True)
        (stage / name).write_bytes(body)

    def dotnet(*args):
        proc = subprocess.run(['dotnet', *args], cwd=stage, env=env, timeout=100,
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', errors='replace')
        if proc.returncode:
            raise SystemExit(proc.stdout.strip() or f'dotnet exit {proc.returncode}')
        return proc.stdout.strip()

    sdk = dotnet('--version')
    build = dotnet('build', 'CrossPlay.csproj', '--artifacts-path', stage / 'artifacts',
                   '--disable-build-servers', '-c', 'Release', '-m:1', '-v:q', '-o', stage / 'app')
    saves = stage / 'saves'
    saves.mkdir()
    rows = json.loads(dotnet(stage / 'app/CrossPlay.dll', '--saves', saves))
    if any(saves.iterdir()) or len(rows) != 4 or {(r['host'], r['guest']) for r in rows} != {
            (h, g) for h in ('03', '04') for g in ('03', '04')}:
        raise ValueError('Unexpected saves or incomplete join matrix')
    print(stage.name, sdk, build)
    for r in rows:
        print(f"  guest {r['guest']} -> host {r['host']}: {r['Notice'] or 'joined'}; "
              f"resumed={r['resumedWithRotatedKey']} seats={r['Seats']} after-close={r['seatsAfterClose']}")
    return {'sdk': sdk, 'rows': rows}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--strict', action='store_true', help='require explicit mixed-build rejection and no new-host allocation')
    parser.add_argument('--out', type=Path, default=OUT, help='isolated results and temporary build directory')
    args = parser.parse_args()
    dll = flight03()
    data = sources()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='work-', dir=out) as temp:
        work = Path(temp)
        env = environment(work)
        result = {'flight03ExeSha256': PIN, 'flight03GameDllSha256': sha256(dll).hexdigest(),
                  'currentSourceSha256': {k: sha256(v).hexdigest() for k, v in data.items()},
                  'current': matrix(work, env, data, dll)}
    if sources() != data or sha256(EXE.read_bytes()).hexdigest() != PIN:
        raise SystemExit('Game inputs changed while testing; rerun')
    # Flight-03 cannot be retrofitted. Still require a warning in both directions.
    unsafe = []
    for row in result['current']['rows']:
        if row['hostProtocol'] != int(row['host']) or row['guestProtocol'] != int(row['guest']):
            unsafe.append(row)
            continue
        if row['guest'] == row['host']:
            continue
        ship = row['ownShip']
        silent = any(case['accepted'] or 'same build' not in case['Notice'] for case in (row, ship))
        allocated = (row['Seats'] or row['reservedAfterFirstClose'] or row['Advertised'] is not None
                     or row['snapshotHasPostReady'] is not None or ship['Seats'] or ship['hullsAfterClose'] != 1
                     or ship['welcomeSent'] or ship['snapshotSent'])
        if silent or (row['host'] == '04' and (allocated or 'version' not in row['badBerth'])):
            unsafe.append(row)
    result['strictMixedReleaseGate'] = 'FAIL' if unsafe else 'PASS'
    (out / 'results.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print('Strict mixed-build release gate:', result['strictMixedReleaseGate'])
    return 1 if unsafe and args.strict else 0


if __name__ == '__main__':
    raise SystemExit(main())
