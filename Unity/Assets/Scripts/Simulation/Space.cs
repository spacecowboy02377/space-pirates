using System;
using static System.MathF;
namespace Solar {
    [Serializable] public struct V {
        public float x,y,z;
        public V(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public float Length()=>Sqrt(Dot(this,this));
        public V Unit(){float f=Length(); return f<.00001f ? default : this/f;}
        public static V operator +(V a,V b)=>new V(a.x+b.x,a.y+b.y,a.z+b.z);
        public static V operator -(V a,V b)=>new V(a.x-b.x,a.y-b.y,a.z-b.z);
        public static V operator *(V a,float b)=>new V(a.x*b,a.y*b,a.z*b);
        public static V operator /(V a,float b)=>a*(1/b);
        public static float Dot(V a,V b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public static V Cross(V a,V b)=>new V(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        public V Plane(V up)=>this-up*Dot(this,up);
        public bool Finite()=>!float.IsNaN(Dot(this,this)) && Dot(this,this)<1e12f;
        public static float Distance(V a,V b)=>(a-b).Length();
    }
    public static class Orbit {
        public const float Earth=965, Radius=1250, Floor=1060, Ceiling=1590;
        public static V Point(float azimuth,float height=Radius,float latitude=0)=>new V(Sin(latitude),Cos(azimuth)*Cos(latitude),Sin(azimuth)*Cos(latitude))*height;
        public static V Port()=>Point(-.05f,Radius+62);
        public static V Moon(float t){
            // An inclined great circle through the Earth's centre, with the near limb visible from launch.
            float a=t*.012f-.43f;
            return new V(Cos(a)*Cos(.19f),Cos(a)*Sin(.19f),Sin(a))*2850;
        }
        public static V Wind(V p,float t){var u=p.Unit();var jet=V.Cross(new V(1,.28f,.13f),u);return (jet*.65f+new V(.62f*Sin(t*.14f+u.z*4),.36f*Cos(t*.09f),.55f*Cos(u.x*5+t*.08f))).Unit();}
        public static float Clamp(float x,float a,float b)=>Min(b,Max(a,x));
        public static string Name(int design)=>design==2?"Keelwing":design==5?"Silk Knife":design==10?"Shearwater":"Secondhand Ghost";
    }
}
