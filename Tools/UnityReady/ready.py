"""Offline Unity developer check; only --build may invoke the project's Windows builder."""
import ctypes
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import tempfile

ROOT = Path(__file__).absolute().parents[2]
LOG = ROOT / 'Evidence/Builds/Unity.log'
OUTPUT = ROOT / 'Builds/Windows'
EXE = 'SolarCutthroats.exe'
LICENSE_ERROR = b'No valid Unity Editor license found. Please activate your license.'
VERSION = '2022.3.57f1'
DEFAULT_EDITOR = f'C:/Program Files/Unity {VERSION}/Editor/Unity.exe'
PACKAGES = {'com.unity.render-pipelines.high-definition': '14.0.11',
            'com.unity.burst': '1.8.19', 'com.unity.mathematics': '1.2.6'}


def local_stat(path):
    # No UNC, mapped drives, junctions or cloud recalls in the offline check.
    if (not path.is_absolute() or len(path.drive) != 2 or '..' in path.parts or
            ctypes.windll.kernel32.GetDriveTypeW(path.anchor) not in (2, 3, 6)):
        raise ValueError('Use a local, fully extracted project and Editor.')
    for part in (*reversed(path.parents), path):
        try:
            info = part.lstat()
        except FileNotFoundError:
            return None
        if info.st_file_attributes & 0x441400:
            raise ValueError('Use local files, not links or cloud placeholders.')
    return info


def present(path):
    info = local_stat(path)
    return info and stat.S_ISREG(info.st_mode) and info.st_size > 0


def project():
    settings = ROOT / 'Unity/ProjectSettings/ProjectVersion.txt'
    if not present(settings) or f'm_EditorVersion: {VERSION}' not in settings.read_text('utf-8-sig').splitlines():
        raise ValueError(f'Expected Unity {VERSION} in ProjectSettings/ProjectVersion.txt.')
    manifest = ROOT / 'Unity/Packages/manifest.json'
    try:
        data = json.loads(manifest.read_text('utf-8-sig')) if present(manifest) else None
        dependencies = data['dependencies']
    except (ValueError, TypeError, KeyError):
        raise ValueError('Restore Unity/Packages/manifest.json from the source project.') from None
    for name, version in PACKAGES.items():
        if not isinstance(dependencies, dict) or dependencies.get(name) != version:
            raise ValueError(f'Expected {name} {version} in manifest.json.')
    assets = ROOT / 'Unity/Assets'
    paths = [ROOT / 'Tools/Build-Unity.cmd', assets / 'Resources/OrbitalHaze.shader']
    paths += [assets / f'Editor/{n}.cs' for n in ('BuildGame', 'RenderAssets', 'RenderChecks', 'SurfaceImporter')]
    paths += [assets / f'Scripts/{n}.cs' for n in ('Client/Flight', 'Rendering/LightRig', 'Rendering/Finish')]
    maps = ['Sky.hdr', 'Earth.png', 'Night.png', 'Moon.png', 'Clouds.png']
    maps += [f'{n}{s}.png' for n in ('glass', 'metal', 'cloth', 'rock', 'wood', 'gold') for s in ('', '_M', '_N')]
    paths += [assets / 'Resources/Surface' / name for name in maps]
    for path in paths:
        if not present(path):
            raise ValueError(f'Missing or empty: {path.relative_to(ROOT)}. Restore the source project.')
    print(f'Project: Unity {VERSION}, HDRP 14.0.11, builder, rendering scripts, haze shader and {len(maps)} surface inputs.')


def editor():
    path = Path(os.environ.get('UNITY_EDITOR') or DEFAULT_EDITOR)
    if path.name.lower() != 'unity.exe' or not path.is_absolute() or '"' in str(path) or not present(path):
        raise ValueError(f'Set UNITY_EDITOR to the full path of the Unity {VERSION} Editor\\Unity.exe, not Hub.')
    module = path.parent / 'Data/PlaybackEngines/WindowsStandaloneSupport/Variations/win64_player_nondevelopment_mono'
    if not present(module / 'UnityPlayer.dll') or not present(module / 'Data/Managed/UnityEngine.CoreModule.dll'):
        raise ValueError(f'Windows x64 Mono player support missing. Check the {VERSION} install in Unity Hub.')
    print('Editor and Windows x64 Mono module files found:', path)
    print(f'Confirm this is {VERSION} in Hub. File presence does not verify the installed version.')


def log_stamp():
    info = local_stat(LOG)
    if not info:
        return None
    if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1:
        raise ValueError('Expected a regular, unlinked Evidence/Builds/Unity.log.')
    return (info.st_ino, info.st_mtime_ns, info.st_size) if info.st_size else None


def license_error():
    # Never print, save or classify unrelated log text.
    with LOG.open('rb') as stream:
        return any(LICENSE_ERROR in line for line in stream)


