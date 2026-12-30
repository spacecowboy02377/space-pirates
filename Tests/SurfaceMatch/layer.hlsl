// Isolate the actual non-layered HDRP raster Lit mapping and decode. Inputs are mip-zero constants.
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Debug.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.cs.hlsl"
#define SURFACE_GRADIENT
#define _NORMALMAP_IDX
#define _NORMALMAP_TANGENT_SPACE_IDX
#define _MASKMAP_IDX
#define ADD_IDX(n) n
#define ADD_ZERO_IDX(n) n
#define GetAbsolutePositionWS(x) (x)
#define TransformWorldToObject(x) (x)
// Keep Core's actual UV mapping / RG-or-AG unpack functions. Substitute only texture access.
#undef TEXTURE2D_PARAM
#undef TEXTURE2D_ARGS
#undef SAMPLE_TEXTURE2D
#undef SAMPLE_TEXTURE2D_LOD
#undef SAMPLE_TEXTURE2D_BIAS
#define TEXTURE2D_PARAM(t,s) float4 t
#define TEXTURE2D_ARGS(t,s) t
#define SAMPLE_TEXTURE2D(t,s,uv) t
#define SAMPLE_TEXTURE2D_LOD(t,s,uv,lod) t
#define SAMPLE_TEXTURE2D_BIAS(t,s,uv,bias) t
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Sampling/SampleUVMapping.hlsl"
struct FragInputs {float3x3 tangentToWorld;};
struct LayerTexCoord {
    UVMapping base, details;
    float3 vertexNormalWS, triplanarWeights;
    float3 vertexTangentWS0, vertexBitangentWS0, vertexTangentWS1, vertexBitangentWS1;
    float3 vertexTangentWS2, vertexBitangentWS2, vertexTangentWS3, vertexBitangentWS3;
};
static const float _AlphaRemapMin=0, _AlphaRemapMax=1, _DiffusionProfileHash=0, _SubsurfaceMask=0, _TransmissionMask=0;
static const float _Anisotropy=0, _Thickness=0;
static const float3 _SpecularColor=0;
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitDataIndividualLayer.hlsl"
void frag(out float4 a:SV_Target0,out float4 b:SV_Target1,out float4 c:SV_Target2) {
    FragInputs f;f.tangentToWorld=float3x3(T0,B0,N0);
    LayerTexCoord layer=(LayerTexCoord)0;
    layer.vertexNormalWS=N0;layer.vertexTangentWS0=T0;layer.vertexBitangentWS0=B0;
    ComputeLayerTexCoord(uv0,0,0,0,float4(1,0,0,0),0,float2(1,1),0,1,0,1,0,0,1,UV_MAPPING_UVSET,false,layer);
    SurfaceData d;float3 gradient,bent;
    GetSurfaceData(f,layer,d,gradient,bent);
    a=float4(d.metallic,d.ambientOcclusion,d.perceptualSmoothness,d.baseColor.r);
    b=float4(SurfaceGradientResolveNormal(N0,gradient),d.baseColor.g);
    c=float4(layer.base.uv,d.baseColor.b,1);
}
