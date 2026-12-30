using System;
using System.Collections.Generic;
using Solar;
using UnityEngine;

// Only a settled, non-interpolated pose. FrameCamera and the tactical partial
// are linked from source; no renderer, OS input or camera device is created.
namespace UnityEngine {
    public static class Mathf {
        public const float PI=MathF.PI, Deg2Rad=PI/180, Rad2Deg=180/PI;
        public static float Min(float a,float b)=>MathF.Min(a,b);
        public static float Max(float a,float b)=>MathF.Max(a,b);
        public static int Min(int a,int b)=>Math.Min(a,b);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
        public static float Clamp01(float v)=>Clamp(v,0,1);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
        public static float Abs(float v)=>MathF.Abs(v);
        public static float Sqrt(float v)=>MathF.Sqrt(v);
        public static float Sin(float v)=>MathF.Sin(v);
        public static float Cos(float v)=>MathF.Cos(v);
        public static float Exp(float v)=>MathF.Exp(v);
        public static float Tan(float v)=>MathF.Tan(v);
        public static float Ceil(float v)=>MathF.Ceiling(v);
        public static int CeilToInt(float v)=>(int)Ceil(v);
        public static int RoundToInt(float v)=>(int)MathF.Round(v);
        public static int FloorToInt(float v)=>(int)MathF.Floor(v);
    }
    public readonly struct Vector2 {
        public readonly float x,y;
        public Vector2(float x,float y){this.x=x;this.y=y;}
        public static Vector2 zero=>default;
        public static Vector2 operator *(Vector2 a,float k)=>new(a.x*k,a.y*k);
        public static Vector2 ClampMagnitude(Vector2 a,float cap){float d=MathF.Sqrt(a.x*a.x+a.y*a.y);return d>cap?a*(cap/d):a;}
        public static bool operator ==(Vector2 a,Vector2 b)=>a.x==b.x&&a.y==b.y;
        public static bool operator !=(Vector2 a,Vector2 b)=>!(a==b);
        public override bool Equals(object obj)=>obj is Vector2 b&&this==b;
        public override int GetHashCode()=>HashCode.Combine(x,y);
    }
    public readonly struct Vector3 {
        readonly V v;
        public float x=>v.x;public float y=>v.y;public float z=>v.z;
        public Vector3(float x,float y,float z){v=new V(x,y,z);}
        public Vector3(V point){v=point;}
        public float sqrMagnitude=>Dot(this,this);
        public Vector3 normalized=>new(v.Unit());
        public static Vector3 up=>new(0,1,0);
        public static Vector3 zero=>default;
        public static Vector3 one=>new(1,1,1);
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.v+b.v);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.v-b.v);
        public static Vector3 operator -(Vector3 a)=>a*(-1);
        public static Vector3 operator *(Vector3 a,float b)=>new(a.v*b);
        public static Vector3 Cross(Vector3 a,Vector3 b)=>new(V.Cross(a.v,b.v));
        public static float Dot(Vector3 a,Vector3 b)=>V.Dot(a.v,b.v);
        public static float Distance(Vector3 a,Vector3 b)=>V.Distance(a.v,b.v);
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>t==1?b:throw new Exception("unsettled pose");
    }
    public sealed partial class Quaternion {
        public Vector3 front,right,up;
        public static Quaternion LookRotation(Vector3 dir,Vector3 top){
            var f=dir.normalized;var r=Vector3.Cross(top,f).normalized;
            if(r.sqrMagnitude<.999f)throw new Exception("degenerate pose");
            return new Quaternion{front=f,right=r,up=Vector3.Cross(f,r)};
        }
        public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>t==1?b:throw new Exception("not first frame");
    }
    public sealed partial class Transform {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 up=>rotation.up;public Vector3 right=>rotation.right;public Vector3 forward=>rotation.front;
        public Vector3 TransformDirection(Vector3 v)=>right*v.x+up*v.y+forward*v.z;
        public Vector3 TransformPoint(Vector3 v)=>position+TransformDirection(v);
        public Vector3 InverseTransformPoint(Vector3 p){
            var d=p-position;
            return new Vector3(Vector3.Dot(d,right),Vector3.Dot(d,up),Vector3.Dot(d,forward));
        }
        public void SetPositionAndRotation(Vector3 p,Quaternion q){position=p;rotation=q;}
        public Transform gameObject=>this;
        public void SetActive(bool value){activeInHierarchy=value;}
        public bool activeInHierarchy=true;
        public Transform transform=>this;
    }
    static class Input {
        public static bool GetMouseButtonDown(int b)=>throw new Exception("unexpected input");
        public static bool GetMouseButton(int b)=>throw new Exception("unexpected input");
        public static Vector3 mousePosition=>throw new Exception("unexpected input");
        public static Vector2 mouseScrollDelta=>throw new Exception("unexpected input");
    }
    public sealed class Camera {
        public Transform transform=new();public float fieldOfView;
        public float nearClipPlane=>.1f;
        public float farClipPlane=>12000;
        public float aspect=>Screen.width/(float)Screen.height;
        public Vector3 WorldToViewportPoint(Vector3 pos){
            var d=pos-transform.position;float z=Vector3.Dot(d,transform.forward);
            float extent=2*z*MathF.Tan(fieldOfView*Mathf.Deg2Rad*.5f);
            return new(.5f+Vector3.Dot(d,transform.right)*Screen.height/(Screen.width*extent),
                       .5f+Vector3.Dot(d,transform.up)/extent,z);
        }
    }
}
namespace Solar {
    sealed partial class StageKit {public static Vector3 P(V p)=>new(p);}
    public sealed partial class OrbitalStage {
        readonly Camera camera;
        readonly Transform station=new(),cabin=new(),market=new();
        readonly Dictionary<int,Transform> wounds=new(),people=new();
        readonly Dictionary<int,(Transform root,int design)> fleet=new();
        float azimuth,elevation,zoom=72;
        bool dragging,wasParked,lastFocus,wasDefending,wasInTray;
        Vector3 pointer;int lastRoom=-1,lastHolder,lastSlot=-1;
        public OrbitalStage(Camera lens,GameSession g,Readout ui,float yaw,float pitch,bool focus){
            camera=lens;azimuth=yaw;elevation=pitch;
            var w=g.State;var p=g.Self;var s=w.Find(World.On(p));
            foreach(var boat in w.ships){
                var root=new Transform{position=new(boat.p),rotation=Quaternion.LookRotation(new(boat.f),new(boat.Up()))};
                fleet.Add(boat.id,(root,boat.design));
            }
            cabin=fleet[s.id].root;
            station.position=new(Orbit.Port());var up=Orbit.Port().Unit();
            market.SetPositionAndRotation(new(up*(Orbit.Radius+140)),Quaternion.LookRotation(new(new V(0,0,1).Plane(up)),new(up)));
            foreach(var h in w.people)if(h.hp>0&&!s.Lost()&&World.On(h)==s.id&&h.room!=Room.Market&&World.Layer(h)==World.Layer(p))
                people[h.id]=new Transform{position=new(w.Position(h))};
            foreach(var b in w.holes){
                if(b.ship!=s.id||p.room==Room.Cabin&&!b.open)continue;
                var at=b.at;
                if(p.room==Room.Cabin)at=new V(Math.Clamp(at.x,-4.25f,4.25f),b.zone==Area.Keel?.12f:1,Math.Clamp(at.z,-15,15));
                else if((ui.defending||p.room==Room.Deck||p.room==Room.Boarding)&&b.zone!=Area.Keel)at=b.outlet;
                else if(b.zone>=Area.ForeSail)continue; // no cloth geometry
                wounds[b.id]=new Transform{position=new(s.At(at.x,at.y,at.z))};
            }
            FrameCamera(p,s,ui,World.Dt,false,focus);
        }
    }
}
