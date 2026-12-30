// Native HDRP sinks for LightRig.Setup. They record arguments, never infer a sky,
// direction, shadow flag, quality or exposure from the choice of fixture.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace UnityEngine.Rendering {
    public class Volume:Component {
        public bool isGlobal; public float priority;
        public static Volume last;
        public Volume(){last=this;}
        public readonly VolumeProfile profile=new();
    }
    public class VolumeProfile {
        public string name;
        public readonly List<object> components=new();
        public T Add<T>(bool all=false) where T:new(){var item=new T();components.Add(item);return item;}
        public bool TryGet<T>(out T value) where T:class {value=components.Find(x=>x is T) as T;return value!=null;}
    }
    // Exposure is outside the orientation test (not a radiance simulation).
    public static class ColorUtils {public static float ConvertEV100ToExposure(float ev)=>MathF.Pow(2,-ev);}
}
namespace UnityEngine.Rendering.HighDefinition {
    public static class HDMaterial {public static void ValidateMaterial(Material m){}}
    public enum LightUnit {Lux}
    public enum HDLightTypeAndShape {Directional}
    public enum SkyType {HDRI=1}
    public enum SkyAmbientMode {Dynamic}
    public enum EnvironmentUpdateMode {OnChanged}
    public enum SkyIntensityMode {Multiplier}
    public enum FogColorMode {SkyColor}
    public enum RayCastingMode {RayMarching}
    public enum ExposureMode {Fixed}
    public enum TonemappingMode {ACES}
    public enum ScreenSpaceReflectionAlgorithm {PBRAccumulation,Approximation}
    public enum FrameSettingsField {Postprocess,ExposureControl,ColorGrading,Tonemapping,Antialiasing,Bloom,Dithering,
        MotionVectors,ObjectMotionVectors,TransparentsWriteMotionVector,MotionBlur,ShadowMaps,ReflectionProbe,
        SkyReflection,DirectSpecularLighting,AtmosphericScattering,Volumetrics,SSR,ContactShadows,SSAO}
    public class FrameSet {
        public Dictionary<uint,bool> mask=new();
        public void SetEnabled(FrameSettingsField f,bool value)=>mask[(uint)f]=value;
    }
    public sealed class HDAdditionalCameraData:Component {
        public enum ClearColorMode {Sky} public enum AntialiasingMode {TemporalAntialiasing}
        public enum TAAQualityLevel {Low,Medium,High}
        public TAAQualityLevel TAAQuality; public ClearColorMode clearColorMode; public AntialiasingMode antialiasing;
        public int volumeLayerMask; public float taaHistorySharpening,taaMotionVectorRejection;
        public bool taaAntiHistoryRinging,dithering,customRenderingSettings;
        public FrameSet renderingPathCustomFrameSettings=new(),renderingPathCustomFrameSettingsOverrideMask=new();
    }
    public static class HDLinks {
        public static readonly List<HDAdditionalLightData> lights=new();
        public static HDAdditionalLightData AddHDLight(this GameObject go,HDLightTypeAndShape kind){
            go.AddComponent<Light>();var l=go.AddComponent<HDAdditionalLightData>();lights.Add(l);return l;
        }
    }
    public class HDAdditionalLightData:Component {
        public float intensity,angularDiameter; public Color color; public bool shadows; public LightUnit units;
        public (bool useOverride,bool @override) useContactShadow;
        public void SetColor(Color c)=>color=c;
        public void SetIntensity(float n,LightUnit u){intensity=n;units=u;}
        public void EnableShadows(bool b)=>shadows=b;
        public bool resolutionOverride; public int resolution;
        public void EnableColorTemperature(bool b){} public void SetShadowResolutionOverride(bool b)=>resolutionOverride=b;
        public void SetShadowResolution(int n)=>resolution=n;
    }
    public class Param {public object value;public void Override(object o)=>value=o;}
    public class VolumeComponentWithQuality {public Param quality=new();}
    public class VisualEnvironment {public Param skyType=new(),skyAmbientMode=new();}
    public class HDRISky {public Param hdriSky=new(),rotation=new(),updateMode=new(),skyIntensityMode=new(),multiplier=new();}
    public class Fog {public Param enabled=new(),enableVolumetricFog=new(),baseHeight=new(),maximumHeight=new(),meanFreePath=new(),maxFogDistance=new(),colorMode=new();}
    public class HDShadowSettings {public Param maxShadowDistance=new(),cascadeShadowSplitCount=new();}
    public class ContactShadows:VolumeComponentWithQuality {public Param enable=new(),opacity=new(),length=new(),maxDistance=new(),fadeDistance=new();}
    public class ScreenSpaceAmbientOcclusion:VolumeComponentWithQuality {public Param radius=new(),directLightingStrength=new(),temporalAccumulation=new(),intensity=new();}
    public class ScreenSpaceReflection:VolumeComponentWithQuality {
        public Param tracing=new(),reflectSky=new(),enabledTransparent=new(),enabled=new(),usedAlgorithm=new();
        public float minSmoothness,smoothnessFadeStart;
    }
    public class Exposure {public Param mode=new(),fixedExposure=new(),compensation=new();}
    public class Tonemapping {public Param mode=new();}
    public class Bloom {public Param threshold=new(),intensity=new(),scatter=new();}
    public class MotionBlur {public Param cameraMotionBlur=new(),intensity=new(),minimumVelocity=new(),maximumVelocity=new();}
}
