// Read-only IL/attribute cross-check on the candidate assemblies, not editor callback execution.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Registration {
    const string HD="UnityEngine.Rendering.HighDefinition.";
    static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
    static MethodDefinition Method(TypeDefinition type,string name)=>type.Methods.Single(m=>m.Name==name);
    static TypeDefinition TypeIn(string assembly,string name)=>ModuleDefinition.ReadModule(assembly).GetType(name)??throw new TypeLoadException(name);
    static void Attribute(MethodDefinition method,string stem,string argument=null) {
        var attr=method.CustomAttributes.Single(a=>a.AttributeType.Name==stem || a.AttributeType.Name==stem+"Attribute");
        Check(method.IsStatic && method.Parameters.Count==0,method.Name+" callback");
        if(argument!=null) Check(method.IsPublic && attr.ConstructorArguments[0].Value.ToString()==argument,method.Name+" menu");
        Console.WriteLine($"attribute,{method.DeclaringType.Name}.{method.Name},{attr.AttributeType.FullName},{argument}");
    }
    static void Edges(MethodDefinition method,params string[] names) {
        var references=method.Body.Instructions.Select(i=>i.Operand).OfType<MemberReference>()
            .Where(r=>r.DeclaringType!=null).Select(r=>r.DeclaringType.Name+"."+r.Name).ToList();
        foreach(string name in names)Check(references.Contains(name),method.Name+" missing "+name+": "+string.Join(" ",references));
        Console.WriteLine($"IL,{method.DeclaringType.Name}.{method.Name},"+string.Join(";",names));
    }
    static IEnumerable<TypeDefinition> Types(TypeDefinition t) => new[]{t}.Concat(t.NestedTypes.SelectMany(Types));
    static void Clones(ModuleDefinition module) {
        var keys=File.ReadAllLines("consumer-keys");
        foreach(var m in module.Types.SelectMany(Types).SelectMany(t=>t.Methods).Where(m=>m.HasBody)) {
            var il=m.Body.Instructions;
            for(int i=0;i<il.Count-2;i++) {
                if(il[i].OpCode!=OpCodes.Ldstr || !keys.Contains((string)il[i].Operand))continue;
                if(!(il[i+1].Operand is GenericInstanceMethod load) || load.DeclaringType.FullName!="UnityEngine.Resources" || load.Name!="Load" || load.GenericArguments[0].FullName!="UnityEngine.Material")continue;
                Check(il[i+2].OpCode==OpCodes.Newobj && il[i+2].Operand is MethodReference ctor && ctor.DeclaringType.FullName=="UnityEngine.Material" && ctor.Parameters.Single().ParameterType.FullName=="UnityEngine.Material",m.Name+" not a direct clone");
                Console.WriteLine($"clone,{il[i].Operand},{m.DeclaringType.FullName}.{m.Name}");
            }
        }
    }
    static void Main(string[] args) {
        const string editor="editor/Solar.Editor.dll";
        const string hdrp="editor/Unity.RenderPipelines.HighDefinition.Runtime.dll";
        var build=TypeIn(editor,"Solar.BuildGame");
        Attribute(Method(build,"OnEditorOpen"),"InitializeOnLoadMethod");
        Attribute(Method(build,"Prepare"),"MenuItem","Solar/Prepare Orbit");
        Attribute(Method(build,"Validate"),"MenuItem","Solar/Validate Rendering");
        Attribute(Method(build,"Windows"),"MenuItem","Solar/Build Windows x64");
        Edges(Method(build,"OnEditorOpen"),"EditorApplication.delayCall","BuildGame.OpenFirstScene");
        Edges(Method(build,"OpenFirstScene"),"RenderAssets.get_Installed","BuildGame.Prepare","SurfaceImporter.Prepare");
        Edges(Method(build,"PrepareProject"),"RenderAssets.Prepare","SurfaceImporter.Prepare","BuildGame.CheckScene");
        Edges(Method(build,"Validate"),"BuildGame.PrepareProject","RenderChecks.Run");
        Edges(Method(build,"Windows"),"BuildGame.PrepareProject","RenderChecks.CheckMaterials","BuildPipeline.BuildPlayer");
        Edges(Method(TypeIn(editor,"Solar.SmokePlayer"),"Build"),"BuildGame.Validate","BuildPipeline.BuildPlayer");
        Edges(Method(TypeIn(editor,"Solar.RenderChecks"),"Run"),"RenderChecks.CheckRig","RenderChecks.CheckMaterials");
        var assets=TypeIn(editor,"Solar.RenderAssets");
        Edges(Method(assets,"Prepare"),"GraphicsSettings.set_defaultRenderPipeline","QualitySettings.ForEach","RenderAssets.CheckGlobalSettings","RenderAssets.CreateMaterials","AssetDatabase.SaveAssets");
        Edges(Method(assets,"CheckGlobalSettings"),"GraphicsSettings.GetSettingsForRenderPipeline");
        var importer=TypeIn(editor,"Solar.SurfaceImporter");
        Check(importer.BaseType.FullName=="UnityEditor.AssetPostprocessor" && !Method(importer,"OnPreprocessTexture").IsStatic,"import callback");
        Console.WriteLine("type,SurfaceImporter.OnPreprocessTexture,"+importer.BaseType.FullName);
        var global=TypeIn(hdrp,HD+"HDRenderPipelineGlobalSettings");
        foreach(string key in new[]{"m_RenderPipelineResources","m_DefaultVolumeProfile"}) {
            var field=global.Fields.Single(f=>f.Name==key);
            Check(field.CustomAttributes.Any(a=>a.AttributeType.Name=="SerializeField"),"unserialized "+key);
            Console.WriteLine($"serialized,{key},{field.FieldType.Name}");
        }
        Edges(Method(TypeIn(hdrp,HD+"HDRenderPipelineAsset"),"Reset"),"HDRenderPipelineGlobalSettings.Ensure");
        Edges(Method(global,"Ensure"),"HDRenderPipelineGlobalSettings.UpdateGraphicsSettings");
        Edges(Method(global,"UpdateGraphicsSettings"),"GraphicsSettings.RegisterRenderPipelineSettings");
        var register=Method(global,"UpdateGraphicsSettings").Body.Instructions.Select(i=>i.Operand).OfType<GenericInstanceMethod>().Single(m=>m.Name=="RegisterRenderPipelineSettings");
        Check(register.GenericArguments.Single().FullName==HD+"HDRenderPipeline","wrong registration type");
        Edges(Method(global,"GetOrCreateDefaultVolume"),"HDRenderPipelineGlobalSettings.GetOrCreateDefaultVolumeProfile");
        var core=ModuleDefinition.ReadModule(args[0]);
        var each=core.GetType("UnityEngine.QualitySettings").Methods.Single(m=>m.Name=="ForEach" && m.Parameters[0].ParameterType.FullName=="System.Action");
        Edges(each,"QualitySettings.GetQualityLevel","QualitySettings.SetQualityLevel","Action.Invoke");
        var ctor=core.GetType("UnityEngine.Material").Methods.Single(m=>m.IsConstructor && m.Parameters.Count==1 && m.Parameters[0].ParameterType.FullName=="UnityEngine.Material");
        Edges(ctor,"Material.CreateWithMaterial");
        var game=ModuleDefinition.ReadModule("player/Assembly-CSharp.dll");
        Attribute(Method(game.GetType("Solar.LightRig"),"Reset"),"RuntimeInitializeOnLoadMethod");
        Clones(game);
    }
}
