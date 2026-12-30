using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Solar
{
    /// <summary>One orbital lighting environment per scene, independent of camera motion.</summary>
    public static class LightRig
    {
        const float DaylightEV = 14f;
        const float SunBearing = 231.34f; // Original, unpitched Surface/Sky only.
        static int quality = 1;
        static HDAdditionalCameraData view;
        static HDAdditionalLightData sun;
        internal static Quaternion SunRotation => sun.transform.rotation;
        static Volume volume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            quality = 1;
            view = null;
            sun = null;
            volume = null;
        }

        public static void Setup(Camera camera)
        {
            if (!camera) throw new ArgumentNullException(nameof(camera));
            Finish.Preload();
            ConfigureCamera(camera);
            if (!volume)
            {
                var root = new GameObject("Solar environment");
                volume = root.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100f;
                var profile = volume.profile;
                profile.name = "Orbital daylight";
                bool flightLights = ConfigureSky(profile);
                ConfigureLighting(root.transform, profile, flightLights);
                ConfigurePost(profile);
            }
            SetQuality(quality);
        }

        static void ConfigureCamera(Camera camera)
        {
            // Match HDAdditionalCameraData.OnEnable even on a second Setup. HDRP owns the
            // floating-point color buffer; legacy Camera HDR adds an unwanted conversion.
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, 6000f);
            camera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
            if (!camera.TryGetComponent(out view)) view = camera.gameObject.AddComponent<HDAdditionalCameraData>();
            view.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
            view.volumeLayerMask |= 1; // The global volume lives on Default.
            view.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            view.taaHistorySharpening = 0.26f;
            view.taaMotionVectorRejection = 0.45f;
            view.taaAntiHistoryRinging = true;
            view.dithering = true;
            view.customRenderingSettings = true;
            Frame(FrameSettingsField.Postprocess);
            Frame(FrameSettingsField.ExposureControl);
            Frame(FrameSettingsField.ColorGrading);
            Frame(FrameSettingsField.Tonemapping);
            Frame(FrameSettingsField.Antialiasing);
            Frame(FrameSettingsField.Bloom);
            Frame(FrameSettingsField.Dithering);
            Frame(FrameSettingsField.MotionVectors);
            Frame(FrameSettingsField.ObjectMotionVectors);
            Frame(FrameSettingsField.TransparentsWriteMotionVector);
            Frame(FrameSettingsField.MotionBlur);
            Frame(FrameSettingsField.ShadowMaps);
            Frame(FrameSettingsField.ReflectionProbe);
            Frame(FrameSettingsField.SkyReflection);
            Frame(FrameSettingsField.DirectSpecularLighting);
            Frame(FrameSettingsField.AtmosphericScattering);
            Frame(FrameSettingsField.Volumetrics, false);
        }

        static void Frame(FrameSettingsField field, bool enabled = true)
        {
            view.renderingPathCustomFrameSettings.SetEnabled(field, enabled);
            view.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
        }

        static bool ConfigureSky(VolumeProfile profile)
        {
            var environment = profile.Add<VisualEnvironment>();
            // HDRISky only yaws. The optional HDRP-only panorama already includes Flight's
            // full attitude. Never aim its high sun at the low disk in the shared source.
            var cube = Resources.Load<Cubemap>("Surface/SkyFlight");
            bool flightSky = cube;
            if (!cube) cube = Resources.Load<Cubemap>("Surface/Sky");
            if (cube)
            {
                environment.skyType.Override((int)SkyType.HDRI);
                environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
                var sky = profile.Add<HDRISky>();
                sky.hdriSky.Override(cube);
                if (flightSky) sky.rotation.Override(0f);
                else sky.rotation.Override(Mathf.Repeat(58.5f - SunBearing, 360f));
                sky.updateMode.Override(EnvironmentUpdateMode.OnChanged);
                sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
                // The authored star field is scene-relative, not measured in daylight cd/m².
                sky.multiplier.Override(1f / ColorUtils.ConvertEV100ToExposure(DaylightEV));
            }
            else
            {
                environment.skyType.Override(0);
                Debug.LogWarning("Surface/Sky.hdr was not imported as a cubemap. Using direct light only.");
            }

            // A very thin non-volumetric veil, not HDRP's default ground-level terrestrial fog.
            var fog = profile.Add<Fog>();
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(false);
            fog.baseHeight.Override(1600f);
            fog.maximumHeight.Override(2400f);
            fog.meanFreePath.Override(24000f);
            fog.maxFogDistance.Override(6000f);
            fog.colorMode.Override(FogColorMode.SkyColor);
            return flightSky || !cube; // With no disk, prefer the Flight lights.
        }

        internal static (Vector3 sunward, Vector3 fillward) LightAxes(bool flightLights)
        {
            // Orrery uses vectors *toward* the lights. Undo Flight's X reflection once.
            if (flightLights) return (new Vector3(-.41f, .84f, -.37f).normalized,
                                      new Vector3(28f, 29f, 15f).normalized);
            Vector3 incoming = Quaternion.Euler(18.5f, SunBearing - 180f, 0f) * Vector3.forward;
            return (-incoming, new Vector3(.52f, -.38f, .76f).normalized);
        }

        static void ConfigureLighting(Transform root, VolumeProfile profile, bool flightLights)
        {
            var (sunward, fillward) = LightAxes(flightLights);
            Vector3 incoming = -sunward; // HDRP light.forward is the travel direction.
            sun = Directional(root, "Sun", incoming, 72000f, new Color32(255, 240, 220, 255));
            Shader.SetGlobalVector("_SolarSunward", sunward);
            sun.EnableShadows(true);
            sun.SetShadowResolutionOverride(true);
            sun.angularDiameter = 0.533f;
            sun.useContactShadow.useOverride = true;
            RenderSettings.sun = sun.GetComponent<Light>();
            // Keep the daylight calibration in lux; transfer Orrery's rim/key ratio, not its units.
            var fill = flightLights
                ? Directional(root, "Rim", -fillward, sun.intensity * (1.37f / 3.1f), new Color32(173, 202, 255, 255))
                : Directional(root, "Earth bounce", -fillward, 10500f, new Color(0.58f, 0.76f, 1f));
            fill.EnableShadows(false);
            fill.useContactShadow.useOverride = true;
            fill.useContactShadow.@override = false;

            profile.Add<HDShadowSettings>();
            var contacts = profile.Add<ContactShadows>();
            contacts.opacity.Override(0.72f);
            contacts.length.Override(0.22f);
            contacts.maxDistance.Override(85f);
            contacts.fadeDistance.Override(18f);
            var ao = profile.Add<ScreenSpaceAmbientOcclusion>();
            ao.radius.Override(0.9f);
            ao.directLightingStrength.Override(0.22f);
            ao.temporalAccumulation.Override(true);
            // Override private smoothness parameters as well: the stock 0.9 cutoff excludes hulls.
            var ssr = profile.Add<ScreenSpaceReflection>(true);
            ssr.tracing.Override(RayCastingMode.RayMarching);
            ssr.reflectSky.Override(true);
            ssr.enabledTransparent.Override(false);
            ssr.minSmoothness = 0.39f;
            ssr.smoothnessFadeStart = 0.63f;
        }

        static HDAdditionalLightData Directional(Transform root, string name, Vector3 direction,
                                                 float lux, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.LookRotation(direction);
            var light = go.AddHDLight(HDLightTypeAndShape.Directional);
            light.EnableColorTemperature(false);
            light.SetColor(color);
            light.SetIntensity(lux, LightUnit.Lux);
            return light;
        }

        static void ConfigurePost(VolumeProfile profile)
        {
            // Fixed exposure avoids sky/planet brightness pumping when the ship turns.
            var exposure = profile.Add<Exposure>();
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(DaylightEV);
            exposure.compensation.Override(0f);
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.12f);
            bloom.scatter.Override(0.55f);
            var blur = profile.Add<MotionBlur>();
            blur.cameraMotionBlur.Override(false);
            blur.intensity.Override(0.32f);
            blur.minimumVelocity.Override(2f);
            blur.maximumVelocity.Override(38f);
        }

        /// <summary>0: economy; 1: balanced (default); 2: high. May be called before Setup.</summary>
        public static void SetQuality(int tier)
        {
            quality = Mathf.Clamp(tier, 0, 2);
            if (!view || !volume || !sun) return;
            bool economy = quality == 0;
            bool high = quality == 2;
            view.TAAQuality = (HDAdditionalCameraData.TAAQualityLevel)quality;
            Frame(FrameSettingsField.SSR, !economy);
            Frame(FrameSettingsField.ContactShadows, !economy);
            Frame(FrameSettingsField.SSAO);
            sun.useContactShadow.@override = !economy;
            sun.SetShadowResolution(economy ? 1024 : 2048);

            var profile = volume.profile;
            foreach (var component in profile.components)
                if (component is VolumeComponentWithQuality scalable) scalable.quality.Override(quality);
            profile.TryGet(out HDShadowSettings shadows);
            shadows.maxShadowDistance.Override(economy ? 130f : high ? 360f : 230f);
            shadows.cascadeShadowSplitCount.Override(quality + 2);
            profile.TryGet(out ContactShadows contacts);
            contacts.enable.Override(!economy);
            profile.TryGet(out ScreenSpaceAmbientOcclusion ao);
            ao.intensity.Override(economy ? 0.72f : 1.05f);
            profile.TryGet(out ScreenSpaceReflection ssr);
            ssr.enabled.Override(!economy);
            ssr.usedAlgorithm.Override(high ? ScreenSpaceReflectionAlgorithm.PBRAccumulation
                                            : ScreenSpaceReflectionAlgorithm.Approximation);
        }
    }
}
