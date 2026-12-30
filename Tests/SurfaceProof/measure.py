"""Additional real-geometry witnesses for SurfaceMatch; run via run.py in a private copy."""
import copy
import hashlib
import importlib.util
import json
import re
import struct
import sys
from collections import Counter, defaultdict
from pathlib import Path
import numpy as np
import bounds
import fxcontrol

ROOT = Path.cwd().resolve()
HERE = Path(__file__).resolve().parent
if not __debug__ or ROOT.parent != HERE.parents[1] / 'Evidence/SurfaceProof' or not ROOT.name.startswith('private-'):
    raise RuntimeError('Run python -B Tests/SurfaceProof/run.py instead')
sys.path[:0] = [str(ROOT / 'Tests/SurfaceMatch'), str(ROOT / 'Tools/ShipLOD')]
import check as gate
from check import audit, evidence, managed, primitives
from fleet import pair
spec = importlib.util.spec_from_file_location('fitted', ROOT / 'Tests/FittedFleet/check.py')
fit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(fit)


def chart(uv, f):
    st = uv[f].astype(float)
    det = np.linalg.det(st[:, 1:] - st[:, :1])
    assert np.all(det != 0)
    return np.sign(det)


def shared(f, sign):
    return np.intersect1d(f[sign < 0], f[sign > 0])


def harbor(web):
    result = {}
    for name in sorted(audit.CREW | {'Port', 'Market'}):
        raw = (managed.RES / f'Harbor/{name}.bytes').read_bytes()
        glb = fit.decode(ROOT / f'Art/Harbor/Web/{name}.glb')
        offset = 8
        rows = Counter()
        for i, primitive in enumerate(glb[0]['meshes'][0]['primitives']):
            assert 'TANGENT' not in primitive['attributes']
            v, t = struct.unpack_from('<II', raw, offset + 36)
            offset += 44
            vb, ib = fit.data(glb, 2*i), fit.data(glb, 2*i+1)
            assert vb == raw[offset:offset + 32*v] and ib == raw[offset + 32*v:offset + 32*v + 2*t]
            offset += 32*v + 2*t
            uv = np.frombuffer(vb, '<f4').reshape(-1, 8)[:, 6:]
            f = np.frombuffer(ib, '<u2').reshape(-1, 3)
            seam = shared(f, chart(uv, f))
            if len(seam):
                assert name=='Port' and glb[0]['materials'][i]['name']=='rose'
                batch=web['models'][name][i]
                vertex=np.frombuffer(vb,'<f4').reshape(-1,8)
                for face in f[np.isin(f,seam).any(axis=1)]:
                    vertices=np.column_stack([vertex[face,:6],np.zeros((3,4)),vertex[face,6:]])
                    _,_,_,_,flight,analytic,_=audit.frames(vertices,vertices,batch,False)
                    assert min(*flight,*analytic)>.9
                    rows['derivativeChecks']+=1
            rows.update(vertices=v, triangles=len(f), primitives=1, sharedOpposite=len(seam),
                        adjacentTriangles=np.isin(f, seam).any(axis=1).sum())
        assert offset == len(raw)
        result[name] = dict(rows)
    return result


def directional(p, n, uv, tangent, f, w=audit.WEIGHT):
    # Vectorized shortlist, not a second sampler: replay suspicious faces in audit.trace using real Three.
    q = p[f].astype(float)
    edges = q[:, 1:] - q[:, :1]
    normals = n[f].astype(float)
    t = tangent[f].astype(float)
    wn = audit.unit(w @ audit.unit(normals))
    facing = (audit.unit(np.cross(edges[:, 0], edges[:, 1])) * wn).sum(axis=1)
    nt, nn = w @ t, w @ normals
    nb = np.cross(nn, nt[:, :3]) * np.where(nt[:, 3:] > 0, 1, -1)
    web = audit.unit(t[:, :, :3])
    b = audit.unit(np.cross(audit.unit(normals), web) * t[:, :, 3:])
    def cosine(st, x, y):
        coords = st[f].astype(float)
        gradient = audit.unit(np.linalg.solve(coords[:, 1:] - coords[:, :1], edges))
        return (gradient * audit.unit(np.stack([x, y], axis=1))).sum(axis=2)
    native = cosine(uv, nt[:, :3], nb)
    flipped = uv.copy()
    flipped[:, 1] = 1 - uv[:, 1]
    assert (chart(flipped, f[:, [0, 2, 1]]) == chart(uv, f)).all()
    flipped = flipped.astype(float)
    flipped[:, 1] *= -1  # bitangent sign in current assets.js; mirrored X cancels in the dot product
    flight = cosine(flipped, w @ web, w @ b)
    axes = np.column_stack([native, flight])
    return axes, facing


