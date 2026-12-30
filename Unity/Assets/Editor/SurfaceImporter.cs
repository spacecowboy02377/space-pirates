using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Solar
{
    // Whitelist Observatory's exact paths: other textures (including UI) keep their own policies.
    public sealed class SurfaceImporter : AssetPostprocessor
    {
        internal const string Folder = "Assets/Resources/Surface/";
        internal const float CloudCutoff = 0.42f; // Match the cutout in OrbitalStage.Body.
        internal enum Kind { Tint, Normal, Mask, Sky, Globe, Clouds }
        internal static readonly IReadOnlyDictionary<string, Kind> Paths = BuildPaths();
        // LightRig can fall back to Sky.hdr. A supplied alternative must still pass validation.
        static readonly Dictionary<string, Kind> Optional = new(StringComparer.Ordinal)
        {
            [Folder + "SkyFlight.hdr"] = Kind.Sky
        };

        static Dictionary<string, Kind> BuildPaths()
        {
            var paths = new Dictionary<string, Kind>(StringComparer.Ordinal)
            {
                [Folder + "Sky.hdr"] = Kind.Sky,
                [Folder + "Earth.png"] = Kind.Globe,
                [Folder + "Night.png"] = Kind.Globe,
                [Folder + "Moon.png"] = Kind.Globe,
                [Folder + "Clouds.png"] = Kind.Clouds
            };
            foreach (string key in Finish.Surfaces)
            {
                paths.Add(Folder + key + ".png", Kind.Tint);
                paths.Add(Folder + key + "_N.png", Kind.Normal);
                paths.Add(Folder + key + "_M.png", Kind.Mask);
            }
            return paths;
        }

        static bool IsGlobe(Kind kind) => kind == Kind.Globe || kind == Kind.Clouds;
        static int MaxSize(Kind kind) => kind == Kind.Sky || IsGlobe(kind) ? 4096 : 2048;
        static bool HasAlpha(Kind kind) => kind == Kind.Mask || kind == Kind.Clouds;

        internal static bool TryGetKind(string path, out Kind kind) =>
            Paths.TryGetValue(path, out kind) || Optional.TryGetValue(path, out kind);

        void OnPreprocessTexture()
        {
            if (TryGetKind(assetPath, out Kind kind)) Apply((TextureImporter)assetImporter, kind);
        }

        static TextureImporterFormat Format(Kind kind) => kind switch
        {
            Kind.Sky => TextureImporterFormat.BC6H,
            Kind.Normal => TextureImporterFormat.BC5,
            _ => TextureImporterFormat.BC7 // Preserve mask alpha and the independent RGB channels.
        };

        internal static void Configure(TextureImporterSettings settings, TextureImporterPlatformSettings windows, Kind kind)
        {
            bool sky = kind == Kind.Sky;
            settings.textureType = kind == Kind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            settings.textureShape = sky ? TextureImporterShape.TextureCube : TextureImporterShape.Texture2D;
            settings.sRGBTexture = kind == Kind.Tint || IsGlobe(kind);
            settings.alphaSource = HasAlpha(kind) ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            settings.alphaIsTransparency = false;
            settings.convertToNormalMap = false;
            settings.flipGreenChannel = false;
            settings.readable = false;
            settings.mipmapEnabled = true;
            // A box-filtered cutout loses cloud area with distance. Mask alpha is smoothness,
            // not opacity: never let a stale preserve-coverage setting rescale it.
            settings.mipMapsPreserveCoverage = kind == Kind.Clouds;
            if (kind == Kind.Clouds) settings.alphaTestReferenceValue = CloudCutoff;
            settings.filterMode = FilterMode.Trilinear;
            settings.wrapMode = sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (IsGlobe(kind)) settings.wrapModeV = TextureWrapMode.Clamp; // Repeat longitude, never across the poles.
            settings.aniso = sky ? 1 : 4;
            if (sky)
            {
                // Auto recognizes the 2:1 longitude/latitude panorama. HDRP convolves its own IBL.
                settings.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                settings.cubemapConvolution = TextureImporterCubemapConvolution.None;
            }
            windows.name = "Standalone";
            windows.overridden = true;
            windows.format = Format(kind);
            windows.maxTextureSize = MaxSize(kind);
            windows.crunchedCompression = false;
        }

        static void Apply(TextureImporter importer, Kind kind)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            var windows = importer.GetPlatformTextureSettings("Standalone");
            Configure(settings, windows, kind);
            importer.SetTextureSettings(settings);
            importer.SetPlatformTextureSettings(windows);
        }

        static bool Matches(TextureImporter importer, Kind kind)
        {
            var actual = new TextureImporterSettings();
            importer.ReadTextureSettings(actual);
            return Matches(actual, importer.GetPlatformTextureSettings("Standalone"), kind);
        }

        internal static bool Matches(TextureImporterSettings actual, TextureImporterPlatformSettings windows, Kind kind)
        {
            if (actual.sRGBTexture != (kind == Kind.Tint || IsGlobe(kind)) || !actual.mipmapEnabled ||
                actual.filterMode != FilterMode.Trilinear || actual.readable || actual.aniso != (kind == Kind.Sky ? 1 : 4)) return false;
            if (actual.textureType != (kind == Kind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default)) return false;
            if (HasAlpha(kind) && (actual.alphaIsTransparency || actual.alphaSource != TextureImporterAlphaSource.FromInput)) return false;
            if (actual.mipMapsPreserveCoverage != (kind == Kind.Clouds) ||
                (kind == Kind.Clouds && !Mathf.Approximately(actual.alphaTestReferenceValue, CloudCutoff))) return false;
            if (kind == Kind.Normal && (actual.convertToNormalMap || actual.flipGreenChannel)) return false;
            if (kind == Kind.Sky)
            {
                if (actual.textureShape != TextureImporterShape.TextureCube ||
                    actual.wrapModeU != TextureWrapMode.Clamp || actual.wrapModeV != TextureWrapMode.Clamp ||
                    actual.wrapModeW != TextureWrapMode.Clamp || actual.generateCubemap != TextureImporterGenerateCubemap.AutoCubemap ||
                    actual.cubemapConvolution != TextureImporterCubemapConvolution.None) return false;
            }
            else if (actual.textureShape != TextureImporterShape.Texture2D || actual.wrapModeU != TextureWrapMode.Repeat ||
                     actual.wrapModeV != (IsGlobe(kind) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat)) return false;
            return windows.overridden &&
                   windows.format == Format(kind) && !windows.crunchedCompression &&
                   windows.maxTextureSize == MaxSize(kind);
        }

        // A clean project may import textures before its C# postprocessors have compiled.
        internal static void Prepare(bool strict)
        {
            var errors = new List<string>();
            foreach (var entry in Paths.Concat(Optional))
            {
                string path = entry.Key;
                var kind = entry.Value;
                if (!RenderAssets.Exists(path))
                {
                    if (!Optional.ContainsKey(path)) errors.Add($"{path}: missing");
                    continue;
                }
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer || !Matches(importer, kind))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    importer = AssetImporter.GetAtPath(path) as TextureImporter;
                }
                if (!importer || !Matches(importer, kind))
                {
                    errors.Add($"{path}: missing or misconfigured");
                    continue;
                }
                if (kind == Kind.Sky || IsGlobe(kind))
                {
                    importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    if (height <= 0 || width != 2 * height) errors.Add($"{path}: expected a 2:1 panorama");
                }
                if (kind == Kind.Sky)
                {
                    if (!AssetDatabase.LoadAssetAtPath<Cubemap>(path)) errors.Add($"{path}: expected a cubemap");
                }
                else if (!AssetDatabase.LoadAssetAtPath<Texture2D>(path)) errors.Add($"{path}: expected a Texture2D");
                else if (HasAlpha(kind) && !importer.DoesSourceTextureHaveAlpha())
                    errors.Add($"{path}: missing the alpha data channel");
            }
            if (errors.Count == 0) return;
            string message = "Solar surface import:\n" + string.Join("\n", errors);
            if (strict) throw new BuildFailedException(message);
            Debug.LogWarning(message);
        }
    }
}
