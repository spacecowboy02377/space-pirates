"""Compile selected installed build processors with explicit simulated editor inputs."""
import os
import re

from check import DATA, HERE, ROOT, OPTICS, cs


CASES = '''shader,HDRP/Lit,GBuffer,PROBE_VOLUMES_OFF DECALS_OFF _NORMALMAP _MASKMAP _NORMALMAP_TANGENT_SPACE _DISABLE_SSR_TRANSPARENT,prepared,keep
shader,HDRP/Lit,DepthOnly,_ALPHATEST_ON,prepared,keep
shader,HDRP/Lit,MotionVectors,,prepared,keep
shader,HDRP/Lit,ShadowCaster,,prepared,keep
shader,HDRP/Lit,Forward,USE_CLUSTERED_LIGHTLIST _TRANSPARENT_WRITES_MOTION_VEC _SURFACE_TYPE_TRANSPARENT _ENABLE_FOG_ON_TRANSPARENT SHADOW_MEDIUM AREA_SHADOW_MEDIUM SCREEN_SPACE_SHADOWS_OFF DECALS_OFF PROBE_VOLUMES_OFF,prepared,keep
shader,HDRP/Unlit,ForwardOnly,_EMISSIVE_COLOR_MAP,prepared,keep
shader,HDRP/Unlit,ForwardOnly,_EMISSIVE_COLOR_MAP _SURFACE_TYPE_TRANSPARENT _ENABLE_FOG_ON_TRANSPARENT,prepared,keep
shader,Solar/OrbitalHaze,,,prepared,keep
resource,temporalAntialiasingPS,,LOW_QUALITY ENABLE_MV_REJECTION,prepared,keep
resource,temporalAntialiasingPS,,MEDIUM_QUALITY ENABLE_MV_REJECTION,prepared,keep
resource,temporalAntialiasingPS,,HIGH_QUALITY ANTI_RINGING ENABLE_MV_REJECTION,prepared,keep
resource,cameraMotionVectorsPS,,,prepared,keep
resource,hdriSkyPS,FragRender,SHADOW_MEDIUM AREA_SHADOW_MEDIUM USE_FPTL_LIGHTLIST,prepared,keep
resource,hdriSkyPS,FragBaking,SHADOW_MEDIUM AREA_SHADOW_MEDIUM USE_FPTL_LIGHTLIST,prepared,keep
compute,screenSpaceReflectionsCS,ScreenSpaceReflectionsTracing,SSR_APPROX,prepared,keep
compute,screenSpaceReflectionsCS,ScreenSpaceReflectionsTracing,,prepared,keep
compute,screenSpaceReflectionsCS,ScreenSpaceReflectionsReprojection,,prepared,keep
compute,screenSpaceReflectionsCS,ScreenSpaceReflectionsAccumulateNoWorldSpeedRejectionBoth,,prepared,keep
compute,contactShadowCS,DeferredContactShadow,,prepared,keep
compute,GTAOCS,GTAOMain,HALF_RES TEMPORAL,prepared,keep
compute,GTAOCS,GTAOMain,FULL_RES TEMPORAL,prepared,keep
compute,GTAOTemporalDenoiseCS,TemporalDenoise,HALF_RES,prepared,keep
compute,GTAOTemporalDenoiseCS,TemporalDenoise,FULL_RES,prepared,keep
compute,motionBlurMotionVecPrepCS,MotionVecPreppingCS,CAMERA_DISABLE_CAMERA,prepared,keep
compute,motionBlurCS,MotionBlurCS,,prepared,keep
compute,bloomPrefilterCS,KMain,LOW_QUALITY,prepared,keep
compute,bloomPrefilterCS,KMain,HIGH_QUALITY,prepared,keep
compute,lutBuilder3DCS,KBuild,TONEMAPPING_ACES_APPROX,prepared,keep
compute,deferredCS,Deferred_Direct_Fptl,SHADOW_MEDIUM AREA_SHADOW_MEDIUM SCREEN_SPACE_SHADOWS_OFF PROBE_VOLUMES_OFF,prepared,keep
compute,screenSpaceReflectionsCS,ScreenSpaceReflectionsTracing,,disable-ssr,strip
shader,HDRP/Lit,MotionVectors,,disable-motion,strip
shader,HDRP/Lit,Forward,USE_FPTL_LIGHTLIST SHADOW_MEDIUM AREA_SHADOW_MEDIUM SCREEN_SPACE_SHADOWS_OFF DECALS_OFF PROBE_VOLUMES_OFF,prepared,strip
shader,HDRP/Lit,MotionVectors,_SURFACE_TYPE_TRANSPARENT,prepared,strip
shader,HDRP/Lit,GBuffer,_SURFACE_TYPE_TRANSPARENT,prepared,strip
compute,contactShadowCS,DeferredContactShadow,ENABLE_MSAA,prepared,strip
compute,deferredCS,Deferred_Direct_Fptl,SHADOW_HIGH AREA_SHADOW_MEDIUM SCREEN_SPACE_SHADOWS_OFF PROBE_VOLUMES_OFF,prepared,strip
compute,deferredCS,Deferred_Direct_Fptl,SHADOW_MEDIUM AREA_SHADOW_MEDIUM SCREEN_SPACE_SHADOWS_ON PROBE_VOLUMES_OFF,prepared,strip'''