def sweep(parts):
    # Additional *geometric* probes, independent of the single SurfaceMatch texel location.
    # Do not suppress directions just because a particular painted texel is flat.
    result=Counter(); failures=Counter()
    for _,name,_,p,n,uv,t,f in parts:
        if name not in ('Hull_laminate','Bow_laminate','Stern_laminate'): continue
        for i in range(1,20):
            for j in range(1,20-i):
                axes,front=directional(p,n,uv,t,f,np.array([i,j,20-i-j])/20)
                strong=(front>.8)&(abs(axes).min(axis=1)>.5)
                negative=axes.min(axis=1)<0
                result.update(probes=len(f),strong=strong.sum(),strongInverted=(strong&negative).sum(),
                              weakNegative=(~strong&negative).sum())
                for idx in np.flatnonzero(negative&strong):failures[f'{name}/{idx}']+=1
    return dict(counts=result, byFace=failures)


def fleet(native):
    models, extra, expected, painted = {}, {}, {}, {}
    for key in fit.HULLS:
        for far in (False, True):
            ident = ('lod/' if far else '') + key
            if far:
                assert (ROOT / f'Art/ShipLOD/Fleet/{key}.bytes').read_bytes() == (managed.RES / f'FleetLOD/{key}.bytes').read_bytes()
            source = ROOT / ('Art/ShipLOD' if far else 'Art/Shipyard') / f'Web/{key}.glb'
            original = fit.decode(source)
            fitted = fit.decode(ROOT / 'Art/FittedFleet' / ('Far' if far else 'Near') / (key + '.glb'))
            fit.base(fitted, original)
            mats, parts, _, sizes = pair(key, far)
            digest = hashlib.sha256()
            for i, (material, m) in enumerate(zip(original[0]['materials'], mats, strict=True)):
                digest.update(repr(m[:-1]).encode())
                digest.update(m[-1] or b'')
                if m[-1]:
                    pbr = material[fit.PBR]
                    assert pbr['baseColorFactor'] == [1, 1, 1, 1]
                    if any(m[4]):
                        assert material['emissiveTexture'] == pbr['baseColorTexture']
                        painted[ident, material['name']] = material['emissiveFactor']
            expanded = copy.deepcopy(native[ident]); totals = Counter(); problems = {}
            for k, (group, name, slot, p, n, uv, t, f) in enumerate(parts):
                assert expanded[k]['name'] == name and expanded[k]['triangles'] == len(f)
                digest.update(repr((group, name, slot)).encode())
                for attr in (p, n, uv): digest.update(attr[f].tobytes())
                sign = chart(uv, f)
                wrong = t[f, 3] != sign[:, None]
                mixed = np.ptp(t[f, 3], axis=1) > 0
                axes, facing = directional(p, n, uv, t, f)
                inverse = axes.min(axis=1) < 0
                eligible = (facing > .8) & (abs(axes).min(axis=1) > .5)
                row = dict(vertices=len(p), triangles=len(f), mixed=mixed.sum(), wrongCorners=wrong.sum(),
                           wrongFaces=wrong.any(axis=1).sum(), sharedOpposite=len(shared(f, sign)),
                           negativeDot=inverse.sum(), strongBeforeGreen=(inverse & eligible).sum())
                totals.update(row)
                if row['wrongFaces'] or row['negativeDot']: problems[name] = row
                # Keep the whole three-batch case in both arms, plus any other suspicious face.
                full = ident == 'lod/05' and name in ('Hull_laminate', 'Bow_laminate', 'Stern_laminate')
                selected = inverse | wrong.any(axis=1)
                if ident=='lod/24' and name=='Bow_laminate': selected[1729]=True
                indices = range(len(f)) if full else np.flatnonzero(selected)
                v = np.column_stack([p, n, t, uv])
                expanded[k]['sample'] = [dict(i=int(i), corners=v[f[i]].tolist()) for i in indices]
                for i in indices: expected[ident, k, int(i)] = axes[i]
            if any(row['sample'] for row in expanded): extra[ident] = expanded
            models[ident] = dict(totals=totals, byException=problems, geometryPaint=digest.hexdigest(), sizes=sizes)
            if ident=='lod/05':models[ident]['grid']=sweep(parts)
    return models, extra, expected, painted


