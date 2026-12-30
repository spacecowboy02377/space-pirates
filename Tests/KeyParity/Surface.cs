using UnityEngine;

// The actual held/edge table is compiled from HelmPause. Pointer coordinates below are
// the Unity bottom-left equivalent of the DOM gesture in web.mjs.
namespace Solar {
    internal static partial class Input {
        static bool right,pressed;
        public static Vector2 mousePosition,mouseScrollDelta;
        public static bool GetMouseButtonDown(int n)=>n==1&&pressed;
        public static bool GetMouseButton(int n)=>n==1&&right;
        public static void Point(string action){
            pressed=action=="down";right=pressed||action=="drag";
            mousePosition=action=="drag"?new Vector2(160,80):new Vector2(100,100);
            mouseScrollDelta=action=="wheel"?new Vector2(0,1):default;
        }
    }
    public partial class OrbitalStage {
        // The real input section of FrameCamera is linked into Draw from OrbitalStage.cs.
        public OrbitalStage(Camera camera){}
        public bool Track;
        public object Pose()=>new {az=azimuth,el=elevation,zoom,freeOrbitZ=FreeOrbitZ()};
        static float Clamp(float x,float low,float high)=>Math.Clamp(x,low,high);
        public void Dispose(){}
    }
    public partial class CanvasHud {
        // Link the full native Sail method. Only the IMGUI surface is a recorder.
        readonly Flight f;
        Readout pressedView=>null;
        const float w=1600,h=900;
        const int ink=0,aqua=1,muted=2,white=3,danger=4,gold=5,shade=6,line=7;
        enum TextAnchor {MiddleCenter,MiddleRight}
        enum EventType {Repaint}
        static class Event {public static (EventType type,int unused) current=>(EventType.Repaint,0);}
        static int CeilToInt(float v)=>(int)MathF.Ceiling(v);
        static int RoundToInt(float v)=>(int)MathF.Round(v);
        static float Ceil(float v)=>MathF.Ceiling(v);
        static void Gauge(params object[] args){}
        static void Text(params object[] args){}
        static void Box(params object[] args){}
        static void DeckMarkers(params object[] args){}
        static void Radar(params object[] args){}
        static void Activity(params object[] args){}
        public static readonly List<string> Titles=new();
        public static string Click="";
        readonly Rows GUI;
        int tab;
        Vector2 scroll;
        readonly record struct Rect(float X,float Y,float W,float H);
        enum GUIContent {none}
        enum GUIStyle {none}
        // One synthetic IMGUI click by actionable row, not a coordinate or scroll test.
        sealed class Rows {
            readonly Flight flight;
            Queue<string> keys;
            public Rows(Flight f){flight=f;}
            public Vector2 BeginScrollView(Rect r,Vector2 current,Rect bounds){
                keys=new(flight.Info.items.Where(i=>i.key!="").Select(i=>i.key));return current;
            }
            public bool Button(Rect r,GUIContent c,GUIStyle s)=>keys.Dequeue()==Click;
            public void EndScrollView(){if(keys.Count>0)throw new Exception("Unpainted row");}
        }
        public CanvasHud(Flight flight){f=flight;GUI=new Rows(flight);}
        public static bool HoldLit;
        bool Button(string text,float x,float y,float width,float height,bool on=false,int? bright=null,int size=16){
            Titles.Add(text);
            if(text.StartsWith("F    ")){HoldLit=on;return Click=="secondary";}
            return Click=="relaunch"&&text=="Relaunch with crew";
        }
        public void Paint(){Titles.Clear();HoldLit=false;if(f.Playing&&!f.Hidden&&!f.PauseMenu)Sail();}
        public void Dispose(){}
    }
}
