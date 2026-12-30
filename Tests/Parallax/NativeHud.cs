using System;
using System.Collections.Generic;
using static System.MathF;
using Solar;

// Test sink for the unmodified Radar and Tag methods. No editor or Unity assemblies.
// A stern-looking lens at the bow has screen right = -ship.Right(). Its signed
// viewport includes the usual negative depth and perspective reversal behind it.
partial class NativeHud {
    const float w=1600,h=900,Deg2Rad=PI/180;
    enum Color { ink, line, muted, gold, aqua, danger, white, shade }
    const Color ink=Color.ink,line=Color.line,muted=Color.muted,gold=Color.gold,aqua=Color.aqua,
                danger=Color.danger,white=Color.white,shade=Color.shade;
    enum TextAnchor { MiddleCenter }
    readonly struct Vector2 {
        public readonly float x,y;
        public Vector2(float x,float y){this.x=x;this.y=y;}
        public static Vector2 zero=>default;
        public static Vector2 operator *(Vector2 a,float k)=>new Vector2(a.x*k,a.y*k);
        public static Vector2 ClampMagnitude(Vector2 a,float cap){float d=Sqrt(a.x*a.x+a.y*a.y);return d>cap?a*(cap/d):a;}
        public static bool operator ==(Vector2 a,Vector2 b)=>a.x==b.x&&a.y==b.y;
        public static bool operator !=(Vector2 a,Vector2 b)=>!(a==b);
        public override bool Equals(object b)=>b is Vector2 v&&this==v;
        public override int GetHashCode()=>HashCode.Combine(x,y);
    }
    static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
    NativeHud f=>this;
    NativeHud Stage=>this;
    NativeHud Lens=>this;
    NativeHud transform=>this;
    V position=>Session.Vessel.At(0,Session.Vessel.design==2?3.9f:6.1f,72);
    GameSession Session;
    Vector2 Trim=>default;
    float fieldOfView=>52;
    V Tracked(Readout u,bool precision)=>precision?u.aimPoint:u.point;
    float nearClipPlane=>.1f;
    float farClipPlane=>12000;
    V InverseTransformPoint(V aim){
        var s=Session.Vessel;
        var d=aim-position;
        return new V(-V.Dot(d,s.Right()),V.Dot(d,s.Up()),-V.Dot(d,s.f));
    }
    V WorldToViewportPoint(V aim){
        var local=InverseTransformPoint(aim);float x=local.x,y=local.y,z=local.z;
        float dy=2*z*Tan(fieldOfView*Deg2Rad*.5f);
        return new V(.5f+x*h/(dy*w),.5f+y/dy,z);
    }
    readonly List<object> pins=new List<object>();
    object marker;
    string caption;
    void Box(float x,float y,float width,float height,Color col){
        if(Abs(width-height)<.001f&&(Abs(width-14)<.001f||Abs(width-8)<.001f||Abs(width-6.4f)<.001f||Abs(width-3.6f)<.001f))
            pins.Add(new {x=x+width/2-117,y=y+height/2-(h-316),width,color=col.ToString()});
    }
    void Text(string t,float x,float y,float width,float height,int size,Color col,int font,TextAnchor anchor){
        if(t=="◇"||t=="◀"||t=="▶"||t=="▲"||t=="▼") marker=new {x=x+width/2,y=y+height/2};
        if(t.Contains("TACTICAL")||t.Contains("PILOT")) caption=t;
    }
    public static object Render(GameSession game,Readout ui){
        var sink=new NativeHud{Session=game};
        sink.Radar(game.State,game.Vessel,ui);
        V loc=sink.WorldToViewportPoint(ui.point);
        if(game.Self.room==Room.Helm) sink.Tag(ui);
        return new {sink.pins,sink.caption,sink.marker,loc,clear=World.Sight(sink.position,ui.point)};
    }
}