def bow24(row, maps):
    # On a uniform-W triangle a strongly skewed tangent can still point backwards.
    # Use the same physical point in the real GLB corners and the SCF2 reference.
    shader=row['shader'];wc=np.array(shader['rawCorners'])
    _,parts,_,_=pair('24',True)
    _,name,_,p,n,uv,t,f=parts[row['slot']]
    assert name==row['mesh']=='Bow_laminate'
    ix=f[1729];nc=np.column_stack([p[ix],n[ix],t[ix],uv[ix]])
    w=np.array([1,14,5])/20
    original=audit.WEIGHT
    try:
        audit.WEIGHT=w
        _,_,_,_,flight,native,facing=audit.frames(nc,wc,dict(material=shader['web']),True)
    finally:
        audit.WEIGHT=original
    grad,_=directional(p,n,uv,t,f[1729:1730],w)
    audit.close(np.r_[native,flight],grad[0])
    target=w@uv[ix];target[1]=1-target[1]
    file=w[[0,2,1]]@wc[:,10:]
    audit.close(file,target,1e-7)
    tex=shader['web']['maps']['normal']
    rgb=2*maps.at(tex['file'],file,False,tex['wrap'])[:3]-1
    assert facing>.8 and min(abs(grad[0]))>.5 and abs(rgb[1])>.025
    return dict(weights=w,dots=grad[0],facing=facing,fileUV=file,normalSignal=rgb)


def expanded_probe(extra, expected, maps, work):
    replay = work / 'dense'; replay.mkdir()
    (replay / 'native.json').write_text(json.dumps(extra))
    web = gate.flight(replay, gate.NODE)
    rows = audit.run(maps, extra, web)
    assert len(rows) == len(expected)
    bad, counts, probes = [], Counter(), {}
    for r in rows:
        k = r['id'], r['slot'], r['triangle']
        actual = np.r_[r['unityAxisCos'], r['flightAxisCos']]
        audit.close(expected[k], actual, 2e-6)
        assert not r['wrongUV']
        for a, b in [('nativeNormalRGB', 'flightNormalRGB'), ('nativeLinear', 'flightLinear')]:
            audit.close(r[a], r[b], 2e-4)
        m = r['nativeMask']; audit.close([m[1], 1-m[3], m[0], 1], r['webORM'], 2e-4)
        counts.update(samples=1, valid=int(r['valid']), negativeDot=int(min(actual)<0), wrongUV=int(r['wrongUV']))
        detail = {x:r[x] for x in ('id','slot','mesh','triangle','unityAxisCos','flightAxisCos','valid','sourceGreen','uvErrorPx')}
        if r['valid'] and min(actual) < 0:
            bad.append(detail)
            for axis, c in zip(['nativeX','nativeY','flightX','flightY'], actual):
                if c < 0: counts[axis] += 1
        probes['/'.join(map(str, k))] = detail
    (ROOT / 'axes.json').write_text(evidence.jtext(probes))
    bow=next(r for r in rows if r['id']=='lod/24' and r['mesh']=='Bow_laminate' and r['triangle']==1729)
    return dict(counts=counts, failures=bad,offcentreBow24=bow24(bow,maps))


def shading(rows, painted, actual_paint):
    lit = managed.HDRP / 'Runtime/Material/Lit'
    default = float(re.search(r'_AlbedoAffectEmissive\s*\([^\n]+?\)\s*=\s*([.\d]+)', (lit/'Lit.shader').read_text()).group(1))
    assert default == 0
    assert 'surfaceData.baseColor.rgb, _AlbedoAffectEmissive' in (lit/'LitBuiltinData.hlsl').read_text()
    values = defaultdict(list); colors = {}; gain = defaultdict(set); failures = []
    failures_by_group = Counter(); examples = {}
    for r in rows:
        sh = r['shader']; u = sh['native']; w = sh['web']
        g = .35 if r['family'] == 'cloth' else .62
        audit.close(w['normal'], [g, -g]); audit.close(sh['params']['_NormalScale'], 1)
        gain[r['family']].add((sh['params']['_NormalScale'], *w['normal']))
        if not any(w['emission']):
            assert not any(u['emissionModel'])
            continue
        if r['paint']:
            audit.close(painted[r['id'], w['name']], w['emission'])
            audit.close(actual_paint[r['id']+'/'+r['mesh']], w['emission'])
            amount = sh['params'].get('_AlbedoAffectEmissive', default)
            a = np.array(u['emissionModel']) * ((1-amount) + amount * r['nativeLinear'])
            b = np.array(w['emission']) * sh['webInputs']['base'][:3]
            err = np.max(abs(a-b))
            key = 'canvas'
            if err > 5e-6: failures.append((r['id'],r['mesh'],r['triangle'],a,b))
        else:
            key = r['group'] + ':' + w['name']
            a = np.array(u['emissionModel']); b = np.array(w['emission'])
            assert not sh['params'].get('_AlbedoAffectEmissive', default)
        err = float(np.max(abs(a-b)))
        values[key].append(err)
        if err > 5e-6: failures_by_group[key] += 1
        if key not in examples or examples[key]['max'] < err:
            examples[key] = dict(max=err,id=r['id'],mesh=r['mesh'],triangle=r['triangle'],native=a,flight=b)
        colors[r['id'], r['slot']] = (u['emissionModel'],w['emission'],r['paint'])
    assert len(painted) and values['canvas'] and len(actual_paint) == sum(x[2] for x in colors.values())
    return dict(mappedEmitters=len(colors), paintedSlots=len(painted), paintedDraws=sum(x[2] for x in colors.values()),
                paintedFailures=len(failures), examples=failures[:2], normalScales={k:sorted(v) for k,v in gain.items()},
                peakNativeVsFlightFactor=[np.max([v[i] for v in colors.values()],axis=0) for i in [0,1]],
                modeFailures=failures_by_group, examplesByClass=examples,
                peakModeledDelta={k:[len(v),max(v)] for k,v in values.items()})


