"""Opt-in check of the staged, HDRP-only matched sky; no Unity process or shared outputs."""
import hashlib
import io
import json
import os
from pathlib import Path
import runpy
import subprocess
import sys
import tempfile
from unittest.mock import patch

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/SkyImport'
SURFACE = ROOT / 'Unity/Assets/Resources/Surface'
SOURCE = ROOT / 'Evidence/SunMatch/SkyFlight.hdr'
sys.path.insert(0, str(ROOT / 'Tools/Rendering'))
sys.path.insert(0, str(SOURCE.parent))
from check_surfaces import inspect_sky
from reorient import read_hdr
import verify


def assets():
    staged = SURFACE / SOURCE.name
    assert staged.is_file(), f'Not staged: {staged}'
    assert staged.read_bytes() == SOURCE.read_bytes(), 'SkyFlight differs from SunMatch'
    with staged.open('rb') as stream:
        try:
            inspect_sky(io.BytesIO(stream.read(4096)))
        except ValueError as e:
            assert 'truncated' in str(e)
        else:
            raise AssertionError('Accepted truncated SkyFlight')
    expected = json.loads((SOURCE.parent / 'report.json').read_text())['sha256']
    result = {}
    for path in (staged, SURFACE / 'Sky.hdr'):
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        assert digest == expected[path.name], f'Changed panorama: {path}'
        with path.open('rb') as stream:
            w, h, exponent = inspect_sky(stream)
            assert (w, h) == (4096, 2048) and not stream.read(1), path
        result[path.name] = dict(sha256=digest, width=w, height=h, peakExponent=exponent)
    return result


def audit():
    # The release audit normally writes Evidence/QA. Redirect just its report, never its reads.
    def private_report(path, text):
        assert path == ROOT / 'Evidence/QA/Asset-check.json'
        return (OUT / path.name).write_bytes(text.encode())
    with patch.object(Path, 'write_text', private_report):
        audit = runpy.run_path(str(HERE.parent / 'Assets/check.py'))['checked']
    assert len(audit['surface']) == 23 and 'Sky.hdr' in audit['surface']
    return {name: len(items) for name, items in audit.items()}


def rig_source(work):
    # Link verbatim method bodies to the recording sinks. Compile the full real rig separately.
    rig = (verify.ASSETS / 'Scripts/Rendering/LightRig.cs').read_text(encoding='utf-8-sig')
    def between(start, end):
        return rig[rig.index(start):rig.index(end, rig.index(start))]
    body = (between('const float DaylightEV', 'static int quality') +
            between('static bool ConfigureSky(', 'static void ConfigureLighting(') +
            between('static void ConfigurePost(', '/// <summary>'))
    source = work / 'RigMethods.cs'
    source.write_text(rig[:rig.index('namespace Solar')] + 'namespace Solar { static partial class Probe {\n' + body + '}}')
    return source


def managed(work):
    cache = Path(os.environ['LOCALAPPDATA']) / 'Unity/cache/packages/packages.unity.com'
    verify.check_package(verify.EDITOR)
    for mode in ('player', 'editor'):
        verify.compile_check(verify.EDITOR, cache, work / mode, editor_mode=mode == 'editor', full_project=True)
    work /= 'editor'
    data = verify.EDITOR / 'Data'
    editor = data / 'Managed/UnityEngine'
    # Reuse only flags and references from this private compilation, not existing build outputs.
    rsp = (work / 'Solar.Editor.rsp').read_text(encoding='utf-8-sig').splitlines()
    flags = [x for x in rsp if x.startswith('/') and not x.startswith(('/out:', '/target:'))]
    sources = [HERE / 'Import.cs', HERE / 'Rig.cs', rig_source(work), verify.ASSETS / 'Editor/SurfaceImporter.cs']
    flags += ['/target:exe', '/out:Probe.exe', *(f'"{p}"' for p in sources)]
    (work / 'probe.rsp').write_text('\n'.join(flags), encoding='utf-8-sig')
    env = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_HOME=str(work), MONO_PATH=str(editor))
    subprocess.run([data / 'NetCoreRuntime/dotnet.exe', data / 'DotNetSdkRoslyn/csc.dll', '/noconfig', '@probe.rsp'],
                   cwd=work, env=env, check=True, timeout=45)
    output = subprocess.check_output([data / 'MonoBleedingEdge/bin/mono.exe', '--optimize=-inline', 'Probe.exe', verify.PROJECT],
                                     cwd=work, env=env, text=True, timeout=30).splitlines()
    picks, rejected = {}, []
    for line in output[:-1]:
        if line.startswith('REJECT '):
            rejected.append(line.removeprefix('REJECT '))
            continue
        tag, scenario, path, yaw, x, y, z = line.split()
        assert tag == 'PICK', line
        picks[scenario] = dict(path=None if path == '-' else path, yaw=float(yaw) if path != '-' else None,
                               sunward=list(map(float, (x, y, z))))
    assert picks['missing'] == picks['unloadable'] and picks['matchedOnly'] == picks['both']
    assert picks['neither']['sunward'] == picks['both']['sunward']
    assert len(set(rejected)) == 4 and output[-1].startswith('OK ')
    print(output[-1])
    return picks, output[-1], rejected


