// Only the Unity device boundary is inert. Flight.Update, working controls and both stages run unchanged.
using Solar;
using UnityEngine;
namespace UnityEngine {
    public class MonoBehaviour : Component {
        protected MonoBehaviour(){gameObject=new GameObject("recorder");}
        public bool isActiveAndEnabled=>true;
        protected static T FindObjectOfType<T>() where T:new()=>new T();
    }
    public static class Time {
        public static double realtimeSinceStartupAsDouble;
        public static float unscaledTime=>(float)realtimeSinceStartupAsDouble;
        public static float unscaledDeltaTime;
    }
    public static class Application {
        public static bool isFocused=true,runInBackground;
        public static int targetFrameRate;
        public static string persistentDataPath=>throw new NotSupportedException("No saves in this lab");
    }
    public class AudioListener : Component {public static float volume;}
    public static class PlayerPrefs {
        public static int GetInt(string k,int fallback)=>fallback;
        public static string GetString(string k,string fallback="")=>fallback;
        public static bool HasKey(string k)=>false;
        public static void SetString(string k,string s)=>throw new NotSupportedException();
        public static void SetInt(string k,int s)=>throw new NotSupportedException();
    }
}
namespace Solar {
    public sealed class ProximityVoice: Component {
        public string Status=>"Offline"; public bool enabled; public Action<byte[]> Transmit;
        public void Receive(int who,byte[] data,float gain,float pan)=>throw new NotSupportedException();
    }
    public sealed class Soundings {
        public Soundings(Transform t){} public void Click(){} public void Start(){} public void Stop(){}
        public void Draw(World w,Hand h){} public void Dispose(){}
    }
    public sealed class Direct {
        public Direct(GameSession game,Passage p,string addr,int port,string code)=>throw new NotSupportedException("No sockets");
        public string Error=>"";public void Poll()=>throw new NotSupportedException();public void Dispose(){}
    }
    public sealed partial class OrbitalStage {
        public void Dispose()=>kit.Dispose();
        public void Snap(World w,Hand hand,Readout view,bool focus){
            lastRoom=-1;Draw(w,hand,view,1,false,focus,1);
        }
        public static V Vector(Vector3 a)=>new V(a.x,a.y,a.z);
        public object Basis(){
            var t=camera.transform;
            return new {eye=Vector(t.position),up=Vector(t.up),right=Vector(t.right),axis=Vector(t.forward),fov=camera.fieldOfView};
        }
    }
    public sealed class CanvasHud {
        public CanvasHud(Flight f){} public void Paint(){} public void Dispose(){}
    }
}
