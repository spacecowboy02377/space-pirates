using System;
using System.Linq;
using System.IO;
using System.Globalization;
using Solar;
using static System.Math;
using static Solar.V;

static partial class Trial {
    static readonly int[] Hulls = { 2, 5, 10, 24 };
    const int Hz = 30;
    const double Degrees = 180 / PI;
    static void Need(bool ok, string message) {
        if (!ok) throw new InvalidOperationException(message);
    }
    static GameSession Launch(int hull) {
        var g = new GameSession();
        g.Begin(new Passage { design=hull, crew=4, name="Pilot", raid=false });
        Need(World.Helm(g.Self,g.Vessel) && g.State.frame==0, "not at helm");
        return g;
    }
    // Only positions count. The great circle is fixed before any helm order.
    sealed class Track {
        readonly V origin, east, pole, meridian;
        readonly int sign;
        double prior;
        public double net, arc, reverse, maxLatitude, miss, antipode=180;
        public int finish, quarters;
        public readonly int[] split=new int[4];
        public Track(Ship s, int sign) {
            origin=s.p; meridian=origin.Unit(); east=s.f; pole=Cross(meridian,east).Unit();
            this.sign=sign;
        }
        public void Add(V previous, V p, int tick) {
            if(finish!=0)return;
            var q=p.Unit();
            double longitude=Atan2(Dot(q,east),Dot(q,meridian));
            double delta=sign*IEEERemainder(longitude-prior,Tau)*Degrees;
            prior=longitude;
            net+=delta; reverse+=Max(0,-delta);
            arc+=Atan2(Cross(previous,p).Length(),Dot(previous,p))*Degrees;
            double latitude=Abs(Asin(Clamp(Dot(q,pole),-1,1)))*Degrees;
            maxLatitude=Max(maxLatitude,latitude);
            antipode=Min(antipode,Atan2(Cross(p,origin).Length(),-Dot(p,origin))*Degrees);
            Need(Abs(delta)<.2 && latitude<45, "ambiguous progress");
            if(net>=90*(quarters+1))split[quarters++]=tick;
            if(quarters==4){finish=tick;miss=Distance(p,origin);}
        }
    }
    static void Move(GameSession g,int x=0,int z=0,int y=0) =>
        Need(g.Input(new Order {op="move",x=x,y=y,z=z}), "helm order refused");
    static void Controls(int hull,StreamWriter checks) {
        var g=Launch(hull);var s=g.Vessel;var t=new Track(s,1);
        void Hold(int ticks,int x=0,int z=0,int y=0) {
            for(int i=0;i<ticks;i++) {
                if(i==0 || i*100/240!=(i-1)*100/240)Move(g,x,z,y);
                var p=s.p;g.Tick();t.Add(p,s.p,g.State.frame);
            }
            Move(g);
        }
        var ui=new Instruments(g,true);
        var tip=ui.View().tip;
        ui.Press("tab:7");
        Need(ui.View().items.Any(i=>i.text.Contains("Q/E down/up")),"missing F1 helm guidance");
        ui.Press("tab:7");
        double altitude=ui.View().altitude;
        Hold(Hz,y:-1);Hold(2*Hz);double down=ui.View().altitude;
        Hold(Hz,y:1);Hold(2*Hz);double up=ui.View().altitude;
        Need(down<altitude-15 && up>down+15, "Q/E sign");
        var f=s.f;
        Hold(10*Hz,1);
        Need(Abs(t.net)<.0001 && Dot(s.f,f)<.5, "spin advanced position or did not turn");
        double spin=t.net; Hold(10*Hz,-1);
        Hold(2*Hz,z:1); Hold(4*Hz);
        Need(t.net>5 && s.throttle==1, "W not latched");
        double before=t.net;
        Hold(2*Hz,z:-1);Hold(8*Hz);
        Need(s.throttle<0 && t.net<before && t.reverse>2, "S astern incorrectly counted as progress");
        double after=t.net; ui.Press("brake"); Hold(3*Hz);
        Need(s.throttle==0 && s.v.Length()<.1, "C did not coast to rest");
        checks.WriteLine($"{hull:00},{spin:F6},{before:F4},{after:F4},{t.reverse:F4},{s.v.Length():F4},{down-altitude:F3},{up-down:F3},\"{tip}\"");
    }
    static void Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Directory.SetCurrentDirectory(args[0]);
        using var checks=new StreamWriter("controls.csv");
        checks.WriteLine("hull,D10s_net_deg,W_release_net_deg,S_release_net_deg,backtracked_deg,C_plus_3s_mps,Q_m,E_m,helm_tip");
        foreach(int hull in Hulls) Controls(hull,checks);
        using var voyage=laps=new StreamWriter("laps.csv");
        using var ledger=commands=new StreamWriter("orders.csv");
        using var helm=damage=new StreamWriter("steering.csv");
        using var chart=legs=new StreamWriter("legs.csv");
        laps.WriteLine("hull,route,direction,ticks,seconds,band,net_deg,arc_deg,reverse_deg,max_off_plane_deg,antipode_miss_deg,closure_m,flown_m,q1_s,q2_s,q3_s,wind6,mean_wind,head_s,tail_s,powered_s,complete_zigzags,true_tacks,gybes,min_rig");
        commands.WriteLine("hull,route,direction,tick,seconds,action,scored_deg,mps,rig,throttle");
        using var positions=gates=new StreamWriter("gates.csv");
        gates.WriteLine("hull,route,direction,tick,gate_deg,x,y,z");
        using var arrival=returns=new StreamWriter("dock.csv");
        returns.WriteLine("hull,route,direction,P_s,O_s,gap_m");
        legs.WriteLine("hull,route,direction,leg,target,interruption,travel_4s_m,speed_after_4s_mps,elapsed_s,berth_m,berth_mps");
        damage.WriteLine("hull,route,direction,hit_s,complete_s,elapsed_to_repair_s,first_D_deg,first_A_deg,before_C_mps,coast_m,second_D_deg,second_A_deg");
        foreach(int hull in Hulls) foreach(int dir in new[]{1,-1}) {
            foreach (var mode in new[]{"chart","nudge","cancel","stop","browse"})Novice(hull,dir,mode);
            WindTrial(hull,dir,false);
            WindTrial(hull,dir,true);
            Partial(hull,dir,false);
            Partial(hull,dir,true);
            foreach (var mode in new[]{"brake","auto","standby","resume"})Setback(hull,dir,mode);
        }

    }
}