def recovery():
    print('Unity could not find a valid Editor license to make the Windows game.')
    print('Sign in to Unity Hub yourself. In Settings > Licenses, activate an eligible')
    print('license or ask your team for a seat. You do not need Unity to play Flight Test.')


def history():
    if log_stamp() and license_error():
        print('Previous build:')
        recovery()


def clean_target():
    if local_stat(OUTPUT) is not None:
        raise ValueError(r'Builds\Windows already exists. PLAY.cmd may select an OLD or partial game first.'
                         '\nClose any running game and move the entire folder aside before retrying. Nothing moved.')
    print(r'No existing Builds\Windows output.')


def check_x64(path, dll):
    # Only check the headers. Never run a player to identify it.
    with path.open('rb') as stream:
        dos = stream.read(64)
        stream.seek(int.from_bytes(dos[60:64], 'little'))
        pe = stream.read(26)
    flags = int.from_bytes(pe[22:24], 'little')
    if (dos[:2] != b'MZ' or pe[:6] != b'PE\0\0\x64\x86' or pe[24:] != b'\x0b\x02' or
            not flags & 2 or bool(flags & 0x2000) != dll):
        raise ValueError(f'Invalid Windows x64 header: {path.name}')


def verify_output():
    for name in (EXE, 'UnityPlayer.dll', 'SolarCutthroats_Data/boot.config',
                 'SolarCutthroats_Data/globalgamemanagers', 'SolarCutthroats_Data/Managed/Assembly-CSharp.dll',
                 'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll'):
        path = OUTPUT / name
        if not present(path) or path.stat().st_nlink != 1:
            raise ValueError(f'Missing, linked or empty native output: {name}')
    check_x64(OUTPUT / EXE, False)
    check_x64(OUTPUT / 'UnityPlayer.dll', True)


def set_aside():
    # Only called on this attempt's own directory. Never delete player files.
    if not any(OUTPUT.iterdir()):
        OUTPUT.rmdir()
        return
    evidence = ROOT / 'Evidence/UnityReady'
    local_stat(evidence)
    evidence.mkdir(parents=True, exist_ok=True)
    target = Path(tempfile.mkdtemp(prefix='failed-', dir=evidence)) / 'Windows'
    OUTPUT.rename(target)
    print('Unverified files kept out of PLAY.cmd:', target.relative_to(ROOT))


def build():
    before = log_stamp()
    # Exclusive creation also stops another wrapper from sharing our destination.
    OUTPUT.mkdir(parents=True, exist_ok=False)
    owned = OUTPUT.stat()
    print(r'Running Tools\Build-Unity.cmd. Wait for completion; do not use PLAY.cmd yet.', flush=True)
    cmd = Path(os.environ['SystemRoot']) / 'System32/cmd.exe'
    status = subprocess.run([cmd, '/d', '/v:off', '/c', r'.\Tools\Build-Unity.cmd'], cwd=ROOT,
                            stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT).returncode
    current = local_stat(OUTPUT)
    if not current or not os.path.samestat(owned, current):
        raise ValueError('Output folder changed during build. No player verified.')
    try:
        after = log_stamp()
        if not after or after == before:
            raise ValueError(f'No fresh Unity.log for this attempt (exit {status}). Check the Editor path and permissions.')
        if license_error():
            recovery()
            raise ValueError('Activate the Editor before retrying.')
        if status:
            raise ValueError(f'Build-Unity.cmd exit {status}. Check import and compile errors in the Unity Console.')
        verify_output()
    except (OSError, ValueError):
        set_aside()
        raise
    print('Verified new Windows build output:', (OUTPUT / EXE).relative_to(ROOT))
    print('NOT launch-tested. Open that EXE directly, start a solo voyage and check the scene and controls.')


def main(args):
    print('Solar Cutthroats | Unity Windows developer check')
    if args not in ([], ['--project-only'], ['--build']) or sys.platform != 'win32':
        print(r'Windows usage: Tools\UnityReady\READY.cmd [--project-only | --build]')
        return 2
    building = args == ['--build']
    checks = [clean_target, project]
    if not building:
        print('Read-only. This is not a live license check. No compile, build or launch test.')
        checks.insert(0, history)
    if args == ['--project-only']:
        print('Editor and module NOT checked. Double-click READY.cmd for the full local check.')
    else:
        checks.append(editor)
    result = 0
    for check in checks:
        try:
            check()
        except (OSError, ValueError) as error:
            print('[STOP]', error)
            result = 2
    if building and not result:
        try:
            build()
            return 0
        except (KeyboardInterrupt, OSError, ValueError) as error:
            print('[STOP]', str(error) or 'Interrupted')
            print('No verified player. Do not use PLAY.cmd or any partial output.')
            return 3
    print('After activation, let the project finish importing in Unity and close the Editor.')
    print(r'Then, from the project root: Tools\UnityReady\READY.cmd --build')
    return result


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
