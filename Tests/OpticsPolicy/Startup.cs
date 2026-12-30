// Supply a stock in-memory asset; capture its assignments before native global resource access.
using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Solar {
    static class PlayerSettings { public static ColorSpace colorSpace; }
    static class GraphicsSettings {
        public static RenderPipelineAsset defaultRenderPipeline;
        public static RenderPipelineAsset currentRenderPipeline => throw new NotSupportedException();
        public static Object GetSettingsForRenderPipeline<T>() => throw new NotSupportedException();
    }
    static class QualitySettings {
        public static RenderPipelineAsset renderPipeline;
        public static int antiAliasing;
        public static ShadowQuality shadows;
        public static ShadowmaskMode shadowmaskMode;
        public static bool reset;
        public static void ForEach(Action configure) {
            // Run the real per-level callback on deliberately contrary settings, not on OS levels.
            renderPipeline=Managed.Alive(Managed.Shell<HDRenderPipelineAsset>());
            antiAliasing=4;shadows=ShadowQuality.Disable;shadowmaskMode=ShadowmaskMode.Shadowmask;
            configure();
            reset=ReferenceEquals(renderPipeline,null) && antiAliasing==0 && shadows==ShadowQuality.All &&
                shadowmaskMode==ShadowmaskMode.DistanceShadowmask;
            throw new Captured(); // Stop before CheckGlobalSettings requires native SerializedObject.
        }
    }
    static class AssetDatabase {
        internal static HDRenderPipelineAsset asset;
        public static T LoadAssetAtPath<T>(string path) where T : Object =>
            path.EndsWith("/SolarHDRP.asset") && typeof(T) == typeof(HDRenderPipelineAsset)
                ? (T)(Object)asset : throw new InvalidOperationException(path);
        public static bool IsValidFolder(string path) => throw new NotSupportedException();
        public static string CreateFolder(string path, string child) => throw new NotSupportedException();
        public static void CreateAsset(Object o, string path) => throw new NotSupportedException();
        public static string GetAssetPath(Object o) => throw new NotSupportedException();
        public static bool CopyAsset(string src, string dst) => throw new NotSupportedException();
        public static void SaveAssets() => throw new NotSupportedException();
        public static void ImportAsset(string path, UnityEditor.ImportAssetOptions options) => throw new NotSupportedException();
        public static Object LoadMainAssetAtPath(string path) => throw new NotSupportedException();
    }
    class Captured : Exception {}
    static class EditorUtility {
        public static bool IsPersistent(Object o) => throw new NotSupportedException();
        public static void CopySerialized(Object a, Object b) => throw new NotSupportedException();
        public static void SetDirty(Object o) {
            if (!ReferenceEquals(o,AssetDatabase.asset)) throw new InvalidOperationException("wrong asset");
        }
    }
    static class Startup {
        static void Main() {
            Managed.Install();
            var asset=AssetDatabase.asset=Managed.Alive(Managed.Shell<HDRenderPipelineAsset>());
            var stock=Managed.Defaults();
            typeof(HDRenderPipelineAsset).GetField("m_RenderPipelineSettings", Managed.Private).SetValue(asset,stock);
            try { RenderAssets.Prepare(); throw new InvalidOperationException("missed startup settings"); }
            catch(Captured) {}
            var configured=asset.currentPlatformRenderPipelineSettings;
            if (!RenderAssets.SupportsCamera(configured) || PlayerSettings.colorSpace!=ColorSpace.Linear ||
                !ReferenceEquals(GraphicsSettings.defaultRenderPipeline,asset) || !QualitySettings.reset)
                throw new InvalidOperationException("startup cannot support camera");
            Console.WriteLine($"assignment,{PlayerSettings.colorSpace},{QualitySettings.antiAliasing},{QualitySettings.shadows},{QualitySettings.shadowmaskMode},{QualitySettings.reset}");
            foreach(var field in typeof(RenderPipelineSettings).GetFields(BindingFlags.Instance|BindingFlags.Public)
                    .Where(f=>f.FieldType == typeof(bool) || f.Name=="supportedLitShaderMode" || f.Name=="msaaSampleCount"))
                Console.WriteLine($"{field.Name},{field.GetValue(stock)},{field.GetValue(configured)}");
        }
    }
}
