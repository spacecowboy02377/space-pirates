using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using Solar;
using UnityEngine;

static class Audit {
    static readonly (int w,int h)[] sizes={(800,600),(1024,768),(1260,780),(1280,720),(1280,800),
        (1366,768),(1920,1080),(2560,1080),(1280,1024),(1080,1920)};
    static readonly Dictionary<string,int> problems=new(),panels=new(),views=new(),actions=new();
    static readonly Dictionary<string,object> examples=new();
    static readonly Dictionary<string,int> byPanel=new(),byView=new(),byControl=new();
    static readonly HashSet<string> flags=new();
    static string id,view,scenario;
    static int frames,centres,hiddenCentres,checks,buttons,reach,failedFrames,scenes;
    static readonly Dictionary<string,float> minButtonPx=new(),minFontPx=new();
    static StreamWriter output;
    static readonly JsonSerializerOptions json=new(){DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull};
    static void Inc(Dictionary<string,int> map,string name)=>map[name]=map.GetValueOrDefault(name)+1;
    static void Test(bool pass,string code,Op a=null,Op b=null,string detail=null){
        checks++;if(pass)return;
        if(flags.Add(code))Inc(problems,code);
        string category=code+":"+(a?.Key??a?.Owner)+":"+(b?.Key??b?.Owner);
        if(a?.Kind=="button"||b?.Kind=="button")Inc(byControl,category);
        examples.TryAdd(category,new{id,code,detail,first=a?.Pack(),second=b?.Pack(),
              intersection=a!=null&&b!=null?a.Visible.Intersect(b.Visible).Coords():null});
    }
    static bool Overlap(Op a,Op b){var r=a.Visible.Intersect(b.Visible);return r.width>.01f&&r.height>.01f;}
    static bool Backplate(Op o)=>o.Kind=="fill"&&o.Tint.a>=.7f&&o.Raw.width>=90&&o.Raw.height>=20;
    static bool Placard(Op o)=>o.Owner is "PaintPin" or "PaintBeacon"||o.Owner.StartsWith("<PaintPin>",StringComparison.Ordinal);
    static bool Projected(Op o)=>o.Owner=="Tag"||o.Owner=="Marker"||Placard(o);
    static readonly Dictionary<string,int> coverage=new();
    static readonly Dial dial=new();
    static object CheckPressure(Flight f){
        var hand=f.Session.Self;var ship=f.Session.State.Find(World.On(hand));
        dial.Paint(f.Session);
        bool cabin=hand.room==Room.Cabin;
        Test(dial.Inside==cabin&&dial.Visible==(cabin&&!ship.Lost()),"manometer-visibility");
        if(!dial.Visible)return null;
        Inc(coverage,dial.Alarm?"lowCabin":"normalCabin");
        if(hand.aboard!=0)Inc(coverage,"foreignCabin");
        Test(Math.Abs(dial.Degrees-(125-2.5f*Math.Clamp(ship.pressure,0,100)))<.001f,"manometer-needle");
        Test(dial.Alarm==(ship.pressure<=28),"manometer-alarm");
        return new{ship.id,ship.pressure,dial.Alarm,dial.Degrees};
    }
    static void Deck(Flight f,Op[] pins,Op[] layers){
        var u=f.Info;var self=f.Session.Self;var world=f.Session.State;
        bool eligible=!u.recovering&&(u.defending||self.room is Room.Deck or Room.Boarding or Room.Cabin or Room.Underbelly);
        var deck=GUI.Ops.Where(Placard).ToArray();
        var captions=pins.Where(Placard).ToArray();
        // Both the self chevron and the other labels draw in screen pixels.
        var beacon=deck.Where(o=>o.Owner=="PaintBeacon").ToArray();
        if(beacon.Length!=0){
            Inc(coverage,u.tab==0?"beacon":"beaconWithTray");
            var ink=beacon.Where(o=>o.Kind=="fill"&&o.Tint.r<.5f&&o.Tint.g>.985f&&o.Tint.b>.93f).ToArray();
            Test(beacon.Length==9&&ink.Length==4,"incomplete-self-marker");
            Test(beacon.All(b=>deck.All(p=>p.Owner=="PaintBeacon"||!Overlap(p,b))),"self-marker-vs-pin");
            Test(self.hp>0&&world.people.Any(h=>h!=self&&h.hp>0&&World.On(h)==World.On(self)&&World.Layer(h)==World.Layer(self)),"orphan-self-marker");
            if(ink.Length==4){
                var tip=ink.OrderBy(o=>o.Raw.width).First().Raw.centre;
                var foot=world.Position(self);var hat=foot+world.Find(World.On(self)).Up()*2.12f;
                bool Near(Vector3 pixel)=>Math.Abs(tip.x*GUI.Scale-pixel.x*Screen.width)<1.1f&&
                    Math.Abs(tip.y*GUI.Scale-(1-pixel.y)*Screen.height)<6;
                Test(Near(f.Lens.WorldToViewportPoint(new Vector3(hat)))||Near(f.Lens.WorldToViewportPoint(new Vector3(foot))),"detached-self-marker",ink[0]);
            }
        }
        if(u.tab!=0){
            // Hull/market projections still disappear. Deck ink stays live beside
            // an open panel, but none of it may paint through the tray.
            var tray=layers.Single(o=>o.Owner=="Tray");
            Test(GUI.Ops.Where(Projected).All(o=>eligible&&Placard(o)&&!Overlap(o,tray)),"world-marker-through-tray");
        }
        Test(eligible||deck.Length==0,"placard-wrong-room");
        if(deck.Length!=0)Inc(coverage,u.tab==0?"deck":"deckWithTray");
        foreach(var op in deck){
            Test(op.Full&&op.Raw.area>0,"placard-offscreen",op);
            var obstruction=GUI.Ops.FirstOrDefault(o=>!Placard(o)&&Overlap(op,o));
            Test(obstruction==null,"placard-vs-hud",op,obstruction);
        }
        var crew=world.people.Where(h=>h!=self&&h.hp>0&&World.On(h)==World.On(self)&&World.Layer(h)==World.Layer(self));
        string Title(Hand h)=>(h.id==u.foe?"› ":"")+Callsigns.Pirate(h,16)+"  "+Math.Ceiling(h.hp)+" HP";
        foreach(var op in captions.Where(o=>o.Text.EndsWith(" HP",StringComparison.Ordinal)))
            Test(crew.Count(h=>Title(h)==op.Text)==1,"placard-identity",op);
        bool FocusStroke(Op o){
            float x=o.Raw.width*GUI.Scale,y=o.Raw.height*GUI.Scale;
            return o.Owner=="PaintPin"&&o.Kind=="fill"&&o.Tint.r==.99f&&o.Tint.g==.78f&&o.Tint.b==.44f&&
                (Math.Abs(x-8)<.01f&&Math.Abs(y-2)<.01f||Math.Abs(x-2)<.01f&&Math.Abs(y-8)<.01f);
        }
        var corners=deck.Where(FocusStroke).ToArray();
        if(scenario is "boarding" or "boarding-return" or "defend"){
            var foe=world.Player(101);string title="› P101 "+foe.name+"  "+Math.Ceiling(foe.hp)+" HP";
            Test(foe.id==u.foe&&captions.Count(o=>o.Text==title&&o.Size==14)==1,"missing-deck-lock",detail:title);
            Test(corners.Length==8,"missing-lock-corners");
            if(corners.Length==8){
                var feet=world.Position(foe);var head=feet+world.Find(World.On(foe)).Up()*2.12f;
                var a=f.Lens.WorldToViewportPoint(new Vector3(feet));var b=f.Lens.WorldToViewportPoint(new Vector3(head));
                var pivot=new Vector2((a.x+b.x)*.5f*Screen.width/GUI.Scale,(1-(a.y+b.y)*.5f)*Screen.height/GUI.Scale);
                Test(corners.Count(o=>o.Raw.right<pivot.x)==4&&corners.Count(o=>o.Raw.x>pivot.x)==4&&
                    corners.Count(o=>o.Raw.bottom<pivot.y)==4&&corners.Count(o=>o.Raw.y>pivot.y)==4,"lock-not-on-defender",corners[0]);
            }
            Inc(coverage,u.tab==0?"focus":"focusWithTray");
        }else if(!crew.Any(h=>h.id==u.foe)){
            Test(!corners.Any()&&!captions.Any(o=>o.Text.StartsWith("› ",StringComparison.Ordinal)),"ghost-deck-lock");
        }
        if(scenario is "deploy" or "nanites"){
            string status=scenario=="deploy"?"DEPLOYING":"FILLING  "+Math.Ceiling((world.holes.Single(b=>b.done>0).done-world.frame)*World.Dt)+" s";
            Test(captions.Count(o=>o.Text==status)==1,"missing-repair-placard",detail:status);
            Inc(coverage,scenario);
        }
    }
    static void Collisions(Flight f){
        var all=GUI.Ops;
        var layers=all.Where(o=>!o.Scroll&&Backplate(o)&&o.Owner!="Button"&&!Projected(o)).ToArray();
        var labels=all.Where(o=>!o.Scroll&&o.Kind=="text"&&!string.IsNullOrEmpty(o.Text)).ToArray();
        var pins=labels.Where(Projected).ToArray();
        var sights=all.Where(o=>o.Owner=="Tag"&&o.Kind=="fill"&&Math.Min(o.Raw.width,o.Raw.height)<=2).ToArray();
        foreach(var op in all){
            Test(op.Raw.Coords().All(float.IsFinite)&&op.Raw.width>=0&&op.Raw.height>=0,"bad-geometry",op);
            if(!op.Scroll&&op.Kind=="text"&&op.Text!="")Test(op.Full,"text-offscreen",op);
            if(sights.Contains(op))Test(op.Full,"trim-offscreen",op);
            if(op.Full&&op.Kind=="button")minButtonPx[view]=Math.Min(minButtonPx.GetValueOrDefault(view,float.MaxValue),GUI.Scale*Math.Min(op.Raw.width,op.Raw.height));
            Test(op.DrawScale==(Placard(op)?1:GUI.Scale),"draw-scale",op);
            if(op.Full&&op.Kind=="text"&&op.Text!="")minFontPx[view]=Math.Min(minFontPx.GetValueOrDefault(view,float.MaxValue),op.DrawScale*op.Size);
        }
        for(int i=0;i<all.Count;i++){
            var a=all[i];if(a.Kind!="button"||a.Visible.area==0)continue;
            for(int j=i+1;j<all.Count;j++){
                var b=all[j];if(b.Visible.area==0||!Overlap(a,b))continue;
                if(b.Kind=="button")Test(false,"button-overlap",a,b);
                else if(b.Kind=="fill"&&b.Tint.a>=.7f)Test(false,"paint-over-button",a,b);
                else if(b.Kind=="text"&&b.Text!="")Test(false,"text-over-button",a,b);
            }
        }
        // Rects, not estimated glyph widths. Compare independent layers only:
        // e.g. never count a gauge's two aligned labels or a label on its own fill.
        foreach(var pin in pins){
            foreach(var layer in layers)Test(!Overlap(pin,layer),"projection-vs-"+layer.Owner,pin,layer);
            foreach(var text in labels.Where(o=>o.Owner=="Sail"&&(o.Text==f.Toast||o.Text.Contains(" RDS ")||o.Text.Contains(" HP  /  "))))
                Test(!Overlap(pin,text),"projection-vs-readout",pin,text);
        }
        // A later tab can hide the lock just as the range plaque can cover an earlier button.
        foreach(var pin in pins.Concat(sights)){
            foreach(var b in all.Skip(all.IndexOf(pin)+1).Where(o=>o.Kind=="button"))
                Test(!Overlap(pin,b),"button-over-projection",pin,b);
        }
        foreach(var sight in sights)foreach(var layer in layers)
            Test(!Overlap(sight,layer),"trim-vs-"+layer.Owner,sight,layer);
        foreach(var sight in sights)foreach(var plate in labels.Where(o=>o.Owner=="Tag"&&o.Text!="◇"||o.Text==f.Toast))
            Test(!Overlap(sight,plate),"trim-vs-caption",sight,plate);
        for(int i=0;i<pins.Length;i++)for(int j=i+1;j<pins.Length;j++)
            Test(!Overlap(pins[i],pins[j]),"projection-pair",pins[i],pins[j]);
        for(int i=0;i<layers.Length;i++)for(int j=i+1;j<layers.Length;j++)
            Test(!Overlap(layers[i],layers[j]),"panel-pair",layers[i],layers[j]);
        var u=f.Info;
        foreach(string value in new[]{u.target,u.tip,u.warning,u.advice,u.activity,u.tab!=0?u.heading:""})
            if(!string.IsNullOrEmpty(value))Test(labels.Any(o=>o.Text==value),"vanished-readout",detail:value);
        Test(labels.Any(o=>o.Owner=="Radar")==(!f.Session.Vessel.Lost()&&f.Session.Self.room!=Room.Market),"radar-presence");
        Deck(f,pins,layers);
        Test(labels.Count(o=>o.Text=="LOCK   /   "+u.bearingLabel.ToUpperInvariant())==1,"bearing-card");
        var home=f.Session.Vessel;
        Test(labels.Count(o=>o.Text==Math.Ceiling(home.air)+"%  "+Math.Ceiling(home.pressure)+" kPa")==1,"home-pressure");
        if(u.defending&&u.tab==0)Test(!pins.Any(o=>o.Owner=="Tag"),"defence-hull-tag");
        if(!u.defending&&u.tab==0&&!f.Session.Vessel.Lost()&&f.Session.Self.hp>0&&f.Session.Self.room is Room.Helm or Room.Gun or Room.Lookout)
        {
            string expected=u.sightNote;
            if(expected==""){
                var aim=f.Stage.Tracked(u,f.Session.Self.room is Room.Gun or Room.Lookout);
                var p=f.Lens.WorldToViewportPoint(aim);
                float w=Screen.width/GUI.Scale,h=Screen.height/GUI.Scale;
                float x=p.x*w,y=(1-p.y)*h;
                expected="◇";
                if(p.z<=f.Lens.nearClipPlane||p.z>=f.Lens.farClipPlane||x<=56||x>=w-56||y<=185||y>=h-235){
                    var d=f.Lens.transform.InverseTransformPoint(aim);
                    expected=d.x*d.x+d.y*d.y<.0001f?"▶":Math.Abs(d.x)>=Math.Abs(d.y)?(d.x<0?"◀":"▶"):(d.y>0?"▲":"▼");
                    Test(sights.Length==0,"reticle-without-lock");
                }
            }
            Test(pins.Count(o=>o.Owner=="Tag"&&o.Text==expected)==1,"missing-sight",detail:expected);
            var tag=pins.Where(o=>o.Owner=="Tag").ToArray();
            if(expected!="◇"){
                Inc(coverage,u.sightNote!=""?"parked":"edge");
                Test(tag.Length==1&&sights.Length==0,"extra-parked-or-edge-sight");
            }else if(f.Session.Self.room is Room.Gun or Room.Lookout){
                string caption=(u.sightWarning!=""?u.sightWarning+" / ":u.verticalSight?"Vertical / ":"")+u.sightMetres;
                Test(tag.Length==2&&tag.Count(o=>o.Text==caption)==1,"precision-caption",detail:caption);
                bool ready=u.sightWarning=="";
                Inc(coverage,ready?"liveStation":"blockedStation");
                Test(sights.Length==(ready?2:0),"station-cue");
            }
        }
    }
    static void Probe(Flight f,CanvasHud hud,HashSet<int> visited){
        var u=f.Info;var choices=u.items.Where(c=>!string.IsNullOrEmpty(c.key)).ToArray();
        int row=0;var top=new List<string>();
        foreach(var b in GUI.Ops.Where(o=>o.Kind=="button")){
            buttons++;
            if(b.Scroll){
                if(row>=choices.Length)throw new Exception("surplus tray row: "+id);
                b.Key=choices[row].key;Test(choices[row].text==b.Text,"row-label",b);row++;
            }else Test(b.Full,"button-offscreen",b);
            if(!b.Full||b.Visible.area==0)continue;
            GUI.Begin(GUI.Offset,b.Raw.centre);hud.Paint();centres++;
            Test(GUI.Pressed.Count==1,"center-not-unique",b,detail:string.Join(";",GUI.Pressed));
            var key=GUI.Pressed.FirstOrDefault()??"";
            if(b.Scroll){Test(key==b.Key,"row-action",b,detail:key);visited.Add(row-1);}
            else if(b.Text=="Space   "+u.primary){
                Test(key.StartsWith("primary:",StringComparison.Ordinal),"unbound-primary",b,detail:key);
                if(u.tab==3)Test(choices.Count(c=>c.text==u.primary&&c.sub=="Space"&&c.key==key)==1,"different-panel-trigger",b);
                b.Key=key;top.Add("primary");
            }else {b.Key=key;top.Add(key);}
            Inc(actions,key);
            // F2 hides both the ink and the hit area. Replaying the same centre
            // must never leak a command through a hidden HUD.
            f.Hidden=true;GUI.Begin(GUI.Offset,b.Raw.centre);hud.Paint();hiddenCentres++;
            Test(GUI.Pressed.Count==0,"hidden-action",b);f.Hidden=false;
        }
        Test(row==choices.Length,"missing-row");
        var fixedKeys=new List<string>{"next","primary","secondary","sector","helm","cabin","deck","gun","look","belly"};
        fixedKeys.AddRange(Enumerable.Range(1,7).Select(i=>"tab:"+i));
        var vessel=f.Session.Vessel;var helm=f.Session.Self;
        bool course=World.Helm(helm,vessel)&&!helm.exiled&&(vessel.leader==0||vessel.order==0)&&!u.spent&&
            (vessel.nav==u.locked||f.Session.State.Destination(vessel,u.locked,out _,out _));
        Test(u.canPilot==course,"pilot-permission");
        if(course)fixedKeys.Add("course:"+u.locked+":"+vessel.id+":"+(vessel.nav==u.locked?1:0));
        if(u.tab!=0)fixedKeys.Add("tab:0");
        bool recovering=helm.exiled||helm.hp<=0||vessel.Lost();
        Test(u.recovering==recovering,"recovery-flag");
        if(recovering){
            fixedKeys.Clear();
            Test(u.tab==0&&choices.Length==0&&!course,"recovery-commands");
            if(vessel.Lost()&&!helm.exiled&&vessel.wreck<=25)fixedKeys.Add("relaunch");
        }
        Test(top.OrderBy(x=>x).SequenceEqual(fixedKeys.OrderBy(x=>x)),"fixed-actions",detail:string.Join(",",top));
    }
    public static void Capture(Flight f,string name,int panel,float yaw,float pitch,bool focus){
        scenario=name;scenes++;
        foreach(var (w,h) in sizes){
            Screen.width=w;Screen.height=h;view=w+"x"+h;var u=f.Info;
            // DuelFrame uses the current aspect, including when a tray is open.
            f.Stage=new OrbitalStage(f.Lens,f.Session,u,yaw,pitch,focus);
            using var hud=new CanvasHud(f);var visited=new HashSet<int>();
            f.Hidden=true;GUI.Begin(0);hud.Paint();f.Hidden=false;
            if(GUI.Ops.Count>0)throw new Exception("F2 still paints: "+name+"/"+view);
            float offset=0;int page=0;
            while(true){
                flags.Clear();id=$"{name}/{panel}/{view}/{page}";
                GUI.Begin(offset);hud.Paint();
                Test(Math.Abs(GUI.Scale-Math.Min(w/1260f,h/780f))<.0001f&&GUI.matrix.scale==1,"gui-scale");
                Probe(f,hud,visited);Collisions(f);var meter=CheckPressure(f);
                bool last=GUI.Offset>=GUI.MaxOffset;
                if(last){int expected=u.items.Count(c=>c.key!="");reach+=expected;
                    Test(visited.Count==expected,"unreachable-row",detail:visited.Count+"/"+expected);}
                Inc(panels,u.heading);Inc(views,view);frames++;
                if(flags.Count>0){failedFrames++;Inc(byPanel,u.heading);Inc(byView,view);}
                output.WriteLine(JsonSerializer.Serialize(new{id,scenario,view,panel,yaw,pitch,focus,
                    f.Session.Vessel.design,room=f.Session.Self.room.ToString(),u.target,u.warning,u.activity,u.advice,u.locked,
                    u.bearingLabel,u.sightNote,u.sightWarning,u.sightMetres,u.foe,u.primary,u.secondary,u.tip,f.Toast,
                    trim=new[]{f.Trim.x,f.Trim.y},scale=GUI.Scale,offset=GUI.Offset,maxOffset=GUI.MaxOffset,
                    meter,problems=flags,ops=GUI.Ops.Select(o=>o.Pack())},json));
                if(last)break;
                if(++page>100||GUI.Page<=40)throw new Exception("invalid scroll range "+id);
                offset=Math.Min(GUI.MaxOffset,GUI.Offset+GUI.Page-40);
            }
        }
    }
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using(output=new StreamWriter(new GZipStream(File.Create("draws.jsonl.gz"),CompressionLevel.Fastest)))Scenarios.Run();
        dial.Dispose();
        foreach(var key in new[]{"lowCabin","normalCabin","foreignCabin","focus","focusWithTray","deploy","nanites","parked","liveStation","blockedStation","edge"})
            if(coverage.GetValueOrDefault(key)<sizes.Length)throw new Exception("missing coverage: "+key);
        var report=new{scenes,frames,centres,hiddenCentres,checks,buttons,trayRows=reach,coverage,failedFrames,problems,byPanel,byView,byControl,views,panels,minButtonPx,minFontPx,actions,examples};
        File.WriteAllText("summary.json",JsonSerializer.Serialize(report,json));
    }
}
