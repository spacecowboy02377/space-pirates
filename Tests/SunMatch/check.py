"""CPU-only Flight/HDRP agreement. From the repository root: python -B Tests/SunMatch/check.py"""
import hashlib
import json
from pathlib import Path
import subprocess
import sys

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Evidence/SunMatch'
BASE = json.loads((ROOT / 'Evidence/StaticSea/report.json').read_text(encoding='utf8'))
ORIGINAL = ROOT / 'Unity/Assets/Resources/Surface/Sky.hdr'
CANDIDATE = OUT / 'SkyFlight.hdr'
sys.path.insert(0, str(ROOT / 'Tools/Rendering'))
sys.path.insert(0, str(OUT))
import check_surfaces
import haze_check
import managed
import reorient
import skyview
from managed import sea


def unit(a):
    a = np.asarray(a, dtype=float)
    return a / np.linalg.norm(a, axis=-1, keepdims=True)


def degrees(a, b):
    a, b = unit(a), unit(b)
    return float(np.degrees(np.arctan2(np.linalg.norm(np.cross(a, b)), a @ b)))


def vector(d):
    return np.array([d[k] for k in 'xyz'])


def flight(path):
    # Use the existing offline probe and the actual Three materials; no WebGL or scene imports.
    script = '''
      import {orrery, readSky} from './Tests/StaticSea/sky.mjs';
      import {point,v} from './Playtest/src/assets.js';
      const {system,haze,globe,shine,attitude,pmremMatrix}=orrery();
      system.frame({world:{frame:0,nodes:[]},ui:{moon:v(0,2850,0),port:v(0,1111,0)}},{},v(),{position:v()},true);
      const axis = l => point(l.position.clone().sub(l.target.position).normalize());
      console.log(JSON.stringify({sun:axis(system.sun),rim:axis(system.rim),night:point(globe.uniforms.sunAxis.value),
        haze:point(haze.material.uniforms.sun.value),reflection:point(shine.uniforms.lightAxis.value),
        fragment:haze.material.fragmentShader,attitude:attitude.elements,pmrem:pmremMatrix.elements,
        sky:readSky(process.argv[1])}));
    '''
    return json.loads(subprocess.check_output(['node', '--no-warnings', '--input-type=module', '-e', script, path],
                                              cwd=ROOT, timeout=30))


def disk_report(data, yaw):
    axis = vector(data['sun'])
    assert max(degrees(axis, vector(data[k])) for k in ('haze','night','reflection')) < 1e-6
    np.testing.assert_allclose(data['attitude'], BASE['flightAttitudeColumnMajor'], atol=1e-8, rtol=0)
    np.testing.assert_allclose(data['attitude'], data['pmrem'], atol=1e-12, rtol=0)
    errors = []
    for band in data['sky']['bands']:
        lon, lat = np.radians(band['lonLatDeg'])
        bearing = lon - np.radians(yaw)
        world = [np.sin(bearing)*np.cos(lat), np.sin(lat), np.cos(bearing)*np.cos(lat)]
        errors.append(degrees(world, axis))
    assert max(errors) < .025, f'Flight key vs HDRP disk errors {errors} degrees at yaw {yaw}'
    return {'diskDeg_50_10_1pct': errors, 'disk': data['sky'], 'key': data['sun']}