def read(path):
    return path.read_text(encoding='utf-8-sig')


def resolve(hd,resources,sha):
    fields={key:(int(kind),guid) for key,kind,guid in re.findall(
        r'(?m)^    (\w+): \{fileID: (\d+), guid: ([\da-f]+),',read(resources))}
    cases=[row.split(',') for row in CASES.splitlines()]
    needed={fields[k][1]:k for kind,k,*_ in cases if kind!='shader'}
    paths={'HDRP/Lit':hd/'Runtime/Material/Lit/Lit.shader','HDRP/Unlit':hd/'Runtime/Material/Unlit/Unlit.shader',
           'Solar/OrbitalHaze':ROOT/'Unity/Assets/Resources/OrbitalHaze.shader'}
    for suffix in ('*.compute.meta','*.shader.meta'):
        for meta in (hd/'Runtime').rglob(suffix):
            guid=re.search(r'(?m)^guid: (\w+)',read(meta))[1]
            if guid in needed:
                paths[needed[guid]]=meta.with_suffix('')
    if not set(needed.values())<=set(paths):
        raise ValueError('missing shader GUIDs: '+str(set(needed.values())-set(paths)))
    shaders={name:read(path) for name,path in paths.items()}
    names={k:re.search(r'(?m)^\s*Shader\s+"([^"]+)"',s)[1] for k,s in shaders.items() if paths[k].suffix=='.shader'}
    for kind,key,entry,words,_,_ in cases:
        body=shaders[key]
        if kind=='compute':
            if not re.search(r'(?m)^\s*#pragma\s+kernel\s+'+re.escape(entry)+r'\b',body):
                raise ValueError('kernel '+entry)
        else:
            if not re.search(r'"RenderPipeline"\s*=\s*"HDRenderPipeline"',body) or (kind=='shader' and names[key]!=key):
                raise ValueError('pipeline tag or shader name: '+key)
            if entry and not re.search(r'Name\s+"'+re.escape(entry)+r'"',body):
                raise ValueError('pass '+entry)
        for word in words.split():
            if not re.search(r'(?m)^\s*#pragma\s+(?:multi_compile|shader_feature)\w*\s+[^\n]*\b'+re.escape(word)+r'\b',body):
                raise ValueError('missing declaration '+key+' '+word)
    mapped={k:dict(path=p.relative_to(HDroot(p,hd)).as_posix(),guid=fields[k][1] if k in needed.values() else None,sha256=sha(p)) for k,p in paths.items()}
    return names,mapped


