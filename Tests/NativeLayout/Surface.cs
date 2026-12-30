using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// The entire CanvasHud and TacticalDisplay sources compile unchanged against this
// surface. Only Paint calls from live in-memory sessions are exercised.
namespace Solar {
    public sealed class Flight {
        public static readonly int[] Designs={2,5,10,24};
        public GameSession Session;public Readout Info;public OrbitalStage Stage;public Camera Lens=new();
        public string PaintedFire;
        public bool Playing=>Session?.Vessel!=null;
        public bool PauseMenu,Hidden,Paused,Online,Muted,Raid;
        public int ShipIndex,ModeIndex,Size,JoinType,Quality;
        public float Fps;
        public string Toast="",Radio="Offline",Callsign,Code,PortText,JoinId,Address,Error;
        public Vector2 Trim;
        public void Press(string key)=>GUI.Pressed.Add(key);
        public void Pause()=>throw new NotSupportedException();
        public void EndGame()=>throw new NotSupportedException();
        public void StartGame()=>throw new NotSupportedException();
        public void Mute()=>throw new NotSupportedException();
        public void Settings()=>throw new NotSupportedException();
    }
}
namespace UnityEngine {
    public readonly struct Rect {
        public readonly float x,y,width,height;
        public Rect(float x,float y,float width,float height){this.x=x;this.y=y;this.width=width;this.height=height;}
        public float right=>x+width;public float bottom=>y+height;
        public float area=>width*height;
        public Vector2 centre=>new(x+.5f*width,y+.5f*height);
        public bool Contains(Vector2 p)=>p.x>=x&&p.y>=y&&p.x<right&&p.y<bottom;
        public Rect Intersect(Rect other){
            float l=Math.Max(x,other.x),t=Math.Max(y,other.y);
            return new Rect(l,t,Math.Max(0,Math.Min(right,other.right)-l),Math.Max(0,Math.Min(bottom,other.bottom)-t));
        }
        public float[] Coords()=>new[]{x,y,width,height};
        public bool Full(Rect r)=>Math.Abs(r.width-width)<.01f&&Math.Abs(r.height-height)<.01f;
    }
    public readonly struct Color {
        public readonly float r,g,b,a;
        public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;}
        public static Color white=>new(1,1,1);
        public static Color black=>new(0,0,0);
    }
    struct Matrix4x4 {public float scale;public static Matrix4x4 Scale(Vector3 v)=>new(){scale=v.x};}
    enum TextAnchor {MiddleLeft,MiddleCenter,MiddleRight}
    enum TextClipping {Clip}
    enum ScaleMode {ScaleAndCrop,ScaleToFit}
    sealed partial class Texture2D {public static Texture2D whiteTexture=new();public Texture2D(){}}
    static class Resources {public static T Load<T>(string path) where T:class=>null;}
    static class Object {public static void Destroy(Font font){}}
    static class Application {public static void Quit()=>throw new NotSupportedException();}
    sealed class Font {
        public string name;
        public static Font CreateDynamicFontFromOSFont(string[] names,int size)=>new(){name=names[0]};
    }
    sealed class GUIStyleState {public Color textColor;}
    sealed class RectOffset {}
    sealed class GUIContent {public static GUIContent none=new();public string text;}
    sealed class GUIStyle {
        public static GUIStyle none=new(null);
        public Font font;public int fontSize;public TextAnchor alignment;
        public bool wordWrap,richText;public RectOffset padding;public TextClipping clipping;
        public GUIStyleState normal=new(),focused=new();
        public GUIStyle(GUIStyle source){}
        public Vector2 CalcSize(GUIContent content){
            // Monospaced Consolas advances measured with Pillow at the two
            // actual 1:1 placard sizes. Do not claim to measure other styles.
            if(font.name!="Consolas"||fontSize!=13&&fontSize!=14)throw new NotSupportedException("unmeasured label style");
            // CJK names can use a fallback font. Reserve a full em per wide
            // glyph, as in the independent Pillow nameplate width bound.
            int width=0;
            foreach(char c in content.text)width+=c>0x2fff?fontSize:fontSize==14?8:7;
            return new Vector2(width,fontSize);
        }
    }
    sealed class Skin {public GUIStyle label=GUIStyle.none;}
    static class Screen {public static int width,height;}
    enum EventType {Repaint,MouseDown,MouseUp}
    sealed class Event {public static Event current=new();public Vector2 mousePosition;public EventType type;}

    sealed class Op {
        public string Kind,Owner,Text,Key,Font,Anchor;
        public float DrawScale;
        public Rect Raw,Visible;public Color Tint;public int Size;public bool Scroll;
        public bool Full=>Raw.Full(Visible);
        public object Pack()=>new{kind=Kind,owner=Owner,text=Text,key=Key,rect=Raw.Coords(),
            visible=Full?null:Visible.Coords(),scroll=Scroll,size=Size,font=Font,anchor=Anchor,drawScale=DrawScale,
            rgba=new[]{Tint.r,Tint.g,Tint.b,Tint.a}};
    }
    static class GUI {
        public static Skin skin=new();public static Matrix4x4 matrix=Matrix4x4.Scale(new Vector3(1,1,1));
        public static Color color=Color.white;
        public static readonly List<string> Pressed=new();
        public static readonly List<Op> Ops=new();
        static bool recording,inScroll;
        static Rect screen,viewport;
        static float want;
        public static float Scale,Offset,MaxOffset,Page;
        public static void Begin(float request,Vector2? probe=null){
            if(inScroll)throw new Exception("unbalanced scroll view");
            recording=!probe.HasValue;want=request;Pressed.Clear();
            Event.current.type=recording?EventType.Repaint:EventType.MouseUp;
            Event.current.mousePosition=probe??new Vector2(-100,-100);
            if(recording){Ops.Clear();MaxOffset=Offset=Page=0;}
        }
        static Rect Global(Rect r)=>inScroll?new Rect(viewport.x+r.x,viewport.y+r.y-Offset,r.width,r.height):r;
        static Rect Clip(Rect r)=>inScroll?r.Intersect(viewport).Intersect(screen):r.Intersect(screen);
        static Op Add(string kind,string owner,Rect r,string text,Color tint){
            // PaintPin temporarily switches to screen pixels. Keep one logical
            // coordinate system for clipping, overlap tests and click probes.
            if(Ops.Count==0){Scale=matrix.scale;screen=new Rect(0,0,Screen.width/Scale,Screen.height/Scale);}
            float k=matrix.scale/Scale;
            var abs=Global(new Rect(r.x*k,r.y*k,r.width*k,r.height*k));
            var op=new Op{Kind=kind,Owner=owner,Text=text,Raw=abs,Visible=Clip(abs),Scroll=inScroll,Tint=tint,DrawScale=matrix.scale};
            Ops.Add(op);return op;
        }
        public static void DrawTexture(Rect r,Texture2D t,ScaleMode mode=default){
            if(recording)Add("fill",new StackFrame(2).GetMethod().Name,r,null,color);
        }
        public static void Label(Rect r,string text,GUIStyle s){
            if(!recording)return;
            var op=Add("text",new StackFrame(2).GetMethod().Name,r,text,s.normal.textColor);
            op.Size=s.fontSize;op.Font=s.font.name;op.Anchor=s.alignment.ToString();
        }
        public static bool Button(Rect r,GUIContent label,GUIStyle style){
            if(!recording)return Clip(Global(r)).Contains(Event.current.mousePosition);
            // Tray renders title, sub (including empty) then hit; Button renders its label last.
            var title=Ops[Ops.Count-(inScroll?2:1)];
            if(title.Kind!="text"||string.IsNullOrEmpty(title.Text))throw new Exception("unnamed button");
            Add("button",inScroll?"Tray":new StackFrame(2).GetMethod().Name,r,title.Text,default);
            return false;
        }
        public static Vector2 BeginScrollView(Rect window,Vector2 scroll,Rect content){
            if(inScroll)throw new NotSupportedException("nested scroll");
            MaxOffset=Math.Max(0,content.height-window.height);Page=window.height;
            Offset=Math.Clamp(want,0,MaxOffset);
            // Reserve a vertical gutter; this HUD does not need horizontal scrolling.
            viewport=new Rect(window.x,window.y,window.width-(MaxOffset>0?16:0),window.height);
            if(content.width>viewport.width)throw new NotSupportedException("horizontal scroll");
            inScroll=true;return new Vector2(0,Offset);
        }
        public static void EndScrollView(){inScroll=false;}
        public static string PasswordField(Rect r,string value,char c,int length,GUIStyle s)=>throw new NotSupportedException();
        public static string TextField(Rect r,string value,int length,GUIStyle s)=>throw new NotSupportedException();
    }
}
