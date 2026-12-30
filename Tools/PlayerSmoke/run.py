"""Build and exercise the native Windows HDRP probe in a fresh project copy (licensed Editor required)."""
import argparse
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

from PIL import Image, ImageChops, ImageStat

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / 'Tests/PlayerSmoke'
FLAG = '--solar-player-smoke'
SIZE = (1280, 720)


def options(args):
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument(FLAG, action='count', required=True, help='explicitly allow a Unity build and graphics run')
    parser.add_argument('--editor', type=Path, default=os.environ.get('UNITY_EDITOR') or
                        'C:/Program Files/Unity 2022.3.57f1/Editor/Unity.exe')
    parsed = parser.parse_args(args)
    if parsed.solar_player_smoke != 1:
        parser.error('specify ' + FLAG + ' exactly once')
    return parsed


def commands(editor, stage):
    build = [editor, '-batchmode', '-quit', '-buildTarget', 'Win64', '-projectPath', stage / 'Project',
             '-executeMethod', 'Solar.SmokePlayer.Build', FLAG, '-logFile', stage.parent / 'Editor.log']
    play = [stage / 'Player/SolarProbe.exe', FLAG, '-force-d3d11', '-screen-fullscreen', '0',
            '-screen-width', str(SIZE[0]), '-screen-height', str(SIZE[1]), '-logFile', stage.parent / 'Player.log']
    return build, play


def copy_project(source, stage):
    project = stage / 'Project'
    project.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(source / name, project / name, copy_function=shutil.copyfile)
    (stage / '.solar-player-smoke').touch(exist_ok=False)


def check_log(text):
    # Native diagnostics may precede the MonoBehaviour or arrive after Application.Quit.
    bad = re.compile(r'\b(?:\w*Exception:|Assertion failed|Fatal error|DXGI_ERROR_|GPU crash|Shader Unsupported|'
                     r'Shader error|Shader compilation failed|Unable to find shader|Invalid pass index|'
                     r'Failed to (?:create|load|compile|initialize graphics)|Incomplete Surface/|Surface/Sky.hdr was not imported)|'
                     r'(?:shader|material|render pipeline|d3d11|graphics device).*'
                     r'(?:not supported|unsupported|not found|missing|failed|error:|lost)', re.I)
    if not text.strip():
        raise ValueError('empty Player.log')
    for line in text.splitlines():
        if bad.search(line):
            raise ValueError('Player.log: ' + line[:400])


def motion(start, end):
    width, height = start.size
    centre = (width // 4, height // 4, 3 * width // 4, 3 * height // 4)
    for image in (start, end):
        red, green, blue = image.split()
        rb = ImageChops.darker(red, blue).point(lambda x: 255 if x >= 210 else 0)
        pink = ImageChops.multiply(rb, green.point(lambda x: 255 if x < 35 else 0))
        if pink.histogram()[255] > width * height * .001:
            raise ValueError('magenta shader-error pixels')
        if ImageStat.Stat(image.crop(centre).convert('L')).stddev[0] < 4:
            raise ValueError('blank or flat centre of frame')
    delta = ImageChops.difference(start.crop(centre), end.crop(centre)).convert('L')
    fraction = sum(delta.histogram()[13:]) / (delta.width * delta.height)
    if fraction < .01:
        raise ValueError('frozen frame: less than 1% centre motion above noise')
    return fraction


def read_png(path):
    with Image.open(path) as image:
        if image.format != 'PNG' or image.size != SIZE:
            raise ValueError(f'{path}: expected a {SIZE} PNG')
        image.verify()
    with Image.open(path) as image:
        return image.convert('RGB')


def percentiles(values, minimum):
    if len(values) < minimum or not all(type(v) in (int, float) and math.isfinite(v) and v > 0 for v in values):
        raise ValueError('missing, non-finite or non-positive timing samples')
    ordered = sorted(values)
    return {'count': len(ordered), **{f'p{p}': ordered[math.ceil(p * len(ordered) / 100) - 1] for p in (50, 95, 99)}}


def validate_hulls(hulls, folder):
    if [h['design'] for h in hulls] != [2, 5, 10, 24]:
        raise ValueError('expected hulls 02, 05, 10, 24 exactly once')
    results = []
    for hull in hulls:
        code = f"{hull['design']:02d}"
        if (hull['hdrpFrames'] != 184 or len(hull['wallMs']) != 120 or
                not (len(hull['gpuMs']) == len(hull['cpuMs']) <= 120) or
                not (math.isfinite(hull['metres']) and hull['metres'] > 30 and
                     math.isfinite(hull['cameraMetres']) and hull['cameraMetres'] > 5)):
            raise ValueError(f'{code}: incomplete render, timing or motion record')
        stats = {key: percentiles(hull[key], 60) for key in ('wallMs', 'cpuMs', 'gpuMs')}
        changed = motion(read_png(folder / f'{code}-start.png'), read_png(folder / f'{code}-end.png'))
        results.append({'design': code, 'metres': hull['metres'], 'cameraMetres': hull['cameraMetres'],
                        'changedCentreFraction': changed, 'fps': len(hull['wallMs']) * 1000 / sum(hull['wallMs']), **stats})
    return results


def verify_run(run_dir):
    check_log((run_dir / 'Player.log').read_text(encoding='utf-8-sig', errors='replace'))
    folder = run_dir / 'frames'
    report = json.loads((folder / 'report.json').read_text(encoding='utf-8-sig'))
    if (report['pipeline'] != 'HDRenderPipeline' or report['api'] != 'Direct3D11' or
            not report['gpu'] or re.search('Basic Render Driver|WARP|software|Null Device', report['gpu'], re.I) or
            (report['width'], report['height']) != SIZE):
        raise ValueError('expected native hardware D3D11 HDRP frames at the requested resolution')
    report['hulls'] = validate_hulls(report['hulls'], folder)
    with (run_dir / 'summary.json').open('x', encoding='utf-8') as output:
        json.dump(report, output, indent=2, allow_nan=False)
    return report


def run(editor):
    editor = editor.resolve(strict=True)
    if not editor.is_file() or editor.name.lower() != 'unity.exe':
        raise ValueError('set UNITY_EDITOR to the Unity 2022.3.57f1 Editor executable')
    run_dir = Path(tempfile.mkdtemp(prefix='run-', dir=OUTPUT))
    print('Evidence:', run_dir, flush=True)
    with tempfile.TemporaryDirectory(prefix='work-', dir=run_dir) as work:
        stage = Path(work)
        copy_project(ROOT / 'Unity', stage)
        build, play = commands(editor, stage)
        subprocess.run(build, cwd=stage, check=True, timeout=7200)
        if not play[0].is_file() or not play[0].stat().st_size:
            raise FileNotFoundError('no smoke player built; inspect Editor.log')
        subprocess.run(play, cwd=play[0].parent, check=True, timeout=300)
    report = verify_run(run_dir)
    print('PASS: native HDRP,', report['gpu'])
    for h in report['hulls']:
        print(f"  {h['design']}: {h['fps']:.1f} fps, p95 wall {h['wallMs']['p95']:.2f} ms, GPU {h['gpuMs']['p95']:.2f} ms")


if __name__ == '__main__':
    try:
        run(options(sys.argv[1:]).editor)
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        sys.exit(f'FAIL: {error}')
