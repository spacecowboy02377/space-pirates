// Only device, rendering, persistence and transport edges are stand-ins. No Unity or OS audio API.
using System.Reflection;
using UnityEngine;

namespace UnityEngine {
    public class DisallowMultipleComponent : Attribute {}
    public class UnityException : Exception {}
    public class Object {
        public static T FindObjectOfType<T>() where T:new() => new();
        public static void Destroy(Object value) {
            if (value is MonoBehaviour behaviour) behaviour.enabled=false;
        }
    }
    public class Transform {}
    public class GameObject : Object {
        readonly List<object> components = new();
        public GameObject(string name="") {}
        public T AddComponent<T>() where T:new() {
            var part=new T(); components.Add(part);
            if(part is MonoBehaviour behaviour) behaviour.gameObject=this;
            return part;
        }
        public T GetComponent<T>() => components.OfType<T>().LastOrDefault();
        public IEnumerable<AudioSource> Sources => components.OfType<AudioSource>();
    }
    public class MonoBehaviour : Object {
        public GameObject gameObject=new();
        public Transform transform=new();
        public bool isActiveAndEnabled {get;private set;}=true;
        public bool enabled {
            get=>isActiveAndEnabled;
            set {if(value==isActiveAndEnabled)return;isActiveAndEnabled=value;if(!value && this is Solar.ProximityVoice)InvokeEvent("OnDisable");}
        }
        public T GetComponent<T>()=>gameObject.GetComponent<T>();
        public void InvokeEvent(string name,params object[] args) => GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(this,args);
    }
    public static class Application {
        public static bool isFocused=true,runInBackground;
        public static int targetFrameRate;
        public static string persistentDataPath=>throw new InvalidOperationException("RadioWatch must not open saves");
    }
    public static class Time {
        public static double realtimeSinceStartupAsDouble;
        public static float unscaledTime=>(float)realtimeSinceStartupAsDouble;
        public static float unscaledDeltaTime;
    }
    public static class AudioSettings {public static double dspTime;}
    public class AudioListener {public static float volume=1; public static bool pause;}
    public class AudioClip : Object {
        public int frequency,channels,samples;
        public float First;
        public static AudioClip Create(string name,int frames,int channels,int hz,bool stream) => new(){frequency=hz,samples=frames,channels=channels};
        public bool GetData(float[] pcm,int offset){
            for(int i=0;i<pcm.Length;i++)pcm[i]=Microphone.Ring[(offset+i)%samples];
            return true;
        }
        public bool SetData(float[] pcm,int offset){First=pcm[0];return true;}
    }
    public class AudioSource : Object {
        public bool loop,playOnAwake;
        public float spatialBlend,panStereo,volume;
        public AudioClip clip;
        public double Start,End;
        public int Starts;
        public bool isPlaying=>AudioSettings.dspTime<End;
        public void PlayScheduled(double at){Starts++;Start=at;End=at+clip.samples/(double)clip.frequency;}
        public void Stop(){End=0;}
    }
    public static class Microphone {
        public static string[] devices => new[]{"synthetic"};
        public static int Position,Starts;
        public static bool Active,Frozen;
        public static float Sample=.25f;
        public static readonly float[] Ring=new float[16000];
        public static void Write(double seconds){
            if(Frozen)return;
            int frames=(int)Math.Round(Ring.Length*seconds);
            for(int i=0;i<frames;i++){
                Ring[Position]=Sample;Position=(Position+1)%Ring.Length;
            }
        }
        public static bool IsRecording(string name)=>Active;
        public static int GetPosition(string name)=>Position;
        public static AudioClip Start(string name,bool loop,int seconds,int rate){
            if(name!="synthetic"||Active)throw new InvalidOperationException("unexpected device");
            Active=true;Starts++;Position=0;return AudioClip.Create(name,seconds*rate,1,rate,false);
        }
        public static void End(string name){Active=false;}
    }
    public enum KeyCode {V,Escape,Alpha1,Alpha2,Alpha3,Alpha4,Alpha5,Alpha6,T,Z,X,C,F,Space,B,R,L,N,M,P,O,G,Return,Tab,I,K,H,J,U,F1,F2,Y,E,A,D,Q,S,W,LeftArrow,RightArrow,DownArrow,UpArrow,Backspace}
    public static class Input {
        public static bool Held,Pressed;
        public static bool GetKey(KeyCode key)=>key==KeyCode.V&&Held;
        public static bool GetKeyDown(KeyCode key)=>key==KeyCode.V&&Pressed;
    }
    public static class Mathf {
        public static float Clamp01(float x)=>Math.Clamp(x,0,1);
        public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
        public static int Clamp(int x,int a,int b)=>Math.Clamp(x,a,b);
        public static float Min(float a,float b)=>Math.Min(a,b);
    }
    public record struct Vector2(float x,float y) {
        public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.x+b.x,a.y+b.y);
        public static Vector2 operator *(Vector2 a,float b)=>new(a.x*b,a.y*b);
        public static Vector2 ClampMagnitude(Vector2 a,float b)=>a;
    }
    public class Camera : MonoBehaviour {
        public static Camera main=new(); public string tag; public float nearClipPlane,farClipPlane,fieldOfView; public bool allowHDR;
    }
    public static class Debug {public static void LogException(Exception e)=>throw new InvalidOperationException("Flight exception",e);}
    public static class PlayerPrefs {
        public static int GetInt(string key,int fallback)=>fallback;
        public static string GetString(string key,string fallback="")=>fallback;
        public static bool HasKey(string key)=>false;
        public static void SetInt(string key,int value){}
        public static void SetString(string key,string value){}
        public static void Save()=>throw new InvalidOperationException("Unexpected save");
    }
}
namespace Solar {
    public class LightRig {public static void Setup(Camera c){} public static void SetQuality(int q){}}
    public class CanvasHud {public CanvasHud(Flight f){} public void Paint(){} public void Dispose(){}}
    public class Soundings {public Soundings(Transform t){} public void Click(){} public void Start(){} public void Draw(World w,Hand h){} public void Stop(){} public void Dispose(){}}
    public class OrbitalStage {public OrbitalStage(Camera c){} public void Draw(World w,Hand h,Readout r,float dt,bool active,bool focus,int q){} public void Dispose(){}}

