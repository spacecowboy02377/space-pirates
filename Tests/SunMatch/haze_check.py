"""Evaluate the live haze equations by D3DCompiler constant folding. No device, ShaderLab or GPU."""
import re

import numpy as np

from managed import sea
import check_shaders as dx


def literal(v):
    return 'float3(' + ','.join(f'{x:.10f}' for x in v) + ')'


def folded(source):
    asm = dx.disassemble(dx.compile_haze(source)['frag'])
    # Only accept a genuinely folded return. Any dependency on a live input invalidates this test.
    rgba = sea.one(asm, r'mov o0\.xyzw, l\(([^)]+)\)')
    return np.array(list(map(float, rgba.split(','))))


def check(glsl, axis, reference):
    src = sea.read(dx.HAZE)
    sea.guard(src, 'Blend One One', 'ZWrite Off', 'Cull Back', '"LightMode"="ForwardOnly"')
    code = dx.compile_haze(src)
    asm = dx.disassemble(code['frag'])
    sea.guard(asm, 'float3 _SolarSunward;', 'float4 _Tint;', 'float _Gain;', 'cbuffer UnityPerMaterial')
    stage = sea.read(sea.CLIENT/'OrbitalStage.cs')
    gain = float(sea.one(stage, r'SetFloat\("_Gain",\s*([\d.]+)f\)'))
    tint = sea.one(src, r'_Tint\([^)]*\)\s*=\s*\(([^)]*)\)')
    # Port only the syntax of the live Orrery GLSL, not an independently retyped set of coefficients.
    flight = re.search(r'void main\(\)\{(.*?)gl_FragColor=vec4\((.*?),1\.\);', glsl, re.S)
    body = flight[1].replace('vec3','float3').replace('mix(', 'lerp(') + f'return float4({flight[2]},0);'
    signature = 'float4 frag(Out i):SV_Target {'
    prefix = src.split(signature)[0] + signature
    right = np.cross(reference, [0., 1., 0.]); right /= np.linalg.norm(right)
    up = np.cross(reference, right)
    cases = []
    for solar, edge in ((-.99,.08),(-.19,.04),(-.1,.1),(0.,.1),(.22,.25),(.49,.07),(.99,.09),(.4,.9)):
        normal = solar*reference + np.sqrt(1-solar**2)*right
        eye = edge*normal + np.sqrt(1-edge**2)*up
        constants = (f'\n#define _SolarSunward {literal(axis)}\n#define _Tint float4({tint})\n#define _Gain {gain}\n'
                     f'i.normal={literal(normal)};i.view={literal(eye)};\n')
        actual = folded(src.replace(signature, signature + constants))
        expected = folded(prefix + f'float3 n={literal(normal)},eye={literal(eye)},sun={literal(reference)};'
                          + body + '}\nENDHLSL')
        np.testing.assert_allclose(actual, expected, atol=3e-6, rtol=0)
        cases.append({'NdotL':solar, 'NdotV':edge, 'rgb':actual[:3].tolist(),
                      'maxAbsDifference':float(np.max(np.abs(actual-expected)))})
    return {'dxbcBytes':{k:len(v) for k,v in code.items()}, 'gain':gain, 'cases':cases}
