using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Solar
{
    /// <summary>Shared, immutable ship finishes. Pass sRGB colours, including for HDR emission.</summary>
    public static class Finish
    {
        public static readonly IReadOnlyList<string> Surfaces = Array.AsReadOnly(
            new[] { "metal", "gold", "wood", "cloth", "glass", "rock" });

        // Keep full float precision: Color32 would alias HDR emitters and subtle paint differences.
        static readonly Dictionary<(string, Color, float, float, Color), Material> Cache = new();
        static readonly Dictionary<string, (Texture2D albedo, Texture2D normal, Texture2D mask)> Maps = new();
        static Material[] templates;
        static Shader lit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            // Only generated finishes are ours. Resources owns the maps, shaders and templates.
            foreach (var material in Cache.Values) if (material) UnityEngine.Object.Destroy(material);
            Cache.Clear();
            Maps.Clear();
            templates = null;
            lit = null;
        }

        internal static void Preload()
        {
            if (lit) return;
            // Keep the Resources materials alive, including the variants used by runtime FX.
            templates = Resources.LoadAll<Material>("SolarRendering");
            foreach (var template in templates)
                if (template && template.shader && template.shader.name == "HDRP/Lit")
                {
                    lit = template.shader;
                    break;
                }
            if (!lit) lit = Shader.Find("HDRP/Lit");
            if (!lit) throw new InvalidOperationException("Missing HDRP/Lit. Run Solar.BuildGame.Prepare before playing.");
        }

        public static Material Get(string key, Color tint, float metallic, float smoothness, Color emission)
        {
            metallic = Mathf.Clamp01(metallic);
            smoothness = Mathf.Clamp01(smoothness);
            var id = (key, tint, metallic, smoothness, emission);
            if (Cache.TryGetValue(id, out var cached) && cached) return cached;

            Preload();
            var material = new Material(lit);
            try { Configure(material, key, tint, metallic, smoothness, emission); }
            catch { UnityEngine.Object.Destroy(material); throw; }
            Cache[id] = material;
            return material;
        }

        static void Configure(Material material, string key, Color tint, float metallic, float smoothness, Color emission)
        {
            material.name = "Solar / " + key;
            material.hideFlags = HideFlags.DontSaveInEditor;
            // _BaseColor is a regular ShaderLab Color (Unity converts it). _EmissiveColor is [HDR]
            // and consumes linear light directly. Keep engine lights visible at daylight exposure.
            material.SetColor("_BaseColor", tint);
            HDMaterial.SetEmissiveColor(material, emission.linear);
            material.SetFloat("_EmissiveExposureWeight", 0f);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_DoubleSidedEnable", key == "cloth" ? 1f : 0f);
            material.SetFloat("_ReceivesSSR", 1f);
            if (key == "glass" && tint.a < 1f)
            {
                material.SetFloat("_SurfaceType", 1f);
                material.SetFloat("_TransparentWritingMotionVec", 1f);
                HDMaterial.SetRenderingPass(material, HDMaterial.RenderingPass.Default);
            }

            if (!string.IsNullOrEmpty(key) && TryMaps(key, out var maps))
            {
                if (maps.albedo) material.SetTexture("_BaseColorMap", maps.albedo);
                if (maps.normal) material.SetTexture("_NormalMap", maps.normal);
                if (maps.mask)
                {
                    material.SetTexture("_MaskMap", maps.mask);
                    // With _MASKMAP the Lit shader ignores both ordinary sliders. Red and alpha
                    // must be remapped instead. Green remains the authored ambient occlusion.
                    material.SetFloat("_MetallicRemapMax", metallic);
                    // Mid-grey alpha reproduces the caller's slider; retain authored highlights.
                    material.SetFloat("_SmoothnessRemapMin", smoothness * 0.5f);
                    material.SetFloat("_SmoothnessRemapMax", Mathf.Min(smoothness * 1.5f, 1f));
                }
            }

            // HDRP also sets the GBuffer stencil, render passes, backface culling and normal flip.
            HDMaterial.ValidateMaterial(material);
        }

        static bool TryMaps(string key, out (Texture2D albedo, Texture2D normal, Texture2D mask) maps)
        {
            if (Maps.TryGetValue(key, out maps)) return true;
            foreach (var surface in Surfaces)
            {
                if (surface != key) continue;
                string path = "Surface/" + key;
                maps = (Resources.Load<Texture2D>(path), Resources.Load<Texture2D>(path + "_N"),
                        Resources.Load<Texture2D>(path + "_M"));
                Maps.Add(key, maps);
                if (!maps.albedo || !maps.normal || !maps.mask)
                    Debug.LogWarning($"Incomplete {path} maps: using HDRP defaults for missing channels.");
                return true;
            }
            return false; // Plain tint for untextured geometry; never load arbitrary resource paths.
        }
    }
}
