using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using Solar;
using UnityEngine;

// All mutations go through the real session, including peer Hello, Resume, Run and Frame.
static partial class Probe {
    static readonly Dictionary<string,string> issues=new();
    static readonly List<object> draws=new();
    static readonly List<object> actions=new();
    static int snapshots;
    static int checks;
    static void Need(bool valid,string why){if(!valid)throw new Exception(why);}
    static void Verify(bool valid,string kind,string detail){
        checks++;
        if(!valid)issues.TryAdd(kind,detail);
    }
    static string Token(int id)=>id>0?"P"+id:"B"+(-(long)id);
    static bool Has(string label,string code)=>label==code||label.StartsWith(code+" ",StringComparison.Ordinal);
    static Choice Row(Readout u,string key)=>u.items.Single(i=>i.key==key||i.key.StartsWith(key+":",StringComparison.Ordinal));
    static Choice Pick(Readout u,int id)=>Row(u,"pick:"+id);
    static Choice Promote(Readout u)=>u.items.Single(i=>i.key.Split(':')[0]=="appoint");
    static Readout Panel(Instruments ui,int tab){
        if(ui.View().tab!=tab)ui.Press("tab:"+tab);
        var u=ui.View();Need(u.tab==tab,"Cannot open tab "+tab);return u;
    }
    sealed class Match {
        public readonly GameSession host=new();
        readonly Dictionary<int,GameSession> peers=new();
        int connection=51;
        public Order last;
        public Match(string name,int hull){
            host.Begin(new Passage{name=name,design=hull,crew=3});
            host.Send=(k,msg)=>peers[k].Receive(0,msg);
        }
        public GameSession Join(string name,int ship=0,string ticket=null){
            int k=++connection;var g=peers[k]=new GameSession();
            g.Send=(_,msg)=>{
                if(msg[0]==Codec.Run){
                    last=Codec.Unpack<Order>(msg);
                    actions.Add(new{frame=host.State.frame,actor=g.Id,order=last});
                }
                host.Receive(k,msg);
            };
            g.Request(new Passage{name=name,join=ship,crew=3,design=host.Vessel.design,resume=ticket});
            Need(g.Id>1&&g.Self!=null,"No berth: "+g.Notice);return g;
        }
        public void Drop(GameSession former){
            int k=peers.Single(x=>x.Value==former).Key;
            host.Disconnect(k);peers.Remove(k);former.Disconnect(0);
        }
        public void Sync(int frames=3){
            for(int i=0;i<frames;i++)host.Tick();
            File.AppendAllText("state.jsonl",Codec.Print(host.State)+"\n");snapshots++;
            foreach(var g in peers.Values){
                Need(g.State.frame==host.State.frame,"Missed snapshot");
                Need(g.Self!=host.State.Player(g.Id),"Not a remote copy");
                foreach(var h in host.State.people){
                    var p=g.State.Player(h.id);
                    Need(p!=null&&p.name==h.name&&p.rank==h.rank&&p.ship==h.ship&&p.bot==h.bot&&
                         p.relief==h.relief&&p.hp==h.hp&&p.aboard==h.aboard,"Shared hand identity diverged");
                }
                foreach(var s in host.State.ships){
                    var t=g.State.Find(s.id);
                    Need(t!=null&&t.name==s.name&&t.design==s.design&&t.mode==s.mode&&t.leader==s.leader,"Hull divergence");
                }
            }
        }
    }
    static void Inspect(GameSession g,Readout u,string phase,params int[] markers){
        actions.Add(new{phase,actor=g.Id,u.ship,u.locked,u.foe,u.pick,rows=u.items.Select(o=>new{o.key,o.tone}).ToArray()});
        Screen.width=1260;Screen.height=780;
        var f=new Flight{Session=g,Info=u,Online=true};
        f.Stage=new OrbitalStage(f.Lens,g,u,-88,30,false);
        using var hud=new CanvasHud(f);
        GUI.Begin(0);hud.Paint();
        var texts=GUI.Ops.Where(o=>o.Kind=="text").ToArray();
        void Save(Op op,string role)=>draws.Add(new{phase,role,text=op.Text,font=op.Font,px=op.Size,width=op.Raw.width});
        var t=g.State.Find(u.locked);
        var own=texts.Single(o=>o.Text.EndsWith(" hold")&&!o.Scroll);
        Verify(Has(own.Text,Token(g.Id)),"own hand",own.Text);
        Verify(Has(u.label,"#"+g.Vessel.id),"own ship",u.label);
        Save(own,"own");
        if(t!=null){
            Verify(Has(u.target,"#"+t.id),"lock",u.target+" vs #"+t.id);
            Save(texts.Single(o=>!o.Scroll&&o.Text==u.target&&o.Size==24),"lock");
        }
        if(u.duel!=""){
            Verify(Has(u.duel,Token(u.foe)),"duel",u.duel+" vs "+Token(u.foe));
            Save(texts.Single(o=>!o.Scroll&&o.Text.StartsWith(u.duel,StringComparison.Ordinal)),"duel");
        }
        var rows=texts.Where(o=>o.Scroll).ToArray();
        Need(rows.Length==2*u.items.Count,"Tray recording changed");
        for(int i=0;i<u.items.Count;i++){
            var item=u.items[i];var k=item.key.Split(':');rows[i*2].Key=item.key;
            if(k[0]=="pick"){
                Verify(Has(item.text,Token(int.Parse(k[1]))),phase+" crew",item.key+" "+item.text);
                Save(rows[i*2],"crew");
            }else if(k[0]=="appoint"){
                Verify(Has(item.text,"Promote "+Token(u.pick)),"promotion",item.text+" for "+u.pick);
                Save(rows[i*2],"promote");
            }else if(k[0]=="target"&&g.State.Find(int.Parse(k[1]))!=null||k[0]=="command"||k[0]=="release"){
                string id="#"+k[1];
                Verify(item.text.Split(' ').Contains(id),"fleet",item.key+" "+item.text);
                Save(rows[i*2],"vessel row");
                if(k[0]=="command"){
                    if(t!=null&&item.sub!="To flagship")Verify(Has(item.sub,"#"+t.id),"fleet destination",item.sub);
                    Save(rows[i*2+1],"destination");
                }
            }else if(k[0]=="course"&&t!=null||k[0]=="board"&&item.text.StartsWith("Board ")){
                Verify(item.text.Split(' ').Contains("#"+t.id),"vessel action",item.text);
                Save(rows[i*2],"action");
            }else if((k[0]=="gun"||k[0]=="look")&&k.Length>1&&item.sub!="Free"&&item.sub!="YOU"){
                var post=k[0]=="gun"?Room.Gun:Room.Lookout;
                var occupant=g.State.people.Single(p=>p.ship==u.ship&&p.hp>0&&p.room==post&&p.slot==int.Parse(k[1]));
                Verify(Has(item.sub,Token(occupant.id)),"station",item.key+" "+item.sub);
                Save(rows[i*2+1],"station");
            }
        }
        if(markers.Length==0)return;
        // Record the actual screen-space placement, not a second layout pass. Labels
        // can be shifted off a fighter, but the pin must still hug that fighter.
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var deck=typeof(CanvasHud).GetField("deck",flags).GetValue(hud);
        var pins=(List<Placards.Pin>)typeof(Placards).GetField("placed",flags).GetValue(deck);
        var marked=new List<Op>();
        foreach(int id in markers){
            var p=g.State.Player(id);var ship=g.State.Find(World.On(p));
            Need(p.hp>0&&World.On(g.Self)==ship.id&&World.Layer(p)==World.Layer(g.Self),"Not on visible deck");
            var point=f.Lens.WorldToViewportPoint(StageKit.P(g.State.Position(p)+ship.Up()*2.12f));
            var feet=f.Lens.WorldToViewportPoint(StageKit.P(g.State.Position(p)));
            var current=pins.Where(pin=>!pin.repair&&pin.id==id).ToArray();
            Need(current.Length==1,phase+" missing or duplicate pin for "+Token(id)+"; visible: "+string.Join(",",pins.Select(q=>q.id)));
            var pin=current[0];var box=pin.box;
            Need(Math.Abs(pin.x-(point.x+feet.x)*Screen.width*.5f)<=.51f&&Math.Abs(pin.y-(2-point.y-feet.y)*Screen.height*.5f)<=.51f,
                 phase+" pin does not follow body for "+Token(id));
            var captions=texts.Where(o=>o.Owner=="PaintPin"&&Has(o.Text.TrimStart('›',' '),Token(id))).ToArray();
            Need(captions.Length==1,phase+" missing or duplicate health caption for "+Token(id)+"; visible: "+string.Join(",",texts.Where(o=>o.Owner=="PaintPin").Select(o=>o.Text)));
            var label=captions[0];
            Need(label.Text==pin.text&&Math.Abs(label.Raw.centre.x*GUI.Scale-(box.x+box.width*.5f+1))<.1f&&
                 Math.Abs(label.Raw.centre.y*GUI.Scale-(box.y+box.height*.5f))<.1f,"Wrong caption anchor for "+Token(id));
            Need(label.Full&&label.Text.EndsWith("  "+Math.Ceiling(p.hp)+" HP"),"Marker missing HP or clipped");
            Need(label.Text.StartsWith("› ")== (id==u.foe),"Wrong focus bracket");
            Need((label.Tint.g>.7f&&label.Tint.r>.9f)==(id==u.foe),"Focus does not follow actual foe");
            Need((label.Tint.r>.9f)==g.State.Opposed(g.Self,p),"Native allegiance wrong");
            Verify(Has(label.Text.TrimStart('›',' '),Token(id)),"marker",label.Text+" vs "+Token(id));
            Save(label,"marker");marked.Add(label);
        }
        Need(marked[0].Raw.Intersect(marked[1].Raw).area==0,"Separated fighters have overlapping nameplates");
        Verify(marked[0].Text!=marked[1].Text,"marker pair",marked[0].Text+" vs "+marked[1].Text);
        Console.WriteLine($"  {phase} foe={u.foe} pick={u.pick} {u.duel}; plates: {string.Join(" | ",marked.Select(o=>o.Text))}");
        File.AppendAllText("frames.jsonl",Codec.Print(new{world=g.State,ui=u,self=g.Id,markers,phase,native=marked.Select(o=>o.Text).ToArray()})+"\n");
    }
    static int Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;Console.OutputEncoding=new UTF8Encoding(false);
        Voyage("Rook",24,false);
        Voyage("Rook",24,true);
        Voyage(new string('W',18),2,false);
        Voyage(new string('帆',18),5,true);
        Voyage("Nightwatch-Corsai1",10,false);
        foreach(var item in issues)Console.WriteLine($"FAIL {item.Key}: {item.Value}");
        Console.WriteLine($"{checks} identity checks; {issues.Count} failing categories; {draws.Count} HUD strings");
        File.WriteAllText("report.json",Codec.Print(new{checks,issues,draws,snapshots,actions}));
        return issues.Count==0?0:1;
    }
}
