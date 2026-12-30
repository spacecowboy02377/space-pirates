"""Recheck the export with both loaders and write a geometric audit, offline."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

import numpy as np

sys.dont_write_bytecode = True
from geometry import ROOT, load
from export import OUTPUT

TOOLS = ROOT / 'Tools/Anchors'
EVIDENCE = ROOT / 'Evidence/Anchors'


def clipped_area(tris, center, half):
    """Exact planar clipping, not the fraction of vertices inside a box."""
    low, high = center - half, center + half
    lo, hi = tris.min(axis=1), tris.max(axis=1)
    inside = ((lo >= low) & (hi <= high)).all(1)
    touch = ((hi >= low) & (lo <= high)).all(1)
    a, b, c = tris[inside].transpose(1, 0, 2)
    total = np.linalg.norm(np.cross(b - a, c - a), axis=1).sum()
    for tri in tris[touch & ~inside]:
        polygon = list(tri)
        for i in range(3):
            for sign, value in ((1, low[i]), (-1, high[i])):
                clipped = []
                for j, b in enumerate(polygon):
                    a = polygon[j - 1]
                    da, db = sign * (a[i] - value), sign * (b[i] - value)
                    if (da >= 0) != (db >= 0):
                        clipped.append(a + (b - a) * (da / (da - db)))
                    if db >= 0:
                        clipped.append(b)
                polygon = clipped
        if len(polygon) >= 3:
            edges = np.array(polygon[1:]) - polygon[0]
            total += np.linalg.norm(np.cross(edges[:-1], edges[1:]), axis=1).sum()
    return total / 2


def box_for(group, lower):
    # Historical baseline only. Current collision uses measured UV sheets and drive banks.
    return (np.array([0, -10 if lower else 12, 6 if group == 'ForeSail' else -6]),
            np.array([8, 5.7 if lower else 8.5, 5.8]))


def coverage():
    lines = ['Historical comparison only: overlap with retired boxes, NOT live collision coverage.',
             'centers (0,12,+/-6), half (8,8.5,5.8); 02 wings (0,-10,+/-6), half (8,5.7,5.8).',
             'Faces clipped at all six planes; fore is +Z. No flags, stays, spars or render motion.',
             'ID  curtain                        group         area m2    inside m2   overlap']
    counts = dict(batches=0, vertices=0, triangles=0)
    for key, ship in json.loads(OUTPUT.read_bytes()).items():
        meshes = load(key)
        counts['batches'] += len(meshes)
        counts['vertices'] += sum(len(m.p) for m in meshes.values())
        counts['triangles'] += sum(len(m.f) for m in meshes.values())
        for sail in ship['sails']:
            m = meshes[sail['mesh']]
            lower = sail['layer'] == 'lower'
            # Two matching sides; count the area only once.
            area = clipped_area(m.p[m.f], *box_for(m.group, lower)) / 2
            lines.append(f"{key}  {m.name:30} {m.group:10} {sail['area']:11.3f} {area:12.3f} {100*area/sail['area']:8.3f}%")
    return '\n'.join(lines + ['', 'Paired Unity SCF2 / GLB: ' + ', '.join(f'{v} {k}' for k,v in counts.items())])


def run(*args, **opts):
    p = subprocess.run(args, cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, **opts)
    print(p.stdout, end='')
    p.check_returncode()
    return p.stdout.strip()


def main():
    results = ['Solar Cutthroats | fleet anchor check | local metres, +X starboard, +Y up, +Z bow',
               run(sys.executable, '-B', TOOLS / 'export.py', '--check'),
               run(sys.executable, '-B', TOOLS / 'combat.py', '--check'),
               run(sys.executable, '-B', TOOLS / 'test_anchors.py')]
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    # Keep .NET obj/bin, including intermediate files, out of every shared directory.
    with tempfile.TemporaryDirectory(prefix='anchor-check-', dir=EVIDENCE) as tmp:
        env = dict(os.environ, TMP=tmp, TEMP=tmp, DOTNET_CLI_TELEMETRY_OPTOUT='1')
        run('dotnet', 'build', TOOLS / 'AnchorCheck.csproj', '-c', 'Release', '--artifacts-path', tmp,
            '--nologo', '--verbosity', 'quiet', env=env)
        results += ['Unmodified FleetMesh.cs with Shipyard recording Unity types + live Simulation/*.cs (not an editor run)',
                    run('dotnet', Path(tmp) / 'bin/AnchorCheck/release/AnchorCheck.dll', OUTPUT, env=env)]
        geo = Path(tmp) / 'surface'
        run('dotnet', 'build', ROOT / 'Tests/Geometry/Geometry.csproj', '-c', 'Release',
            '--artifacts-path', geo, '--nologo', '--verbosity', 'quiet', env=env)
        results += ['Live sweep: actual launch commands and area-weighted surface probes via World.Step.',
                    run('dotnet', geo / 'bin/Geometry/release/Geometry.dll', env=env, encoding='utf-8')]
    results += ['Playtest Three.js GLTFLoader, geometry only (not a WebGL render)',
                run('node', TOOLS / 'check_web.mjs'), coverage()]
    print(results[-1])
    (EVIDENCE / 'verification.txt').write_text('\n\n'.join(results) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
