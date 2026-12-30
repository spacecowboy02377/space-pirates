// Reuse OpticsPolicy's real helpers and native-boundary stand-ins. Do not open a Unity scene.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bit = UnityEngine.Rendering.HighDefinition.FrameSettingsField;

namespace Solar {
    static class Matrix {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly MethodInfo Rig = typeof(LightRig).GetMethod("Reset", Managed.Static);
        static T Data<T>(string name) => (T)typeof(LightRig).GetField(name, Managed.Static).GetValue(null);
        static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Instance).Invoke(target,args);
        static object Helper(string name, params object[] args) => typeof(Policy).GetMethod(name,Managed.Static).Invoke(null,args);
        static void Require(bool ok,string key) { if (!ok) throw new InvalidOperationException(key); }
        static string[] scalars;
        static int loaded;
        // Mono resolves the legacy fallback while JITing HDCamera.clearColorMode even
        // though every game camera here has HDAdditionalCameraData and must bypass it.
        static int legacyClearReads;
        delegate int ReadClear(IntPtr ptr);
        static readonly ReadClear unusedClear=ptr=>{legacyClearReads++;return (int)CameraClearFlags.Skybox;};

        static VolumeStack Effective(Volume volume) {
            var stack = (VolumeStack)Activator.CreateInstance(typeof(VolumeStack),true);
            var states=(Dictionary<Type,VolumeComponent>)typeof(VolumeStack).GetField("components",Managed.Private).GetValue(stack);
            var bottom = new List<VolumeComponent>();
            foreach (var item in volume.profile.components) {
                states.Add(item.GetType(),Managed.Component(item.GetType()));
                bottom.Add(Managed.Component(item.GetType()));
            }
            loaded=0;
            foreach (var line in scalars) {
                var row=line.Split(',');
                var component=bottom.SingleOrDefault(c=>c.GetType().Name==row[0]);
                if (ReferenceEquals(component,null)) continue;
                var field=component.GetType().GetField(row[1],Instance);
                if (field==null) throw new MissingFieldException(component.GetType().Name,row[1]);
                var param=(VolumeParameter)field.GetValue(component);
                var property=param.GetType().GetProperty("value");
                var type=property.PropertyType;
                object value=type.IsEnum ? Enum.ToObject(type,int.Parse(row[2])) :
                    type==typeof(bool) ? (object)(row[2]=="1") : Convert.ChangeType(row[2],type,CultureInfo.InvariantCulture);
                property.SetValue(param,value); param.overrideState=true; loaded++;
            }
            var manager=Managed.Shell<VolumeManager>();
            Call(manager,"OverrideData",stack,bottom,1f);
            Require(stack.GetComponent<MotionBlur>().intensity.value==0.5f && stack.GetComponent<ContactShadows>().enable.value &&
                stack.GetComponent<HDShadowSettings>().maxShadowDistance.value==150f, "installed profile did not seed stack");
            Call(manager,"OverrideData",stack,volume.profile.components,volume.data.weight);
            return stack;
        }

        static void VerifyTemporal(HDCamera c,HDAdditionalCameraData view) {
            var type=typeof(HDCamera);
            c.camera=Managed.Alive(Managed.Shell<UnityEngine.Camera>());
            type.GetField("m_AdditionalCameraData",Instance).SetValue(c,view);
            Require(CoreUtils.AreAnimatedMaterialsEnabled(c.camera) && CoreUtils.ArePostProcessesEnabled(c.camera),"player post prerequisites");
            Call(c,"UpdateAntialiasing");
            var reset=type.GetField("resetPostProcessingHistory",Instance);
            Require((bool)reset.GetValue(c) && (bool)Call(c,"RequiresCameraJitter") && !(bool)Call(c,"IsTAAUEnabled"),"temporal initialization");
            // Supply a completed reset; this is not evidence that a render actually filled history.
            reset.SetValue(c,false);
            Call(c,"UpdateAntialiasing");
            Require(!(bool)reset.GetValue(c) && type.GetProperty("antialiasing",Instance).GetValue(c).Equals(view.antialiasing) &&
                type.GetProperty("TAAQuality",Instance).GetValue(c).Equals(view.TAAQuality) &&
                (float)type.GetField("taaHistorySharpening",Instance).GetValue(c)==.26f &&
                (float)type.GetField("taaMotionVectorRejection",Instance).GetValue(c)==.45f &&
                (bool)type.GetField("taaAntiRinging",Instance).GetValue(c),"resolved temporal settings");
        }

