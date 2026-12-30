"""Use FXC as an evaluator of actual shader branches. No device or GPU execution."""
import re
import numpy as np
from managed import PACKAGES,HERE
from audit import close
import check_shaders as dx


def lit(x):
    if np.ndim(x)==0:return f'({float(x):.12f})'
    return f'float{len(x)}('+','.join(lit(v) for v in x)+')'


def defines(values):return ''.join(f'#define {k} {lit(v)}\n' for k,v in values.items())


def folded(body,tag,targets=3):
    program='''#pragma target 4.5
#pragma vertex vert
#pragma fragment frag
float4 vert(float4 p:POSITION):SV_POSITION{return p;}
#ifdef SHADER_STAGE_FRAGMENT
'''+body+'\n#endif\n'
    asm=dx.disassemble(dx._compile(program,tag,PACKAGES.resolve())['frag'])
    values=[]
    for i in range(targets):
        m=re.findall(rf'mov o{i}\.xyzw, l\(([^)]+)\)',asm)
        if len(m)!=1:raise ValueError(f'{tag} did not constant-fold: {asm[-1250:]}')
        values.append([float(v) for v in m[0].split(',')])
    return np.array(values)


def native(row,base):
    s=row['shader'];inputs=s['nativeInputs'];nt=s['nativeFrames']
    values={k:v for k,v in s['params'].items() if 'Remap' in k or k=='_NormalScale'}
    values.update(T0=nt[0],B0=nt[1],N0=nt[2],uv0=row['uv'],_MaskMap=inputs['orm'],
                  _NormalMap=np.r_[inputs['normal'][:2],0,1])
    # Core's reference transfer on each real source byte tap, not on an averaged gamma value.
    taps='+'.join(f'{lit(w)}*SRGBToLinear({lit(v/255.)})' for w,v in zip(base['weights'],base['rgba8']))
    tint=lit([*s['native']['tint'],1])
    source=defines(values)+f'#define _BaseColorMap ({taps})\n#define _BaseColor SRGBToLinear({tint})\n'
    return folded(source+(HERE/'layer.hlsl').read_text(),'HDRP.Lit')


def three(row,chunks):
    # GLSL column constructors -> HLSL rows; multiply the normal from the left.
    s=row['shader'];m=s['web'];tex=s['webInputs'];p=s['rawCorners']
    code='''#define vec2 float2
#define vec3 float3
#define vec4 float4
#define mat3 float3x3
#define inversesqrt rsqrt
#define USE_NORMALMAP_TANGENTSPACE
#define USE_MAP
#define USE_AOMAP
#define USE_ROUGHNESSMAP
#define gl_FrontFacing true
#define texture2D(t,uv) t
struct Light {float3 indirectDiffuse;};
struct PhysicalMaterial {float3 diffuseColor, specularColor; float roughness,specularF90;};
'''
    if m['mappedMetal']:code+='#define USE_METALNESSMAP\n'
    if s['ship']:code+='#define USE_TANGENT\n'
    for i,op in enumerate(['dFdx','dFdy']):
        code+=f'float3 {op}(float3 v){{return {lit(s["deltaP"][i])};}}\n'
        code+=f'float2 {op}(float2 v){{return {lit(s["deltaUV"][i])};}}\n'
    code+=chunks['normalmap_pars_fragment'].replace('uv.st','uv.xy')+'\n#define USE_NORMALMAP\n'
    code+='''float3x3 frame(float3 transformedNormal,float4 tangent){
      float3 transformedTangent=tangent.xyz,vTangent=0,vNormal=0,vBitangent=0;
    '''+chunks['normal_vertex']+'''\nreturn float3x3(vTangent,vBitangent,vNormal);}
    void frag(out float4 a:SV_Target0,out float4 b:SV_Target1,out float4 c:SV_Target2,out float4 d:SV_Target3){
    Light reflectedLight; reflectedLight.indirectDiffuse=1;
    '''
    weights=[.25,.3125,.4375] if s['ship'] else [.25,.4375,.3125]
    code+='float3x3 f='+'+'.join(f'{w}*frame({lit(v[3:6])},{lit(v[6:10])})' for v,w in zip(p,weights))+';\n'
    code+='float3 vTangent=f[0],vBitangent=f[1],vNormal=f[2],vViewPosition=0;float2 vNormalMapUv=0;\n'
    code+=defines(dict(map=tex['base'],normalMap=tex['normal'],normalScale=m['normal'],aoMapIntensity=m['ao'],
                       roughnessMap=tex['orm'],metalnessMap=tex['orm'],aoMap=tex['orm'],roughness=m['rough'],metalness=m['metal']))
    code+=f'float4 diffuseColor={lit([*m["tint"],1])};\n'
    for name in ['map_fragment','metalnessmap_fragment','roughnessmap_fragment','normal_fragment_begin','normal_fragment_maps','aomap_fragment']:
        code+=chunks[name].replace('tbn * mapN','mul(mapN,tbn)')+'\n'
    # Isolate the material term from screen-dependent geometric roughening with zero normal derivatives.
    code+='''
#undef roughness
#define mix lerp
#define dFdx(n) float3(0,0,0)
#define dFdy(n) float3(0,0,0)
'''+chunks['lights_physical_fragment'].replace('vec3( 0.04 )','float3(.04,.04,.04)')
    code+='''\nd=float4(1-material.roughness,material.diffuseColor);
    a=float4(metalnessFactor,reflectedLight.indirectDiffuse.r,1-roughnessFactor,diffuseColor.r);
    b=float4(normal,diffuseColor.g);c=float4(tbn[1],diffuseColor.b);}
    '''
    return folded(code,'Three.r174',4)


def check(row,chunks,base):
    n=native(row,base);t=three(row,chunks);s=row['shader']
    def expected(prefix,last):
        rgb=row[prefix+'Linear']
        return np.array([[*row[prefix+'MAS'],rgb[0]],[*row[prefix+'Model'],rgb[1]],last])
    a=expected('native',[*row['uv'],row['nativeLinear'][2],1]);b=expected('flight',[*s['webFrames'][1],row['flightLinear'][2]])
    b=np.vstack((b,np.r_[row['flatFlightGloss'],row['flightLinear']*(1-row['flightMAS'][0])]))
    close(n,a,5e-6);close(t,b,5e-6)
    return dict(hdrp=n,three=t,maxAbsError=max(float(abs(n-a).max()),float(abs(t-b).max())))
