// Offline command trace. No injected bolts, synthetic hits, reflection, game host, or saves.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Solar;

class CrestTrace {
    static readonly HashSet<Area> patched = new HashSet<Area>();
    static float[] XYZ(V v) => new[] {v.x,v.y,v.z};
    static V At(Ship s,V v) => s.At(v.x,v.y,v.z);
    static float[] Local(Ship s,V point) {
        var p=point-s.p;
        return new[] {V.Dot(s.Right(),p),V.Dot(s.Up(),p),V.Dot(s.f,p)};
    }
    static V Read(JsonElement item, string field="center") {
        var a=item.GetProperty(field);
        return new V(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
    }
    static void Require(bool ok,string label) { if (!ok) throw new InvalidOperationException(label); }

    static object Patch(World w,Breach b) {
        var room=b.zone==Area.Keel?Room.Underbelly:Room.Deck;
        Require(w.Act(2,new Order{op="room",n=(int)room}) && w.Act(2,new Order{op="patch",n=b.id}),"repair command");
        var hand=w.Player(2);int start=w.frame;
        while(b.worker==0 && w.frame-start<120) w.Step();
        var station=new V(hand.x, room==Room.Deck?2.1f:-5,hand.z);
        int walk=w.frame-start;
        while(w.holes.Contains(b) && w.frame-start<700) w.Step();
        return new {station=XYZ(station),walk,active=start+walk,end=w.frame,elapsed=w.frame-start,restored=!w.holes.Contains(b)};
    }

    // Station is target relative to shooter for normal locks. For an explicitly trimmed
    // shot, place the shooter relative to the target so individual curtains can be reached.
    static void Fire(int design,string label,V station,Room room,int slot,int kind,Area zone,V? goal=null,
                     int delay=0,int trimX=0,int trimY=0,int facing=0) {
        var w=new World();var s=w.Launch(1,"A",design);var t=w.Launch(2,"B",design);
        if(goal==null) {
            s.p=Orbit.Point(0);t.p=At(s,station);t.f=t.f.Plane(t.Up()).Unit();
            if(facing!=0) t.f=s.Right().Plane(t.Up()).Unit()*(-Math.Sign(station.x)*facing);
        } else {
            t.p=Orbit.Point(0);s.p=At(t,station);s.f=(At(t,goal.Value)-s.p).Plane(s.Up()).Unit();
        }
        for(int i=0;i<delay;i++) w.Step();
        if(room!=Room.Helm) Require(w.Act(1,new Order{op="room",n=(int)room,m=slot}),"station");
        V mount=room==Room.Lookout?World.Seat(room,slot):World.Muzzle(design,slot);
        V from=At(s,mount), aim=World.Aim(t,(int)zone), diff=aim-from;
        V across=V.Cross(s.Up(),diff).Unit(), flat=V.Cross(across,s.Up());
        var trim=default(V);
        if(goal!=null) {
            V ray=At(t,goal.Value)-from;
            trim=(ray*(V.Dot(diff,flat)/V.Dot(ray,flat))-diff)/(.22f*diff.Length());
        }
        float x=V.Dot(trim,across)+trimX, y=V.Dot(trim,s.Up())+trimY;
        Require(Math.Abs(x)<=1 && Math.Abs(y)<=1, label+" outside trim");
        bool fired=w.Act(1,new Order{op=room==Room.Helm?"special":"fire",n=t.id,m=(int)zone,k=kind,x=x,y=y});
        if(!fired && label=="edge") {
            // Deliberate trim beyond traverse: a rejected shot must neither launch nor count as clear.
            Require(w.shots.Count==0 && (x!=0 || y!=0) && World.InBatteryArc(s,mount,diff),"unexpected refusal");
            Console.WriteLine(JsonSerializer.Serialize(new {design,label="refused",slot,x,y}));
            return;
        }
        Require(fired,$"{label} refused {design}/{slot} d={diff.x},{diff.y},{diff.z} trim={x},{y}");
        var bolt=w.shots.Single();
        var signal=w.events.Last();
        Require(signal.ship==s.id && signal.who==1 && signal.frame==w.frame && signal.victim==0 &&
                V.Distance(bolt.p,from)<.0001f && V.Distance(bolt.p,signal.at)<.0001f,"flash/shot mismatch");
        var flash=new {signal.ship,signal.kind,signal.text,signal.frame,at=Local(s,signal.at)};
        var launch=Local(s,from+bolt.v);float launchLife=bolt.life;
        var target=Local(s,t.p);var sight=Local(s,aim);var lockAt=Local(t,aim);
        var up=Local(t,t.p+s.Up());
        var own=new List<float[]>();var rival=new List<float[]>();
        do {
            own.Add(Local(s,bolt.p));rival.Add(Local(t,bolt.p));
            if(w.shots.Count==0) break;
            Require(w.frame-delay<180,"shot still live beyond longest fuse");
            w.Step();
        } while(true);
        var b=w.holes.SingleOrDefault();
        // The gunner receipt is distinct from the victim's wound event (also
        // called "impact" for a drive). Never infer registration from an FX card.
        var receipt=w.events.Single(e=>e.frame==w.frame && e.ship==s.id && e.who==1 &&
            (e.kind=="impact" || e.kind=="miss" || e.kind=="flare"));
        Require(receipt.kind==(b==null?"miss":"impact") && V.Distance(receipt.at,bolt.p)<.001f,
                $"{design}/{label}: terminal receipt disagrees with bolt or wound");
        object hit=null;
        if(b!=null) {
            Require(b.ship==t.id && V.Distance(At(t,b.at),bolt.p)<.001f, "impact location");
            var patch=label=="scan" || (label!="grid" && patched.Add(b.zone)) ? Patch(w,b) : null;
            hit=new {area=b.zone.ToString(),at=XYZ(b.at),outlet=XYZ(b.outlet),b.loss,patch};
        }
        Console.WriteLine(JsonSerializer.Serialize(new {design,label,room=room.ToString(),slot,kind,dial=zone.ToString(),
            mount=XYZ(mount),target,sight,lockAt,up,x,y,delay,launch,launchLife,own,rival,hit,
            boltId=bolt.id,flash,receipt=receipt.kind,terminalFrame=receipt.frame,
            goal=goal.HasValue?XYZ(goal.Value):null}));
    }

    static void Walk(int id,int side) {
        var w=new World();w.Launch(1,"Captain",id);
        Require(w.Act(1,new Order{op="room",n=(int)Room.Deck}),"deck");
        // Two metres to port or starboard, then straight forward to the walk stop.
        for(int i=0;i<90;i++) {
            Require(w.Act(1,new Order{op="move",x=i<10?side:0,z=i<10?0:1}),"walk");
            w.Step();
        }
        var p=w.Player(1);
        Console.WriteLine(JsonSerializer.Serialize(new {design=id,label="deck",point=XYZ(new V(p.x,2.1f,p.z))}));
    }
    static void Main(string[] args) {
        using var file=JsonDocument.Parse(System.IO.File.ReadAllBytes(args[0]));
        foreach(int id in new[]{2,5,10,24}) {
            patched.Clear();var data=file.RootElement.GetProperty(id.ToString("00"));
            Walk(id,-1);Walk(id,1);
            foreach(int dx in new[]{-1,0,1}) foreach(int dz in new[]{-1,0,1}) {
                if(dx==0 && dz==0) continue;
                var target=new V(65*dx,0,65*dz);
                foreach(Area area in Enum.GetValues(typeof(Area))) {
                    Fire(id,"lock",target,Room.Helm,-1,4,area);
                    for(int post=0;post<4;post++) Fire(id,"lock",target,Room.Lookout,post,2,area);
                    if(dx==0) continue;
                    for(int slot=dx<0?0:1;slot<8;slot+=2)
                        for(int k=0;k<4;k++) Fire(id,"lock",target,Room.Gun,slot,k,area);
                }
            }
            // Crossing the T: the gun faces the target's decorated end. Centre the
            // receiver first on the shooter's hull, then directly across from the gun.
            foreach(int end in new[]{1,-1}) {
                if((end<0 && id!=10 && id!=24) || (end>0 && id==24)) continue;
                for(int slot=0;slot<8;slot++) {
                    V muzzle=World.Muzzle(id,slot);
                    foreach(float z in new[]{0f,muzzle.z}) foreach(Area dial in Enum.GetValues(typeof(Area)))
                        for(int k=0;k<4;k++) Fire(id,end==1?"cross_Bow":"cross_Stern",
                            new V(Math.Sign(muzzle.x)*65,0,z),Room.Gun,slot,k,dial,facing:end);
                }
            }
            // Exercise a legal edge-of-arc lock with every extreme of the player's lead controls.
            for(int slot=0;slot<8;slot++) foreach(int fore in new[]{-1,1}) {
                var mount=World.Muzzle(id,slot);
                var target=mount+new V(Math.Sign(mount.x)*8,0,65*fore);
                for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++)
                    Fire(id,"edge",target,Room.Gun,slot,3,Area.Hull,trimX:x,trimY:y);
            }
            // Real bow wounds which send the drone to opposite ends of the foremost repair row.
            // Vary the start clock by a whole job (18 s) to cover independent scanner phases.
            foreach(int side in new[]{-1,1}) for(int tick=0;tick<8*60*30;tick+=540)
                Fire(id,"scan",new V(side*65,0,-65),Room.Helm,-1,4,Area.Bow,delay:tick);
            foreach(var a in data.GetProperty("sails").EnumerateArray()) {
                V p=Read(a), n=Read(a,"direction");string name=a.GetProperty("mesh").GetString();
                var dial=Enum.Parse<Area>(a.GetProperty("group").GetString());
                // The lower wings face the bilge. Approach from below; the Afterimage front is sheltered.
                if(a.GetProperty("layer").GetString()=="lower") { n=new V(Math.Sign(p.x),-.8f,0).Unit();dial=Area.Hull; }
                else n=new V(n.x,n.y*.4f,n.z).Unit()*(name=="Curtain_Afterimage"?-1:1);
                Fire(id,name,p+n*96,Room.Helm,-1,4,dial,p);
            }
            foreach(var bank in data.GetProperty("drives").EnumerateArray()) {
                V p=Read(bank);Fire(id,"mouth",p-new V(0,0,56),Room.Helm,-1,4,Area.Drive,p);
                if(bank.TryGetProperty("slats",out var slats)) foreach(var slit in slats.EnumerateArray()) {
                    V q=Read(slit);Fire(id,"slit",q-new V(0,0,56),Room.Helm,-1,4,Area.Drive,q);
                }
            }
            // Deliberate raking fire. Keep these separate from untrimmed locks in the report.
            foreach(int side in new[]{1,-1}) {
                if((side<0 && id!=10 && id!=24) || (side>0 && id==24)) continue;
                for(int i=-8;i<=8;i++) for(int j=-2;j<=11;j++) {
                    V point=new V(i*.5f,j,side*21);
                    Fire(id,"grid",new V(0,0,side*110),Room.Helm,-1,4,side>0?Area.Bow:Area.Stern,point);
                }
            }
        }
    }
}
