"""Compile selected HLSL passes with installed HDRP headers and Windows D3DCompiler (not ShaderLab)."""
import ctypes as c
import re

from verify import ASSETS, EDITOR, HDRP

HAZE = ASSETS / 'Resources/OrbitalHaze.shader'
PTR = c.c_void_p
UINT = c.c_uint


def _blob(pointer):
    """Copy and release one ID3DBlob (IUnknown, GetBufferPointer, GetBufferSize)."""
    if not pointer:
        return b''
    vtable = c.cast(pointer, c.POINTER(c.POINTER(PTR)))[0]
    try:
        address = c.WINFUNCTYPE(PTR, PTR)(vtable[3])(pointer)
        size = c.WINFUNCTYPE(c.c_size_t, PTR)(vtable[4])(pointer)
        return c.string_at(address, size)
    finally:
        c.WINFUNCTYPE(UINT, PTR)(vtable[2])(pointer)


def disassemble(code):
    decode = c.WinDLL('d3dcompiler_47.dll').D3DDisassemble
    decode.argtypes = [PTR, c.c_size_t, UINT, PTR, c.POINTER(PTR)]
    decode.restype = c.c_long
    result = PTR()
    if decode(code, len(code), 0, None, c.byref(result)) < 0:
        raise ValueError('Invalid DXBC bytecode')
    return _blob(result).decode(errors='replace')


def _compile(program, label, packages, keywords=(), required=()):
    buffers = {}

    # ID3DInclude asks for only the includes active in this D3D11 permutation. Resolve Unity's
    # virtual Packages/ paths directly, without symlinking or copying the editor installation.
    @c.WINFUNCTYPE(c.c_long, PTR, UINT, c.c_char_p, PTR, c.POINTER(PTR), c.POINTER(UINT))
    def include(_, kind, name, parent, data, size):
        try:
            header = name.decode('utf-8')
            if header.startswith('Packages/'):
                path = packages / header[len('Packages/'):]
            else:
                path = buffers[parent][0].parent / header
            path = path.resolve()
            if not path.is_relative_to(packages) or path.suffix not in ('.hlsl', '.cginc'):
                return -1
            text = path.read_bytes().removeprefix(b'\xef\xbb\xbf')
            buf = c.create_string_buffer(text)
            buffers[c.addressof(buf)] = path, buf
            data[0], size[0] = c.addressof(buf), len(text)
            return 0
        except (KeyError, OSError, ValueError):
            return -1

    @c.WINFUNCTYPE(c.c_long, PTR, PTR)
    def close(_, data):
        buffers.pop(data, None)
        return 0

    methods = (PTR * 2)(c.cast(include, PTR), c.cast(close, PTR))
    handler = c.cast(methods, PTR)
    d3d = c.WinDLL('d3dcompiler_47.dll').D3DCompile
    d3d.argtypes = [PTR, c.c_size_t, c.c_char_p, PTR, PTR, c.c_char_p, c.c_char_p, UINT, UINT,
                    c.POINTER(PTR), c.POINTER(PTR)]
    d3d.restype = c.c_long
    compiled = {}
    model, = re.findall(r'#pragma\s+target\s+(\d\.\d)', program)
    # Only enable keywords declared for the compiled stage. Skip ShaderLab directives in FXC.
    declarations = re.findall(r'^\s*#pragma (?:shader_feature(?:_local)?|multi_compile)(\w*) (.+)$', program, re.M)
    missing = set(required) - {k for suffix, keys in declarations if suffix in ('', '_vertex', '_fragment') for k in keys.split()}
    if missing:
        raise ValueError(f'{label}: undeclared features {sorted(missing)}')
    for stage, target in [('vertex', b'vs_5_0'), ('fragment', b'ps_5_0')]:
        entry, = re.findall(rf'#pragma\s+{stage}\s+(\w+)', program)
        defines = f'#define SHADER_API_D3D11 1\n#define SHADER_TARGET {model.replace(".", "")}\n#define SHADER_STAGE_{stage.upper()} 1\n'
        allowed = {k for suffix, keys in declarations if suffix in ('', '_' + stage) for k in keys.split()}
        defines += ''.join(f'#define {k} 1\n' for k in (*keywords, *required) if k in allowed)
        hlsl = (defines + re.sub(r'^\s*#pragma .*$', '', program, flags=re.M)).encode()
        binary, messages = PTR(), PTR()
        # D3DCOMPILE_ENABLE_BACKWARDS_COMPATIBILITY: D3D11 maps global 'half' to float.
        result = d3d(hlsl, len(hlsl), label.encode(), None, c.byref(handler), entry.encode(), target,
                     1 << 12, 0, c.byref(binary), c.byref(messages))
        code, log = _blob(binary), _blob(messages).rstrip(b'\0').decode(errors='replace')
        if result < 0 or not code.startswith(b'DXBC'):
            raise ValueError(f'{label} {stage} compilation failed: {log}')
        compiled[entry] = code
    return compiled