        static void RunLevel(string level) {
            Rig.Invoke(null,null);
            var lens=new Camera { allowHDR=true, nearClipPlane=.1f, farClipPlane=12000, fieldOfView=51 };
            LightRig.SetQuality(2);
            LightRig.Setup(lens);
            LightRig.Setup(lens);
            var volume=Data<Volume>("volume");
            var view=Data<HDAdditionalCameraData>("view");
            var sun=Data<HDAdditionalLightData>("sun");
            var pipeline=(HDRenderPipeline)RenderPipelineManager.currentPipeline;
            var settings=(RenderPipelineSettings)typeof(Policy).GetField("startup",Managed.Static).GetValue(null);
            Require(volume.priority==100f && volume.isGlobal && volume.data.weight==1 && (view.volumeLayerMask.value&1)!=0,"volume routing");
            Require(!lens.allowMSAA && !lens.allowHDR && view.customRenderingSettings && (int)view.TAAQuality==2,"repeated setup");
            foreach (var tier in new[]{2,0,1,2}) {
                LightRig.SetQuality(tier);
                bool fx=tier!=0;
                var frames=Managed.Aggregate(view,Managed.CameraDefaults(),settings);
                Helper("FrameContract",frames,fx);
                Require(frames.IsEnabled(Bit.OpaqueObjects)&&frames.IsEnabled(Bit.TransparentObjects)&&!frames.IsEnabled(Bit.ScreenSpaceShadows),"object/shadow gates");
                Require(view.antialiasing==HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing && (int)view.TAAQuality==tier &&
                    (lens.depthTextureMode&DepthTextureMode.MotionVectors)!=0 && view.taaAntiHistoryRinging &&
                    view.taaHistorySharpening==.26f && view.taaMotionVectorRejection==.45f && view.dithering &&
                    frames.IsEnabled(Bit.Dithering),"TAA/velocity");
                var stack=Effective(volume);
                var c=(HDCamera)Helper("Bind",stack,frames);
                VerifyTemporal(c,view);
                var ssr=stack.GetComponent<ScreenSpaceReflection>();
                var ao=stack.GetComponent<ScreenSpaceAmbientOcclusion>();
                var contact=stack.GetComponent<ContactShadows>();
                var shadow=stack.GetComponent<HDShadowSettings>();
                var blur=stack.GetComponent<MotionBlur>();
                var bloom=stack.GetComponent<Bloom>();
                var sky=stack.GetComponent<HDRISky>();
                var exposure=stack.GetComponent<Exposure>();
                var fog=stack.GetComponent<Fog>();
                var mask=(int)Helper("ContactMask",c,sun);
                Require((mask!=0)==fx && contact.enable.value==fx && contact.length.value==.22f && contact.opacity.value==.72f &&
                    contact.maxDistance.value==85f && contact.fadeDistance.value==18f,"contact gate and fade");
                Require(shadow.maxShadowDistance.value==new[]{130f,230f,360f}[tier] && shadow.cascadeShadowSplitCount.value==tier+2 &&
                    sun.shadowResolution.useOverride && sun.shadowResolution.@override==(fx?2048:1024) &&
                    sun.shadowResolution.@override<=settings.hdShadowInitParams.maxDirectionalShadowMapResolution,"shadow caps");
                Require((bool)Call(c,"IsSSREnabled",false)==fx && !(bool)Call(c,"IsSSREnabled",true) && ssr.reflectSky.value &&
                    ssr.tracing.value==RayCastingMode.RayMarching && ssr.minSmoothness==.39f && ssr.smoothnessFadeStart==.63f &&
                    ssr.usedAlgorithm.value==(tier==2?ScreenSpaceReflectionAlgorithm.PBRAccumulation:ScreenSpaceReflectionAlgorithm.Approximation),"opaque SSR");
                c.colorPyramidHistoryIsValid=false;
                string cold=Call(pipeline,"GetReflectionsMode",c).ToString();
                c.colorPyramidHistoryIsValid=true;
                var first=typeof(HDCamera).GetProperty("isFirstFrame",Instance);
                first.SetValue(c,true);
                Require(Call(pipeline,"GetReflectionsMode",c).ToString()=="Off","first frame cannot consume history");
                first.SetValue(c,false);
                string warm=Call(pipeline,"GetReflectionsMode",c).ToString();
                Require(cold=="Off" && warm==(fx?"ScreenSpace":"Off"),"reflection history predicate");
                Require((bool)Call(pipeline,"IsAmbientOcclusionActive",c,ao) && ao.temporalAccumulation.value && ao.radius.value==.9f &&
                    ao.intensity.value==(fx?1.05f:.72f) && ao.directLightingStrength.value==.22f,"AO");
                Require(blur.IsActive() && !blur.cameraMotionBlur.value && blur.intensity.value==.32f && blur.minimumVelocity.value==2 &&
                    blur.maximumVelocity.value==38 && bloom.IsActive() && bloom.intensity.value==.12f && bloom.threshold.value==1.05f &&
                    stack.GetComponent<Tonemapping>().mode.value==TonemappingMode.ACES,"post");
                Require(stack.GetComponent<VisualEnvironment>().skyAmbientMode.value==SkyAmbientMode.Dynamic && sky.hdriSky.value &&
                    exposure.mode.value==ExposureMode.Fixed && exposure.fixedExposure.value==14f &&
                    Mathf.Approximately(sky.multiplier.value*ColorUtils.ConvertEV100ToExposure(exposure.fixedExposure.value),1f) &&
                    fog.enabled.value && !fog.enableVolumetricFog.value && fog.meanFreePath.value==24000f,"daylight/IBL");
                foreach(var part in new VolumeComponentWithQuality[]{ssr,ao,contact,blur,bloom})
                    Require(part.quality.overrideState && part.quality.value==tier,"sampling tier "+part.GetType().Name);
                Require(blur.sampleCount==new[]{4,8,12}[tier] && ssr.rayMaxIterations==new[]{16,32,64}[tier] &&
                    contact.sampleCount==new[]{6,10,16}[tier] && ao.stepCount==settings.lightingQualitySettings.AOStepCount[tier],"sample count");
                Console.WriteLine(string.Join(",",new object[]{level,tier,loaded,view.TAAQuality,frames.litShaderMode,frames.msaaMode,frames.IsEnabled(Bit.SkyReflection),frames.IsEnabled(Bit.ReflectionProbe),
                    cold,warm,ssr.usedAlgorithm.value,fx?ssr.rayMaxIterations:0,ssr.minSmoothness,ssr.smoothnessFadeStart,
                    mask,fx?contact.sampleCount:0,shadow.maxShadowDistance.value,shadow.cascadeShadowSplitCount.value,sun.shadowResolution.@override,
                    ao.stepCount,ao.fullResolution,ao.intensity.value,blur.sampleCount,blur.cameraMotionBlur.value,bloom.resolution,bloom.highQualityPrefiltering}));
            }
        }
        public static void Main(string[] args) {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Managed.Install();
            typeof(Managed).GetMethod("Bind",Managed.Static).Invoke(null,new object[]{typeof(UnityEngine.Camera),"get_clearFlags",unusedClear});
            var log=Console.Out;
            Console.SetOut(TextWriter.Null);
            Policy.Init(args[0]);
            Console.SetOut(log);
            scalars=File.ReadAllLines(args[1]);
            Console.WriteLine("unityLevel,tier,defaultScalars,taa,lit,msaa,skyReflection,probe,ssrNoHistory,ssrHistory,algorithm,ssrSteps,ssrMin,ssrFade,contactMask,contactSamples,maxShadowDistance,cascades,resolution,aoSteps,aoFull,aoIntensity,objectBlurSamples,cameraBlur,bloom,prefilter");
            foreach(string level in File.ReadAllLines(args[2])) RunLevel(level.Split(',')[0]);
            Require(legacyClearReads==0,"missing additional camera data");
        }
    }
}
