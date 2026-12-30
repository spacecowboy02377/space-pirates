"""Inspect the real stage and key through StaticSea's managed recorder, without launching Unity."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import math
import shutil
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'Tests/StaticSea'))
import managed

RADIUS = 965


def dot(a, b):
    return sum(i*j for i, j in zip(a, b))


def inspect(label, record):
    rig = record['rig']
    sun, = (light for light in rig['lights'] if light['sun'])
    assert sun['shadows'] and all(not l['shadows'] for l in rig['lights'] if not l['sun'])
    assert all(not obj['casts'] for obj in record['bodies'])
    print(label, 'key', sun['forward'], 'shadow-only masks', len(record['masks']), flush=True)
    assert len(record['masks']) == 1, 'Earth must block the key without rendering a second globe'
    mask, = record['masks']
    assert mask['opaque'] and mask['origin'] == [0,0,0]
    inc = mask['incoming']
    assert math.dist(inc, sun['forward']) < 1e-5
    assert math.dist(inc, [-v for v in rig['global']]) < 1e-5
    assert abs(dot(mask['up'], mask['right'])) < 1e-5
    assert abs(dot(inc, mask['up'])) < 1e-5 and abs(dot(inc, mask['right'])) < 1e-5
    pts = [[v*s for v,s in zip(p,mask['scale'])] for p in mask['points']]
    ids = mask['indices']
    assert len(ids) % 3 == 0 and 3 < len(ids) <= 512*3
    assert pts[0] == [0,0,0] and len(pts)==1+len(ids)//3
    assert all(p[2] == 0 for p in pts)
    assert len(mask['normals']) == len(pts) and all(n == [0,0,-1] for n in mask['normals'])
    assert all(abs(math.hypot(*p)-RADIUS) < .001 for p in pts[1:])
    arcs = set()
    depths = []
    for a,b,c in zip(ids[::3],ids[1::3],ids[2::3]):
        assert a == 0 and b != c and c and b and c not in arcs
        assert b==1+c%(len(pts)-1)
        arcs.add(c)
        x,y,_ = pts[b]; u,v,_ = pts[c]
        signed = x*v-y*u
        assert signed < 0, 'caster faces away from the light'
        depths.append(-signed/math.hypot(x-u,y-v))
    assert len(arcs) == len(pts)-1
    error = RADIUS-min(depths)
    assert error < .04, f'limb misregistration: {error}m'
    # Independent one-way rays: every exterior point whose ray hits Earth must cross this disc.
    # Use the polygon support function from the actual edges, not a circular approximation.
    checks = 0
    edges = [(pts[b][0]+pts[c][0],pts[b][1]+pts[c][1],depth) for b,c,depth in zip(ids[1::3],ids[2::3],depths)]
    halfplanes = [(x/math.hypot(x,y),y/math.hypot(x,y),d) for x,y,d in edges]
    for shell in (1060,1250,1590):
        for rho in (0,20,915,964.95,965.05,shell-1):
            for side in (-1,1):
                for j in range(37):
                    az = j*2*math.pi/37
                    x,y,z = rho*math.cos(az),rho*math.sin(az),side*math.sqrt(shell**2-rho**2)
                    p = [x*i+y*k+z*l for i,k,l in zip(mask['right'],mask['up'],inc)]
                    along = dot(p,sun['forward'])
                    hit = along>0 and dot(p,p)-along*along < RADIUS**2
                    actual = z>0 and all(x*i+y*k <= d for i,k,d in halfplanes)
                    assert actual==hit, (label,shell,rho,side,j)
                    checks+=1
    print(f'PASS {label}: {len(arcs)} triangles, max deficit {error*1000:.3f} mm; {checks} front/back rays')


def main():
    out = ROOT/'Evidence/Umbra'; out.mkdir(exist_ok=True,parents=True)
    with TemporaryDirectory(dir=out) as tmp:
        work=Path(tmp)
        record=managed.capture(work,managed.RESOURCES/'Surface/SkyFlight.hdr')
        inspect('SkyFlight',record)
        for choice in ('Sky','no panorama'):
            cubes = work/choice
            (cubes/'Surface').mkdir(parents=True)
            if choice=='Sky':
                shutil.copyfile(managed.RESOURCES/'Surface/Sky.hdr',cubes/'Surface/Sky.hdr')
            alt=json.loads(managed.run(work,managed.CORE/'dotnet.exe','exec','--runtimeconfig',
                                       managed.CSC/'csc.runtimeconfig.json','Lap.dll',managed.RESOURCES,cubes,'lap'))
            assert alt['rig']['sky']==record['fallback' if choice=='Sky' else 'empty']['sky']
            inspect(choice,alt)
    print('Managed geometry and lighting; not an HDRP GPU capture.')


if __name__=='__main__':
    main()
