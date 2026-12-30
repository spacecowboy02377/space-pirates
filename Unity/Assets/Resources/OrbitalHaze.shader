Shader "Solar/OrbitalHaze" {
 Properties { _Tint("Air colour", Color)=(1,1,1,1) _Gain("Radiance",Float)=4.2 }
 SubShader {
  Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
  Pass {
   Tags {"LightMode"="ForwardOnly"}
   ZWrite Off Cull Back ZTest LEqual Blend One One
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 4.5
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Tint;
    float _Gain;
   CBUFFER_END
   float3 _SolarSunward; // LightRig's world-space direction toward the selected HDR disk.
   struct Out { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 view:TEXCOORD1; };
   Out vert(float3 vertex:POSITION,float3 n:NORMAL){
    Out o;float3 wp=TransformObjectToWorld(vertex);
    o.pos=TransformWorldToHClip(wp);o.normal=TransformObjectToWorldNormal(n);o.view=GetCameraRelativePositionWS(_WorldSpaceCameraPos)-wp;return o;
   }
   float4 frag(Out i):SV_Target {
    float3 n=normalize(i.normal);
    float edge=saturate(dot(n,normalize(i.view)));
    float rim=pow(1.0-edge,4.6)*smoothstep(0.0,0.085,edge);
    // An unbound material preview uses the original Surface/Sky, not a second in-game sun.
    float3 sun=dot(_SolarSunward,_SolarSunward)>0.5 ? _SolarSunward : normalize(float3(-0.74051433,0.31730467,-0.59241563));
    float solar=clamp(dot(n,sun),-1.0,1.0);
    float day=smoothstep(-0.19,0.49,solar);
    float3 band=lerp(float3(0.025,0.118,0.53),float3(0.078,0.52,1.24),day);
    band+=float3(0.89,0.36,0.12)*pow(1.0-abs(solar),8.0);
    // Preserve OrbitalStage's 4.2 gain control; Flight's pre-tonemap rim scale is 1.72.
    return float4(_Tint.rgb*band*rim*(_Gain*(1.72/4.2)),0);
   }
   ENDHLSL
  }
 }
}
