// Run only managed arithmetic and importer policy. No native scene, assets, lights or shader globals.
using System;
using System.Globalization;
using Solar;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

static class Probe
{
    static void Print(string name, Vector3 axis)
    {
        if (Math.Abs(axis.magnitude - 1) > 1e-6f) throw new InvalidOperationException(name + " not normalized");
        Console.WriteLine($"{name} {axis.x:R} {axis.y:R} {axis.z:R}");
    }

    static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var (sun, rim) = LightRig.LightAxes(true);
        Print("sun", sun);
        Print("rim", rim);
#if UNITY_EDITOR
        // Test the required Kind.Sky policy, not whether an optional asset has been staged or imported.
        var settings = new TextureImporterSettings();
        var win = new TextureImporterPlatformSettings();
        const SurfaceImporter.Kind sky = SurfaceImporter.Kind.Sky;
        SurfaceImporter.Configure(settings, win, sky);
        if (!SurfaceImporter.Matches(settings, win, sky) || settings.sRGBTexture ||
            settings.textureShape != TextureImporterShape.TextureCube || win.format != TextureImporterFormat.BC6H ||
            settings.generateCubemap != TextureImporterGenerateCubemap.AutoCubemap ||
            settings.cubemapConvolution != TextureImporterCubemapConvolution.None)
            throw new InvalidOperationException("HDRP panorama must use linear BC6H AutoCubemap with no importer convolution");
        bool mapped = SurfaceImporter.TryGetKind(SurfaceImporter.Folder + "SkyFlight.hdr", out var kind);
        Console.WriteLine("policy " + (mapped && kind == sky ? "registered" : "not-registered"));
#endif
    }
}
