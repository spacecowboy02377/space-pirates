using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace Solar
{
    // Exercise the runtime factories with real imported assets. Nothing is added to Orbit.
    internal static class RenderChecks
    {
        static void Require(bool ok, string reason)
        {
            if (!ok) throw new BuildFailedException("Solar render check: " + reason);
        }

        internal static void Run()
        {
            Require(RenderAssets.Installed, "check the active HDRP asset, deferred camera features, Resources variants and linear colour space");
            CheckMaterials();
            CheckRig();
        }

        static Texture2D Surface(string key)
        {
            var map = Resources.Load<Texture2D>("Surface/" + key);
            Require(map && AssetDatabase.GetAssetPath(map) == SurfaceImporter.Folder + key + ".png", "wrong or missing Surface/" + key);
            return map;
        }

        internal static void CheckMaterials()
        {
            var templates = Resources.LoadAll<Material>("SolarRendering");
            Require(templates.Any(m => m.shader.name == "HDRP/Unlit"), "missing HDRP/Unlit");
            var haze = Resources.Load<Shader>("OrbitalHaze");
            Require(haze && haze.name == "Solar/OrbitalHaze" && haze.FindPropertyIndex("_Gain") >= 0 &&
                    !ShaderUtil.ShaderHasError(haze), "missing or invalid OrbitalHaze pass");
            // SkyFlight is optional; the shared panorama must still resolve even when it isn't active.
            var baseline = Resources.Load<Cubemap>("Surface/Sky");
            Require(baseline && AssetDatabase.GetAssetPath(baseline) == SurfaceImporter.Folder + "Sky.hdr",
                    "wrong or missing HDRI cubemap Surface/Sky");
            var tint = new Color(0.75f, 0.42f, 0.19f, 1f);
            var emission = new Color(1.2f, 0.52f, 0.13f, 1f);
            var created = new HashSet<Material>();
            try
            {
                foreach (string key in Finish.Surfaces)
                {
                    var mat = Finish.Get(key, tint, 0.7f, 0.6f, emission);
                    created.Add(mat);
                    Require(mat && mat.shader.name == "HDRP/Lit" && mat.GetColor("_BaseColor") == tint, key + " tint");
                    Require(mat == Finish.Get(key, tint, 0.7f, 0.6f, emission), key + " cache miss");
                    Require(mat.GetColor("_EmissiveColor") == emission.linear, key + " HDR emission");
                    Require(mat.GetTexture("_BaseColorMap") == Surface(key) && mat.GetTexture("_MaskMap") == Surface(key + "_M") &&
                            mat.GetTexture("_NormalMap") == Surface(key + "_N"), key + " texture routes");
                    Require(mat.IsKeywordEnabled("_MASKMAP") && mat.IsKeywordEnabled("_NORMALMAP") &&
                            mat.IsKeywordEnabled("_NORMALMAP_TANGENT_SPACE"), key + " map keywords");
                    Require(mat.IsKeywordEnabled("_DOUBLESIDED_ON") == (key == "cloth") &&
                            (mat.GetFloat("_CullMode") == 0f) == (key == "cloth"), key + " culling");
                }
                var glass = Finish.Get("glass", new Color(1f, 1f, 1f, 0.55f), 0f, 0.9f, Color.black);
                created.Add(glass);
                Require(glass.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && glass.IsKeywordEnabled("_TRANSPARENT_WRITES_MOTION_VEC") &&
                        glass.renderQueue >= (int)RenderQueue.Transparent, "glass and transparent motion vectors");
                created.Add(Finish.Get("metal", tint, 0.7f, 0.6f, new Color(1.8f, emission.g, emission.b, emission.a)));
                Require(created.Count == Finish.Surfaces.Count + 2, "material cache aliases different keys or HDR values");

                // OrbitalStage clones the mapped rock material, so a plain emissive or cutout
                // template alone would still strip the globe's combined local variants.
                var rock = Finish.Get("rock", tint, 0.7f, 0.6f, emission);
                foreach (string body in new[] { "Earth", "Clouds", "Moon" })
                {
                    var mat = new Material(rock) { name = body };
                    created.Add(mat);
                    mat.SetTexture("_BaseColorMap", Surface(body));
                    if (body == "Earth") mat.SetTexture("_EmissiveColorMap", Surface("Night"));
                    if (body == "Clouds")
                    {
                        mat.SetFloat("_AlphaCutoffEnable", 1f);
                        mat.SetFloat("_AlphaCutoff", SurfaceImporter.CloudCutoff);
                        HDMaterial.SetRenderingPass(mat, HDMaterial.RenderingPass.Default);
                    }
                    Require(HDMaterial.ValidateMaterial(mat) && mat.IsKeywordEnabled("_EMISSIVE_COLOR_MAP") == (body == "Earth") &&
                            mat.IsKeywordEnabled("_ALPHATEST_ON") == (body == "Clouds"), body + " map keywords");
                    if (body == "Clouds")
                        Require(mat.GetInt("_ZTestGBuffer") == (int)CompareFunction.Equal &&
                                mat.renderQueue >= (int)RenderQueue.AlphaTest && mat.renderQueue <= (int)RenderQueue.GeometryLast,
                                "cloud cutout requires the deferred depth prepass");
                }
                foreach (var mat in created)
                {
                    var keywords = new HashSet<string>(mat.shaderKeywords);
                    Require(templates.Any(m => m.shader == mat.shader && keywords.SetEquals(m.shaderKeywords)),
                            "no matching Resources shader variant for " + mat.name);
                }
            }
            finally
            {
                foreach (var mat in created) Object.DestroyImmediate(mat);
            }
        }

        static void CheckSkyAndPost(VolumeStack stack, HDAdditionalLightData sun)
        {
            var sky = stack.GetComponent<HDRISky>();
            var environment = stack.GetComponent<VisualEnvironment>();
            var flight = Resources.Load<Cubemap>("Surface/SkyFlight");
            var selected = flight ? flight : Resources.Load<Cubemap>("Surface/Sky");
            string key = flight ? "SkyFlight" : "Sky";
            Require(environment.skyType.value == (int)SkyType.HDRI && environment.skyAmbientMode.value == SkyAmbientMode.Dynamic,
                    "dynamic HDRI lighting");
            Require(sky.hdriSky.value && sky.hdriSky.value == selected &&
                    AssetDatabase.GetAssetPath(selected) == SurfaceImporter.Folder + key + ".hdr", $"expected active Surface/{key}");
            float yaw = flight ? 0f : 187.16f;
            Require(Mathf.Abs(Mathf.DeltaAngle(sky.rotation.value, yaw)) <= 0.01f, $"Surface/{key} yaw must be {yaw} degrees");

            // Calibrated directions toward each disk, independent of LightRig. The key shines the other way.
            Vector3 sunward = flight ? new Vector3(-0.40784412f, 0.83558308f, -0.36805445f)
                                     : new Vector3(-0.74051434f, 0.31730467f, -0.59241563f);
            Require(sun.type == HDLightType.Directional && (sun.transform.forward + sunward).sqrMagnitude < 1e-8f,
                    $"Surface/{key} directional key");
            Vector3 haze = Shader.GetGlobalVector("_SolarSunward");
            Require((haze - sunward).sqrMagnitude < 1e-8f, $"Surface/{key} _SolarSunward");

            var exposure = stack.GetComponent<Exposure>();
            Require(exposure.mode.value == ExposureMode.Fixed && sky.skyIntensityMode.value == SkyIntensityMode.Multiplier &&
                    Mathf.Approximately(sky.multiplier.value * ColorUtils.ConvertEV100ToExposure(exposure.fixedExposure.value), 1f), "sky exposure");
            Require(stack.GetComponent<Tonemapping>().mode.value == TonemappingMode.ACES &&
                    stack.GetComponent<Bloom>().intensity.value > 0f, "ACES and bloom");
        }

        static void CheckTier(HDAdditionalCameraData view, HDAdditionalLightData sun, VolumeStack stack, int tier)
        {
            CheckSkyAndPost(stack, sun);
            bool effects = tier > 0;
            var frames = view.renderingPathCustomFrameSettings;
            var mask = view.renderingPathCustomFrameSettingsOverrideMask.mask;
            foreach (var bit in new[] {
                FrameSettingsField.Postprocess, FrameSettingsField.Antialiasing, FrameSettingsField.ExposureControl,
                FrameSettingsField.ColorGrading, FrameSettingsField.Tonemapping, FrameSettingsField.Bloom,
                FrameSettingsField.MotionVectors, FrameSettingsField.ObjectMotionVectors, FrameSettingsField.MotionBlur,
                FrameSettingsField.TransparentsWriteMotionVector, FrameSettingsField.ShadowMaps, FrameSettingsField.SSAO,
                FrameSettingsField.SkyReflection, FrameSettingsField.ReflectionProbe, FrameSettingsField.DirectSpecularLighting,
                FrameSettingsField.SSR, FrameSettingsField.ContactShadows })
            {
                bool enabled = effects || (bit != FrameSettingsField.SSR && bit != FrameSettingsField.ContactShadows);
                Require(mask[(uint)bit] && frames.IsEnabled(bit) == enabled, $"tier {tier}: camera override {bit}");
            }
            var shadows = stack.GetComponent<HDShadowSettings>();
            Require(shadows.cascadeShadowSplitCount.value == tier + 2 && shadows.maxShadowDistance.value > 0 &&
                    sun.shadowResolution.useOverride && sun.shadowResolution.@override == (effects ? 2048 : 1024), "shadow cascades and resolution");
            var contacts = stack.GetComponent<ContactShadows>();
            Require(contacts.enable.value == effects && contacts.length.value > 0 && sun.useContactShadow.useOverride &&
                    sun.useContactShadow.@override == effects, "camera, light and volume contact shadows");
            var ao = stack.GetComponent<ScreenSpaceAmbientOcclusion>();
            Require(ao.intensity.value > 0 && ao.quality.value == tier, "AO");
            var ssr = stack.GetComponent<ScreenSpaceReflection>();
            Require(ssr.enabled.value == effects && ssr.reflectSky.value && ssr.minSmoothness < 0.5f &&
                    ssr.usedAlgorithm.value == (tier == 2 ? ScreenSpaceReflectionAlgorithm.PBRAccumulation : ScreenSpaceReflectionAlgorithm.Approximation), "SSR");
            var blur = stack.GetComponent<MotionBlur>();
            Require(blur.IsActive() && !blur.cameraMotionBlur.value && blur.quality.value == tier &&
                    (int)view.TAAQuality == tier, "object blur and temporal AA quality");
        }

        static void CheckRig()
        {
            var original = SceneManager.GetActiveScene();
            var test = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            VolumeProfile profile = null;
            try
            {
                Require(SceneManager.SetActiveScene(test), "could not activate test scene");
                var camera = new GameObject("Render check").AddComponent<Camera>();
                camera.enabled = false;
                LightRig.SetQuality(2); // Non-default selection must survive first and repeated setup.
                LightRig.Setup(camera);
                LightRig.Setup(camera);
                Require(!camera.allowHDR && !camera.allowMSAA, "repeated setup enabled legacy HDR or MSAA");
                var roots = BuildGame.SceneRoots(test);
                var volume = roots.SelectMany(go => go.GetComponentsInChildren<Volume>()).Single(v => v.isGlobal);
                profile = volume.profile;
                Require(volume.priority > 0f && volume.weight == 1f, "game volume must override the default sky");
                var lights = roots.SelectMany(go => go.GetComponentsInChildren<Light>()).ToArray();
                Require(lights.Length == 2 && lights.Contains(RenderSettings.sun) && RenderSettings.sun.shadows != LightShadows.None,
                        "expected one shadowed sun and one fill after repeated setup");
                var sun = RenderSettings.sun.GetComponent<HDAdditionalLightData>();
                var fill = lights.Single(l => l != RenderSettings.sun);
                Require(sun && sun.lightUnit == LightUnit.Lux && sun.intensity > 0f && fill.shadows == LightShadows.None &&
                        !fill.GetComponent<HDAdditionalLightData>().useContactShadow.@override, "sun and unshadowed fill");
                var view = camera.GetComponent<HDAdditionalCameraData>();
                Require(view && view.customRenderingSettings && view.antialiasing == HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing &&
                        view.TAAQuality == HDAdditionalCameraData.TAAQualityLevel.High, "TAA and preselected quality");
                // Checking only the source profile misses disabled overrides, layer masks and priorities.
                using var stack = VolumeManager.instance.CreateStack();
                VolumeManager.instance.Update(stack, camera.transform, view.volumeLayerMask);
                CheckTier(view, sun, stack, 2);
                foreach (int tier in new[] { 0, 1 })
                {
                    LightRig.SetQuality(tier);
                    VolumeManager.instance.Update(stack, camera.transform, view.volumeLayerMask);
                    CheckTier(view, sun, stack, tier);
                }
            }
            finally
            {
                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(test, true);
                if (profile)
                {
                    foreach (var component in profile.components) Object.DestroyImmediate(component);
                    Object.DestroyImmediate(profile);
                }
            }
        }
    }
}
