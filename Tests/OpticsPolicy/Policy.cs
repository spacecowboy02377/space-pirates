using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bit = UnityEngine.Rendering.HighDefinition.FrameSettingsField;

namespace Solar {
    static class Policy {
        static HDRenderPipeline pipeline;
        static RenderPipelineSettings startup;
        static readonly Bit[] retained={Bit.Postprocess,Bit.Antialiasing,Bit.ColorGrading,Bit.Tonemapping,
            Bit.ExposureControl,Bit.Bloom,Bit.ShadowMaps,Bit.SkyReflection,Bit.ReflectionProbe,Bit.DirectSpecularLighting,
            Bit.AtmosphericScattering,Bit.SSAO,Bit.MotionBlur,Bit.MotionVectors,Bit.ObjectMotionVectors,Bit.TransparentsWriteMotionVector};
        static void Require(bool ok,string what) { if(!ok) throw new InvalidOperationException(what); }
        static T Rig<T>(string field) => (T)typeof(LightRig).GetField(field,Managed.Static).GetValue(null);
        static object Invoke(object target,string method,params object[] args) =>
            target.GetType().GetMethod(method,Managed.Private).Invoke(target,args);

        public static void Init(string assetCsv) {
            // Rehydrate the prepared public switches on the player's own HDRP 14 sampling defaults.
            object settings=Managed.Defaults();
            foreach(string row in File.ReadAllLines(assetCsv)) {
                var values=row.Split(',');var field=typeof(RenderPipelineSettings).GetField(values[0]);
                Require(field.GetValue(settings).ToString()==values[1],"stock editor/player mismatch: "+values[0]);
                field.SetValue(settings,field.FieldType==typeof(bool)?(object)bool.Parse(values[2]):Enum.Parse(field.FieldType,values[2]));
            }
            startup=(RenderPipelineSettings)settings;
            var asset=Managed.Shell<HDRenderPipelineAsset>();
            typeof(HDRenderPipelineAsset).GetField("m_RenderPipelineSettings",Managed.Private).SetValue(asset,startup);
            pipeline=Managed.Shell<HDRenderPipeline>();
            typeof(HDRenderPipeline).GetField("m_Asset",Managed.Private).SetValue(pipeline,asset);
            typeof(RenderPipelineManager).GetField("s_CurrentPipeline",Managed.Static).SetValue(null,pipeline);
            Require(startup.supportSSR && startup.supportSSAO && startup.supportMotionVectors && !startup.supportSSRTransparent,
                "prepared asset feature mismatch");
            Console.WriteLine("seed,phase,design,playing,online,menu,paused,lens,preference,lastDraw,tier,taa,ssr,transparentSSR,algorithm,ssrSteps,ssao,aoSteps,aoFull,contactFrame,contactVolume,contactMask,contactSamples,motion,opaqueMotion,transparentMotion,objectBlur,cameraBlur,blurSamples,bloom,prefilter,cascades,shadowDistance,shadowSize");
        }
        static VolumeStack Blend(Volume volume) {
            Require(volume.isGlobal && volume.data.weight==1f && volume.priority>0,"global volume");
            var stack=(VolumeStack)Activator.CreateInstance(typeof(VolumeStack),true);
            var states=(Dictionary<Type,VolumeComponent>)typeof(VolumeStack).GetField("components",Managed.Private).GetValue(stack);
            var components=volume.profile.components;
            foreach(var part in components) states.Add(part.GetType(),Managed.Component(part.GetType()));
            Invoke(Managed.Shell<VolumeManager>(),"OverrideData",stack,components,volume.data.weight);
            return stack;
        }
        static HDCamera Bind(VolumeStack stack,FrameSettings frame) {
            var camera=Managed.Shell<HDCamera>();
            typeof(HDCamera).GetProperty("frameSettings").SetValue(camera,frame);
            typeof(HDCamera).GetProperty("volumeStack").SetValue(camera,stack);
            return camera;
        }
        static int ContactMask(HDCamera camera,HDAdditionalLightData sun) {
            var type=typeof(HDRenderPipeline).Assembly.GetType("UnityEngine.Rendering.HighDefinition.HDGpuLightsBuilder",true);
            var builder=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);
            object[] args={sun,startup.lightSettings.useContactShadow,camera,0,0f};
            Invoke(builder,"GetContactShadowMask",args);
            return (int)args[3];
        }
        static void FrameContract(FrameSettings frame,bool reflections) {
            foreach(var bit in retained)Require(frame.IsEnabled(bit),"missing "+bit);
            Require(frame.IsEnabled(Bit.SSR)==reflections && frame.IsEnabled(Bit.ContactShadows)==reflections,"tier frame flags");
            Require(!frame.IsEnabled(Bit.Volumetrics)&&!frame.IsEnabled(Bit.TransparentSSR),"unwanted frame flags");
            Require(frame.litShaderMode==LitShaderMode.Deferred && frame.msaaMode==MSAAMode.None,"rendering path");
        }
        public static void Check(Flight f,string phase,int tier) {
            var view=Rig<HDAdditionalCameraData>("view");
            var sun=Rig<HDAdditionalLightData>("sun");
            var volume=Rig<Volume>("volume");
            bool reflections=tier!=0;
            Require(ReferenceEquals(view,f.Lens.GetComponent<HDAdditionalCameraData>()),"settings routed to another camera");
            Require(view.customRenderingSettings && (view.volumeLayerMask.value & 1)!=0 && !f.Lens.allowMSAA && !f.Lens.allowHDR,"view");
            Require((f.Lens.depthTextureMode & DepthTextureMode.MotionVectors)!=0,"motion texture");
            Require(view.antialiasing==HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing && (int)view.TAAQuality==tier,"TAA");
            var defaults=Managed.CameraDefaults();
            var frame=Managed.Aggregate(view,defaults,startup);
            FrameContract(frame,reflections);
            // Opposed global settings must not conceal a stale or missing per-camera override.
            var hostile=defaults;
            foreach(var bit in retained)hostile.SetEnabled(bit,false);
            hostile.SetEnabled(Bit.SSR,!reflections);hostile.SetEnabled(Bit.ContactShadows,!reflections);
            FrameContract(Managed.Aggregate(view,hostile,startup),reflections);
            var stack=Blend(volume);
            var camera=Bind(stack,frame);
            var ssr=stack.GetComponent<ScreenSpaceReflection>();
            var ao=stack.GetComponent<ScreenSpaceAmbientOcclusion>();
            var shadows=stack.GetComponent<HDShadowSettings>();
            var contact=stack.GetComponent<ContactShadows>();
            var blur=stack.GetComponent<MotionBlur>();
            var bloom=stack.GetComponent<Bloom>();
            var mask=ContactMask(camera,sun);
            bool opaque=(bool)Invoke(camera,"IsSSREnabled",false), transparent=(bool)Invoke(camera,"IsSSREnabled",true);
            bool ambient=(bool)Invoke(pipeline,"IsAmbientOcclusionActive",camera,ao);
            Require(opaque==reflections && !transparent && !ssr.enabledTransparent.value && ssr.enabled.value==reflections,"SSR gates");
            Require(ssr.tracing.value==RayCastingMode.RayMarching && ssr.reflectSky.value && ssr.minSmoothness<0.5f,"SSR reach");
            Require(ssr.usedAlgorithm.value==(tier==2?ScreenSpaceReflectionAlgorithm.PBRAccumulation:ScreenSpaceReflectionAlgorithm.Approximation),"SSR algorithm");
            Require(ambient && ao.temporalAccumulation.value && ao.intensity.value>0,"SSAO");
            Require(contact.enable.value==reflections && contact.length.value>0 && (mask!=0)==reflections,"contact volume or sun");
            Require(shadows.cascadeShadowSplitCount.value==tier+2 && shadows.maxShadowDistance.value>0 &&
                sun.shadowResolution.useOverride && sun.shadowResolution.@override==(reflections?2048:1024),"directional shadows");
            Require(blur.IsActive() && blur.cameraMotionBlur.overrideState && !blur.cameraMotionBlur.value && bloom.IsActive() &&
                stack.GetComponent<Exposure>().mode.value==ExposureMode.Fixed &&
                stack.GetComponent<Tonemapping>().mode.value==TonemappingMode.ACES,"post");
            foreach(var effect in new VolumeComponentWithQuality[]{ssr,ao,contact,blur,bloom})
                Require(effect.quality.overrideState && effect.quality.value==tier,"stale tier "+effect.GetType().Name);
            var light=startup.lightingQualitySettings; var post=startup.postProcessQualitySettings;
            Require(ao.stepCount==light.AOStepCount[tier] && ao.fullResolution==light.AOFullRes[tier] &&
                ssr.rayMaxIterations==light.SSRMaxRaySteps[tier] && contact.sampleCount==light.ContactShadowSampleCount[tier] &&
                blur.sampleCount==post.MotionBlurSampleCount[tier] && bloom.highQualityPrefiltering==post.BloomHighQualityPrefiltering[tier],"preset sampling");
            Console.WriteLine(string.Join(",",new object[]{Scenarios.Seed,phase,f.Session?.Vessel?.design,f.Playing,f.Online,f.PauseMenu,
                f.Paused,f.Lens.enabled,Scenarios.Preference,f.Stage?.lastTier,tier,view.TAAQuality,
                opaque,transparent,ssr.usedAlgorithm.value,ssr.rayMaxIterations,ambient,ao.stepCount,ao.fullResolution,
                frame.IsEnabled(Bit.ContactShadows),contact.enable.value,mask,contact.sampleCount,frame.IsEnabled(Bit.MotionVectors),
                frame.IsEnabled(Bit.ObjectMotionVectors),frame.IsEnabled(Bit.TransparentsWriteMotionVector),blur.IsActive(),blur.cameraMotionBlur.value,
                blur.sampleCount,bloom.IsActive(),bloom.highQualityPrefiltering,shadows.cascadeShadowSplitCount.value,
                shadows.maxShadowDistance.value,sun.shadowResolution.@override}));
        }

