// No native AssetDatabase or texture import here. Run the production selector and settings
// on Unity's own managed objects, including the real callback for every excluded texture.
using System;
using System.IO;
using System.Reflection;
using Solar;
using UnityEditor;
using UnityEngine;

static class Policy
{
    const string Root = "Assets/Resources/HullPortraits/";
    static readonly MethodInfo Hook = typeof(HullPortraitImporter).GetMethod("OnPreprocessTexture",
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Excluded(string path)
    {
        Require(!HullPortraitImporter.IsPortrait(path), "incorrectly claimed " + path);
        // No native importer is attached: an unguarded read/write fails here.
        Hook.Invoke(new HullPortraitImporter { assetPath = path }, null);
    }

    static TextureImporterPlatformSettings Lossy(string name) => new()
    {
        name = name, maxTextureSize = 128, format = TextureImporterFormat.DXT1,
        textureCompression = TextureImporterCompression.Compressed, crunchedCompression = true,
        allowsAlphaSplitting = true
    };

    static void Check(string path)
    {
        Require(HullPortraitImporter.IsPortrait(path) && !SurfaceImporter.TryGetKind(path, out _), path);
        var s = new TextureImporterSettings {
            textureType = TextureImporterType.NormalMap, textureShape = TextureImporterShape.TextureCube,
            sRGBTexture = false, alphaSource = TextureImporterAlphaSource.None, alphaIsTransparency = false,
            swizzleR = TextureImporterSwizzle.G, swizzleG = TextureImporterSwizzle.B,
            swizzleB = TextureImporterSwizzle.R, swizzleA = TextureImporterSwizzle.One,
            npotScale = TextureImporterNPOTScale.ToNearest, readable = true, mipmapEnabled = true,
            convertToNormalMap = true, vtOnly = true, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat
        };
        var defaults = Lossy("DefaultTexturePlatform");
        var win = Lossy("Standalone");
        for (int pass = 0; pass < 2; pass++)
        {
            HullPortraitImporter.Configure(s, defaults, win);
            Require(s.textureType == TextureImporterType.Default && s.textureShape == TextureImporterShape.Texture2D &&
                    !s.convertToNormalMap && !s.vtOnly && !s.readable, path + ": regular 2D texture");
            Require(s.sRGBTexture && s.alphaIsTransparency && s.alphaSource == TextureImporterAlphaSource.FromInput &&
                    s.swizzleR == TextureImporterSwizzle.R && s.swizzleG == TextureImporterSwizzle.G &&
                    s.swizzleB == TextureImporterSwizzle.B && s.swizzleA == TextureImporterSwizzle.A, path + ": colour/alpha");
            Require(s.npotScale == TextureImporterNPOTScale.None && !s.mipmapEnabled &&
                    s.wrapModeU == TextureWrapMode.Clamp && s.wrapModeV == TextureWrapMode.Clamp &&
                    s.filterMode == FilterMode.Bilinear, path + ": NPOT or sampling");
            foreach (var p in new[] { defaults, win })
                Require(p.maxTextureSize >= 392 && p.textureCompression == TextureImporterCompression.Uncompressed &&
                        !p.crunchedCompression && !p.allowsAlphaSplitting, path + ": " + p.name + " storage");
            Require(defaults.name == "DefaultTexturePlatform" && defaults.format == TextureImporterFormat.Automatic &&
                    win.name == "Standalone" && win.overridden && win.format == TextureImporterFormat.RGBA32,
                    path + ": default or Windows format");
        }
        Console.WriteLine($"{path}: {s.textureShape} sRGB={s.sRGBTexture} alpha={s.alphaSource} transparency={s.alphaIsTransparency} " +
            $"NPOT={s.npotScale} mips={s.mipmapEnabled} default={defaults.textureCompression} Standalone={win.format} cap={win.maxTextureSize}");
    }

    public static void Main(string[] args)
    {
        string assets = Path.Combine(args[0], "Assets");
        // Bind both menu overloads without invoking the native player.
        Func<string, Texture2D> load = Resources.Load<Texture2D>;
        Action<Rect, Texture, ScaleMode, bool> draw = GUI.DrawTexture;
        Console.WriteLine($"{typeof(TextureImporterSettings).Assembly.GetName().Name}; bound only: {load.Method}, {draw.Method}");
        Require(typeof(AssetPostprocessor).IsAssignableFrom(typeof(HullPortraitImporter)) &&
                Hook != null && Hook.ReturnType == typeof(void) && Hook.GetParameters().Length == 0, "texture callback");
        int portraits = 0, skipped = 0, surfaces = 0;
        foreach (string file in Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories))
        {
            string path = Path.GetRelativePath(args[0], file).Replace('\\', '/');
            if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".hdr" or ".exr" or ".tga")) continue;
            if (path == Root + "02.png" || path == Root + "05.png" || path == Root + "10.png" || path == Root + "24.png")
            {
                Check(path);
                portraits++;
                continue;
            }
            Excluded(path);
            skipped++;
            if (!SurfaceImporter.TryGetKind(path, out var kind)) continue;
            var texture = new TextureImporterSettings();
            var windows = new TextureImporterPlatformSettings();
            SurfaceImporter.Configure(texture, windows, kind);
            Require(SurfaceImporter.Matches(texture, windows, kind), path + ": surface policy");
            surfaces++;
        }
        Require(portraits == 4 && surfaces >= SurfaceImporter.Paths.Count, "incomplete input set");
        string[] decoys = { Root + "02-oblique.png", Root + "02-broadside.png", Root + "03.png", Root + "2.png",
            Root + "02.PNG", Root + "02.jpg", Root + "extra/02.png", Root + "02.png.meta", "Assets/Resources/Cards/02.png",
            "Assets/Resources/hullportraits/02.png", "Assets/Resources/Surface/02.png", "Assets/Resources/HullPortraits2/02.png" };
        foreach (string path in decoys) Excluded(path);
        Console.WriteLine($"OK {portraits} settings x 2 passes, {skipped} other textures and {decoys.Length} decoys skipped, " +
                          $"{surfaces} existing surface policies passed");
    }
}