def atlas(data, candidate):
    # Check sampled RGBE bytes in world directions against the live Flight basis, independently
    # of the offline baker's matrix. Include both sides of the seam, the poles and the solar disk.
    src, dst = map(reorient.read_hdr, (ORIGINAL, CANDIDATE))
    h, w = dst.shape[:2]
    x, y = np.meshgrid(np.linspace(0,w-1,257,dtype=int), np.linspace(0,h-1,129,dtype=int))
    cx, cy = data['sky']['peakXY']
    xx, yy = np.meshgrid(np.arange(cx-9,cx+10), np.arange(cy-9,cy+10))
    x, y = np.append(x,xx), np.append(y,yy)
    lon, lat = ((x+.5)/w-.5)*2*np.pi, (.5-(y+.5)/h)*np.pi
    flight_rays = np.stack((-np.sin(lon)*np.cos(lat),np.sin(lat),np.cos(lon)*np.cos(lat)))
    a = np.reshape(data['attitude'], (3,3), order='F')
    p, q, r = a @ flight_rays
    u, v = (np.arctan2(r,p)/(2*np.pi)+.5)*w-.5, (.5-np.arcsin(q)/np.pi)*h-.5
    expected = np.zeros((len(x),3))
    for i in (0,1):
        for j in (0,1):
            col, row = np.floor(u).astype(int)+i, np.floor(v).astype(int)+j
            weight = (1-abs(col-u))*(1-abs(row-v))
            expected += weight[:, None]*src[row.clip(0,h-1),col%w]
    relative = abs(dst[y,x]-expected).max(axis=1) / np.maximum(expected.max(axis=1), 1e-10)
    # RGBE has a shared exponent; bound the worst channel against the brightest local channel.
    assert relative.max() < .0041, f'Atlas mismatch: {relative.max()}'
    row_area = np.sin((np.arange(h)+.5)*np.pi/h)
    power = lambda image: row_area @ image.sum(axis=1,dtype=float)
    ratio = power(dst)/power(src)
    np.testing.assert_allclose(ratio, np.ones(3), atol=.005, rtol=0)
    return {'projection':skyview.project(BASE,candidate,data,src,dst,OUT),
            'samples':len(x),'maxChannelErrorOverLocalPeak':float(relative.max()),
            'solidAngleFluxRatioRGB':ratio.tolist(), 'outputToInputRows':reorient.attitude().tolist()}


def circuit(axis):
    # StaticSea launch is in the YZ plane. Compare the managed key to Flight's recorded bearings.
    lap = np.genfromtxt(ROOT/'Evidence/StaticSea/lap.csv', delimiter=',', names=True)
    assert len(lap) == 37 and lap['frame'][-1] == BASE['orbit']['poses']-1
    t = np.radians(lap['orbitDeg'])
    x, y, z = unit(axis)
    local = y*np.cos(t) + z*np.sin(t)
    shadow = np.degrees(np.arctan2(-x, y*np.sin(t)-z*np.cos(t)))
    alt = np.degrees(np.arcsin(local))
    alt_delta = float(np.max(abs(alt-lap['flightAlt'])))
    bearing_delta = float(np.max(abs(shadow-lap['flightShadow'])))
    assert max(alt_delta, bearing_delta) < .001
    earth = BASE['orbit']['earth']/BASE['orbit']['radius']
    np.testing.assert_array_equal(local < -np.sqrt(1-earth**2), lap['earthBlockedF'])
    return {'samples':len(lap),'maxAltDeltaDeg':alt_delta,'maxShadowDeltaDeg':bearing_delta,
            'geometricEarthOccultationMismatches':0}


