// Record calls from LightRig.ConfigureSky/ConfigurePost, without native Unity objects.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Q = UnityEngine.Quaternion;

namespace Solar
{
    static partial class Probe
    {
        sealed class Cube
        {
            public string path;
            public static implicit operator bool(Cube cube) => cube != null;
        }

        static class Resources
        {
            public static Cube Load<T>(string key)
            {
                string path = "Assets/Resources/" + key + ".hdr";
                Require(typeof(T) == typeof(Cubemap), "expected Load<Cubemap>");
                return RenderAssets.Exists(path) && AssetDatabase.LoadAssetAtPath<T>(path) ? new Cube { path = path } : null;
            }
        }

        sealed class Slot
        {
            public object value;
            public void Override(object input) => value = input;
        }

        sealed class VolumeProfile
        {
            readonly Dictionary<Type, Component> values = new();
            public Component Add<T>() => values[typeof(T)] = new();
            public Component Get<T>() => values[typeof(T)];
        }

        sealed class Component
        {
            public Slot skyType = new(), skyAmbientMode = new(), hdriSky = new(), rotation = new(), updateMode = new(),
                skyIntensityMode = new(), multiplier = new(), enabled = new(), enableVolumetricFog = new(),
                baseHeight = new(), maximumHeight = new(), meanFreePath = new(), maxFogDistance = new(), colorMode = new(),
                mode = new(), fixedExposure = new(), compensation = new(), threshold = new(), intensity = new(),
                scatter = new(), cameraMotionBlur = new(), minimumVelocity = new(), maximumVelocity = new();
        }

        // Native Euler uses Z, X, Y in that order. Keep Unity's managed product and vector operators.
        static class Quaternion
        {
            static Q Axis(Vector3 v, float d)
            {
                float half = d * Mathf.Deg2Rad / 2;
                v *= MathF.Sin(half);
                return new Q(v.x, v.y, v.z, MathF.Cos(half));
            }
            public static Q Euler(float x, float y, float z) => Axis(Vector3.up, y) * Axis(Vector3.right, x) * Axis(Vector3.forward, z);
        }

        static void Pick(string scenario, string expected, bool flight, float yaw = 0)
        {
            Debug.Warning = null;
            var p = new VolumeProfile();
            bool high = ConfigureSky(p);
            ConfigurePost(p);
            var sun = LightAxes(high).sunward;
            var env = p.Get<VisualEnvironment>();
            var sky = (int)env.skyType.value == (int)SkyType.HDRI ? p.Get<HDRISky>() : null;
            var cube = (Cube)sky?.hdriSky.value;
            Require(high == flight && cube?.path == expected, scenario + ": cube/key selection");
            if (cube)
            {
                Require(Debug.Warning == null && (SkyAmbientMode)env.skyAmbientMode.value == SkyAmbientMode.Dynamic &&
                    (SkyIntensityMode)sky.skyIntensityMode.value == SkyIntensityMode.Multiplier &&
                    Mathf.Approximately((float)sky.rotation.value, yaw), scenario + ": sky binding");
                var exposure = p.Get<Exposure>();
                float gain = (float)sky.multiplier.value * ColorUtils.ConvertEV100ToExposure((float)exposure.fixedExposure.value);
                Require((ExposureMode)exposure.mode.value == ExposureMode.Fixed && (float)exposure.compensation.value == 0 &&
                    Mathf.Approximately(gain, 1f), "changed visible radiance");
            }
            else Require((int)env.skyType.value == 0 && Debug.Warning?.Contains("direct light only") == true, "missing direct-only warning");
            Console.WriteLine($"PICK {scenario} {cube?.path ?? "-"} {sky?.rotation.value ?? 0} {sun.x:R} {sun.y:R} {sun.z:R}");
        }
    }
}
