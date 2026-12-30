using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Solar
{
    internal static class RenderAssets
    {
        const string Root = "Assets/Scripts/Rendering";
        const string Pipeline = Root + "/SolarHDRP.asset";
        const string Materials = Root + "/Resources/SolarRendering";
        const string Package = "Packages/com.unity.render-pipelines.high-definition/";

        internal static bool Installed => GraphicsSettings.defaultRenderPipeline is HDRenderPipelineAsset current &&
            PlayerSettings.colorSpace == ColorSpace.Linear && current == AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(Pipeline) &&
            GraphicsSettings.currentRenderPipeline == current && SupportsCamera(current.currentPlatformRenderPipelineSettings) &&
            GraphicsSettings.GetSettingsForRenderPipeline<HDRenderPipeline>() &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Lit.mat") &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/LitMapped.mat") &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/LitCloth.mat") &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/LitGlass.mat") &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/LitEarth.mat") &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/LitClouds.mat") &&
            AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Unlit.mat");

        internal static bool Exists(string assetPath) => File.Exists(Path.Combine(Application.dataPath, "..", assetPath));

        internal static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            Folder(parent);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, path.Substring(slash + 1))))
                throw new BuildFailedException("Could not create " + path);
        }

        // Volume and frame overrides cannot enable features stripped from the active asset.
        internal static bool SupportsCamera(in RenderPipelineSettings settings) =>
            settings.supportedLitShaderMode == RenderPipelineSettings.SupportedLitShaderMode.DeferredOnly &&
            settings.msaaSampleCount == MSAASamples.None && settings.supportMotionVectors && settings.supportSSAO && settings.supportSSR;

        internal static void ConfigureCameraFeatures(ref RenderPipelineSettings settings)
        {
            settings.supportedLitShaderMode = RenderPipelineSettings.SupportedLitShaderMode.DeferredOnly;
            settings.msaaSampleCount = MSAASamples.None;
            settings.supportMotionVectors = true;
            settings.supportSSAO = true;
            settings.supportSSR = true; // Off in a new HDRP 14 asset, even with SSR in a volume.
        }

        internal static void Prepare()
        {
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            var pipeline = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(Pipeline);
            if (!pipeline)
            {
                if (Exists(Pipeline)) throw new BuildFailedException("Not an HDRP asset: " + Pipeline);
                // Match HDRP 14's HDAssetFactory: Reset initializes the global resources via Ensure.
                pipeline = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(pipeline, Pipeline);
            }

            var settings = pipeline.currentPlatformRenderPipelineSettings;
            ConfigureCameraFeatures(ref settings);
            settings.supportSSRTransparent = false;
            settings.supportSSGI = false;
            settings.supportVolumetrics = false;
            settings.supportVolumetricClouds = false;
            settings.supportRayTracing = false;
            settings.supportDecals = false;
            settings.supportSubsurfaceScattering = false;
            pipeline.currentPlatformRenderPipelineSettings = settings;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.ForEach(() =>
            {
                // Every Unity quality level must inherit this asset, including the Windows default.
                QualitySettings.renderPipeline = null;
                QualitySettings.antiAliasing = 0;
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowmaskMode = ShadowmaskMode.DistanceShadowmask;
            });
            CheckGlobalSettings();
            CreateMaterials();
            AssetDatabase.SaveAssets();
        }

        static void CheckGlobalSettings()
        {
            // HDRenderPipelineGlobalSettings itself is internal in 14.0.11. Its postprocessor
            // registers it on domain reload. Check its persisted references before batch build.
            var global = GraphicsSettings.GetSettingsForRenderPipeline<HDRenderPipeline>();
            if (!global || !EditorUtility.IsPersistent(global))
                throw new BuildFailedException("Missing HDRP Global Settings. Run the HDRP Wizard and retry Prepare.");
            using var serialized = new SerializedObject(global);
            RequireReference(serialized, "m_RenderPipelineResources", "Runtime/RenderPipelineResources/HDRenderPipelineRuntimeResources.asset");
            const string defaults = "Editor/RenderPipelineResources/DefaultSettingsVolumeProfile.asset";
            RequireReference(serialized, "m_DefaultVolumeProfile", defaults);
            // As in the HDRP wizard, promote the package's editor-only default profile to a
            // project asset, but preserve an existing custom profile and its sub-assets.
            var profile = serialized.FindProperty("m_DefaultVolumeProfile");
            if (AssetDatabase.GetAssetPath(profile.objectReferenceValue) == Package + defaults)
            {
                const string local = Root + "/SolarDefaults.asset";
                if (!Exists(local) && !AssetDatabase.CopyAsset(Package + defaults, local))
                    throw new BuildFailedException("Failed to copy the HDRP default volume profile.");
                profile.objectReferenceValue = AssetDatabase.LoadAssetAtPath<VolumeProfile>(local);
                if (!profile.objectReferenceValue) throw new BuildFailedException("Invalid HDRP profile: " + local);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(global);
        }

        static void RequireReference(SerializedObject global, string field, string source)
        {
            var property = global.FindProperty(field);
            if (property == null) throw new BuildFailedException("Unexpected HDRP Global Settings version: " + field);
            if (property.objectReferenceValue) return;
            property.objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(Package + source);
            if (!property.objectReferenceValue) throw new BuildFailedException("Missing HDRP resource: " + source);
        }

        static void CreateMaterials()
        {
            Folder(Materials);
            var lit = AssetDatabase.LoadAssetAtPath<Shader>(Package + "Runtime/Material/Lit/Lit.shader");
            var unlit = AssetDatabase.LoadAssetAtPath<Shader>(Package + "Runtime/Material/Unlit/Unlit.shader");
            if (!lit || !unlit) throw new BuildFailedException("HDRP/Lit or HDRP/Unlit missing from the installed package.");
            // A plain Shader.Find reference would not retain local shader_feature variants.
            SaveMaterial("Lit", lit);
            SaveMaterial("LitAlpha", lit, transparent: true);
            SaveMaterial("LitMapped", lit, mapped: true);
            SaveMaterial("LitCloth", lit, mapped: true, cloth: true);
            SaveMaterial("LitGlass", lit, mapped: true, transparent: true);
            SaveMaterial("LitEmissive", lit, emissiveMap: true);
            // The planet materials clone the normal- and mask-mapped rock finish.
            SaveMaterial("LitEarth", lit, mapped: true, emissiveMap: true);
            SaveMaterial("LitClouds", lit, mapped: true, cutout: true);
            SaveMaterial("Unlit", unlit);
            SaveMaterial("UnlitAlpha", unlit, transparent: true);
            SaveMaterial("UnlitEmissive", unlit, emissiveMap: true);
            SaveMaterial("UnlitAlphaEmissive", unlit, transparent: true, emissiveMap: true);
        }

        static void SaveMaterial(string name, Shader shader, bool mapped = false, bool cloth = false,
                                 bool transparent = false, bool emissiveMap = false, bool cutout = false)
        {
            string path = $"{Materials}/{name}.mat";
            var target = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!target && Exists(path)) throw new BuildFailedException("Not a material: " + path);
            var prototype = new Material(shader) { name = name };
            if (mapped)
            {
                prototype.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SurfaceImporter.Folder + "metal_N.png"));
                prototype.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SurfaceImporter.Folder + "metal_M.png"));
            }
            if (emissiveMap)
                prototype.SetTexture("_EmissiveColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SurfaceImporter.Folder + "metal.png"));
            if (cloth) prototype.SetFloat("_DoubleSidedEnable", 1f);
            if (cutout)
            {
                prototype.SetFloat("_AlphaCutoffEnable", 1f);
                prototype.SetFloat("_AlphaCutoff", SurfaceImporter.CloudCutoff);
            }
            if (transparent)
            {
                prototype.SetFloat("_SurfaceType", 1f);
                if (mapped) prototype.SetFloat("_TransparentWritingMotionVec", 1f);
            }
            if (cutout || transparent) HDMaterial.SetRenderingPass(prototype, HDMaterial.RenderingPass.Default);
            if (!HDMaterial.ValidateMaterial(prototype)) throw new BuildFailedException("Invalid HDRP shader: " + shader.name);
            if (!target) AssetDatabase.CreateAsset(prototype, path);
            else
            {
                EditorUtility.CopySerialized(prototype, target); // Keep the asset GUID on repeat builds.
                EditorUtility.SetDirty(target);
                Object.DestroyImmediate(prototype);
            }
        }
    }
}
