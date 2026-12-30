using System;
using System.IO;
using System.Linq;
using Solar;
using static Solar.V;
using static System.Math;

static partial class Trial {
    static StreamWriter laps, commands, damage, legs, returns, gates;

    sealed class Run {
        public readonly GameSession game;
        public readonly Instruments ui;
        public readonly Ship ship;
        public readonly Track track;
        public readonly string key;
        public readonly int direction;
        public World world=>game.State;
        public int tick=>world.frame;
        public int struck, fixedAt, powered, inHead, inTail, zigzags, tacks, gybes;
        public double air, opening, path, minRig=1;
        public Run(int hull, string route, int direction) {
            game=Launch(hull); ship=game.Vessel; ui=new Instruments(game,true);
            track=new Track(ship,direction); this.direction=direction;
            key=$"{hull:00},{route},{(direction>0?"prograde":"retrograde")}";
            Gate();
        }
        void Gate() {
            var p=ship.p;
            gates.WriteLine($"{key},{tick},{track.quarters*90},{p.x:R},{p.y:R},{p.z:R}");
        }
        public void Note(string command) => commands.WriteLine($"{key},{tick},{tick/30d:F3},{command},{track.net:F3},{ship.v.Length():F2},{world.Rigging(ship):F3},{ship.throttle:F3}");
        void Step() {
            var p=ship.p;
            double dot=Dot(Orbit.Wind(p,world.Time()),ship.f);
            game.Tick();
            Need(World.Helm(game.Self,ship) && tick<720*Hz, $"{key} helm lost/timeout at {tick}");
            if(track.finish!=0)return;
            int gate=track.quarters;track.Add(p,ship.p,tick);
            if(gate!=track.quarters)Gate();
            path+=Distance(p,ship.p);
            if(ship.throttle>.01) {
                powered++;air+=dot;
                if(powered<=6*Hz)opening+=dot;
                if(dot<-.25)inHead++;
                if(dot>.25)inTail++;
            }
            var rig=world.Rigging(ship);
            minRig=Min(minRig,rig);
            if(rig<.999 && struck==0){struck=tick;Note("fore impact");}
            if(rig==1 && struck!=0 && fixedAt==0){fixedAt=tick;Note("repair finished");}
            if(track.finish!=0)Note("360 crossing");
        }
        public void Wait(int ticks) {
            for(int i=0;i<ticks;i++)Step();
        }
        public void Hold(int duration,int x=0,int z=0) {
            string key=x==1?"D":x==-1?"A":z==1?"W":"S";
            Note($"{key} {duration/30d:0.###}s");
            for(int i=0;i<duration;i++) {
                // Flight sends an edge then renews at 80 ms. Round up to simulation ticks.
                if(i==0 || i*100/240!=(i-1)*100/240)Move(game,x,z);
                float beam=Dot(Orbit.Wind(ship.p,world.Time()),ship.Right());
                Step();
                if(x!=0 && track.finish==0 && ship.throttle>.99) {
                    var wind=Orbit.Wind(ship.p,world.Time());
                    float now=Dot(wind,ship.Right());
                    if((beam<0)!=(now<0)) {
                        float along=Dot(wind,ship.f);
                        if(along<-.25)tacks++;
                        if(along>.25)gybes++;
                    }
                }
            }
            Move(game);
        }
        public void TurnOut() {
            int duration=ship.design==10?120:96;
            var forward=ship.f;
            if(direction<0)Hold(duration,x:1);else Wait(duration);
            Need(direction*Dot(forward,ship.f)>.999 && track.net==0,"launch turn");
        }
        public void Power() {
            Hold(42,z:1);
            Need(ship.throttle==1 && ship.nav==0, "W not latched");
        }
        public void Finish() {
            var t=track;
            while(t.finish==0)Step();
            Need(t.net>=360 && t.net<360.2 && t.arc>=359.99 && t.antipode<15 && t.miss<99,
                 $"{key} bad closure: {t.miss:F1} m; antipode {t.antipode:F2}; arc {t.arc:F2}");
            double time=t.finish/30d;
            string band=time<120?"short":time>300?"long":"in";
            laps.WriteLine($"{key},{t.finish},{time:F3},{band},{t.net:F4},{t.arc:F3},{t.reverse:F3},{t.maxLatitude:F2},{t.antipode:F2},{t.miss:F2},{path:F1},"+
                $"{t.split[0]/30d:F2},{t.split[1]/30d:F2},{t.split[2]/30d:F2},{opening/180:F4},{air/powered:F4},{inHead/30d:F2},{inTail/30d:F2},{powered/30d:F2},{zigzags},{tacks},{gybes},{minRig:F4}");
        }
    }

    // A short W press latches a partial sail. Repeat with a HUD-informed correction.
    static void Partial(int hull,int direction,bool correct) {
        var r=new Run(hull,correct?"topup":"partial",direction);
        r.TurnOut();r.Hold(18,z:1);r.Wait(12*Hz-18);
        var setting=Round(100*r.ship.throttle);
        r.Note($"HUD: {setting}% sail");
        Need(setting==52,"partial thrust not retained");
        if(correct)r.Power();
        r.Finish();
        Need(Round(100*r.ship.throttle)==(correct?100:setting),"throttle drift");
    }

    static void WindTrial(int hull,int direction,bool tack) {
        var r=new Run(hull,tack?"tack":"direct",direction);
        r.TurnOut(); r.Power();
        Need(r.ship.Cruise()==(hull==2?44:hull==5?48:hull==10?38:41),"manual cruise");
        if(tack) {
            r.Wait(8*Hz-42);
            int side=1;
            while(r.track.finish==0) {
                // Repeat the same timed zigzag in both winds, alternating the first side.
                r.Hold(18,x:side);r.Wait(3*Hz);if(r.track.finish!=0)break;
                r.Hold(36,x:-side);r.Wait(3*Hz);if(r.track.finish!=0)break;
                r.Hold(18,x:side);
                if(r.track.finish==0)r.zigzags++;
                r.Wait(20*Hz-72-6*Hz);
                side=-side;
            }
        }
        r.Finish();
        Need(!tack || (direction<0?r.tacks:r.gybes)>=2, "no genuine wind crossings");
        Need(r.air*direction/r.powered>.35 && (direction>0?r.inTail:r.inHead)>.65*r.powered,"wind not sustained");
    }
}
