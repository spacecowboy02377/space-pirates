using System;
using UnityEngine;

namespace Solar {
    internal static class GlobePose {
        public const float CloudRadius=Orbit.Earth+8, HazeRadius=Orbit.Earth+27, MoonRadius=227;

        // Flight uses intrinsic XYZ, not Unity's ZXY. Conjugating by the scene X
        // reflection keeps X rotation and negates Y and Z. All angles are radians.
        static Quaternion Axis(Vector3 axis,double radians){
            var v=axis*(float)Math.Sin(radians*.5);
            return new Quaternion(v.x,v.y,v.z,(float)Math.Cos(radians*.5));
        }
        static readonly Quaternion Tilt=Axis(Vector3.right,.21), Bank=Axis(Vector3.forward,.51);
        static Quaternion Surface(int frame,double rate)=>Tilt*Axis(Vector3.up,-(frame/30.0*rate+1.65))*Bank;
        public static Quaternion Earth(int frame)=>Surface(frame,.002);
        public static Quaternion Clouds(int frame)=>Surface(frame,.006);
        public static Quaternion Moon(int frame)=>Axis(Vector3.up,-(frame/30.0*.013));

        // Leave room beyond haze for both near planes and their corners (.10/.14 m).
        const float EyeRadius=HazeRadius+.5f, EyeRadiusSq=EyeRadius*EyeRadius;

        // Shorten the boom along the requested heading, without changing the stored zoom.
        public static Vector3 ClampEye(Vector3 at,Vector3 eye){
            if(eye.sqrMagnitude>=EyeRadiusSq)return eye;
            float c=at.sqrMagnitude-EyeRadiusSq;
            if(c<=0)return ClearEye(eye);
            var delta=eye-at;
            float b=-Vector3.Dot(at,delta);
            float t=c/(b+Mathf.Sqrt(Mathf.Max(0,b*b-c*delta.sqrMagnitude)));
            return at+delta*t;
        }

        // A blend between two safe endpoints can cut a chord through the shell.
        public static Vector3 ClearEye(Vector3 eye){
            float r2=eye.sqrMagnitude;
            if(r2>=EyeRadiusSq)return eye;
            return r2>0?eye*(EyeRadius/Mathf.Sqrt(r2)):Vector3.up*EyeRadius;
        }
    }
}
