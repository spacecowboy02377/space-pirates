using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static Solar.SurfaceImporter;

// Exercise UnityEditor managed settings, not a mock importer or any native engine object.
public static class ImportContract
{
    static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    public static void Main(string[] args)
    {
        var settings = new TextureImporterSettings();
        var windows = new TextureImporterPlatformSettings();
        foreach (var entry in Paths)
        {
            string path = entry.Key;
            Require(File.Exists(Path.Combine(args[0], path)), "missing " + path);
            bool sky = path.EndsWith("Sky.hdr");
            bool normal = path.EndsWith("_N.png");
            bool mask = path.EndsWith("_M.png");
            bool cloud = path.EndsWith("Clouds.png");
            bool globe = cloud || path.EndsWith("Earth.png") || path.EndsWith("Night.png") || path.EndsWith("Moon.png");
            Configure(settings, windows, entry.Value);
            Require(Matches(settings, windows, entry.Value), path + ": configured policy fails its own probe");
            Require(settings.mipmapEnabled && !settings.readable && settings.filterMode == FilterMode.Trilinear, path + ": sampling");
            Require(settings.textureShape == (sky ? TextureImporterShape.TextureCube : TextureImporterShape.Texture2D) &&
                    settings.sRGBTexture == !(sky || normal || mask), path + ": shape or colour space");
            Require(settings.wrapModeU == (sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat) &&
                    settings.wrapModeV == (sky || globe ? TextureWrapMode.Clamp : TextureWrapMode.Repeat), path + ": wrap");
            Require(settings.alphaSource == (cloud || mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None) &&
                    !settings.alphaIsTransparency, path + ": alpha");
            Require(settings.mipMapsPreserveCoverage == cloud && (!cloud || settings.alphaTestReferenceValue == 0.42f),
                    path + ": preserve coverage only on clouds at the 0.42 cutout");
            Require(settings.textureType == (normal ? TextureImporterType.NormalMap : TextureImporterType.Default) &&
                    !settings.flipGreenChannel && !settings.convertToNormalMap, path + ": tangent normal");
            var format = sky ? TextureImporterFormat.BC6H : normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            Require(windows.name == "Standalone" && windows.overridden && !windows.crunchedCompression &&
                    windows.format == format && windows.maxTextureSize == (sky || globe ? 4096 : 2048), path + ": Standalone compression");
        }
        Require(Paths.Count == 23 && Paths[Folder + "Clouds.png"] == Kind.Clouds, "expected six triplets, sky and four planet maps");
        Configure(settings, windows, Kind.Clouds);
        settings.alphaTestReferenceValue = 0.5f;
        Require(!Matches(settings, windows, Kind.Clouds), "stale cloud cutoff did not trigger a reimport");
        Configure(settings, windows, Kind.Mask);
        settings.mipMapsPreserveCoverage = true;
        Require(!Matches(settings, windows, Kind.Mask), "stale coverage will corrupt smoothness");
        Configure(settings, windows, Kind.Sky);
        settings.generateCubemap = TextureImporterGenerateCubemap.Spheremap;
        Require(!Matches(settings, windows, Kind.Sky), "spherical sky projection silently passed instead of lat-long");
        Configure(settings, windows, Kind.Sky);
        settings.wrapMode = TextureWrapMode.Repeat;
        Require(!Matches(settings, windows, Kind.Sky), "repeating sky silently passed");
        Configure(settings, windows, Kind.Globe);
        settings.filterMode = FilterMode.Point;
        Require(!Matches(settings, windows, Kind.Globe), "point-filtered Earth silently passed");
        Console.WriteLine($"  OK {Paths.Count} real surface files and managed Unity texture policies, including stale settings");

        var pipeline = new RenderPipelineSettings();
        Solar.RenderAssets.ConfigureCameraFeatures(ref pipeline);
        Require(Solar.RenderAssets.SupportsCamera(pipeline), "configured HDRP asset fails its own startup check");
        var stale = pipeline;
        stale.supportMotionVectors = false;
        Require(!Solar.RenderAssets.SupportsCamera(stale), "missing motion vectors accepted");
        stale = pipeline;
        stale.supportSSR = false;
        Require(!Solar.RenderAssets.SupportsCamera(stale), "missing SSR accepted");
        stale = pipeline;
        stale.supportSSAO = false;
        Require(!Solar.RenderAssets.SupportsCamera(stale), "missing SSAO accepted");
        stale = pipeline;
        stale.msaaSampleCount = MSAASamples.MSAA4x;
        Require(!Solar.RenderAssets.SupportsCamera(stale), "MSAA accepted with deferred TAA");
        stale = pipeline;
        stale.supportedLitShaderMode = RenderPipelineSettings.SupportedLitShaderMode.ForwardOnly;
        Require(!Solar.RenderAssets.SupportsCamera(stale), "forward-only HDRP asset accepted");
        Console.WriteLine("  OK managed HDRP startup settings: deferred TAA, motion vectors, SSR, SSAO");
    }
}
