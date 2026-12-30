"""Compare painted fleet emission at matched image samples. No Unity or GPU launch."""
from collections import Counter
import re

import numpy as np

from audit import close
from fold import defines, folded, lit
from managed import HDRP


def evaluate(r, chunk, amount):
    # Evaluate the real untextured HDRP branch and Three's texture branch on
    # already-decoded inputs. Light accumulation and tonemapping are out of scope.
    src = (HDRP/'Runtime/Material/Lit/LitBuiltinData.hlsl').read_text(encoding='utf-8-sig')
    fn, = re.findall(r'float3 GetEmissiveColor\(SurfaceData surfaceData\)\s*\{[^}]+\}', src)
    s = r['shader']
    code = defines({'_EmissiveColor': s['native']['emissionModel'], '_AlbedoAffectEmissive': amount})
    code += 'struct SurfaceData {float3 baseColor;};\n' + fn + '\n'
    code += '#define USE_EMISSIVEMAP\n#define vec4 float4\n'
    code += '#define texture2D(tex,uv) float4(' + lit(s['webInputs']['base'][:3]) + ',1)\n'
    code += 'void frag(out float4 a:SV_Target0,out float4 b:SV_Target1){\n'
    code += 'SurfaceData d;d.baseColor=' + lit(r['nativeLinear']) + ';\n'
    code += 'a=float4(GetEmissiveColor(d),1);\n'
    code += 'float3 totalEmissiveRadiance=' + lit(s['web']['emission']) + ';\n'
    code += chunk + '\nb=float4(totalEmissiveRadiance,1);}\n'
    return folded(code, 'Canvas.Emission', targets=2)[:, :3]


def check(rows, chunks):
    lit_rows, dark, witness, errors = Counter(), Counter(), {}, []
    for r in rows:
        s = r['shader']
        if not s['ship']:
            continue
        w, n, f = s['web'], s['native'], s['params']
        amount = f['_AlbedoAffectEmissive']
        if not r['paint']:
            assert amount == 0 and not w['emissiveMap'], (r['id'], r['mesh'])
            continue
        assert f['_EmissiveExposureWeight'] == 0 and '_EmissiveColorMap' not in n['maps']
        close(n['emissionModel'], w['emission'])
        if not any(w['emission']):
            dark[r['group']] += 1
            assert amount == 0 and not w['emissiveMap'], (r['id'], r['mesh'])
            continue
        assert w['emissiveMap'] == w['maps']['base'] and w['family'] == 'cloth'
        lit_rows[r['id']] += 1
        native = np.asarray(n['emissionModel']) * (1 - amount + amount * r['nativeLinear'])
        web = np.asarray(w['emission']) * s['webInputs']['base'][:3]
        errors.append(np.max(np.abs(native-web)))
        key = r['id'], w['emissiveMap']['file']
        deviation = np.max(np.abs(n['emissionModel'] - web))
        if key not in witness or deviation > witness[key][0]:
            witness[key] = deviation, r, native, web
    assert set(lit_rows) == {tier+d for tier in ('', 'lod/') for d in ('02','05','10','24')}, lit_rows
    assert dark and witness, (dark, witness.keys())
    shader_errors = []
    for gap, r, native, web in witness.values():
        amount = r['shader']['params']['_AlbedoAffectEmissive']
        shader = chunks['emissivemap_fragment']
        a, b = evaluate(r, shader, amount)
        close(a, native); close(b, web)
        shader_errors.append(np.max(np.abs(a-b)))
        flat, reference = evaluate(r, shader, 0)
        close(reference, b)
        assert gap > 1e-4 and np.max(np.abs(flat-reference)) > 1e-4
    print('Painted solar cloth: samples', dict(lit_rows), 'dark controls', dict(dark), flush=True)
    print(f'FXC: {len(witness)} painted maps + flat controls, max shader error {max(shader_errors):.9g}; '
          f'{sum(e>2e-6 for e in errors)}/{len(errors)} mismatches, max linear error {max(errors):.9g}', flush=True)
    assert max(errors) <= 2e-6 and max(shader_errors) <= 2e-6, 'Painted sail emission does not track the dyed weave'
