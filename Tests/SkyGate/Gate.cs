// Native boundaries for the linked LightRig and RenderChecks methods. Cubes have identity, not just a path.
using System;
using System.Collections.Generic;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Solar
{
    static partial class Gate
    {
        sealed class Cubemap
        {
            public string path;
            public static implicit operator bool(Cubemap cube) => cube != null;
        }
        static class Resources
        {
            public static Cubemap original, flight;
            public static Cubemap Load<T>(string key) where T : class => key switch
            {
                "Surface/Sky" => original,
                "Surface/SkyFlight" => flight,
                _ => throw new ArgumentException(key)
            };
        }
        static class AssetDatabase { public static string GetAssetPath(Cubemap cube) => cube.path; }
        static class Debug { public static void LogWarning(string message) {} }
        sealed class Slot<T>
        {
            public T value;
            public void Override(T input) => value = input;
        }
        class VolumeProfile
        {
            readonly Dictionary<Type, object> entries = new();
            public T Add<T>() where T : new() { var value = new T(); entries.Add(typeof(T), value); return value; }
            public T GetComponent<T>() where T : new() => entries.TryGetValue(typeof(T), out var v) ? (T)v : Add<T>();
        }
        sealed class VolumeStack : VolumeProfile {}
        sealed class VisualEnvironment { public Slot<int> skyType = new(); public Slot<SkyAmbientMode> skyAmbientMode = new(); }
        sealed class HDRISky
        {
            public Slot<Cubemap> hdriSky = new();
            public Slot<float> rotation = new(), multiplier = new();
            public Slot<EnvironmentUpdateMode> updateMode = new();
            public Slot<SkyIntensityMode> skyIntensityMode = new();
        }
        sealed class Exposure { public Slot<ExposureMode> mode = new(); public Slot<float> fixedExposure = new(), compensation = new(); }
        sealed class Tonemapping { public Slot<TonemappingMode> mode = new(); }
        sealed class Bloom { public Slot<float> threshold = new(), intensity = new(), scatter = new(); }
        sealed class MotionBlur { public Slot<object> cameraMotionBlur = new(), intensity = new(), minimumVelocity = new(), maximumVelocity = new(); }
        sealed class Fog
        {
            public Slot<object> enabled = new(), enableVolumetricFog = new(), baseHeight = new(), maximumHeight = new(),
                meanFreePath = new(), maxFogDistance = new(), colorMode = new();
        }
        sealed class Transform { public Vector3 forward; }
        sealed class HDAdditionalLightData { public Transform transform = new(); public HDLightType type = HDLightType.Directional; }
        static HDAdditionalLightData sun;
        static HDAdditionalLightData Directional(Transform root, string name, Vector3 direction, float lux, Color color) =>
            new HDAdditionalLightData { transform = new Transform { forward = direction.normalized } };
        static class Shader
        {
            static readonly Dictionary<string, Vector4> globals = new();
            public static void Clear() => globals.Clear();
            public static void SetGlobalVector(string key, Vector4 value) => globals[key] = value;
            public static Vector4 GetGlobalVector(string key) => globals[key];
        }

        static VolumeStack Setup(bool matched, bool original = true)
        {
            Shader.Clear();
            Resources.original = original ? new Cubemap { path = SurfaceImporter.Folder + "Sky.hdr" } : null;
            Resources.flight = matched ? new Cubemap { path = SurfaceImporter.Folder + "SkyFlight.hdr" } : null;
            var stack = new VolumeStack();
            ConfigureLighting(new Transform(), stack, ConfigureSky(stack));
            ConfigurePost(stack);
            return stack;
        }

        static void Reject(bool matched, string name, string reason, Action<VolumeProfile> corrupt, bool original = true)
        {
            var stack = Setup(matched, original);
            corrupt(stack);
            try { Validate(stack); }
            catch (BuildFailedException e) when (e.Message.Contains(reason))
            {
                Console.WriteLine($"REJECT {(matched ? "SkyFlight" : "Sky")} {name}: {e.Message}");
                return;
            }
            throw new InvalidOperationException("accepted " + name);
        }

        static void Main()
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            const string original = SurfaceImporter.Folder + "Sky.hdr", matchedPath = SurfaceImporter.Folder + "SkyFlight.hdr";
            var paths = SurfaceImporter.Paths;
            if (paths.Count != 23 || paths[original] != SurfaceImporter.Kind.Sky || paths.ContainsKey(matchedPath) ||
                !SurfaceImporter.TryGetKind(matchedPath, out var kind) || kind != SurfaceImporter.Kind.Sky)
                throw new InvalidOperationException("expected 23 required inputs and an optional SkyFlight");
            foreach (bool matched in new[] { true, false })
            {
                var stack = Setup(matched);
                Validate(stack);
                var sky = stack.GetComponent<HDRISky>();
                if (sky.hdriSky.value.path != (matched ? matchedPath : original)) throw new InvalidOperationException("unexpected selection");
                Console.WriteLine($"PASS {sky.hdriSky.value.path} yaw={sky.rotation.value:R} sunward={-sun.transform.forward:F7}");
                Reject(matched, "missing-original", "missing HDRI", _ => {}, false);
                Reject(matched, "missing-active", "expected active", s => s.GetComponent<HDRISky>().hdriSky.value = null);
                Reject(matched, "other-cube", "expected active", s => s.GetComponent<HDRISky>().hdriSky.value =
                    matched ? Resources.original : new Cubemap { path = matchedPath });
                Reject(matched, "same-path-different-object", "expected active", s => s.GetComponent<HDRISky>().hdriSky.value =
                    new Cubemap { path = sky.hdriSky.value.path });
                Reject(matched, "misrouted-original", "missing HDRI", _ => Resources.original.path = "Assets/Other.hdr");
                if (matched)
                    Reject(true, "misrouted-optional", "expected active", _ => Resources.flight.path = "Assets/Other.hdr");
                Reject(matched, "not-HDRI", "dynamic HDRI", s => s.GetComponent<VisualEnvironment>().skyType.value = 0);
                Reject(matched, "static-ambient", "dynamic HDRI", s => s.GetComponent<VisualEnvironment>().skyAmbientMode.value = SkyAmbientMode.Static);
                Reject(matched, "exposure-mode", "sky exposure", s => s.GetComponent<Exposure>().mode.value = ExposureMode.Automatic);
                Reject(matched, "intensity-mode", "sky exposure", s => s.GetComponent<HDRISky>().skyIntensityMode.value = SkyIntensityMode.Exposure);
                Reject(matched, "gain", "sky exposure", s => s.GetComponent<HDRISky>().multiplier.value *= .5f);
                Reject(matched, "no-ACES", "ACES and bloom", s => s.GetComponent<Tonemapping>().mode.value = TonemappingMode.None);
                Reject(matched, "no-bloom", "ACES and bloom", s => s.GetComponent<Bloom>().intensity.value = 0f);
                Reject(matched, "other-yaw", "yaw", s => s.GetComponent<HDRISky>().rotation.value = matched ? 187.16f : 0f);
                Reject(matched, "yaw-shift", "yaw", s => s.GetComponent<HDRISky>().rotation.value += .1f);
                Reject(matched, "NaN-yaw", "yaw", s => s.GetComponent<HDRISky>().rotation.value = float.NaN);
                Reject(matched, "other-key", "key", _ => sun.transform.forward = -LightAxes(!matched).sunward);
                Reject(matched, "other-key-and-haze", "key", _ => {
                    sun.transform.forward = -LightAxes(!matched).sunward;
                    Shader.SetGlobalVector("_SolarSunward", -sun.transform.forward);
                });
                Reject(matched, "reversed-key", "key", _ => sun.transform.forward *= -1f);
                Reject(matched, "zero-key", "key", _ => sun.transform.forward = Vector3.zero);
                Reject(matched, "point-key", "key", _ => sun.type = HDLightType.Point);
                Reject(matched, "wrong-haze", "_SolarSunward", _ => Shader.SetGlobalVector("_SolarSunward", LightAxes(!matched).sunward));
                Reject(matched, "absent-haze", "_SolarSunward", _ => Shader.SetGlobalVector("_SolarSunward", Vector4.zero));
            }
        }
    }
}