def flight_axis():
    script = '''
      import {orrery} from './Tests/StaticSea/sky.mjs';
      import {point,v} from './Playtest/src/assets.js';
      const {system} = orrery();
      system.frame({world:{frame:0,nodes:[]},ui:{moon:v(0,2850,0),port:v(0,1111,0)}},{},v(),{position:v()},true);
      const {sun} = system;
      console.log(JSON.stringify(point(sun.position.clone().sub(sun.target.position).normalize()).toArray()));
    '''
    return json.loads(subprocess.check_output(['node', '--no-warnings', '--input-type=module', '-e', script], cwd=ROOT, timeout=30))


def luminance(pick, other):
    # Scene-linear RGBE. Core RP latitude/longitude: atan2(world X, world Z) + HDRP yaw.
    y = read_hdr(verify.PROJECT / pick['path']) @ np.array([.2126, .7152, .0722], dtype=np.float32)
    h, w = y.shape
    peak = float(y.max())
    yaw = np.deg2rad(pick['yaw'])
    weights = np.sin((np.arange(h) + .5) * np.pi / h)
    mean = float(weights @ y.mean(axis=1, dtype=float) / weights.sum())

    def at(axis):
        a, b, c = axis / np.linalg.norm(axis)
        u = .5 + (np.arctan2(a, c) + yaw) / (2 * np.pi)
        v = .5 - np.arcsin(b) / np.pi
        return float(y[int(h * v), int(w * (u % 1))])

    axis = pick['sunward']
    errors = []
    for frac in (.5, .1, .01):
        row, col = np.where(y >= peak * frac)
        lon = ((col + .5) / w - .5) * 2 * np.pi - yaw
        lat = (.5 - (row + .5) / h) * np.pi
        rays = np.stack([np.sin(lon)*np.cos(lat), np.sin(lat), np.cos(lon)*np.cos(lat)])
        disk = rays @ (y[row, col] * weights[row])
        errors.append(float(np.degrees(np.arctan2(np.linalg.norm(np.cross(disk, axis)), disk @ axis))))
    on, off = at(axis), at(other['sunward'])
    assert max(errors) < .01 and on > .8 * peak > 8 > off, (pick, on, peak, off, errors)
    print(f"{pick['path']}: yaw {pick['yaw']}, key Y {on:.2f}, wrong key Y {off:.5f}, max disk error {max(errors):.6f} deg")
    return dict(peakY=peak, solidAngleMeanY=mean, keyY=on, wrongKeyY=off, errorsDeg_50_10_1pct=errors)


if __name__ == '__main__':
    if not __debug__:
        sys.exit('Run without -O; assertions required')
    OUT.mkdir(exist_ok=True)
    result = dict(method='CPU source RGBE, managed Editor + player builds, recorded native boundaries. No Unity import or GPU.',
                  images=assets(), audit=audit(), flightSunward=flight_axis())
    with tempfile.TemporaryDirectory(dir=OUT) as folder:
        picks, result['policy'], result['warnAndReject'] = managed(Path(folder))
    result['selection'] = picks
    matched, fallback = picks['both'], picks['missing']
    np.testing.assert_allclose(matched['sunward'], result['flightSunward'], atol=1e-6, rtol=0)
    a = result['matched'] = luminance(matched, fallback)
    b = result['fallback'] = luminance(fallback, matched)
    ratio = result['meanYRatio'] = a['solidAngleMeanY'] / b['solidAngleMeanY']
    assert abs(ratio - 1) < .005, ratio
    (OUT / 'report.json').write_text(json.dumps(result, indent=2, allow_nan=False) + '\n', encoding='utf-8')
    print(f'PASS: solid-angle mean luminance ratio {ratio:.8f}; Evidence/SkyImport/report.json')
