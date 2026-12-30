// CPU sink for the actual Soundings.Draw. No Unity runtime or device.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;

namespace UnityEngine {
    public class Object { public static void Destroy(Object o) {} }
    public class Transform { public void SetParent(Transform parent, bool preserve) {} }
    public class GameObject : Object {
        public readonly Transform transform = new Transform();
        public GameObject(string name) {}
        public T AddComponent<T>() where T : new() {
            var t = new T();
            if(t is AudioSource source) { source.owner = this; AudioSource.All.Add(source); }
            if(t is AudioLowPassFilter filter) low = filter;
            return t;
        }
        public AudioLowPassFilter low;
    }
    public static class AudioSettings { public static double dspTime; }
    public static class Time { public static float unscaledDeltaTime; }
    public static class Mathf {
        public static float Clamp01(float x) => Math.Clamp(x, 0, 1);
        public static float Lerp(float x, float y, float t) => x + (y-x)*Clamp01(t);
        public static float Exp(float x) => MathF.Exp(x);
    }
    public class AudioClip { public string name; public float length; }
    public static class Resources {
        public static T Load<T>(string path) where T : class {
            var file = "Unity/Assets/Resources/" + path + ".wav";
            if (!File.Exists(file)) return null;
            return new AudioClip { name = Path.GetFileNameWithoutExtension(path),
                length = (new FileInfo(file).Length-44)/96000f } as T;
        }
    }
    public class AudioLowPassFilter { public float cutoffFrequency = 22000, lowpassResonanceQ; }
    public class AudioSource {
        public static readonly List<AudioSource> All = new List<AudioSource>();
        public GameObject owner;
        public bool loop, playOnAwake;
        public float spatialBlend, dopplerLevel, panStereo, pitch = 1, volume = 1;
        public AudioClip clip;
        double start, end;
        float scale;
        public bool isPlaying => AudioSettings.dspTime < end;
        public void Play() => PlayOneShot(clip, 1);
        public void PlayOneShot(AudioClip c, float gain) {
            clip = c; scale = gain; start = AudioSettings.dspTime;
            end = loop ? double.PositiveInfinity : start+c.length/pitch;
        }
        public void Stop() { end = 0; }
        public object State() => new { name = clip.name, loop, gain = volume*scale,
            pitch, pan = panStereo, hz = owner.low?.cutoffFrequency ?? 22000,
            q = owner.low?.lowpassResonanceQ ?? 0, start };
    }
}

class Probe {
    static void Main() {
        var fields = new JsonSerializerOptions { IncludeFields = true };
        using var json = JsonDocument.Parse(Console.In.ReadToEnd());
        foreach(var test in json.RootElement.EnumerateArray()) {
            AudioSource.All.Clear();
            using var mix = new Soundings(new Transform());
            double previous = 0;
            foreach(var tick in test.EnumerateArray()) {
                double now = tick.GetProperty("time").GetDouble();
                Time.unscaledDeltaTime = (float)(now-previous); previous = now;
                AudioSettings.dspTime = now;
                if(tick.TryGetProperty("start", out _)) mix.Start();
                if(tick.TryGetProperty("world", out var data)) {
                    var world = data.Deserialize<World>(fields);
                    mix.Draw(world,world.people[0]);
                }
                if(tick.TryGetProperty("click",out _)) mix.Click();
                if(tick.TryGetProperty("stop", out _)) mix.Stop();
                Console.WriteLine(JsonSerializer.Serialize(AudioSource.All.Where(a => a.isPlaying).Select(a => a.State())));
            }
        }
    }
}
