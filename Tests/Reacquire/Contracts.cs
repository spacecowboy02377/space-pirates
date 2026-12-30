using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static Check;

static class Contracts
{
    // Mutations are isolated negative fixtures, not the sailing or firing trial.
    sealed class Fixture
    {
        public World w = new() { frame = 120 };
        public Ship s;
        public Hand h;
        public Readout ui = new();
        public bool cut,remote=true;
        public double now = 1000;
        public Fixture()
        {
            s = w.Launch(1,"Helm",5); h = w.Player(1); h.room=Room.Deck; h.z=0;
            s.p = new V(0,1250,0); s.v = new V(0,0,55);
        }
    }

    public static string[] Interlocks(List<object> vectors)
    {
        var cases = new Dictionary<string, Action<Fixture>> {
            ["correction"] = x => x.s.p.x += 8,
            ["deck position"] = x => x.h.z += 2,
            ["pilot rank"] = x => x.h.rank = 1,
            ["mining"] = x => x.h.mine = 5,
            ["new spawn grace"] = x => x.s.protection = 12,
            ["live bolt"] = x => x.w.shots.Add(new Bolt()),
            ["contact"] = x => {
                var other = x.w.Launch(2,"Contact",2); other.p = x.s.p; other.v = x.s.v;
                x.w.Step(); That(V.Distance(x.s.p,other.p) > 23.99f, "real separation not exercised");
            },
            ["relaunch"] = x => {
                int before = x.s.id; x.s.mode = Mode.Split;
                That(x.w.Relaunch(x.h,x.s) && x.h.ship != before, "real relaunch missing"); x.s = x.w.Find(x.h.ship);
            },
            ["room: helm"] = x => x.h.room = Room.Helm, ["slot"] = x => x.h.slot++,
            ["recovery UI"] = x => x.ui.recovering = true,
            ["host"] = x => x.remote = false,
            ["gun"] = x => x.h.room = Room.Gun, ["lookout"] = x => x.h.room = Room.Lookout,
            ["boarding"] = x => x.h.aboard = 3, ["cabin"] = x => x.h.room = Room.Cabin,
            ["viewer"] = x => x.h.id++, ["respawn"] = x => x.h.respawn = 2,
            ["hp"] = x => x.h.hp = 0, ["exile"] = x => x.h.exiled = true,
            ["design"] = x => x.s.design = 2, ["hull"] = x => x.h.ship = ++x.s.id,
            ["dock"] = x => x.s.docked = true, ["mode"] = x => x.s.mode = Mode.Drifting,
            ["wreck"] = x => x.s.mode = Mode.Split, ["combat"] = x => x.s.combat = 32,
            ["defending"] = x => x.ui.defending = true, ["foe"] = x => x.ui.foe = 2,
            ["sight"] = x => x.ui.sightNote = "parked", ["tray"] = x => x.ui.tab = 1,
            ["cooldown"] = x => x.h.delay = 1, ["local intent / focus / reset"] = x => x.cut = true,
            ["rollback"] = x => x.w.frame = 1, ["render suspension"] = x => x.now += 1000,
            ["bad position"] = x => x.s.p.z = float.NaN, ["floor"] = x => x.s.p.y = Orbit.Floor,
            ["turn"] = x => x.s.f = new V(1,0,0), ["brake"] = x => x.s.v = default
        };
        foreach (var test in cases)
        foreach (bool during in new[]{false,true})
        {
            var x = new Fixture(); var c = new Reacquire();
            var at = x.s.p;
            var steps = new List<object>();
            void Sample(double ms, bool expected)
            {
                var h=x.h; var s=x.s;
                bool permit=Reacquire.Permit(x.remote,x.w,h,s,x.ui);
                if(ms==0 || ms>=1000) steps.Add(new {ms,expected,x.w.frame,permit,x.cut,
                    h=new {h.id,h.room,h.rank,h.slot,h.x,h.z}, s=permit ? new {s.id,s.design,s.p,s.v,s.f} : null});
                var o = c.Step(ms,x.w.frame,x.h,x.s,permit,x.cut,at,1,.3f);
                That(c.Active == expected && (expected || o.root.Length() == 0 && o.eye.Length() == 0),
                    $"{test.Key}: {(during ? "during" : "before")} recovery, t={ms}, active={c.Active}");
            }
            for (int i=0;i<50;i++) Sample(20*i,false);
            That(c.Stale,"duplicate frames hid stale link");
            x.w.frame += 30; x.s.p.z = 55;
            if (during) { Sample(1000,true); x.now += 20; x.w.frame += 3; x.s.p.z += 5.5f; }
            test.Value(x); Sample(x.now,false); Sample(x.now+20,false);
            vectors.Add(new {test.Key,during,steps});
        }
        return cases.Keys.ToArray();
    }

    public static int Boundaries(List<object> vectors)
    {
        int count=0;
        foreach(var (gap,ticks,travel,expect) in new[]{
            (200,6,11,false),(400,12,22,false),(800,24,44,false),(1000,30,55,true),
            (1200,36,66,true),(1300,33,60,false),(1000,30,73,false),(1000,30,0,false)})
        {
            var x = new Fixture(); var c=new Reacquire(); var before=x.s.p;
            var steps=new List<object>();
            x.s.v.z=travel*30f/ticks;
            void Sample(int ms,bool expected)
            {
                var h=x.h; var s=x.s;
                bool permit=Reacquire.Permit(x.remote,x.w,h,s,x.ui);
                steps.Add(new {ms,expected,x.w.frame,permit,x.cut,h=new {h.id,h.room,h.rank,h.slot,h.x,h.z},s=new {s.id,s.design,s.p,s.v,s.f}});
                var result=c.Step(ms,x.w.frame,h,s,permit,false,before,.35f,.27f);
                That(c.Active==expected && result.root.Length()<=72 && result.eye.Length()<=72,
                     $"{gap} ms, travel {travel}, at {ms}: active {c.Active}");
                if(!expected) That(result.root.Length()+result.eye.Length()==0,"residual offset");
            }
            for(int ms=0;ms<gap;ms+=20) Sample(ms,false);
            x.w.frame+=ticks; x.s.p.z=travel;
            foreach(int dt in new[]{0,11,44,66,89,110,160,182,230,279,280,300,340})
                Sample(gap+dt,expect && dt<280); // Age starts at the last displayed sample (gap - 20).
            vectors.Add(new {Key=$"{gap} ms / {travel} m",steps}); count++;
        }
        return count;
    }
}
