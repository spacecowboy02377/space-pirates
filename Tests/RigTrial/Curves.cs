using System;
using System.Linq;
using Solar;

static partial class Bench {
    static (World world, Bolt bolt) LaunchAt(int design, int frame, int kind, float x, float y) {
        var w = new World { frame=frame };
        var s = Launch(w,1,design);
        var t = Launch(w,2,design);
        Seat(w,1,Room.Gun,4);
        t.p = Muzzle(s,4) + Port*420;
        Check(Fire(w,t,kind,x,y),"Bore calibration shot rejected");
        return (w,w.shots.Single());
    }

    static float[] Curve(int design, int frame, int kind, int sign) {
        // The same trim is NOT the same muzzle direction: fire control subtracts wind.
        // Measure its two trim responses on sacrificial launches, then zero the slope
        // with player inputs. Keep the real 420 m lock (including missile guidance).
        var v = LaunchAt(design,frame,kind,0,0).bolt.v;
        var vx = LaunchAt(design,frame,kind,1,0).bolt.v;
        var vy = LaunchAt(design,frame,kind,0,1).bolt.v;
        float tx = -(v.x/v.z)/(vx.x/vx.z-v.x/v.z);
        float ty = -(v.y/v.z)/(vy.y/vy.z-v.y/v.z);
        Check(tx*tx+ty*ty<=1,"Cannot zero with legal trim");
        var (w,b) = LaunchAt(design,frame,kind,tx,ty);
        float error = V.Distance(b.v.Unit(),Port);
        V origin = b.p;
        float wind = Orbit.Wind(origin,w.Time()).x;
        string key = $"{design:00} {Weapons[kind]} frame {frame}";
        Check(error<1e-6f && sign*wind>.8f, $"{key}: unpaired bore or gust, error {error}, wind {wind}");
        float[] offsets = new float[3];
        for (int n=0; n<offsets.Length; n++) {
            float gate = (n+1)*100;
            V before = b.p-origin;
            while (b.p.z-origin.z<gate) {
                Check(w.shots.Count==1 && w.frame-frame<180,$"{key} lost before {gate} m");
                before = b.p-origin;
                w.Step();
            }
            V after = b.p-origin;
            V crossing = before + (after-before)*((gate-before.z)/(after.z-before.z));
            offsets[n] = crossing.x;
            Check(sign*crossing.x>0 && (n==0 || sign*(crossing.x-offsets[n-1])>0),$"{key} wrong bend at {gate} m: {crossing.x}");
        }
        Tables["curves.csv"].AppendLine($"{design:00},{Weapons[kind]},{frame},{wind:F6},{tx:F7},{ty:F7},{error:E3},{offsets[0]:F5},{offsets[1]:F5},{offsets[2]:F5}");
        return offsets;
    }

    static void Curves() {
        Table("curves","hull,weapon,frame,wind_x,trim_x,trim_y,unit_vector_error,x_at_100_m,x_at_200_m,x_at_300_m");
        Line("## Same muzzle angle, opposite solar gusts");
        Line();
        Line("Signed +X displacement (m), head / tail phases **3570 / 5670**. Mean of 02/05/10/24, port slot 4, same +Z bore. Direction verified within 1e-6 by legal trim, not a bolt edit. Interpolated crossings, 420 m stationary lock; missile guidance stays on. [Per hull](curves.csv).");
        Line();
        Line("|Weapon|100 m|200 m|300 m|");
        Line("|---|---:|---:|---:|");
        for (int k=0; k<Weapons.Length; k++) {
            var neg = Fleet.Select(d=>Curve(d,3570,k,-1)).ToArray();
            var pos = Fleet.Select(d=>Curve(d,5670,k,1)).ToArray();
            string Pair(int n) => $"{neg.Average(v=>v[n]):F2} / +{pos.Average(v=>v[n]):F2}";
            Line($"|{Weapons[k]}|{Pair(0)}|{Pair(1)}|{Pair(2)}|");
        }
        Line();
    }
}
