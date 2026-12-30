using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Solar;
using UnityEngine;

// CPU sinks only. The staged methods own event selection, flash fallback, UVs,
// spark counts, lifetimes, danger, bell suppression and HUD text.
namespace Solar {
    static class StageKit {
        internal static Vector3 P(V v)=>new(v.x,v.y,v.z);
        internal static string Surface(string key,string hex,float glow)=>hex;
        public sealed class Transform {
            public Transform transform=>this;
            public Transform gameObject=>this;
            public Vector3 position,localScale;
            public Vector3 right=>Vector3.right;
            public Vector3 up=>Vector3.up;
            public Vector3 forward=>Vector3.forward;
            public bool activeInHierarchy=true,activeSelf=true;
            public void SetActive(bool on)=>activeSelf=on;
            public T GetComponent<T>() where T:new()=>new T();
            public void SetPositionAndRotation(Vector3 at,Vector3 axis){position=at;Emissions.Add(new V(at.x,at.y,at.z));}
        }
        public sealed class Renderer {public string sharedMaterial {get; set;}}
        internal static class Quaternion {internal static Vector3 LookRotation(Vector3 axis)=>axis;}
        internal static readonly List<V> Emissions=new();
        public sealed class Kitchen {
            internal Transform Shape(string n,object parent,PrimitiveType t,string mat,Vector3 at,Vector3 scale)=>new();
        }
    }
    partial class Particles {
        readonly StageKit.Kitchen kit=new();
        internal V[] Play(World w,Ship s,float dt){
            StageKit.Emissions.Clear();Effects(w,s,dt);return StageKit.Emissions.ToArray();
        }
    }
    partial class Cues {
        readonly bool running=true;
        int frame=-1,last,lastBell,due,danger;
        sealed class Bed {public void Follow(float a,float b,float c,float d){}}
        readonly Bed wind=new(),drive=new();
        static class Time {public const float unscaledDeltaTime=World.Dt;}
        void StopEffects(){}
        Cues alert=>this;
        string Clip(string name)=>name;
        internal readonly List<string> calls=new();
        void Play(string name,float volume,float pan=0,float pitch=1,float cutoff=18000)=>calls.Add(name);
    }
    partial class Labels {
        Labels f=>this;
        public GameSession Session;
        public Readout Info;
        string Toast=>Session.Notice;
        bool Online=>true;
        string Radio=>"";
        float Fps=>0;
        const float w=1920,h=1080;
        static readonly Color ink=default,aqua=new(0,1,1),danger=new(1,0,0),white=new(1,1,1),gold=default,muted=default,shade=default;
        static readonly string[] postLabels=new string[6],postKeys=new string[6],tabKeys=new string[8];
        static readonly int[] postRooms=new int[6];
        enum TextAnchor { MiddleCenter }
        enum EventType { Layout, Repaint }
        static class Event {public static (EventType type,int n) current=>(EventType.Layout,0);}
        void Press(string key)=>throw new Exception("read-only HUD");
        void DeckMarkers(params object[] o){} void Radar(params object[] o){} void Activity(Readout u){} void Tray(Readout u){}
        void Gauge(params object[] o){} void Box(params object[] o){}
        readonly List<string> log=new();
        string button,alarm,ready;
        void Text(string t,float x,float y,float wide,float high,int font,Color c,int style=0,TextAnchor align=default){
            if(x==32 && high==28)log.Add(t);
            if(y==78 && high==37)alarm=t;
            if(wide==540)ready=t;
        }
        bool Button(string title,float x,float y,float wide,float high,bool on=false,Color? c=null,int size=16){
            if(title?.StartsWith("Space   ")==true)button=title.Substring(8);
            return false;
        }
        internal object Paint(GameSession g,Readout u){
            Session=g;Info=u;log.Clear();button=alarm=ready="";Sail();return new{log=log.ToArray(),button,alarm,ready};
        }
    }
}

sealed class Native {
    readonly Salvos.Batch rounds=new();
    readonly InterceptField.Batch field=new(){resolve=null};
    readonly Particles particles=new();
    readonly Cues cues=new();
    readonly Labels labels=new();
    readonly BreachFX.Batch vents=new(){wounds=null};
    int previous=-1;
    public static int[][] Spectra(){
        var px=Salvos.Atlas();
        return Enumerable.Range(0,5).Select(i=>{var c=px[32*320+64*i+45];return new int[]{c.r,c.g,c.b,c.a};}).ToArray();
    }
    int[] Contacts(){
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        var pool=(Array)field.GetType().GetField("contacts",flags).GetValue(field);
        return pool.Cast<object>().Select(c=>(int)c.GetType().GetField("id",flags).GetValue(c)).Where(x=>x!=0).ToArray();
    }
    object Sample(GameSession g,Readout u,float dt){
        var w=g.State;var s=g.Vessel;var h=g.Self;
        var sparks=particles.Play(w,s,dt);
        rounds.Compose(w,s,h,dt);field.Compose(w,s,h,dt);vents.Compose(w,s,h,dt);
        int[] columns=new int[5];int[] iris=new int[5];
        for(int i=0;i<rounds.count;i+=4){
            var uv=rounds.vertices[i].uv;int k=(int)(uv.x*5);columns[k]++;
            if((int)(uv.y*5)==4)iris[k]++;
        }
        cues.calls.Clear();cues.Draw(w,h);
        return new{columns,iris,contacts=Contacts(),field=field.count,vent=vents.count,
            sparks,sounds=cues.calls.ToArray(),hud=labels.Paint(g,u)};
    }
    public object Draw(GameSession g,Readout u){
        float dt=previous<0?0:(g.State.frame-previous)*World.Dt;previous=g.State.frame;
        return new{view=Sample(g,u,dt),repeat=Sample(g,u,0)};
    }
}