def HDroot(path,hd):
    return hd if path.is_relative_to(hd) else ROOT


def run(work,built,hd,core,resources,sha):
    names,mapped=resolve(hd,resources,sha)
    common=hd/'Editor/BuildProcessors/HDRPPreprocessShaders.cs'
    output=core/'Runtime/Utilities/HDROutputUtils.cs'
    rules=[core/'Editor/BuildTargetExtensions.cs',hd/'Editor/Material/BaseShaderPreprocessor.cs',
           hd/'Editor/Material/Lit/LitShaderPreprocessor.cs',hd/'Editor/RenderPipeline/Raytracing/RayTracingShaderPreprocessor.cs',
           hd/'Editor/AssetProcessors/HDRenderPipelineGlobalSettingsPostprocessor.cs',
           *(hd/'Editor/BuildProcessors/ShaderStrippers'/(name+'.cs') for name in
             ('HDRPShaderVariantStripper','HDRPComputeShaderVariantStripper','HDRPDisabledComputeShaderVariantStripper'))]
    text=read(common).replace('using Debug = UnityEngine.Debug;','')
    (work/'Processors.cs').write_text(text,encoding='utf-8')
    # Reuse the Core HDR output method, scoped to string-backed keyword handles.
    code=read(output).splitlines()
    generated=['namespace UnityEditor.Rendering.HighDefinition {','static class HDROutputUtils {',
               *code[37:63],*code[229:239],'}','class Catalog {']
    compute=read(rules[-2])
    keys=set(re.findall(r'\.shaders\.(\w+)',text+compute))|{k for k,v in mapped.items() if v['guid']}
    for k in sorted(keys):
        if '.shaders.'+k in compute or (k in mapped and k not in names):
            generated.append('public ComputeShader '+k+'=new();')
        else:
            generated.append('public Shader '+k+'=new Shader{name="'+names.get(k,k)+'"};')
    generated.append('}}')
    (work/'Catalog.cs').write_text('\n'.join(generated),encoding='utf-8')
    (work/'cases.csv').write_text(CASES+'\n',encoding='utf-8')
    refs=[*sorted((DATA/'NetStandard').rglob('*.dll')),*sorted(cs.ENGINE.glob('Unity*.dll')),*sorted(built.glob('Unity*.dll'))]
    # Four unused legacy m_Shadow* fields in the package are never initialized. Keep
    # warnings-as-errors elsewhere, including all of our stand-ins.
    (work/'Base.cs').write_text('#pragma warning disable 0649\n'+read(rules[1]),encoding='utf-8')
    sources=[HERE/'Strip.cs',OPTICS/'Managed.cs',work/'Processors.cs',work/'Catalog.cs',rules[0],work/'Base.cs',*rules[2:]]
    name='Unity.RenderPipelines.HighDefinition.Editor.Tests.exe'
    cs.compile_cs(work,name,sources,refs,'/target:exe','/define:UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_2022_3;UNITY_2022_3_OR_NEWER;UNITY_STANDALONE_WIN')
    trace=cs.run(work,DATA/'MonoBleedingEdge/bin/mono-sgen.exe','--optimize=-inline',name,
                 MONO_PATH=os.pathsep.join(map(str,(cs.ENGINE,built))))
    if 'cant resolve internal call' in trace or [r[5:] for r in trace.splitlines() if r.startswith('case,')]!=CASES.splitlines():
        raise RuntimeError('incomplete processor trace')
    counts={k:sum(r.endswith(','+k) for r in CASES.splitlines()) for k in ('keep','strip')}
    print('PASS installed processor predicates:',counts,'; verified',sum(v['guid'] is not None for v in mapped.values()),'resource GUIDs')
    return dict(cases=counts,trace=trace.splitlines(),assets=mapped,processorSHA256={
        p.relative_to(hd.parent).as_posix():sha(p) for p in [*rules,common,output]})
