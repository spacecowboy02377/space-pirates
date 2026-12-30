using UnityEditor;
using UnityEngine;

namespace Solar
{
    public sealed class HullPortraitImporter : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/HullPortraits/";
        internal static bool IsPortrait(string path) =>
            path == Folder + "02.png" || path == Folder + "05.png" ||
            path == Folder + "10.png" || path == Folder + "24.png";

        void OnPreprocessTexture()
        {
            if (!IsPortrait(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            var texture = new TextureImporterSettings();
            importer.ReadTextureSettings(texture);
            var defaults = importer.GetDefaultPlatformTextureSettings();
            var windows = importer.GetPlatformTextureSettings("Standalone");
            Configure(texture, defaults, windows);
            importer.SetTextureSettings(texture);
            importer.SetPlatformTextureSettings(defaults);
            importer.SetPlatformTextureSettings(windows);
        }

        internal static void Configure(TextureImporterSettings texture, TextureImporterPlatformSettings defaults,
                                       TextureImporterPlatformSettings windows)
        {
            texture.textureType = TextureImporterType.Default;
            texture.textureShape = TextureImporterShape.Texture2D;
            texture.vtOnly = texture.convertToNormalMap = texture.readable = false;
            texture.sRGBTexture = true;
            texture.alphaSource = TextureImporterAlphaSource.FromInput;
            texture.alphaIsTransparency = true;
            texture.swizzleR = TextureImporterSwizzle.R;
            texture.swizzleG = TextureImporterSwizzle.G;
            texture.swizzleB = TextureImporterSwizzle.B;
            texture.swizzleA = TextureImporterSwizzle.A;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.mipmapEnabled = false;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            // Preserve the 392 x 284 canvas and fine translucent rigging, even on a stale override.
            defaults.maxTextureSize = windows.maxTextureSize = 512;
            defaults.textureCompression = windows.textureCompression = TextureImporterCompression.Uncompressed;
            defaults.crunchedCompression = windows.crunchedCompression = false;
            defaults.allowsAlphaSplitting = windows.allowsAlphaSplitting = false;
            defaults.format = TextureImporterFormat.Automatic;
            windows.name = "Standalone";
            windows.overridden = true;
            windows.format = TextureImporterFormat.RGBA32;
        }
    }
}
