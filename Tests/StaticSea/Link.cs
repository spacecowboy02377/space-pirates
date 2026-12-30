// Select complete C# syntax nodes for a CPU run. No parsing of coefficients, expressions or comments.
// The native resource/transform/device boundaries are recorded by Boundary.cs, not called.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

sealed class Link : CSharpSyntaxRewriter {
    readonly string src;
    Link(string src) { this.src=src; }
    ClassDeclarationSyntax Type(string file,string type) {
        var tree=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(src,file+".cs")),
            new CSharpParseOptions(preprocessorSymbols:new[]{"UNITY_5_3_OR_NEWER","UNITY_STANDALONE_WIN"}));
        return tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single(t=>t.Identifier.ValueText==type);
    }
    // These Unity methods would otherwise enter native code even though the arithmetic around them is managed.
    public override SyntaxNode VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
        if (node.Expression is IdentifierNameSyntax owner &&
            ((owner.Identifier.ValueText=="Quaternion" && node.Name.Identifier.ValueText is "Euler" or "Slerp" or "LookRotation") ||
             (owner.Identifier.ValueText=="Mathf" && node.Name.Identifier.ValueText=="PerlinNoise")))
            return node.WithExpression(IdentifierName("EngineMath").WithTriviaFrom(owner));
        return base.VisitMemberAccessExpression(node);
    }
    static bool Uses(SyntaxNode s,params string[] names) => s.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
        .Any(id=>names.Contains(id.Identifier.ValueText));
    static BlockSyntax Only(BlockSyntax body,Func<StatementSyntax,bool> keep) =>
        body.WithStatements(List(body.Statements.Where(keep)));
    void Emit(string path,ClassDeclarationSyntax t) {
        File.WriteAllText(path+".cs", "using System; using System.Collections.Generic; using System.Linq; using UnityEngine; "+
            "using UnityEngine.Rendering; using UnityEngine.Rendering.HighDefinition; using static UnityEngine.Mathf; "+
            "using static Solar.StageKit; using Obj=UnityEngine.Object; namespace Solar {\n"+Visit(t).NormalizeWhitespace()+"\n}");
    }
    void Run() {
        Emit("Rig",Type("Rendering/LightRig","LightRig"));
        var kit=Type("Client/StageKit","StageKit");
        Emit("Kit",kit.WithBaseList(null).WithMembers(List(kit.Members.Where(m=>m switch {
            FieldDeclarationSyntax f=>f.Declaration.Variables.Any(v=>v.Identifier.ValueText is "root" or "owned"),
            MethodDeclarationSyntax d=>d.Identifier.ValueText is "P" or "Keep" or "Group" or "Part" or "Globe" or "SolarLimb" or "Dispose", _=>false
        }))));
        var stage=Type("Client/OrbitalStage","OrbitalStage");
        // Do not depend on which unrelated artwork/effect subsystems the current scene has.
        bool State(FieldDeclarationSyntax f)=>f.Declaration.Type is PredefinedTypeSyntax or GenericNameSyntax ||
            Uses(f.Declaration.Type,"StageKit","Camera","Transform","GameObject","Vector3","V");
        var art=stage.Members.OfType<FieldDeclarationSyntax>().Where(f=>!State(f))
            .SelectMany(f=>f.Declaration.Variables).Select(v=>v.Identifier.ValueText).ToArray();
        var members=new List<MemberDeclarationSyntax>();
        foreach(var m in stage.Members) {
            if (m is FieldDeclarationSyntax f && State(f)) members.Add(f);
            if (m is ConstructorDeclarationSyntax c) {
                // Strip only unrelated calls/assignments, not the enclosing try, catch or rethrow.
                var omitted=c.Body.DescendantNodes().OfType<ExpressionStatementSyntax>()
                    .Where(s=>Uses(s,art)||Uses(s,"cabin","weather","market","StallSigns"));
                var body=c.Body.RemoveNodes(omitted,SyntaxRemoveOptions.KeepNoTrivia);
                members.Add(c.WithBody(body.AddStatements(ParseStatement("cabin=market=weather=new GameObject(\"interior\");"))));
            }
            if (m is MethodDeclarationSyntax d) switch(d.Identifier.ValueText) {
                case "Draw":
                    // Preserve the actual stage clock, body writes, fleet poses and FrameCamera call.
                    // The render-only wreck witness is the fourth argument to Craft.
                    // Leaving it in the stub drops the entire fleet loop as unrelated art.
                    var traces=d.Body.DescendantNodes().OfType<ArgumentSyntax>()
                        .Where(x=>x.Parent?.Parent is ObjectCreationExpressionSyntax obj && Uses(obj.Type,"Craft")&&Uses(x,"wreckage","WitnessFor"));
                    var drawn=d.Body.RemoveNodes(traces,SyntaxRemoveOptions.KeepNoTrivia);
                    members.Add(d.WithBody(Only(drawn,s=>!Uses(s,art)&&!Uses(s,"Rocks","Characters","Impacts","Effects"))));
                    break;
                case "Body":case "FrameCamera":case "DuelFrame":case "Pose":members.Add(d);break;
            }
        }
        members.AddRange(Type("Client/TacticalDisplay","OrbitalStage").Members.OfType<MethodDeclarationSyntax>()
            .Where(m=>m.Identifier.ValueText=="Tracked"));
        Emit("Stage",stage.WithBaseList(null).WithMembers(List(members)));
        var awake=Type("Client/Flight","Flight").Members.OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.ValueText=="Awake");
        // No user settings, MonoBehaviour, listeners, input devices, slots or network.
        var boot=Only(awake.Body,s=>s is ExpressionStatementSyntax && Uses(s,"Lens") && !Uses(s,"enabled","main"));
        File.WriteAllText("Boot.cs","using UnityEngine; namespace Solar { static class Boot {public static void Apply(Camera Lens)"+boot.NormalizeWhitespace()+"}}");
    }
    public static void Main(string[] args)=>new Link(args[0]).Run();
}
