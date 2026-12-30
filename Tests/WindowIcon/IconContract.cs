using System;
using System.IO;
using System.Linq;
using UnityEditor;
using Solar;

// Pure managed settings only: do not instantiate a Texture2D or call native PlayerSettings here.
static class IconContract
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void Main(string[] args)
    {
        int[] sizes = { 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80, 96, 128, 256, 512, 1024 };
        foreach (int n in sizes)
        {
            string original = Path.Combine(args[0], "Art/Insignia/png", $"framed-{n}.png");
            string local = Path.Combine(args[0], "Unity", StandaloneIcon.AssetPath(n));
            Require(File.Exists(local) && File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(local)),
                    $"Missing or stale {n}px The Last Tack asset: {local}");
        }
        var settings = new TextureImporterSettings
        {
            textureType = TextureImporterType.NormalMap, textureShape = TextureImporterShape.TextureCube,
            sRGBTexture = false, alphaSource = TextureImporterAlphaSource.None, alphaIsTransparency = false,
            convertToNormalMap = true, npotScale = TextureImporterNPOTScale.ToNearest, mipmapEnabled = true
        };
        var platform = new TextureImporterPlatformSettings
        {
            format = TextureImporterFormat.BC7, maxTextureSize = 32, crunchedCompression = true,
            textureCompression = TextureImporterCompression.Compressed
        };
        StandaloneIcon.Configure(settings, platform);
        Require(settings.textureType == TextureImporterType.Default && !settings.convertToNormalMap &&
                settings.textureShape == TextureImporterShape.Texture2D, "expected an ordinary 2D texture");
        Require(settings.sRGBTexture && settings.alphaSource == TextureImporterAlphaSource.FromInput &&
                settings.alphaIsTransparency, "expected sRGB artwork with transparent edges");
        Require(!settings.mipmapEnabled && settings.npotScale == TextureImporterNPOTScale.None,
                "mipmaps or power-of-two scaling would resize optical cuts");
        Require(platform.name == "Standalone" && platform.overridden && platform.maxTextureSize >= sizes.Max() &&
                platform.format == TextureImporterFormat.RGBA32 && !platform.crunchedCompression &&
                platform.textureCompression == TextureImporterCompression.Uncompressed, "lossy or undersized icon format");
        Console.WriteLine($"OK {sizes.Length} original PNG cuts and managed Standalone sRGB/RGBA32 settings (no Editor run)");
    }
}
