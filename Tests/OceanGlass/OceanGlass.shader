Shader "Solar/OceanGlass" {
 Properties {
  _BaseColorMap("Day",2D)="white"{}
  _BaseColor("Tint",Color)=(1,1,1,1)
  _NormalMap("Normal",2D)="bump"{}
  _NormalScale("Normal scale",Float)=.06
  _MaskMap("Finish",2D)="white"{}
  _MetallicRemapMin("Metal min",Float)=0
  _MetallicRemapMax("Metal max",Float)=.04
  _SmoothnessRemapMin("Gloss min",Float)=.18
  _SmoothnessRemapMax("Gloss max",Float)=.54
  _AORemapMin("AO min",Float)=0
  _AORemapMax("AO max",Float)=1
  _AlphaRemapMax("Alpha max",Float)=1
  _EmissiveColorMap("Night",2D)="black"{}
  [HDR] _EmissiveColor("Cities",Color)=(.45,.45,.45,1)
  _EmissiveExposureWeight("Exposure weight",Float)=0
  [HideInInspector] _AlbedoAffectEmissive("",Float)=0
  [HideInInspector] _UVMappingMask("",Color)=(1,0,0,0)
  [HideInInspector] _UVDetailsMappingMask("",Color)=(1,0,0,0)
  [HideInInspector] _UVMappingMaskEmissive("",Color)=(1,0,0,0)
  [HideInInspector] _CullMode("",Float)=2
  [HideInInspector] _AlphaCutoffEnable("",Float)=0
  [HideInInspector] _ZTestGBuffer("",Int)=4
  [HideInInspector] _StencilRefGBuffer("",Int)=2
  [HideInInspector] _StencilWriteMaskGBuffer("",Int)=3
  [HideInInspector] _StencilRefDepth("",Int)=0
  [HideInInspector] _StencilWriteMaskDepth("",Int)=8
  [HideInInspector] _StencilRefMV("",Int)=32
  [HideInInspector] _StencilWriteMaskMV("",Int)=32
 }
 SubShader {
  Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="HDLitShader" }
  Pass {
   Name "GBuffer"
   Tags { "LightMode"="GBuffer" }
   Cull [_CullMode] ZTest [_ZTestGBuffer]
   Stencil { WriteMask [_StencilWriteMaskGBuffer] Ref [_StencilRefGBuffer] Comp Always Pass Replace }
   HLSLPROGRAM
   #pragma target 4.5
   #pragma only_renderers d3d11
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fragment _ LIGHT_LAYERS
   #pragma multi_compile_fragment _ SHADOWS_SHADOWMASK
   #define PREFER_HALF 0
   #define _DEFERRED_CAPABLE_MATERIAL
   #define _NORMALMAP
   #define _NORMALMAP_TANGENT_SPACE
   #define _MASKMAP
   #define _EMISSIVE_COLOR_MAP
   #define _DISABLE_SSR
   #define DECALS_OFF
   #define PROBE_VOLUMES_OFF
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/FragInputs.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPass.cs.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitProperties.hlsl"
   #define SHADERPASS SHADERPASS_GBUFFER
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Material.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitSharePass.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
   float3 _SolarSunward;
   float2 OceanFinish(float3 c,float city,float3 N,float3 V,float3 L,float rough) {
    float solar=dot(N,L), facing=saturate(dot(N,V));
    float water=(1.-smoothstep(.0037,.00478,c.r))*smoothstep(.022,.044,c.b-c.g)
               *(1.-smoothstep(.067,.088,c.g))*(1.-smoothstep(0.,.001,city));
    // The squared cross-sun term is invariant under Flight's X reflection.
    float mirror=dot(reflect(-V,N),L), across=dot(V,cross(L,N));
    float footprint=1./(1.+16.*max(0.,1.-mirror+7.*across*across));
    float seaLobe=footprint*smoothstep(.075,.42,facing)*smoothstep(.17,.51,solar);
    float day=smoothstep(0.,.30,solar);
    return float2(lerp(rough,lerp(.77,.66-.25*seaLobe,water),day),1.-smoothstep(-.26,.22,solar));
   }
   void EarthSurface(FragInputs input,float3 V,inout PositionInputs pos,out SurfaceData s,out BuiltinData b) {
    GetSurfaceAndBuiltinData(input,V,pos,s,b);
    // Lit's zero exposure weight inverse-exposed the emissive sample; undo only for classification.
    float city=b.emissiveColor.r*GetCurrentExposureMultiplier()/max(.001,_EmissiveColor.r);
    float2 finish=OceanFinish(s.baseColor,city,normalize(s.geomNormalWS),V,_SolarSunward,1.-s.perceptualSmoothness);
    s.perceptualSmoothness=1.-finish.x;
    b.emissiveColor*=finish.y;
   }
   #define GetSurfaceAndBuiltinData EarthSurface
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPassGBuffer.hlsl"
   ENDHLSL
  }
  UsePass "HDRP/Lit/DEPTHONLY"
  UsePass "HDRP/Lit/MOTIONVECTORS"
  UsePass "HDRP/Lit/SHADOWCASTER"
 }
}
