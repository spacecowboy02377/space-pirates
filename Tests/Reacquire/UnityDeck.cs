// CPU adapter for the generated OrbitalStage expressions, not a Unity runtime.
using System;
using System.Numerics;
using Solar;
using static Check;
using static System.MathF;

partial class UnityDeck
{
    UnityDeck transform => this; // Deck adapter rejects both interior branches before Aim.
    public Vector3 up => Vector3.Transform(Vector3.UnitY, attitude);
    public Vector3 forward => Vector3.Transform(Vector3.UnitZ, attitude);
    Vector3 TransformPoint(Vector3 v) => P(Root) + Vector3.Transform(v, attitude);
    static Vector3 P(V v) => new(v.x,v.y,v.z);
    static V Vec(Vector3 v) => new(v.X,v.Y,v.Z);
    static float Clamp(float x,float a,float b) => Math.Clamp(x,a,b);
    static Quaternion Look(Vector3 f,Vector3 u)
    {
        f = Vector3.Normalize(f);
        var r = Vector3.Normalize(Vector3.Cross(u,f)); u = Vector3.Cross(f,r);
        return Quaternion.CreateFromRotationMatrix(new Matrix4x4(r.X,r.Y,r.Z,0, u.X,u.Y,u.Z,0, f.X,f.Y,f.Z,0, 0,0,0,1));
    }
    Quaternion attitude = Quaternion.Identity, lens;
    bool initialized;
    public V Root, Eye;
    public float Mix, Follow;
    Vector3 centre;
    public void Draw(Ship s, Hand p, float dt, bool deck)
    {
        var d = s.p - Root;
        Mix = BodyAlpha(V.Dot(d,d),dt);
        Root += d * Mix;
        attitude = Quaternion.Slerp(attitude, Look(P(s.f),P(s.Up())),Mix);
        Follow = EyeAlpha(!initialized,dt);
        if (!deck) return;
        That(p.room == Room.Deck, "outside the deck adapter");
        Aim(p,out var at,out var position);
        // No clamping needed in this corpus; fail closed if either shell guard would change position.
        That(position.Length() >= 992.5f,"requested boom touched haze");
        Eye = Vec(Vector3.Lerp(P(Eye),position,Follow));
        That(Eye.Length() >= 992.5f,"eye touched haze");
        lens = Quaternion.Slerp(initialized ? lens : Quaternion.Identity,Look(at-position,up),Follow);
        centre = TransformPoint(new Vector3(p.x,3.25f,p.z)); // Mid-body of the stationary viewer, 2.1 + 1.15.
        initialized = true;
    }
    // 16:9, 56-degree deck FOV. A value above 1 falls outside either edge.
    public float Edge(V bodyOffset, V eyeOffset)
    {
        var local = Vector3.Transform(centre + P(bodyOffset) - P(Eye + eyeOffset),Quaternion.Inverse(lens));
        return local.Z <= 0 ? 1000 : Max(Abs(local.X)*9/16,Abs(local.Y))/(local.Z*Tan(28*PI/180));
    }
}
