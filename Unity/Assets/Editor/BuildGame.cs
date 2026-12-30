using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Solar
{
    public static class BuildGame
    {
        const string OrbitScene = "Assets/Scenes/Orbit.unity";
        const string FlightScript = "Assets/Scripts/Client/Flight.cs";
        const BuildTarget WindowsTarget = BuildTarget.StandaloneWindows64;

        [InitializeOnLoadMethod]
        static void OnEditorOpen()
        {
            if (!Application.isBatchMode && !AssetDatabase.IsAssetImportWorkerProcess())
                EditorApplication.delayCall += OpenFirstScene;
        }

        static void OpenFirstScene()
        {
            const string opened = "Solar.BuildGame.Opened";
            if (EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(opened, false)) return;
            var active = SceneManager.GetActiveScene();
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !active.IsValid() || !active.isLoaded)
            {
                EditorApplication.delayCall += OpenFirstScene;
                return;
            }
            if (SceneManager.sceneCount != 1 || active.isDirty) return;
            if (!string.IsNullOrEmpty(active.path) && active.path != OrbitScene) return;
            var orbit = AssetDatabase.LoadAssetAtPath<SceneAsset>(OrbitScene);
            if (!orbit || !RenderAssets.Installed) Prepare();
            else
            {
                // An existing pipeline does not imply that older texture imports match today's policy.
                SurfaceImporter.Prepare(false);
                if (string.IsNullOrEmpty(active.path)) EditorSceneManager.OpenScene(OrbitScene);
            }
            SessionState.SetBool(opened, true);
        }

        [MenuItem("Solar/Prepare Orbit")]
        public static void Prepare() => PrepareProject(false);

        static void PrepareProject(bool strict)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new BuildFailedException("Exit Play mode and finish compilation before preparing Orbit.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new BuildFailedException("Save or close dirty scenes before preparing Orbit. No edits were discarded.");
            var flight = AssetDatabase.LoadAssetAtPath<MonoScript>(FlightScript)?.GetClass();
            if (flight == null || flight.FullName != "Solar.Flight" || flight.IsAbstract || !typeof(MonoBehaviour).IsAssignableFrom(flight))
                throw new BuildFailedException($"Expected a compiled Solar.Flight MonoBehaviour at {FlightScript}.");

            SurfaceImporter.Prepare(strict);
            RenderAssets.Prepare();
            RenderAssets.Folder("Assets/Scenes");
            if (!RenderAssets.Exists(OrbitScene))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Solar Cutthroats").AddComponent(flight);
                CheckScene(scene, flight);
                if (!EditorSceneManager.SaveScene(scene, OrbitScene))
                    throw new BuildFailedException("Failed to save " + OrbitScene);
            }
            // Re-open from disk, including on the first build. Never overwrite an authored scene.
            CheckScene(EditorSceneManager.OpenScene(OrbitScene, OpenSceneMode.Single), flight);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(OrbitScene, true) };
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(OrbitScene);
            AssetDatabase.SaveAssets();
            Debug.Log("Solar: Orbit is ready (one Flight, no serialized camera or lights).");
        }

        // HDRP can create a hidden default volume while opening a scene; it is never serialized.
        internal static GameObject[] SceneRoots(Scene scene) => scene.GetRootGameObjects()
            .Where(root => (root.hideFlags & HideFlags.DontSaveInEditor) == 0).ToArray();

        static void CheckScene(Scene scene, Type flight)
        {
            var roots = SceneRoots(scene);
            if (roots.Length != 1 || roots[0].transform.childCount != 0 || roots[0].GetComponents<Component>().Length != 2 ||
                !(roots[0].GetComponent(flight) is MonoBehaviour controller) || !controller.enabled || !roots[0].activeInHierarchy)
                throw new BuildFailedException($"Expected one enabled Solar.Flight and no other objects in {OrbitScene}. " +
                                               "Move any custom scene aside before regenerating it.");
        }

        [MenuItem("Solar/Validate Rendering")]
        public static void Validate()
        {
            PrepareProject(true);
            RenderChecks.Run();
            Debug.Log("Solar: renderer and scene checks passed.");
        }

        [MenuItem("Solar/Build Windows x64")]
        public static void Windows()
        {
            PrepareProject(true);
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, WindowsTarget))
                throw new BuildFailedException("Windows x64 player support is not installed in this Unity editor.");
            RenderChecks.CheckMaterials();
            PlayerSettings.productName = "Solar Cutthroats";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            StandaloneIcon.Apply();
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "Windows", "SolarCutthroats.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { OrbitScene },
                target = WindowsTarget,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                locationPathName = output,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(output) || new FileInfo(output).Length == 0)
                throw new BuildFailedException($"Windows build: {report.summary.result}, {report.summary.totalErrors} errors. See Editor.log.");
            Debug.Log($"Solar: built {output} ({report.summary.totalSize:N0} bytes including data).");
        }
    }
}
