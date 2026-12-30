// Native math and out-of-scope boot / platform APIs only. No editor, sockets,
// file-backed slot, input, microphone, audio processing or real preferences.
using System;
using Solar;
using N=System.Numerics;
using UnityEngine;

namespace UnityEngine {
    // The JIT resolves the native PerlinNoise call even on Globe(rough:false).
    public static class Mathf {
        public const float PI=MathF.PI, Deg2Rad=PI/180, Rad2Deg=180/PI;
        public static float PerlinNoise(float x,float y)=>throw new NotSupportedException("rough globe");
        public static float Sin(float x)=>MathF.Sin(x);
        public static float Cos(float x)=>MathF.Cos(x);
        public static float Tan(float x)=>MathF.Tan(x);
        public static float Exp(float x)=>MathF.Exp(x);
        public static float Sqrt(float x)=>MathF.Sqrt(x);
        public static float Pow(float x,float y)=>MathF.Pow(x,y);
        public static float Atan2(float x,float y)=>MathF.Atan2(x,y);
        public static float Abs(float x)=>MathF.Abs(x);
        public static float Max(float x,float y)=>MathF.Max(x,y);
        public static float Min(float x,float y)=>MathF.Min(x,y);
        public static int Min(int x,int y)=>Math.Min(x,y);
        public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
        public static int Clamp(int x,int a,int b)=>Math.Clamp(x,a,b);
        public static float Clamp01(float x)=>Clamp(x,0,1);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
    }
    public readonly record struct Quaternion(N.Quaternion q) {
        public Quaternion(float x,float y,float z,float w):this(new N.Quaternion(x,y,z,w)){}
        public static Quaternion identity=>new(N.Quaternion.Identity);
        public static Quaternion Euler(float x,float y,float z)=>new(N.Quaternion.CreateFromYawPitchRoll(y*Mathf.Deg2Rad,x*Mathf.Deg2Rad,z*Mathf.Deg2Rad));
        public static Quaternion operator *(Quaternion a,Quaternion b)=>new(a.q*b.q);
        public static Vector3 operator *(Quaternion a,Vector3 b){var d=N.Vector3.Transform(new N.Vector3(b.x,b.y,b.z),a.q);return new(d.X,d.Y,d.Z);}
        public static Quaternion LookRotation(Vector3 z)=>LookRotation(z,Vector3.up);
        public static Quaternion LookRotation(Vector3 z,Vector3 y) {
            z.Normalize();var x=Vector3.Cross(y,z).normalized;y=Vector3.Cross(z,x);
            if(x.sqrMagnitude<.01f)return identity;
            return new(N.Quaternion.CreateFromRotationMatrix(new N.Matrix4x4(x.x,x.y,x.z,0,y.x,y.y,y.z,0,z.x,z.y,z.z,0,0,0,0,1)));
        }
        public static Quaternion FromToRotation(Vector3 a,Vector3 b)=>LookRotation(b)*LookRotation(a).Inverse();
        public static float Dot(Quaternion a,Quaternion b)=>N.Quaternion.Dot(a.q,b.q);
        public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>new(N.Quaternion.Slerp(a.q,b.q,t));
        public static Quaternion Inverse(Quaternion q)=>q.Inverse();
        public Quaternion Inverse()=>new(N.Quaternion.Inverse(q));
    }
    public readonly struct Matrix4x4 {public static Matrix4x4 identity=>default; public static Matrix4x4 TRS(Vector3 t,Quaternion q,Vector3 s)=>default;}
    public struct CombineInstance {public Mesh mesh;public Matrix4x4 transform;}
    public readonly record struct Color(float r,float g,float b,float a=1) {
        public static Color white=>new(1,1,1);
        public static Color black=>new(0,0,0);
        public static implicit operator Color(Color32 c)=>new(c.r/255f,c.g/255f,c.b/255f,c.a/255f);
        public static Color operator *(Color c,float k)=>new(c.r*k,c.g*k,c.b*k,c.a*k);
        public static Color operator +(Color c,Color d)=>new(c.r+d.r,c.g+d.g,c.b+d.b,c.a+d.a);
        static float G(float f)=>f<=.0031308f?12.92f*f:f<1?1.055f*MathF.Pow(f,1/2.4f)-.055f:MathF.Pow(f,1/2.2f);
        static float L(float f)=>f<=.04045f?f/12.92f:f<1?MathF.Pow((f+.055f)/1.055f,2.4f):MathF.Pow(f,2.2f);
        public Color gamma=>new(G(r),G(g),G(b),a);
        public Color linear=>new(L(r),L(g),L(b),a);
    }
    public static class ColorUtility {
        public static bool TryParseHtmlString(string s,out Color c){
            if(s.Length!=7||s[0]!='#')throw new FormatException(s);
            int i=Convert.ToInt32(s[1..],16);c=new Color32((byte)(i>>16),(byte)(i>>8),(byte)i,255);return true;
        }
    }
    public class MonoBehaviour:Component {public bool enabled=true;public bool isActiveAndEnabled=>enabled&&gameObject.activeInHierarchy;}
    public class Camera:MonoBehaviour {
        public static Camera main=>FindObjectOfType<Camera>();
        public float aspect=16f/9;
        public float nearClipPlane,farClipPlane,fieldOfView;
        public bool allowHDR;public string tag;
    }
    public class AudioListener:Component {public static float volume;}
    public static class Application {public static bool runInBackground,isFocused=true;public static int targetFrameRate;public static string persistentDataPath=>"in-memory-only";}
    public static class Time {public static double realtimeSinceStartupAsDouble=>unscaledTime;public static float unscaledTime,unscaledDeltaTime=World.Dt;}
    public static class PlayerPrefs {
        public static int GetInt(string key,int fallback)=>fallback;
        public static string GetString(string key,string fallback="")=>fallback;
        public static bool HasKey(string key)=>false;
        public static void SetInt(string key,int v){}
        public static void SetString(string key,string v){}
    }
    public static class Input {
        public static bool GetKeyDown(KeyCode k)=>false;
        public static bool GetKey(KeyCode k)=>false;
        public static bool GetMouseButton(int k)=>false;
        public static bool GetMouseButtonDown(int k)=>false;
        public static Vector3 mousePosition=>default;
        public static Vector2 mouseScrollDelta=>default;
    }
    public static class Debug {
        public static Exception failure;
        public static void LogException(Exception e)=>failure=e;
        public static void LogWarning(string s)=>throw new Exception(s);
    }
}
namespace Solar {
    sealed class SoloSlot:IDisposable {
        public SoloSlot(string path,int design){}
        public Ledger Load(bool mode,out bool recovered,Func<string> legacy){recovered=false;return null;}
        public bool SaveAtPort(Hand h,Ship s)=>throw new InvalidOperationException("Attempted save");
        public void Dispose(){}
    }
    sealed class Direct:IDisposable {
        public Direct(GameSession g,Passage p,string a,int port,string code)=>throw new InvalidOperationException("Online forbidden");
        public string Error=>"";public void Poll()=>throw new NotSupportedException();public void Dispose(){}
    }
    sealed class ProximityVoice:MonoBehaviour {
        public ProximityVoice()=>throw new InvalidOperationException("Voice forbidden");
        public Action<byte[]> Transmit;public string Status=>"";
        public void Receive(int who,byte[] data,float gain,float pan)=>throw new NotSupportedException();
    }
    sealed class CanvasHud {public CanvasHud(Flight f){}public void Paint(){}public void Dispose(){}}
    sealed class Soundings {public Soundings(Transform t){}public void Start(){}public void Stop(){}public void Click(){}public void Draw(World w,Hand h){}public void Dispose(){}}
    static class LightRig {public static Quaternion SunRotation=>Quaternion.identity;public static void Setup(Camera lens)=>Finish.Preload();public static void SetQuality(int tier){}}
}