def rig(data):
    api = sea.api(managed.DATA)
    editor, player = managed.run(True), managed.run(False)
    assert all(editor[k] == player[k] for k in ('sun','rim'))
    light = sea.read(sea.SCRIPTS/'Rendering/LightRig.cs')
    # Guard the native-only binding assumptions; don't pretend Mono instantiated any Unity objects.
    sea.guard(light, 'Resources.Load<Cubemap>("Surface/SkyFlight")', 'if (!cube) cube = Resources.Load<Cubemap>("Surface/Sky")',
              'if (flightSky) sky.rotation.Override(0f);', 'return flightSky || !cube;',
              'Vector3 incoming = -sunward;', 'Directional(root, "Sun", incoming,',
              'Directional(root, "Rim", -fillward,', 'Shader.SetGlobalVector("_SolarSunward", sunward)',
              'go.transform.rotation = Quaternion.LookRotation(direction);', 'sky.hdriSky.Override(cube)')
    errors = {k:degrees(editor[k], vector(data[k])) for k in ('sun','rim')}
    assert max(errors.values()) < .001
    # The shared sky is still a valid fallback. Reconstruct the same native-only Euler convention as StaticSea.
    bearing = float(sea.one(light, r'const float SunBearing = ([\d.]+)f;'))
    elevation = float(sea.one(light, r'Quaternion.Euler\(([\d.]+)f, SunBearing - 180f, 0f\)'))
    longitude = float(sea.one(light, r'Mathf.Repeat\(([\d.]+)f - SunBearing, 360f\)'))
    def polar(az, el):
        a, b = np.radians([az, el])
        return np.array([np.sin(a)*np.cos(b), np.sin(b), np.cos(a)*np.cos(b)])
    lon, lat = BASE['sky']['bands'][1]['lonLatDeg']
    legacy = polar(bearing, elevation)
    fallback_error = degrees(legacy, polar(lon - (longitude-bearing), lat))
    assert fallback_error < .025
    preview = sea.one(sea.read(sea.RESOURCES/'OrbitalHaze.shader'), r'normalize\(float3\(([-.\d,]+)\)\)')
    preview_error = degrees(legacy, list(map(float, preview.split(','))))
    assert preview_error < .001
    staged = ORIGINAL.parent/CANDIDATE.name
    if staged.exists():
        assert hashlib.sha256(staged.read_bytes()).digest() == hashlib.sha256(CANDIDATE.read_bytes()).digest()
    return {'api':api, 'editor':editor, 'standalone':player, 'axisErrorsDeg':errors,
            'assetPresent':staged.exists(), 'yawDeg':0, 'originalFallbackDiskErrorDeg':fallback_error,
            'unboundPreviewVsFallbackKeyDeg':preview_error}


def main():
    if not CANDIDATE.exists():
        raise FileNotFoundError('Run python -B Evidence/SunMatch/reorient.py first')
    with CANDIDATE.open('rb') as stream:
        assert check_surfaces.inspect_sky(stream)[:2] == (4096, 2048)
    data = flight(CANDIDATE)
    lighting = rig(data)
    axis = lighting['editor']['sun']
    target = vector(data['sun'])
    result = disk_report(data, lighting['yawDeg'])
    hashes = {path.name:hashlib.sha256(path.read_bytes()).hexdigest() for path in (ORIGINAL,CANDIDATE)}
    assert hashes[ORIGINAL.name] == reorient.SHA
    result.update({'method':'Offline RGBE + StaticSea/Three + managed references + D3D11 constant folding. No Unity import or GPU.',
                   'sha256':hashes,'rig':lighting, 'atlas':atlas(data,result), 'lap':circuit(axis),
                   'haze':haze_check.check(data['fragment'],axis,target),
                   'bearingDeg':float(np.degrees(np.arctan2(target[0],target[2])) % 360),
                   'elevationDeg':float(np.degrees(np.arcsin(target[1]))),
                   'originalKeyDeltaDeg':degrees(target, vector(BASE['observations']['unityKey'])),
                   'originalHazeDeltaDeg':degrees(target, vector(BASE['observations']['unityHaze']))})
    result['yawOnlyFloorDeg'] = result['elevationDeg'] - BASE['sky']['bands'][1]['lonLatDeg'][1]
    (OUT/'report.json').write_text(json.dumps(result, indent=2, allow_nan=False)+'\n', encoding='utf8')
    print('PASS: disk errors (deg)', result['diskDeg_50_10_1pct'], 'managed axes', lighting['axisErrorsDeg'])
    print(f"{result['atlas']['samples']} sky samples, {result['lap']['samples']} lap samples, "
          f"{len(result['haze']['cases'])} folded haze samples. Optional SkyFlight: {lighting['editor']['policy']}, "
          f"in Unity assets: {lighting['assetPresent']}. See Evidence/SunMatch/report.json.")


if __name__ == '__main__':
    main()
