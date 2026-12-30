// Run the real SurfaceImporter callbacks. Only the native asset store and logging are stand-ins.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using static Solar.SurfaceImporter;

namespace Solar
{
    public class AssetPostprocessor
    {
        public string assetPath;
        public object assetImporter;
    }

    static class Debug
    {
        public static string Warning;
        public static void LogWarning(string message) => Warning = message;
    }

    static class RenderAssets
    {
        public static string Missing;
        public static bool Exists(string path) => path != Missing && File.Exists(path);
    }

    sealed class TextureImporter
    {
        public TextureImporterSettings settings = new();
        public TextureImporterPlatformSettings windows = new();
        public int width = 4096, height = 2048;
        public bool loaded = true;
        public static implicit operator bool(TextureImporter t) => t != null;
        public void GetSourceTextureWidthAndHeight(out int w, out int h) { w = width; h = height; }
        public bool DoesSourceTextureHaveAlpha() => true;
        static T Copy<T>(T source, T target)
        {
            // Unity's CopyTo uses native code. Copy the managed backing fields instead.
            foreach (var f in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                f.SetValue(target, f.GetValue(source));
            return target;
        }
        public void ReadTextureSettings(TextureImporterSettings target) => Copy(settings, target);
        public void SetTextureSettings(TextureImporterSettings value) => settings = value;
        public TextureImporterPlatformSettings GetPlatformTextureSettings(string name) =>
            name == "Standalone" ? Copy(windows, new()) : throw new ArgumentException(name);
        public void SetPlatformTextureSettings(TextureImporterPlatformSettings value) => windows = value;
    }

    static class AssetImporter
    {
        public static readonly Dictionary<string, TextureImporter> Files = new();
        public static object GetAtPath(string path) => Files.TryGetValue(path, out var file) ? file : null;
    }

    static class AssetDatabase
    {
        public static readonly List<string> Imports = new();
        public static bool BlockUpdate;
        public static bool LoadAssetAtPath<T>(string path)
        {
            var file = AssetImporter.Files[path];
            return file.loaded && typeof(T) == (file.settings.textureShape == TextureImporterShape.TextureCube
                ? typeof(Cubemap) : typeof(Texture2D));
        }
        public static void ImportAsset(string path, ImportAssetOptions flags)
        {
            if (flags != (ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport))
                throw new InvalidOperationException("expected synchronous reimport");
            Imports.Add(path);
            if (BlockUpdate) return;
            if (!AssetImporter.Files.TryGetValue(path, out var file)) AssetImporter.Files[path] = file = new();
            var callback = new SurfaceImporter { assetPath = path, assetImporter = file };
            typeof(SurfaceImporter).GetMethod("OnPreprocessTexture", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(callback, null);
        }
    }

    static partial class Probe
    {
        const string Matched = Folder + "SkyFlight.hdr", Original = Folder + "Sky.hdr";
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static void Invalid(string reason)
        {
            Debug.Warning = null;
            Prepare(false);
            Require(Debug.Warning?.Contains(reason) == true, "missing warning: " + reason);
            try { Prepare(true); }
            catch (BuildFailedException e) when (e.Message == Debug.Warning) { Console.WriteLine("REJECT " + reason); return; }
            throw new InvalidOperationException("strict import accepted: " + reason);
        }

        static void CheckSky(TextureImporter file)
        {
            var s = file.settings;
            var w = file.windows;
            Require(Matches(s, w, Kind.Sky) && !s.sRGBTexture && s.mipmapEnabled && !s.readable &&
                s.textureShape == TextureImporterShape.TextureCube && s.filterMode == FilterMode.Trilinear &&
                s.generateCubemap == TextureImporterGenerateCubemap.AutoCubemap &&
                s.cubemapConvolution == TextureImporterCubemapConvolution.None &&
                w.name == "Standalone" && w.overridden && !w.crunchedCompression &&
                w.format == TextureImporterFormat.BC6H && w.maxTextureSize == 4096, "sky policy");
        }

        static void Main(string[] args)
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Directory.SetCurrentDirectory(args[0]);
            Require(Paths.Count == 23 && Paths[Original] == Kind.Sky && !Paths.ContainsKey(Matched), "required inputs changed");
            foreach (string other in new[] { Folder + "skyflight.hdr", Folder + "SkyFlight.png", "Assets/UI/SkyFlight.hdr" })
                Require(!TryGetKind(other, out _), "claimed unrelated asset: " + other);
            RenderAssets.Missing = Matched;
            Prepare(true);
            Require(AssetDatabase.Imports.Count == 23 && !AssetImporter.Files.ContainsKey(Matched) && Debug.Warning == null, "optional absent");
            CheckSky(AssetImporter.Files[Original]);
            Pick("missing", Original, false, 187.16f);
            RenderAssets.Missing = null;
            AssetDatabase.Imports.Clear();
            Prepare(true);
            Require(AssetDatabase.Imports.Count == 1 && AssetDatabase.Imports[0] == Matched, "new SkyFlight not prepared");
            var file = AssetImporter.Files[Matched];
            CheckSky(file);
            Pick("both", Matched, true);
            var stale = new Action[] {
                () => file.settings.sRGBTexture = true, () => file.settings.mipmapEnabled = false,
                () => file.settings.textureShape = TextureImporterShape.Texture2D,
                () => file.settings.generateCubemap = TextureImporterGenerateCubemap.Spheremap,
                () => file.settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular,
                () => file.settings.wrapModeW = TextureWrapMode.Repeat, () => file.settings.filterMode = FilterMode.Point,
                () => file.windows.overridden = false, () => file.windows.maxTextureSize = 1024,
                () => file.windows.format = TextureImporterFormat.BC7, () => file.windows.crunchedCompression = true
            };
            foreach (var change in stale)
            {
                AssetDatabase.Imports.Clear();
                change();
                Require(!Matches(file.settings, file.windows, Kind.Sky), "ignored stale sky setting");
                Prepare(true);
                CheckSky(file);
                Prepare(true);
                Require(AssetDatabase.Imports.Count == 1 && AssetDatabase.Imports[0] == Matched, "expected exactly one repair");
            }
            file.width = 2048;
            Invalid(Matched + ": expected a 2:1 panorama");
            file.width = 4096;
            file.loaded = false;
            Invalid(Matched + ": expected a cubemap");
            Pick("unloadable", Original, false, 187.16f);
            AssetImporter.Files[Original].loaded = false;
            Pick("neither", null, true);
            AssetImporter.Files[Original].loaded = true;
            file.loaded = true;
            AssetDatabase.BlockUpdate = true;
            file.settings.mipmapEnabled = false;
            Invalid(Matched + ": missing or misconfigured");
            AssetDatabase.BlockUpdate = false;
            Prepare(true);
            RenderAssets.Missing = Original;
            Invalid(Original + ": missing");
            Pick("matchedOnly", Matched, true);
            Console.WriteLine($"OK {Paths.Count} required; optional absent/new; linear {file.windows.format} " +
                $"{file.settings.generateCubemap}, mipmapped, no convolution; {stale.Length} stale repairs");
        }
    }
}
