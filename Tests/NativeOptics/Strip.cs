// The installed Core/HDRP processors are compiled beside this file. These stand-ins supply
// the platform, asset handles and keyword queries normally supplied by the native editor.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace UnityEditor.ShaderGraph {}
namespace UnityEditor.Rendering.HighDefinition.ShaderGraph {}
namespace UnityEditor.Rendering.Utilities {}
namespace UnityEditor.Rendering {
    interface IShaderVariantStripper {}
    interface IComputeShaderVariantStripper {}
    interface IComputeShaderVariantStripperSkipper {}
    public class RenderPipelineAsset {}
    static class BuildPipeline {
        public static BuildTargetGroup GetBuildTargetGroup(BuildTarget b) => b==BuildTarget.StandaloneWindows64 ? BuildTargetGroup.Standalone : throw new NotSupportedException();
    }
    class NamedBuildTarget {
        public string TargetName=>"Standalone";
        public static NamedBuildTarget FromBuildTargetGroup(BuildTargetGroup g) => g==BuildTargetGroup.Standalone ? new() : throw new NotSupportedException();
    }
    static class QualitySettings {
        public static int levels;
        public static List<RenderPipelineAsset> overrides=new();
        public static void GetRenderPipelineAssetsForPlatform<T>(string platform,out List<T> assets) {
            if(platform!="Standalone") throw new NotSupportedException();
            assets=overrides.Cast<T>().ToList();
        }
        public static int GetActiveQualityLevelsForPlatformCount(string name)=>name=="Standalone" ? levels : throw new NotSupportedException();
    }
    static class GraphicsSettings { public static RenderPipelineAsset defaultRenderPipeline; }
}
namespace UnityEditor.Rendering.HighDefinition {
    static class EditorUserBuildSettings { public static BuildTarget activeBuildTarget=>BuildTarget.StandaloneWindows64; }
    static class EditorBuildSettings { public static (bool enabled,string path)[] scenes=>new[]{(true,"Assets/Scenes/Orbit.unity")}; }
    static class AssetDatabase {
        public static string[] GetDependencies(string[] paths)=>Array.Empty<string>();
        public static string[] FindAssets(string filter)=>Array.Empty<string>();
        public static string GUIDToAssetPath(string guid)=>throw new NotSupportedException();
        public static T LoadAssetAtPath<T>(string path)=>throw new NotSupportedException();
    }
    static class HDEditorUtils { public static string HDRPAssetBuildLabel=>"include"; }
    static class Application { public static bool isBatchMode=>true; }
    static class EditorUtility { public static bool DisplayDialog(string title,string body,string ok,string cancel)=>throw new NotSupportedException(); }
    static class Debug {
        public static bool isDebugBuild=>false;
        public static void Log(string value) {}
        public static void LogWarning(string value)=>throw new InvalidOperationException(value);
    }
    static class PlayerSettings { public static bool allowHDRDisplaySupport=>false; }
    class ShaderKeyword { public readonly string name; public ShaderKeyword(string s){name=s;} }
    class ShaderKeywordSet {
        readonly HashSet<string> keywords;
        public ShaderKeywordSet(string words) {keywords=new HashSet<string>(words.Split(' '));}
        public bool IsEnabled(ShaderKeyword word)=>keywords.Contains(word.name);
        public MaterialQuality GetMaterialQuality()=>0; // cases carry no MATERIAL_QUALITY_* keyword
    }
    class ShaderCompilerData {
        public ShaderKeywordSet shaderKeywordSet;
        public ShaderCompilerData(string keywords){shaderKeywordSet=new ShaderKeywordSet(keywords);}
    }
    class ShaderSnippetData {public string passName;}
    class Shader {
        public string name;
        public bool IsShaderGraphAsset()=>false;
        public bool TryGetMetadataOfType<T>(out T value)=>throw new NotSupportedException();
    }
    class HDMetadata {public HDMaterial.ShaderID shaderID=>throw new NotSupportedException();}
    class ComputeShader {public int GetInstanceID()=>GetHashCode();}
    class Resources {public Catalog shaders=new();}
    class HDRenderPipelineAsset : RenderPipelineAsset {
        public string name=>"SolarHDRP";
        public RenderPipelineSettings currentPlatformRenderPipelineSettings;
        public MaterialQuality availableMaterialQualityLevels=(MaterialQuality)(-1);
        public bool allowShaderVariantStripping=>true;
        public Resources renderPipelineResources=new();
    }
    static class HDRenderPipeline {public static HDRenderPipelineAsset currentAsset;}
    class HDRenderPipelineGlobalSettings {
        public static HDRenderPipelineGlobalSettings instance=new();
        public static int calls;
        public static HDRenderPipelineGlobalSettings Ensure(bool canCreateNewAsset=true){calls++;return instance;}
        public bool supportRuntimeDebugDisplay=>false;
        public object renderPipelineRayTracingResources=>null;
        public Resources renderPipelineResources=>HDRenderPipeline.currentAsset.renderPipelineResources;
    }
    static class HDShaderUtils {
        public static List<BaseShaderPreprocessor> GetBaseShaderPreprocessorList()=>typeof(BaseShaderPreprocessor).Assembly.GetTypes()
            .Where(t=>!t.IsAbstract && t.IsSubclassOf(typeof(BaseShaderPreprocessor)))
            .Select(t=>(BaseShaderPreprocessor)Activator.CreateInstance(t)).OrderByDescending(t=>t.Priority).ToList();
    }
    static class Strip {
        static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        static void Registration() {
            var callback=typeof(HDRenderPipelineGlobalSettingsPostprocessor).GetMethod("OnPostprocessAllAssets",Managed.Static);
            void Test(string path,bool reload,int expected) {
                var before=HDRenderPipelineGlobalSettings.calls;
                callback.Invoke(null,new object[]{new[]{path},null,null,null,reload});
                Require(HDRenderPipelineGlobalSettings.calls-before==expected,"Ensure trigger");
                Console.WriteLine($"ensure,{path},domainReload={reload},calls={expected}");
            }
            Test("Assets/a.cs",false,0);
            Test("Assets/a.cs",true,1);
            Test("ProjectSettings/GraphicsSettings.asset",false,1);
        }
        static void Assets(HDRenderPipelineAsset asset) {
            var scan=new ShaderBuildPreprocessor();
            GraphicsSettings.defaultRenderPipeline=asset;
            HDRenderPipeline.currentAsset=asset;
            void Expect(string label,params HDRenderPipelineAsset[] expected) {
                scan.OnPreprocessBuild(null);
                var actual=ShaderBuildPreprocessor.hdrpAssets;
                Require(actual.Count==expected.Length && expected.All(actual.Contains),label);
                Console.WriteLine($"assets,{label},{actual.Count}");
            }
            Expect("all-inherit",asset);
            var other=new HDRenderPipelineAsset{currentPlatformRenderPipelineSettings=Managed.Defaults()};
            QualitySettings.overrides.Add(other);
            Expect("partial-override",asset,other);
            while(QualitySettings.overrides.Count<QualitySettings.levels)QualitySettings.overrides.Add(other);
            Expect("all-overridden",other);
            QualitySettings.overrides.Clear();
            Expect("restored",asset);
        }
        public static void Main() {
            Managed.Install();
            Registration();
            object start=Managed.Defaults();
            foreach(string line in File.ReadLines("prepared.csv")) {
                var a=line.Split(',');var f=typeof(RenderPipelineSettings).GetField(a[0]);
                f.SetValue(start,f.FieldType==typeof(bool)?(object)bool.Parse(a[2]):Enum.Parse(f.FieldType,a[2]));
            }
            QualitySettings.levels=File.ReadLines("levels.csv").Count();
            var asset=new HDRenderPipelineAsset{currentPlatformRenderPipelineSettings=(RenderPipelineSettings)start};
            Assets(asset);
            var stock=asset.currentPlatformRenderPipelineSettings;
            var strip=new HDRPShaderVariantStripper();
            var compute=new HDRPComputeShaderVariantStripper();
            var disabled=new HDRPDisabledComputeShaderVariantStripper();
            Require(strip.active && compute.active && !disabled.active && !ShaderBuildPreprocessor.playerNeedRaytracing,"stripper activation");
            var catalog=asset.renderPipelineResources.shaders;
            foreach(string row in File.ReadLines("cases.csv")) {
                var v=row.Split(',');
                var data=new ShaderCompilerData(v[3]);
                var settings=stock;
                if(v[4]=="disable-ssr")settings.supportSSR=false;
                if(v[4]=="disable-motion")settings.supportMotionVectors=false;
                asset.currentPlatformRenderPipelineSettings=settings;
                bool remove;
                if(v[0]=="compute") {
                    var handle=(ComputeShader)catalog.GetType().GetField(v[1]).GetValue(catalog);
                    Require(!compute.SkipShader(handle,v[2]),v[1]+": unexpected raytracing classification");
                    remove=compute.CanRemoveVariant(handle,v[2],data);
                } else {
                    var handle=v[0]=="resource" ? (Shader)catalog.GetType().GetField(v[1]).GetValue(catalog) : new Shader{name=v[1]};
                    remove=strip.CanRemoveVariant(handle,new ShaderSnippetData{passName=v[2]},data);
                }
                Require(remove==(v[5]=="strip"),row+" remove="+remove);
                Console.WriteLine("case,"+row);
            }
            asset.currentPlatformRenderPipelineSettings=stock;
            HDRenderPipeline.currentAsset=null;
            Require(!strip.active && !compute.active && disabled.active && disabled.CanRemoveVariant(catalog.screenSpaceReflectionsCS,"",new ShaderCompilerData("")),"absent HDRP");
            Console.WriteLine("disabled,current=null,strip-screenSpaceReflectionsCS");
        }
    }
}
