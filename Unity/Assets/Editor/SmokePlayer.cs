using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Solar
{
    // No menu or initialization hook. Preparation is allowed only in the runner's disposable copy.
    public static class SmokePlayer
    {
        internal static string Workspace(string dataPath, string[] args, bool batch)
        {
            var project = new DirectoryInfo(dataPath).Parent;
            if (!batch || Array.FindAll(args, a => a == "--solar-player-smoke").Length != 1 ||
                project?.Name != "Project" || project.Parent == null ||
                !File.Exists(Path.Combine(project.Parent.FullName, ".solar-player-smoke")))
                throw new InvalidOperationException("Use Tools/PlayerSmoke/run.py on a disposable project copy.");
            return project.Parent.FullName;
        }

        public static void Build()
        {
            string work = Workspace(Application.dataPath, Environment.GetCommandLineArgs(), Application.isBatchMode);
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new BuildFailedException("Windows x64 player support is required.");
            string output = Path.Combine(work, "Player");
            if (Directory.Exists(output)) throw new BuildFailedException("Refusing to reuse a player directory.");

            // Use the same strict imports, HDRP asset, variants and rig checks as the game.
            BuildGame.Validate();
            const string script = "Assets/Scripts/Client/FrameProbe.cs";
            var probe = AssetDatabase.LoadAssetAtPath<MonoScript>(script)?.GetClass();
            if (probe?.FullName != "Solar.FrameProbe" || !typeof(MonoBehaviour).IsAssignableFrom(probe))
                throw new BuildFailedException("Could not resolve " + script);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Native frame probe").AddComponent(probe);
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/FrameProbe.unity");
            if (!EditorSceneManager.SaveScene(scene, path)) throw new BuildFailedException("Cannot save probe scene");

            // The QA executable must not share the game's Windows preferences namespace.
            PlayerSettings.companyName = "Solar QA";
            PlayerSettings.productName = "Solar Native Frame Probe";
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            Directory.CreateDirectory(output);
            string exe = Path.Combine(output, "SolarProbe.exe");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { path }, target = target, targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)StandaloneBuildSubtarget.Player, locationPathName = exe,
                options = BuildOptions.StrictMode, extraScriptingDefines = new[] { "SOLAR_PLAYER_SMOKE" }
            });
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0 ||
                !File.Exists(exe) || new FileInfo(exe).Length == 0)
                throw new BuildFailedException($"Frame probe build: {report.summary.result}, {report.summary.totalErrors} errors.");
        }
    }
}
