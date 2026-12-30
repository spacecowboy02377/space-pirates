// Unity's managed vector/quaternion operators only. No UnityEngine.Objects or native calls.
using System.IO;
using UnityEngine;
using Solar;

static class Probe {
    static void Write(BinaryWriter b, Vector3 p) { b.Write(p.x); b.Write(p.y); b.Write(p.z); }

    static void Pose(BinaryWriter b, int frame) {
        b.Write(frame);
        foreach (var q in new[]{GlobePose.Earth(frame), GlobePose.Clouds(frame), GlobePose.Moon(frame)}) {
            Write(b,q*Vector3.right); Write(b,q*Vector3.up); Write(b,q*Vector3.forward);
        }
    }

    static void Camera(BinaryWriter b, Vector3 at, Vector3 wanted, Vector3 up) {
        var target=GlobePose.ClampEye(at,wanted);
        // Midpoint of a rapid 180 degree azimuth change. Safe endpoints can have an unsafe chord.
        var midpoint=up*Vector3.Dot(target,up);
        Write(b,at); Write(b,wanted); Write(b,target); Write(b,midpoint); Write(b,GlobePose.ClearEye(midpoint));
    }

    static void Cameras() {
        using var b=new BinaryWriter(File.Create("camera.bin"));
        for (int i=0; i<72; i++) {
            float a=i*5*Mathf.Deg2Rad, yaw=(i*137.5f-88)*Mathf.Deg2Rad;
            var up=new Vector3(Mathf.Sin(a)*.4f,Mathf.Cos(a),Mathf.Sin(a)).normalized;
            var right=Vector3.Cross(up,Vector3.right).normalized;
            var dir=right*Mathf.Sin(yaw)+Vector3.Cross(up,right)*Mathf.Cos(yaw);
            foreach(float r in new[]{Orbit.Floor,1090,1120,Orbit.Radius,Orbit.Ceiling})
            foreach(float offset in new[]{3.9f,6.1f}) {
                var at=up*(r+offset);
                foreach(float degrees in new[]{-58,-53,-45,-30,0,30,78,80})
                foreach(float zoom in new[]{32,35,72,132,152}) {
                    float p=degrees*Mathf.Deg2Rad;
                    Camera(b,at,at+(dir*Mathf.Cos(p)+up*Mathf.Sin(p))*zoom,up);
                }
                // Focus tracking a ship well above the helm, looking down from the camera boom.
                Camera(b,at,at-(up*.97f+dir*.2431f)*152+up*22+Vector3.Cross(up,dir)*16,up);
            }
        }
        Camera(b,Vector3.zero,Vector3.zero,Vector3.up);
    }

    static void Main() {
        Cameras();
        using var poses = new BinaryWriter(File.Create("poses.bin"));
        poses.Write(Orbit.Earth); poses.Write(GlobePose.CloudRadius); poses.Write(GlobePose.HazeRadius); poses.Write(GlobePose.MoonRadius);
        for (int frame=0; frame<=4840; frame++) Pose(poses,frame);
        foreach (int frame in new[]{30*3600,30*86400,int.MaxValue}) Pose(poses,frame);
        using var mesh = new BinaryWriter(File.Create("mesh.bin"));
        var (vertices,uv) = MeshData.Arrays(224);
        for (int i=0; i<vertices.Length; i++) {
            Write(mesh,vertices[i]); mesh.Write(uv[i].x); mesh.Write(uv[i].y);
        }
    }
}