        // Negative controls act on disposable inputs, never production sources. Keep the requested
        // Cinema flags on; check which effective settings really survive each disabled capability.
        public static void Controls() {
            LightRig.SetQuality(2);
            var view=Rig<HDAdditionalCameraData>("view");
            var sun=Rig<HDAdditionalLightData>("sun");
            var volume=Rig<Volume>("volume");
            var defaults=Managed.CameraDefaults();
            using var evidence=new StreamWriter("controls.csv");
            evidence.WriteLine("case,ssr,ssao,motion,opaqueMotion,transparentMotion,contactFrame,contactVolume,contactMask");
            void Test(string name,RenderPipelineSettings settings,bool reflection,bool ambient,bool velocity) {
                var frame=Managed.Aggregate(view,defaults,settings);
                var stack=Blend(volume);
                var camera=Bind(stack,frame);
                var ao=stack.GetComponent<ScreenSpaceAmbientOcclusion>();
                if(name=="volume-off") {
                    stack.GetComponent<ScreenSpaceReflection>().enabled.Override(false);
                    ao.intensity.Override(0f);
                }
                var ssr=(bool)Invoke(camera,"IsSSREnabled",false);
                var ssao=(bool)Invoke(pipeline,"IsAmbientOcclusionActive",camera,ao);
                Require(ssr==reflection && ssao==ambient,name+": volume/frame did not gate effects");
                foreach(var bit in new[]{Bit.MotionVectors,Bit.ObjectMotionVectors,Bit.TransparentsWriteMotionVector})
                    Require(frame.IsEnabled(bit)==velocity,name+": motion gate "+bit);
                evidence.WriteLine(string.Join(",",new object[]{name,ssr,ssao,frame.IsEnabled(Bit.MotionVectors),
                    frame.IsEnabled(Bit.ObjectMotionVectors),frame.IsEnabled(Bit.TransparentsWriteMotionVector),
                    frame.IsEnabled(Bit.ContactShadows),stack.GetComponent<ContactShadows>().enable.value,ContactMask(camera,sun)}));
            }
            Test("prepared",startup,true,true,true);
            Test("unprepared-stock",Managed.Defaults(),false,true,true);
            var off=startup;off.supportSSR=false;Test("no-ssr",off,false,true,true);
            off=startup;off.supportSSAO=false;Test("no-ssao",off,true,false,true);
            off=startup;off.supportMotionVectors=false;Test("no-velocity",off,true,true,false);
            Test("volume-off",startup,false,false,true);
            LightRig.SetQuality(0);Test("lean",startup,false,true,true);
            LightRig.SetQuality(2);Test("restored-cinema",startup,true,true,true);
        }
    }
}
