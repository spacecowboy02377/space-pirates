// Run the production readiness predicate and per-level callback. No AssetDatabase or native objects.
using System;
using System.Collections.Generic;
using System.IO;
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
        public static RenderPipelineAsset currentRenderPipeline => QualitySettings.renderPipeline ?? defaultRenderPipeline;
        public static Object GetSettingsForRenderPipeline<T>() => typeof(T)==typeof(HDRenderPipeline) ? AssetDatabase.global : null;
    }
    sealed class StopBeforeNativeResources : Exception {}
    static class QualitySettings {
        public static string[] levels;
        public static RenderPipelineAsset renderPipeline;
        public static int antiAliasing;
        public static ShadowQuality shadows;
        public static ShadowmaskMode shadowmaskMode;
        public static void ForEach(Action configure) {
            foreach (var row in levels) {
                var fields = row.Split(',');
                renderPipeline = Managed.Alive(Managed.Shell<HDRenderPipelineAsset>()); // conflicting override
                antiAliasing = int.Parse(fields[1]);
                shadows = (ShadowQuality)int.Parse(fields[2]);
                shadowmaskMode = (ShadowmaskMode)int.Parse(fields[3]);
                configure();
                if (!ReferenceEquals(null, renderPipeline) || antiAliasing != 0 || shadows != ShadowQuality.All ||
                    shadowmaskMode != ShadowmaskMode.DistanceShadowmask || !ReferenceEquals(GraphicsSettings.currentRenderPipeline, AssetDatabase.asset))
                    throw new InvalidOperationException("Per-level callback left a conflict on "+row);
                Console.WriteLine($"LEVEL,{row},{antiAliasing},{shadows},{shadowmaskMode},global");
            }
            throw new StopBeforeNativeResources();
        }
    }
    static class AssetDatabase {
        public static HDRenderPipelineAsset asset = Managed.Alive(Managed.Shell<HDRenderPipelineAsset>());
        public static Object global = Managed.Alive(Managed.Shell<VolumeProfile>());
        public static readonly Dictionary<string,Material> catalog = new();
        public static T LoadAssetAtPath<T>(string path) where T:Object {
            if (typeof(T)==typeof(HDRenderPipelineAsset) && path=="Assets/Scripts/Rendering/SolarHDRP.asset") return (T)(Object)asset;
            if (typeof(T)==typeof(Material)) return catalog.TryGetValue(path,out var m) ? (T)(Object)m : null;
            throw new InvalidOperationException("unexpected load: "+path);
        }
        public static bool IsValidFolder(string path)=>throw new NotSupportedException();
        public static string CreateFolder(string path,string child)=>throw new NotSupportedException();
        public static void CreateAsset(Object o,string path)=>throw new NotSupportedException();
        public static string GetAssetPath(Object o)=>throw new NotSupportedException();
        public static bool CopyAsset(string src,string dst)=>throw new NotSupportedException();
        public static void SaveAssets()=>throw new NotSupportedException();
        public static void ImportAsset(string path,UnityEditor.ImportAssetOptions options)=>throw new NotSupportedException();
        public static Object LoadMainAssetAtPath(string path)=>throw new NotSupportedException();
    }
    static class EditorUtility {
        public static bool IsPersistent(Object o)=>throw new NotSupportedException();
        public static void CopySerialized(Object a,Object b)=>throw new NotSupportedException();
        public static void SetDirty(Object o) {
            if (!ReferenceEquals(o, AssetDatabase.asset)) throw new InvalidOperationException("wrong asset");
        }
    }
    static class Installation {
        static int Main(string[] args) {
            Managed.Install();
            var stock = Managed.Defaults();
            typeof(HDRenderPipelineAsset).GetField("m_RenderPipelineSettings", Managed.Private).SetValue(AssetDatabase.asset, stock);
            QualitySettings.levels=File.ReadAllLines(args[0]);
            try { RenderAssets.Prepare(); throw new InvalidOperationException("missed callback"); }
            catch (StopBeforeNativeResources) {}
            var settings=AssetDatabase.asset.currentPlatformRenderPipelineSettings;
            if (PlayerSettings.colorSpace!=ColorSpace.Linear || !RenderAssets.SupportsCamera(settings)) throw new InvalidOperationException("unsupported camera");
            File.WriteAllLines("prepared.csv",typeof(RenderPipelineSettings).GetFields(BindingFlags.Instance|BindingFlags.Public)
                .Where(f=>f.FieldType==typeof(bool) || f.Name=="supportedLitShaderMode" || f.Name=="msaaSampleCount")
                .Select(f=>$"{f.Name},{f.GetValue(stock)},{f.GetValue(settings)}"));
            foreach (string name in File.ReadAllLines(args[1]))
                AssetDatabase.catalog.Add("Assets/Scripts/Rendering/Resources/SolarRendering/"+name+".mat",Managed.Alive(Managed.Shell<Material>()));
            if (!RenderAssets.Installed) throw new InvalidOperationException("complete catalog rejected");
            var global=AssetDatabase.global;
            AssetDatabase.global=null;
            if (RenderAssets.Installed) throw new InvalidOperationException("missing HDRP registration accepted");
            AssetDatabase.global=global;
            Console.WriteLine("PASS complete catalog accepted; missing registration rejected");
            int failed=0;
            foreach (string key in File.ReadAllLines(args[2])) {
                string path="Assets/Scripts/Rendering/Resources/"+key+".mat";
                var saved=AssetDatabase.catalog[path];
                AssetDatabase.catalog.Remove(path);
                bool accepted=RenderAssets.Installed;
                Console.WriteLine((accepted?"FAIL":"PASS")+" missing "+key+" -> Installed="+accepted);
                if (accepted) failed++;
                AssetDatabase.catalog.Add(path,saved);
                if (!RenderAssets.Installed) throw new InvalidOperationException("restoration failed");
            }
            return failed==0 ? 0 : 1;
        }
    }
}
