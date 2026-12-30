using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Reflection;
using Solar;
using UnityEngine;
using static Contract;
using static Solar.StageKit;

// Drive the renderer with real World damage, shot, repair and loss transitions.
// Positions and received snapshots are controlled inputs, not a timed playtest.
static class Battle {
    internal static int draws, fights, salvos, split, tierChanges, culls, returns, replacements, repairs, parked, skinFits, warmReentries;
    internal static int raidTicks, raidHits;
    internal static readonly List<int> betweenRounds=new();
    internal static readonly List<WeakReference> stages=new();
    static readonly V[] rays={new(0,0,1),new(1,0,0),new(0,0,-1),new(-1,0,0)};
    static Transform Root(Ship s)=>Ledger.Live.OfType<GameObject>().SingleOrDefault(g=>g.name==s.name+" / "+s.id)?.transform;
    static MeshFilter[] Curtains(Ship s)=>Root(s).GetComponentsInChildren<MeshFilter>(true).Where(m=>m.name.StartsWith("Curtain_")).ToArray();
    static Mesh[] Wind(Ship s)=>Curtains(s).Select(f=>f.sharedMesh).Where(m=>m.key.Contains("CanvasWind.cs")).ToArray();
    static Mesh[] Jets(Ship s)=>Root(s).GetComponentsInChildren<MeshFilter>(true).Select(m=>m.sharedMesh).Where(m=>m.key.Contains("IonWake.cs")).ToArray();
    static Mesh[] Skins()=>Ledger.Live.OfType<Mesh>().Where(m=>m.name.StartsWith("PoseRig / ")).ToArray();
    static int Torn()=>Ledger.Live.OfType<Mesh>().Count(m=>m.key.Contains("SailDamage.cs"));
    internal static void Draw(Flight f,int tier=1){
        var w=f.Session.State;
        f.Lens.transform.position=P(f.Session.Vessel.p); // Eye = reference ship: hit exact hysteresis edges.
        f.Stage.Draw(w,f.Session.Self,f.Info,World.Dt,false,false,tier);draws++;
        Ledger.Flush();
    }
    internal static void Begin(Flight f,int index,bool raid=false){
        Debug.failure=null;f.ShipIndex=index;f.Raid=raid;f.StartGame();
        Require(f.Playing&&f.Stage!=null&&!f.Online,Debug.failure?.ToString()??f.Error);
        stages.Add(new WeakReference(f.Stage));
    }
    // No snapshot edits here: exercise the solo poll, session/AI tick and stage as wired in Flight.
    internal static void Raid(Flight f,int index){
        Begin(f,index,true);var session=f.Session;var w=session.State;var t=w.ships[1];
        Require(session.Input(new Order{op="focus",n=t.id,m=(int)Area.ForeSail}),"Could not order volley");
        Require(session.Input(new Order{op="special",n=t.id,m=(int)Area.ForeSail}),"Could not launch lance");
        fights++;salvos++;
        var update=typeof(Flight).GetMethod("Update",BindingFlags.NonPublic|BindingFlags.Instance).CreateDelegate<Action>(f);
        Time.unscaledDeltaTime=.2f;var hits=new HashSet<int>();
        for(int i=0;i<300;i++){
            Time.unscaledTime+=Time.unscaledDeltaTime;update();draws++;Ledger.Flush();
            foreach(var signal in w.events)if(signal.kind is "tear" or "breach" or "impact" or "explosion")hits.Add(signal.id);
        }
        Require(w.frame==1800&&hits.Count>0&&session.BytesSent==0,"Raid did not advance offline with damage");
        raidTicks+=w.frame;raidHits+=hits.Count;
        f.EndGame();Ledger.Flush();
    }
    internal static Transform PrepareFar(Flight f){
        var w=f.Session.State;var t=w.Launch(99,"Other",2);var p=f.Session.Vessel.p;
        t.p=p+new V(100,0,0);w.Hit(t,Area.ForeSail,12);Draw(f);
        Require(Torn()==1&&Wind(t).Length>0,"Near private cloth not live before far transition");
        t.p=p+new V(360,0,0);w.frame++;
        return Root(t).GetChild(0);
    }
    internal static void Crew(Flight f,Room room){
        var w=f.Session.State;var s=f.Session.Vessel;
        var crew=w.people.Where(h=>h.ship==s.id).ToArray();
        foreach(var h in crew)h.room=room;
        w.frame++;Draw(f);
        foreach(var h in crew)h.x+=.25f;
        w.frame++;w.Say(s,"cutlass","test",crew[0].id,s.p,crew[1].id);w.Say(s,"bullet","test",crew[1].id,s.p,crew[0].id);Draw(f);
        var live=Ledger.Live.OfType<SkinnedMeshRenderer>().ToArray();
        Require(live.Length==crew.Length&&live.All(r=>r.gameObject.activeInHierarchy),"Missing moving rig");
        Require(live.Select(r=>r.sharedMesh).Distinct().Count()==3&&Skins().Length==3,"Rank mesh not shared");
        foreach(var rig in live){
            var source=rig.transform.parent.GetComponent<MeshRenderer>();
            Require(!source.enabled&&source.sharedMaterials.SequenceEqual(rig.sharedMaterials),"Skin must borrow Harbor finishes");
        }
        skinFits+=live.Length;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Voyage(Flight f,int cycle,bool sameFrameRestart,int rounds=3){
        Begin(f,cycle%4);
        if(sameFrameRestart){
            Draw(f);var previous=Ledger.Live.Where(o=>!o.borrowed && o is Mesh m && m.origin!=0).ToArray();
            Begin(f,cycle%4);Require(previous.Length>0 && previous.All(o=>o.pending&&!o.dead),"Same-frame teardown not deferred");
            Draw(f);Require(previous.All(o=>o.dead),"Former stage retained");warmReentries++;
        }
        var w=f.Session.State;var s=f.Session.Vessel;var self=f.Session.Self;
        w.automated=false;s.p=Orbit.Point(0);s.f=new V(0,0,1);s.throttle=.5f;
        foreach(var n in w.nodes)n.p=s.p+new V(40+n.id%24,0,0);
        var mine=w.nodes[0];mine.owner=s.id;self.mine=mine.id;mine.progress=2;Draw(f);
        mine.owner=self.mine=0;mine.progress=0;
        Mesh[] bank=null;SortedDictionary<string,int> quiet=null;
        for(int round=0;round<rounds;round++){
            var others=Flight.Designs.Select((d,i)=>w.Launch(100+round*4+i,"Contact",d,3)).ToArray();
            Require(others.All(a=>a!=null),"Launch denied");
            void At(int metres,int quality=1){
                // A prior World.Step can offset the reference by a fraction of a metre;
                // (origin + 225) - origin then rounds above the production threshold.
                s.p=Orbit.Point(0);
                for(int i=0;i<others.Length;i++){
                    others[i].p=s.p+rays[i]*metres;
                    Require(Vector3.Distance(P(s.p),P(others[i].p))==metres,"Inexact LOD stimulus");
                }
                w.frame++;Draw(f,quality);
            }
            self.room=Room.Helm;s.special=0;s.shield=1;s.protection=0;
            At(125);fights++;
            var twin=others.Single(a=>a.design==s.design);
            var own=Wind(s);var other=Wind(twin);
            Require(own.Length>0&&own.Select(m=>m.origin).SequenceEqual(other.Select(m=>m.origin))&&!own.Intersect(other).Any(),"Cross-vessel cloth alias");
            Require(w.Act(self.id,new Order{op="special",n=others[0].id,m=(int)Area.ForeSail})&&w.shots.Count>0,"Shot");salvos++;
            foreach(var a in others){w.Hit(a,Area.ForeSail,11,s.id);w.Hit(a,Area.AftSail,14,s.id);}
            var tear=w.Hit(s,Area.ForeSail,8);w.Hit(s,Area.Hull,1);At(125);
            Require(Torn()==9&&Mesh.animatedTorn>0,"Near private index cuts");
            var active=others.SelectMany(Wind).ToArray();var plumes=others.SelectMany(Jets).ToArray();
            Require(active.Length>0&&plumes.Length>0,"No wind/wake witness");
            int issued=Ledger.issued; Draw(f);Require(issued==Ledger.issued,"Duplicate draw allocated handles");
            At(180);At(220);
            Require(others.All(a=>Wind(a).Length==0)&&active.All(m=>m),"Warm parking lost or still displayed");
            At(159);Require(active.SequenceEqual(others.SelectMany(Wind)),"Lost parked identity");parked+=active.Length;
            At(221);Require(active.All(m=>m.dead),"Past warm distance retained");
            var near=others.Select(a=>Root(a).GetChild(0)).ToArray();
            At(290);Require(near.All(t=>t),"Switched at near boundary");
            At(291);Require(near.All(t=>t.dead),"Old near tier retained");tierChanges+=others.Length;
            var far=others.Select(a=>Root(a).GetChild(0)).ToArray();
            Require(Torn()==9 && others.All(a=>Curtains(a).Count(m=>m.sharedMesh.key.Contains("SailDamage.cs"))==2),"Far cuts lost");
            At(226);Require(far.All(t=>t),"No far hysteresis");
            At(225);Require(far.All(t=>t.dead),$"Old far tier retained on round {round+1}, measured eye: "+
                string.Join(",",others.Select(a=>Vector3.Distance(P(a.p),P(s.p)).ToString("R"))));tierChanges+=others.Length;
            At(105);Require(plumes.SequenceEqual(others.SelectMany(Jets)),"Wake remade, not rebound");
            // Complete real robot removal on the next simulation tick without a wall-clock wait.
            foreach(var h in w.holes)h.done=w.frame+1;
            w.Step();Draw(f);
            Require(!w.holes.Contains(tear)&&Torn()==0,"Repair failed to clear cuts");repairs++;
            w.shots.Clear();
            foreach(var a in others)w.Hit(a,Area.AftSail,6);
            At(109);At(550,0);
            Require(others.All(a=>!Root(a))&&plumes.All(m=>m.dead)&&Torn()==0,"Cull retained craft");culls+=others.Length;
            At(550,2);Require(Torn()==4,"Reappearing far craft");returns+=others.Length;
            At(120);tierChanges+=others.Length;
            var old=Root(twin);twin.design=Flight.Designs[(Array.IndexOf(Flight.Designs,twin.design)+1)%4];twin.name=Orbit.Name(twin.design);
            At(120);Require(old.dead&&Root(twin),"Design transfer retained previous root");replacements++;
            var boarder=w.people.First(h=>h.ship==s.id&&h!=self);
            var prize=others[1];prize.mode=Mode.Drifting;prize.p=s.p+new V(49,0,0);
            Require(w.Act(boarder.id,new Order{op="board",n=prize.id}),"Boarding");
            Draw(f);Draw(f);
            Require(Ledger.Live.OfType<Mesh>().Any(m=>m.key.Contains("Grapnels.cs")),"Boarding mesh missing");
            Require(w.Act(boarder.id,new Order{op="return"}),"Return");
            Crew(f,Room.Deck);bank??=Skins();Require(bank.ToHashSet().SetEquals(Skins()),"Skin bank grew by battle");
            self.room=Room.Cabin;Draw(f);self.room=Room.Market;Draw(f);self.room=Room.Helm;Draw(f);
            Require(!Ledger.Live.OfType<SkinnedMeshRenderer>().Any()&&Skins().Length==3,"Room transition leaks actor or evicts rank bank");
            if(round==rounds-1){
                w.Hit(s,Area.AftSail,12);At(105);
                // Exit mid-battle: leave both active cuts and their private wind children behind.
                Require(Torn()==5&&Wind(s).Length>0,"Live teardown witness");break;
            }
            foreach(var a in others){w.Hit(a,Area.Hull,200,s.id);Require(a.Lost(),"Expected split");split++;}
            Draw(f);Require(others.All(a=>Wind(a).Length==0)&&Torn()==0,"Wreck retained animated copies");
            w.people.RemoveAll(h=>h.ship!=s.id);foreach(var a in others)a.wreck=World.Dt;
            w.Step();Draw(f);Require(w.ships.Count==1&&others.All(a=>!Root(a)),"Expired wreck retained");
            if(rounds>3){
                var sites=Ledger.Group(Ledger.Live.Where(o=>!o.borrowed));
                betweenRounds.Add(sites.Values.Sum());
                if(round==1)quiet=sites;
                if(round>1)Require(sites.SequenceEqual(quiet),"Per-site count drift inside a single voyage at round "+(round+1));
            }
        }
        f.EndGame();f.EndGame();Ledger.Flush();
        Require(!f.Playing&&f.Stage==null&&bank.All(m=>m.dead),"Stage or skin bank retained");
    }
}
