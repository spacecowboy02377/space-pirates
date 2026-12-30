#if UNITY_EDITOR || (UNITY_STANDALONE_WIN && SOLAR_PLAYER_SMOKE)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Solar
{
    // Only the dedicated scene contains this component. No runtime initialization hook.
    [AddComponentMenu("")]
    public sealed class FrameProbe : MonoBehaviour
    {
        [Serializable]
        sealed class Report
        {
            public string unity = Application.unityVersion, gpu = SystemInfo.graphicsDeviceName,
                api = SystemInfo.graphicsDeviceType.ToString(), driver = SystemInfo.graphicsDeviceVersion;
            public int width = Screen.width, height = Screen.height;
            public string pipeline;
            public List<ProbeSamples> hulls = new List<ProbeSamples>();
        }

        Camera lens;
        int rendered = -1;
        string failure;

        IEnumerator Start()
        {
            if (Application.isEditor) yield break;
            if (!ProbeSequence.Requested(Environment.GetCommandLineArgs()))
            {
                Application.Quit(2);
                yield break;
            }
            Application.logMessageReceivedThreaded += OnLog;
            RenderPipelineManager.endCameraRendering += EndCamera;
            using var frames = Render();
            while (true)
            {
                bool more;
                try
                {
                    CheckErrors();
                    more = frames.MoveNext();
                    CheckErrors();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    Application.Quit(1);
                    yield break;
                }
                if (!more) break;
                yield return frames.Current;
            }
            Application.Quit(0);
        }

        void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            RenderPipelineManager.endCameraRendering -= EndCamera;
        }

        void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                Interlocked.CompareExchange(ref failure, type + ": " + text, null);
        }

        void CheckErrors()
        {
            string error = Volatile.Read(ref failure);
            if (error != null) throw new InvalidOperationException(error);
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == lens && RenderPipelineManager.currentPipeline is HDRenderPipeline)
                rendered = Time.frameCount;
        }

        IEnumerator<object> Render()
        {
            var player = Directory.GetParent(Application.dataPath);
            if (player?.Name != "Player" || !File.Exists(Path.Combine(player.Parent.FullName, ".solar-player-smoke")))
                throw new InvalidOperationException("Not a disposable smoke player");
            string folder = Path.Combine(player.Parent.Parent.FullName, "frames");
            if (Directory.Exists(folder)) throw new IOException("Capture folder already exists");
            Directory.CreateDirectory(folder);
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 ||
                QualitySettings.activeColorSpace != ColorSpace.Linear ||
                !(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset asset) ||
                !asset.currentPlatformRenderPipelineSettings.supportMotionVectors)
                throw new InvalidOperationException("Expected a windowed D3D11 player with linear HDRP and motion vectors");
            if (!FrameTimingManager.IsFeatureEnabled()) throw new InvalidOperationException("Frame Timing Stats disabled");

            Application.runInBackground = true;
            while (!SplashScreen.isFinished) yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            lens = new GameObject("Navigator").AddComponent<Camera>();
            lens.tag = "MainCamera";
            lens.nearClipPlane = 0.1f;
            lens.farClipPlane = 12000;
            lens.fieldOfView = 51;
            LightRig.Setup(lens);
            LightRig.SetQuality(1);
            var report = new Report();
            var end = new WaitForEndOfFrame();
            var timing = new FrameTiming[1];
            const int baseline = ProbeSequence.Warmup + ProbeSequence.Settle;
            const int last = baseline + ProbeSequence.Samples;
            foreach (int design in new[] { 2, 5, 10, 24 })
            {
                var trip = new ProbeSequence(design);
                var game = trip.Session;
                var samples = new ProbeSamples { design = game.Vessel.design };
                using var stage = new OrbitalStage(lens);
                V origin = default;
                Vector3 eye = default;
                long previous = 0;
                for (int tick = 1; tick <= last; tick++)
                {
                    var info = trip.Advance();
                    stage.Draw(game.State, game.Self, info, World.Dt, false, false, 1);
                    FrameTimingManager.CaptureFrameTimings();
                    yield return end;
                    long now = Stopwatch.GetTimestamp();
                    if (rendered != Time.frameCount || Screen.width != report.width || Screen.height != report.height)
                        throw new InvalidOperationException($"{design:00}/{tick}: missing HDRP camera frame or resized window");
                    samples.hdrpFrames++;
                    if (tick > baseline)
                    {
                        samples.wallMs.Add((now - previous) * 1000d / Stopwatch.Frequency);
                        if (FrameTimingManager.GetLatestTimings(1, timing) == 1) samples.Add(timing[0]);
                    }
                    previous = now;
                    if (tick == ProbeSequence.Warmup)
                    {
                        origin = game.Vessel.p;
                        eye = lens.transform.position;
                        Capture(folder, $"{design:00}-start.png", stage, game.Vessel);
                    }
                    if (tick == last)
                    {
                        samples.metres = V.Distance(origin, game.Vessel.p);
                        samples.cameraMetres = Vector3.Distance(eye, lens.transform.position);
                        Capture(folder, $"{design:00}-end.png", stage, game.Vessel);
                        if (game.State.frame != last || game.Vessel.design != design ||
                            !(samples.metres > 30 && samples.cameraMetres > 5))
                            throw new InvalidOperationException($"{design:00}: hull or camera did not advance");
                        if (samples.gpuMs.Count < ProbeSequence.Samples / 2)
                            throw new InvalidOperationException($"{design:00}: only {samples.gpuMs.Count} valid GPU timings; check device support");
                        report.hulls.Add(samples);
                    }
                    yield return null;
                }
            }
            report.pipeline = RenderPipelineManager.currentPipeline.GetType().Name;
            WriteNew(Path.Combine(folder, "report.json"), Encoding.UTF8.GetBytes(JsonUtility.ToJson(report, true)));
        }

        static void Capture(string folder, string name, OrbitalStage stage, Ship ship)
        {
            if (!stage.ProbeVisibleHull(ship)) throw new InvalidOperationException("No visible HDRP hull: " + name);
            var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = null; // Read the presented backbuffer, not a manually rendered substitute.
                texture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
                texture.Apply(false, false);
                WriteNew(Path.Combine(folder, name), texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(texture);
            }
        }

        static void WriteNew(string path, byte[] data)
        {
            if (data == null || data.Length == 0) throw new IOException("Empty capture: " + path);
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            file.Write(data, 0, data.Length);
        }
    }

    public sealed partial class OrbitalStage
    {
        internal bool ProbeVisibleHull(Ship ship)
        {
            var root = fleet[ship.id].root;
            if (Vector3.Distance(root.position, StageKit.P(ship.p)) > 12) return false;
            foreach (var mesh in root.Find(nameof(Area.Hull)).GetComponentsInChildren<MeshRenderer>())
            {
                var shader = mesh.sharedMaterial.shader;
                if (mesh.isVisible && shader.isSupported && shader.name == "HDRP/Lit" &&
                    mesh.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0) return true;
            }
            return false;
        }
    }

    [Serializable]
    internal sealed class ProbeSamples
    {
        public int design, hdrpFrames;
        public float metres, cameraMetres;
        public List<double> wallMs = new List<double>(ProbeSequence.Samples);
        public List<double> cpuMs = new List<double>(ProbeSequence.Samples);
        public List<double> gpuMs = new List<double>(ProbeSequence.Samples);
        ulong lastStart;

        // The manager reports asynchronously and may return the same completed frame more than once.
        internal bool Add(FrameTiming sample)
        {
            if (sample.frameStartTimestamp <= lastStart || !(sample.cpuFrameTime > 0 && sample.gpuFrameTime > 0) ||
                double.IsInfinity(sample.cpuFrameTime) || double.IsInfinity(sample.gpuFrameTime)) return false;
            lastStart = sample.frameStartTimestamp;
            cpuMs.Add(sample.cpuFrameTime);
            gpuMs.Add(sample.gpuFrameTime);
            return true;
        }
    }

    // One real 30 Hz simulation step per render, independent of measured wall/GPU time.
    internal sealed class ProbeSequence
    {
        internal const int Warmup = 48, Settle = 16, Samples = 120;
        internal readonly GameSession Session = new GameSession();
        readonly Instruments panel;
        readonly Order helm = new Order { op = "move", z = 1, x = 0.33f, y = 0.12f };

        internal static bool Requested(string[] args) => Array.FindAll(args, a => a == "--solar-player-smoke").Length == 1;

        internal ProbeSequence(int design)
        {
            Session.Begin(new Passage { name = "Frame Probe", design = design, crew = 4, raid = false });
            panel = new Instruments(Session);
        }

        internal Readout Advance()
        {
            if (!Session.Input(helm)) throw new InvalidOperationException("Local helm order rejected");
            Session.Tick();
            return panel.View();
        }
    }
}
#endif
