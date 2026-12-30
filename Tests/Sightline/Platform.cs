// Isolate native calls only: managed Vector2/3, Mathf, GlobePose and all linked methods are real.
using System;
using System.Collections.Generic;
using Solar;
using UnityEngine;
using NQ=System.Numerics.Quaternion;
using NM=System.Numerics.Matrix4x4;
using NV=System.Numerics.Vector3;

readonly struct Rotation {
    readonly NQ q;
    Rotation(NQ rot){q=NQ.Normalize(rot);}
    public static Rotation identity=>new Rotation(NQ.Identity);
    public static Rotation LookRotation(Vector3 direction,Vector3 normal){
        var z=direction.normalized;
        if(z.sqrMagnitude<.99f)throw new Exception("undefined forward axis");
        var x=Vector3.Cross(normal,z).normalized;
        // At a pole, roll is unconstrained. Tests do not assert the engine's roll there.
        if(x.sqrMagnitude<.99f)x=Vector3.Cross(MathF.Abs(z.x)>.9f?Vector3.forward:Vector3.right,z).normalized;
        var y=Vector3.Cross(z,x);
        return new Rotation(NQ.CreateFromRotationMatrix(new NM(x.x,x.y,x.z,0,y.x,y.y,y.z,0,z.x,z.y,z.z,0,0,0,0,1)));
    }
    public static Rotation Slerp(Rotation a,Rotation b,float t)=>new Rotation(NQ.Slerp(a.q,b.q,Math.Clamp(t,0,1)));
    public static Vector3 operator *(Rotation r,Vector3 p){
        var v=NV.Transform(new NV(p.x,p.y,p.z),r.q);
        return new Vector3(v.X,v.Y,v.Z);
    }
}

sealed class PoseNode {
    public Vector3 position;
    public Rotation rotation=Rotation.identity;
    public Vector3 forward=>rotation*Vector3.forward;
    public Vector3 right=>rotation*Vector3.right;
    public Vector3 up=>rotation*Vector3.up;
    public PoseNode gameObject=>this;
    public PoseNode transform=>this;
    public PoseNode root=>this;
    public void SetActive(bool _){}
    public void SetPositionAndRotation(Vector3 p,Rotation r){position=p;rotation=r;}
    public Vector3 TransformPoint(Vector3 p)=>position+rotation*p;
    public Vector3 TransformDirection(Vector3 p)=>rotation*p;
    public Vector3 InverseTransformPoint(Vector3 p){
        var d=p-position;
        return new Vector3(Vector3.Dot(d,right),Vector3.Dot(d,up),Vector3.Dot(d,forward));
    }
}

sealed class LensAdapter {
    public readonly PoseNode transform=new PoseNode();
    public float fieldOfView=51,aspect,nearClipPlane=.1f,farClipPlane=12000;
    public Vector3 WorldToViewportPoint(Vector3 point){
        var local=transform.InverseTransformPoint(point);
        float span=2*local.z*MathF.Tan(fieldOfView*Mathf.Deg2Rad*.5f);
        // Keep the negative perspective divisor: rear-facing HUD logic must handle it.
        if(span==0)return new Vector3(.5f,.5f,0);
        return new Vector3(.5f+local.x/(aspect*span),.5f+local.y/span,local.z);
    }
}

partial class Capture {
    static class Input {
        public static bool down,held;
        public static Vector3 mousePosition;
        public static Vector2 mouseScrollDelta;
        public static bool GetMouseButtonDown(int _)=>down;
        public static bool GetMouseButton(int _)=>held;
    }
    readonly Dictionary<int,PoseNode> fleet=new Dictionary<int,PoseNode>(),people=new Dictionary<int,PoseNode>();
    readonly PoseNode station=new PoseNode(),cabin=new PoseNode(),market=new PoseNode();
    readonly LensAdapter camera=new LensAdapter();
    Capture f=>this;
    Capture Stage=>this;
    LensAdapter Lens=>camera;
    GameSession Session;
    Vector2 Trim;
    float w,h;
    const int ink=0,shade=1,aqua=2,gold=3,danger=4,muted=5,white=6,line=7;
    readonly List<object> labels=new List<object>(),boxes=new List<object>();
    void Text(string text,float x,float y,float width,float height,int size,int col,int font=0,TextAnchor anchor=TextAnchor.MiddleLeft){
        labels.Add(new {text,x=x+width*.5f,y=y+height*.5f,col});
    }
    void Box(float x,float y,float width,float height,int col){boxes.Add(new {x,y,width,height,col});}
    static V Vec(Vector3 v)=>new V(v.x,v.y,v.z);
    static object Basis(PoseNode t)=>new {p=Vec(t.position),right=Vec(t.right),up=Vec(t.up),front=Vec(t.forward)};
    public object Record(GameSession game,Readout u,Sample sample){
        Session=game;
        var hand=game.Self;var home=game.Vessel;
        float scale=Math.Min(sample.width/1260f,sample.height/780f);
        w=sample.width/scale;h=sample.height/scale;
        camera.aspect=w/h;
        station.position=StageKit.P(Orbit.Port());
        if(sample.reset){
            azimuth=-sample.az;elevation=sample.el;zoom=sample.zoom;
            fleet.Clear();lastRoom=-1;dragging=false;
            Input.mousePosition=default;
        }
        Input.down=sample.beginDrag;Input.held=sample.beginDrag||sample.dx!=0||sample.dy!=0;
        Input.mousePosition+=new Vector3(sample.dx,-sample.dy,0);
        Input.mouseScrollDelta=new Vector2(0,-sample.wheel);
        foreach(var ship in game.State.ships){
            if(!fleet.TryGetValue(ship.id,out var root))fleet[ship.id]=root=new PoseNode();
            Pose(root,ship,sample.dt);
        }
        FrameCamera(hand,home,u,sample.dt,true,sample.focus);
        Trim=new Vector2(sample.tx,sample.ty);
        boxes.Clear();labels.Clear();Radar(game.State,home,u);var radar=boxes[0];
        boxes.Clear();labels.Clear();
        Card(u);Tag(u);
        bool precise=hand.room==Room.Gun||hand.room==Room.Lookout;
        var target=fleet.TryGetValue(u.locked,out var other)?Basis(other):null;
        return new {w,h,azimuth,elevation,zoom,eye=Basis(camera.transform),fov=camera.fieldOfView,
                    home=Basis(fleet[home.id]),target,goal=Vec(Tracked(u,precise)),labels,boxes,radar};
    }
}