def compile_haze(source, editor=EDITOR):
    program, = re.findall(r'HLSLPROGRAM(.*?)ENDHLSL', source, re.S)
    packages = (editor / 'Data/Resources/PackageManager/BuiltInPackages').resolve()
    return _compile(program, HAZE.name, packages)


def _package_pass(editor, shader, name, keywords, features=''):
    packages = (editor / 'Data/Resources/PackageManager/BuiltInPackages').resolve()
    path = packages / HDRP / 'Runtime' / shader
    source = path.read_text(encoding='utf-8-sig')
    header, = re.findall(r'HLSLINCLUDE(.*?)ENDHLSL', source, re.S)
    body, = re.findall(rf'Name\s+"{re.escape(name)}".*?HLSLPROGRAM(.*?)ENDHLSL', source, re.S)
    return _compile(header + body, f'{path.stem}/{name}', packages, keywords.split(), features.split())


def compile_sky(name, editor=EDITOR):
    return _package_pass(editor, 'Sky/HDRISky/HDRISky.shader', name,
                         'SHADOW_MEDIUM AREA_SHADOW_MEDIUM USE_CLUSTERED_LIGHTLIST')


def compile_lit(name, features, editor=EDITOR):
    mapped = '_NORMALMAP _NORMALMAP_TANGENT_SPACE _MASKMAP _DISABLE_SSR_TRANSPARENT'
    pipeline = 'PROBE_VOLUMES_OFF DECALS_OFF SCREEN_SPACE_SHADOWS_OFF SHADOW_MEDIUM AREA_SHADOW_MEDIUM USE_CLUSTERED_LIGHTLIST'
    return _package_pass(editor, 'Material/Lit/Lit.shader', name, mapped + ' ' + pipeline, features)


if __name__ == '__main__':
    for name, code in compile_haze(HAZE.read_text(encoding='utf-8-sig')).items():
        print(f'OK {HAZE.name} {name}: {len(code)} bytes of D3D11 bytecode')
    for name in ('FragBaking', 'FragRender'):
        code = compile_sky(name)
        print(f'OK HDRISky/{name}: {len(code["Vert"])} + {len(code[name])} bytes of D3D11 bytecode')
    for material, passes, features in [
        ('Earth', ['GBuffer'], '_EMISSIVE_COLOR_MAP'),
        ('Clouds', ['DepthOnly', 'GBuffer', 'MotionVectors'], '_ALPHATEST_ON'),
        ('Hull', ['GBuffer', 'MotionVectors', 'ShadowCaster'], ''),
        ('Cloth', ['GBuffer', 'ShadowCaster'], '_DOUBLESIDED_ON'),
        ('Glass', ['Forward'], '_SURFACE_TYPE_TRANSPARENT _TRANSPARENT_WRITES_MOTION_VEC _ENABLE_FOG_ON_TRANSPARENT')
    ]:
        for name in passes:
            code = compile_lit(name, features)
            print(f'OK {material} Lit/{name}: {len(code["Vert"])} + {len(code["Frag"])} bytes of D3D11 bytecode')
