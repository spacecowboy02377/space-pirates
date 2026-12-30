using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Solar
{
    internal static class StandaloneIcon
    {
        // Keep the artist's optical cuts in the project, outside Resources and independent of the checkout layout.
        internal static string AssetPath(int size) => $"Assets/Editor/Insignia/framed-{size}.png";

        internal static void Configure(TextureImporterSettings settings, TextureImporterPlatformSettings windows)
        {
            settings.textureType = TextureImporterType.Default;
            settings.textureShape = TextureImporterShape.Texture2D;
            settings.convertToNormalMap = false;
            settings.sRGBTexture = true;
            settings.alphaSource = TextureImporterAlphaSource.FromInput;
            settings.alphaIsTransparency = true;
            settings.npotScale = TextureImporterNPOTScale.None; // Keep e.g. 48px at exactly 48px.
            settings.mipmapEnabled = false;
            settings.wrapMode = TextureWrapMode.Clamp;
            windows.name = "Standalone";
            windows.overridden = true;
            windows.maxTextureSize = 1024;
            windows.format = TextureImporterFormat.RGBA32;
            windows.textureCompression = TextureImporterCompression.Uncompressed;
            windows.crunchedCompression = false;
        }

        static Texture2D Load(int size)
        {
            string path = AssetPath(size);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new BuildFailedException("Missing Standalone icon: " + path);
            if (!importer.DoesSourceTextureHaveAlpha())
                throw new BuildFailedException("Expected a transparent PNG: " + path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            var windows = importer.GetPlatformTextureSettings("Standalone");
            Configure(settings, windows);
            importer.SetTextureSettings(settings);
            importer.SetPlatformTextureSettings(windows);
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!icon || icon.width != size || icon.height != size || !icon.isDataSRGB)
                throw new BuildFailedException($"Expected a {size}px sRGB icon at {path}.");
            return icon;
        }

        internal static void Apply()
        {
            var target = NamedBuildTarget.Standalone;
            var sizes = PlayerSettings.GetIconSizes(target, IconKind.Application);
            if (sizes.Length == 0) throw new BuildFailedException("No Standalone application icon slots.");
            var icons = Array.ConvertAll(sizes, Load);
            PlayerSettings.SetIcons(target, icons, IconKind.Application);
            if (!icons.SequenceEqual(PlayerSettings.GetIcons(target, IconKind.Application)))
                throw new BuildFailedException("Standalone application icons did not match the requested artwork.");
        }
    }
}