    // Direct still installs its real callbacks. Only Wire's byte delivery is replaced.
    public sealed class Wire : IDisposable {
        static Wire server;
        static readonly Dictionary<int,Wire> clients=new();
        static int next;
        internal static int LatestPeer=>next;
        internal static bool WaitForPoll;
        public int PeerId {get;private set;}
        public string Error=>"";
        public event Action<int> Joined,Left;
        public event Action<int,byte[]> Message;
        public void Listen(int port,string code,System.Net.IPAddress address=null){if(server!=null)throw new InvalidOperationException("two hosts");server=this;}
        public void Connect(string address,int port,string code){
            PeerId=++next;clients.Add(PeerId,this);server.Joined?.Invoke(PeerId);
            if(!WaitForPoll)Joined?.Invoke(0); // otherwise let Direct.Poll finish the join
        }
        internal static Action NextPoll;
        public void Poll(){
            if(this==server)return;
            var deliver=NextPoll;NextPoll=null;deliver?.Invoke();
        }
        public void Send(int peer,byte[] bytes){
            if(this==server)clients[peer].Message?.Invoke(0,bytes);
            else if(clients.ContainsKey(PeerId))server.Message?.Invoke(PeerId,bytes);
        }
        public void Dispose(){
            if(this==server){server=null;foreach(var client in clients.Values.ToArray())client.Left?.Invoke(0);clients.Clear();}
            else if(clients.Remove(PeerId))server?.Left?.Invoke(PeerId);
        }
    }
}
