// Only the engine-facing endpoints. Link Flight, LightRig, both HUD partials, the session
// and the simulation unchanged. No persistence, sockets, audio, OS input or real scene.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using HD = UnityEngine.Rendering.HighDefinition;
using RP = UnityEngine.Rendering;

namespace Solar {
    static class PlayerPrefs {
        public static readonly Dictionary<string,int> numbers = new();
        public static int GetInt(string key,int fallback) => numbers.TryGetValue(key,out int n) ? n : fallback;
        public static void SetInt(string key,int value) => numbers[key]=value;
        public static string GetString(string key,string fallback="") => fallback;
        public static void SetString(string key,string value) {}
        public static bool HasKey(string key) => false;
    }
    sealed class SoloSlot : IDisposable {
        public SoloSlot(string path,int design) {}
        public Ledger Load(bool fresh,out bool recovered,Func<string> legacy) { recovered=false; return null; }
        public bool SaveAtPort(Hand hand,Ship ship) => true;
        public void Dispose() {}
    }
    sealed class Direct : IDisposable {
        public Direct(GameSession session,Passage passage,string address,int port,string code) {
            if(!session.Hosting) throw new NotSupportedException("no peers");
        }
        public void Dispose() {}
        public void Poll() {}
        public string Error => "";
    }
    sealed class ProximityVoice : MonoBehaviour {
        public string Status => "";
        public Action<byte[]> Transmit;
        public void Receive(int who,byte[] data,float gain,float pan) => throw new NotSupportedException();
    }
    sealed class Soundings {
        public Soundings(Transform t) {}
        public void Click() {} public void Start() {} public void Stop() {} public void Dispose() {}
        public void Draw(World w,Hand h) {}
    }
    static class Application {
        public static bool runInBackground, isFocused=true;
        public static int targetFrameRate;
        public static string persistentDataPath => "memory-only";
        public static void Quit() => throw new NotSupportedException();
    }
    static class Input {
        public static bool escape;
        public static bool GetKeyDown(KeyCode key) => escape && key==KeyCode.Escape;
        public static bool GetKey(KeyCode key) => GetKeyDown(key);
    }
    static class Time {
        public static float unscaledTime, unscaledDeltaTime=World.Dt;
        public static double realtimeSinceStartupAsDouble => unscaledTime;
    }
    static class Debug {
        public static void LogException(Exception e) => throw new InvalidOperationException("voyage",e);
        public static void LogWarning(string s) => throw new InvalidOperationException(s);
    }
    class AudioListener { public static float volume; }
    public class MonoBehaviour {
        public GameObject gameObject { get; internal set; } = new("component");
        public Transform transform => gameObject.transform;
        public bool enabled=true;
        public bool isActiveAndEnabled => enabled;
        public static void Destroy(MonoBehaviour component) {}
        public static T FindObjectOfType<T>() where T:class => null;
    }
    public class Transform {
        public Vector3 position;
        public UnityEngine.Quaternion rotation;
        public void SetParent(Transform parent,bool keepWorld) {}
        public Vector3 TransformPoint(Vector3 point) => throw new NotSupportedException();
    }
    static class Quaternion {
        public static UnityEngine.Quaternion LookRotation(Vector3 dir) => default;
        public static UnityEngine.Quaternion Euler(float x,float y,float z) => throw new NotSupportedException();
    }
    public class GameObject {
        readonly Dictionary<Type,object> parts=new();
        public GameObject(string name) {}
        public readonly Transform transform=new();
        public Transform root => transform;
        public bool activeInHierarchy => false;
        public T AddComponent<T>() where T:class,new() {
            var component=new T();
            if(component is MonoBehaviour behaviour) behaviour.gameObject=this;
            if(component is HDAdditionalCameraData data) Managed.Alive(data);
            parts.Add(typeof(T),component);
            return component;
        }
        public T GetComponent<T>() where T:class => parts.TryGetValue(typeof(T),out var component)?(T)component:null;
        internal HDAdditionalLightData AddHDLight(HDLightTypeAndShape shape) => Managed.Alive(new HDAdditionalLightData());
    }
    public class Camera : MonoBehaviour {
        public static Camera main => null;
        public float nearClipPlane,farClipPlane,fieldOfView;
        public bool allowHDR,allowMSAA=true;
        public string tag;
        public DepthTextureMode depthTextureMode;
        public static bool operator !(Camera value) => value is null;
        public bool TryGetComponent(out HDAdditionalCameraData data) {data=GetComponent<HDAdditionalCameraData>();return data;}
        public T GetComponent<T>() where T:class => gameObject.GetComponent<T>();
        public Vector3 WorldToViewportPoint(Vector3 p) => throw new NotSupportedException();
    }
    static class Finish { public static void Preload() {} }
    static class Shader { public static void SetGlobalVector(string key,Vector3 direction) {} }
    static class Resources {
        public static T Load<T>(string key) where T:class =>
            key=="Surface/SkyFlight" ? Managed.Alive(Managed.Shell<Cubemap>()) as T : null;
    }
    static class RenderSettings { public static Light sun; }
    // Native light color/pose are irrelevant; contact use and resolution are inherited real HDRP APIs.
    sealed class HDAdditionalLightData : HD.HDAdditionalLightData {
        public new void EnableShadows(bool enabled) {}
        public new void EnableColorTemperature(bool enabled) {}
        public new void SetColor(Color color,float temperature=-1) {}
        public new void SetIntensity(float lux,LightUnit unit) => intensity=lux;
        public new float intensity, angularDiameter;
        public new T GetComponent<T>() => default;
    }
    sealed class Volume {
        internal readonly RP.Volume data=new();
        public bool isGlobal {get=>data.isGlobal;set=>data.isGlobal=value;}
        public float priority {get=>data.priority;set=>data.priority=value;}
        public readonly VolumeProfile profile=new();
        public static bool operator !(Volume value) => value is null;
    }
    sealed class VolumeProfile {
        readonly RP.VolumeProfile profile=new();
        public string name;
        public List<VolumeComponent> components => profile.components;
        public T Add<T>(bool all=false) where T:VolumeComponent {
            if(profile.Has<T>()) throw new InvalidOperationException("duplicate "+typeof(T));
            var part=(T)Managed.Component(typeof(T));
            part.SetAllOverridesTo(all);
            components.Add(part);
            return part;
        }
        public bool TryGet<T>(out T value) where T:VolumeComponent => profile.TryGet(out value);
    }
    public sealed partial class OrbitalStage {
        readonly Dictionary<int,GameObject> wounds=new(), people=new(), fleet=new();
        readonly GameObject market=new("market");
        public int draws, lastTier=-1;
        public OrbitalStage(Camera camera) {}
        public void Draw(World w,Hand self,Readout ui,float dt,bool input,bool focus,int quality) { draws++; lastTier=quality; }
        public void Dispose() {}
    }
    static class StageKit { public static Vector3 P(V point) => throw new NotSupportedException(); }
}