def metrics(rows):
    group = audit.metrics(rows)
    if not all(r['shader']['ship'] for r in rows):
        for k in ('bothSigns','explicitAngleP50P95','explicitEqualGainP50P95'): group.pop(k,None)
    return group


def measure():
    work = managed.OUT / ('proof-' + sys.argv[1]); work.mkdir(exist_ok=False)
    policy,effects = fxcontrol.observe(managed, work, adapt_fittings=sys.argv[1]=='private')
    expected = {'Surface/'+name+suffix+'.png' for name in ('metal','gold','wood','cloth','glass','rock')
                for suffix in ('','_M','_N')}
    # Mono may emit the UTF-8 signature before the first field on a Windows pipe.
    # managed.probe has already prepended Surface/ to the decoded console fields.
    first = next(iter(policy))
    if first == 'Surface/\ufeffmetal.png':
        print('Removed leading Mono stdout byte-order mark from the first import-policy field')
        policy['Surface/metal.png'] = policy.pop(first)
    assert set(policy)==expected,repr(set(policy)-expected)
    native = json.loads((work/'native.json').read_bytes())
    observer = ROOT / 'Tests/SurfaceProof/observe.mjs'
    web = gate.flight(work, [*gate.NODE,'--import',observer.as_uri()])
    maps = audit.Maps(work, policy, web['packing'])
    rows = audit.run(maps, native, web); audit.reject(rows)
    _, chart_control = primitives.physical(maps,rows)
    _, fxc = gate.witnesses(list(zip(rows,rows)),web['chunks'],maps)
    models, extra, expected, painted = fleet(native)
    extended = expanded_probe(extra, expected, maps, work)
    emit = shading(rows, painted, json.loads((work/'lit-paint.json').read_bytes()))
    glb = [r for r in rows if r['id'] not in audit.INTERIOR]
    totals = {k:sum(int(m['totals'][k]) for m in models.values()) for k in models['02']['totals']}
    other=bounds.check(sys.modules[__name__])
    report = dict(totals=totals, fleet=models, harbor=harbor(web), dense=extended, materials=emit,otherFaces=other,
                  standard=metrics(rows), glb=metrics(glb), fx=fxc,
                  byModel={key:audit.metrics([r for r in rows if r['id']==key]) for key in native},
                  packing=web['packing'], pose=web['pose'], primitiveControl=chart_control,
                  mappedSlots={k:sum(k in n['material']['maps'] for group in native.values() for n in group)
                               for k in ['_BaseColorMap','_NormalMap','_MaskMap']},
                  policy=policy, heightCorrelation=maps.height, effectControls=effects)
    (ROOT / 'measured.json').write_text(evidence.jtext(report))
    print('Fleet',totals,'dense',dict(extended['counts']),'painted failures',emit['paintedFailures'],flush=True)
    print('Far 05 interior geometry grid:',dict(models['lod/05']['grid']['counts']))
    if totals['wrongFaces'] or extended['failures'] or emit['modeFailures'] or models['lod/05']['grid']['byFace'] or other['totals']['strongInverted']:
        raise SystemExit(3)


if __name__ == '__main__': measure()
