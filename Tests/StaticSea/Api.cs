// Run on both unmodified managed targets. No UnityEngine.Object is constructed here.
using System;
using System.Globalization;
using UnityEngine;
using Solar;
#if UNITY_EDITOR
using UnityEditor;
using static Solar.SurfaceImporter;
#endif

static class Api {
    static void Axis(string name,Vector3 v) {
        if (!(Math.Abs(v.magnitude-1)<1e-6)) throw new Exception(name+" not normalized");
        Console.WriteLine($"{name} {v.x:R} {v.y:R} {v.z:R}");
    }
    public static void Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var (sun,rim)=LightRig.LightAxes(true);
        Axis("sun",sun); Axis("rim",rim);
        foreach (var frame in new[]{0,3128,4840,108000,2592000,int.MaxValue}) {
            Axis("earth"+frame,GlobePose.Earth(frame)*Vector3.right);
            Axis("clouds"+frame,GlobePose.Clouds(frame)*Vector3.forward);
            Axis("moon"+frame,GlobePose.Moon(frame)*Vector3.right);
        }
#if UNITY_EDITOR
        ImportContract.Main(args);
        const string extra=Folder+"SkyFlight.hdr";
        if (Paths.ContainsKey(extra) || !SurfaceImporter.TryGetKind(extra,out var kind) || kind!=Kind.Sky ||
            SurfaceImporter.TryGetKind(Folder+"Unrelated.hdr",out _)) throw new Exception("SkyFlight must be an optional sky only");
        var s=new TextureImporterSettings(); var w=new TextureImporterPlatformSettings();
        Configure(s,w,kind);
        if (!Matches(s,w,kind)||!s.mipmapEnabled||s.sRGBTexture||s.textureShape!=TextureImporterShape.TextureCube||
            s.generateCubemap!=TextureImporterGenerateCubemap.AutoCubemap||s.cubemapConvolution!=TextureImporterCubemapConvolution.None||
            w.format!=TextureImporterFormat.BC6H||!w.overridden||w.maxTextureSize!=4096) throw new Exception("SkyFlight import policy");
        Console.WriteLine($"  OK optional sky: {s.generateCubemap} linear {w.format}, no convolution, mipmapped");
#endif
    }
}
