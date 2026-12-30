using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using static Check;

static class Tape
{
    public record Packet(int At, World World, Hand Viewer, Ship Boat, Readout Ui, bool Remote)
    {
        public bool Permit => Reacquire.Permit(Remote,World,Viewer,Boat,Ui);
        public object Thin() => new {
            at=At, frame=World.frame, permit=Permit,
            h=new {Viewer.id,Viewer.ship,Viewer.rank,Viewer.room,Viewer.slot,Viewer.x,Viewer.z},
            s=new {Boat.id,Boat.design,Boat.p,Boat.v,Boat.f,Boat.mode,Boat.wreck},
            ui=new {Ui.defending,Ui.foe,Ui.sightNote,Ui.tab}
        };
    }
    public static readonly List<Packet> Packets = new();
    public static void Observe(Link link)
    {
        Packets.Clear();
        link.Arrived += w => Packets.Add(new Packet(link.Now,w,link.Peer.Self,link.Peer.Vessel,link.Ui.View(),!link.Peer.Hosting));
    }
}

static class Program
{
    static readonly int[] Ramps = {120,200,250};
    static readonly JsonSerializerOptions Json = new() {IncludeFields=true};
    static int matched, frames, arrivals;
    static object Track(Motion.Sample[] samples, int hz, bool held)
    {
        var deck = new UnityDeck();
        var us = Ramps.Select(r => new Reacquire(r)).ToArray();
        var fs = Ramps.Select(r => new Reacquire(r)).ToArray();
        int k=0, stale=0, entered=0;
        var rows = new List<object>();
        float dt=1f/hz, follow=1-MathF.Exp(-19*dt);
        V flight=default;
        // 1/3000 s units match LongWire. Consume only the last arrival each display would see.
        for(int t=1500;t<22500;t+=3000/hz)
        {
            while(k+1<Tape.Packets.Count && Tape.Packets[k+1].At<=t) ++k;
            var pkt=Tape.Packets[k]; var s=pkt.Boat; var h=pkt.Viewer; int tick=pkt.World.frame;
            That(pkt.At<=t,"no welcome before display");
            if(t==1500) flight=deck.Root=s.p;
            var u0=deck.Root; var f0=flight;
            deck.Draw(s,h,dt,t>=9000);
            float af=V.Distance(flight,s.p)>62 ? 1 : 1-MathF.Exp(-26*dt);
            var goal=s.p+s.v*Math.Min(.09f,(t-pkt.At)/3000f);
            flight+=(goal-flight)*af;
            var reference=samples[(t-1500)/50];
            if(hz==60)
            {
                That(t==reference.Time && tick==reference.Frame && V.Distance(deck.Root,reference.Unity)<.001f &&
                     V.Distance(flight,reference.Flight)<.001f,"reference pose mismatch"); ++matched;
            }
            var shifts = new List<object>();
            for(int j=0;j<Ramps.Length;j++)
            {
                var u=us[j]; var f=fs[j];
                bool prior=u.Active;
                var a=u.Step(t/3d,tick,h,s,pkt.Permit,false,u0,deck.Mix,deck.Follow);
                var b=f.Step(t/3d,tick,h,s,pkt.Permit,false,f0,af,follow);
                That(u.Active==f.Active && u.Stale==f.Stale,"eligibility mismatch");
                if(!held || t<21000 || t>=21000+3*(Ramps[j]+100))
                    That(!u.Active && a.root.Length()+a.eye.Length()+b.root.Length()+b.eye.Length()==0,"out-of-window shift");
                if(j==1 && u.Stale) ++stale;
                if(!prior && u.Active) { That(t==21000,"false re-arm"); ++entered; }
                if(u.Active) shifts.Add(new {j,ur=a.root,ue=a.eye,edge=deck.Edge(a.root,a.eye),fr=b.root,fe=b.eye});
            }
            if(t>=17400) rows.Add(new {t,k,host=reference.Host,ur=deck.Root,ue=deck.Eye,edge=deck.Edge(default,default),fr=flight,shifts});
            ++frames;
        }
        That(held ? entered==Ramps.Length && stale>0 : entered==0 && stale==0,
             $"{hz} Hz held={held}, armed={entered}, stale={stale}");
        return new {hz,rows};
    }

    static Motion.Sample[] Run(Profile p, StreamWriter file, Motion.Sample[] control)
    {
        var samples=Motion.Sail(p,out _,control);
        bool held=p.GapMs>=0;
        var tracks=new[]{30,60,120}.Select(hz=>Track(samples,hz,held)).ToArray();
        arrivals+=Tape.Packets.Count;
        var packets=Tape.Packets.TakeWhile(x=>x.At<22500).Select(x=>x.Thin());
        file.WriteLine(JsonSerializer.Serialize(new {rtt=p.Rtt,seed=p.Seed,held,ramps=Ramps,packets,tracks},Json));
        return samples;
    }

    static int Main(string[] args)
    {
        try
        {
            var vectors=new List<object>();
            var boundaries=Contracts.Boundaries(vectors);
            var interlocks=Contracts.Interlocks(vectors);
            File.WriteAllText(Path.Combine(args[0],"vectors.json"),JsonSerializer.Serialize(vectors,Json));
            var gunnery=Gunnery.Replay(args.Contains("--quick"));
            using var file=File.CreateText(Path.Combine(args[0],"matrix.jsonl"));
            int pairs=0;
            foreach(int rtt in new[]{0,60,140,300})
            foreach(int seed in new[]{34,73,101,127,251,503,757,997})
            {
                if(rtt==0 && seed!=34 || args.Contains("--quick") && (rtt!=300 || seed!=34)) continue;
                var p=new Profile(rtt,seed);
                var clean=Run(p,file,null);
                Run(p with {GapMs=6000},file,clean);
                ++pairs;
            }
            File.WriteAllText(Path.Combine(args[0],"checks.json"),JsonSerializer.Serialize(new {pairs,matched,frames,arrivals,boundaries,interlocks,gunnery},Json));
            Console.WriteLine($"{pairs} pairs; {arrivals} snapshots; {matched} LongWire pose matches; {frames} displays; {interlocks.Length} guards before + during");
            return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
