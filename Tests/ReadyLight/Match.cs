using Solar;
using static Assure;

// GameSession's own welcome, compressed frames and refusals. Orders are not acknowledgements.
sealed class Match : IDisposable {
    public readonly GameSession Host=new();
    public readonly Display Captain,Rival;
    public Ship S=>Host.Vessel;
    public World W=>Host.State;
    public Ship Enemy=>W.Find(Rival.G.Vessel.id);
    public Hand Actor(Display view)=>W.Player(view.G.Id);
    readonly Dictionary<int,Display> clients=new();
    readonly Queue<(int frame,byte[] packet)> backlog=new();
    readonly Action<int,byte[]> deliver;
    int held;
    public readonly List<object> History=new();
    int peer;
    public Match(int crew=3) {
        var passage=new Passage{name="Gale",design=2,crew=crew,raid=false};
        Host.Begin(passage);
        Captain=new Display(Host,new Direct(Host,passage,"memory",Direct.Port,"only-in-lab"));
        deliver=Host.Send;
        Host.Send=(id,bytes)=>{
            if(held!=0 && id==held) {
                Need(bytes[0]==Codec.Frame,"non-frame during passive hold");
                backlog.Enqueue((W.frame,bytes));return;
            }
            deliver(id,bytes);
            if(!clients.TryGetValue(id,out var view))return; // immediate welcome during constructor
            if(bytes[0]==Codec.Denied)view.Denials++;
            if(bytes[0]==Codec.Frame)Need(view.G.State.frame==W.frame && view.G.State!=W,"bad peer snapshot");
        };
        Rival=Join(false);
        Tick(183);
        Need(World.Enemy(S,Enemy) && V.Dot(Enemy.p-S.p,S.Right())<0 && V.Distance(S.p,Enemy.p)<110,"not on port beam");
    }
    public Display Join(bool crew=true,Display resume=null,int aboard=0) {
        var client=new GameSession();
        var passage=new Passage{name=resume?.G.Self.name??"Hand"+(++peer),design=5,crew=3,join=crew?-1:aboard,resume=resume?.G.Resume};
        var link=new Direct(client,passage,"memory",Direct.Port,"only-in-lab");
        Need(client.Self!=null && (client.Self.ship==S.id)==crew && Codec.Print(client.State)==Codec.Print(W),"no matching welcome: "+client.Notice);
        var view=new Display(client,link);
        clients.Add(Wire.LatestPeer,view);
        var deliver=client.Send;
        client.Send=(to,bytes)=>{
            Need(to==0,"unexpected address");
            if(bytes[0]==Codec.Run)view.Sent.Add(Codec.Unpack<Order>(bytes).op);
            deliver(to,bytes);
        };
        if(crew)History.Add(new {W.frame,who=client.Id,op=resume==null?"join":"resume"});
        return view;
    }
    public void Cut(Display d) {
        var id=clients.Single(p=>p.Value==d).Key;
        var old=Actor(d);
        d.Link.Dispose();clients.Remove(id);
        History.Add(new {W.frame,who=d.G.Id,op="cut",relief=old.id});
        Need(old.bot && old.relief && W.people.Contains(old),"no relief hand");
    }
    public void Dispose() {
        foreach(var d in clients.Values)d.Link.Dispose();
        Captain.Link.Dispose();
    }
    // A long, ordered delivery hold, never a fabricated dock inside the combat lock.
    public void Hold(Display d) {
        held=clients.Single(p=>p.Value==d).Key;
        History.Add(new{W.frame,who=d.G.Id,op="hold frames"});
    }
    public void Release(Display d) {
        Need(clients[held]==d && backlog.Count>0,"empty hold");
        History.Add(new{W.frame,who=d.G.Id,op="release frames",count=backlog.Count});
        while(backlog.TryDequeue(out var item)) {
            Need(item.frame==d.G.State.frame+3,"delivery gap");
            deliver(held,item.packet);Need(d.G.State.frame==item.frame,"bad held frame");
        }
        held=0;
    }
    public void Tick(int count) {
        Need(count>=0,"backwards clock");
        while(count-->0)Host.Tick();
    }
    public void Press(Display d,string key) {
        History.Add(new{W.frame,who=d.G.Id,op=key});
        d.Press(key,W.frame);
    }
    public void Arm(Display d,string post,int round) {
        Press(d,"target:"+Enemy.id); Press(d,post); Press(d,"kind:"+round);
        if(d.Panel.View().tab!=3)Press(d,"tab:3");
        var h=Actor(d);
        Need(post==(h.room==Room.Gun?"gun:"+h.slot:h.room==Room.Lookout?"look:"+h.slot:h.room==Room.Helm?"helm":"other"),"station not taken "+post+" / "+h.room+" / "+d.G.Notice);
    }
    public record Result(int kind,int ammo,int hp,string message,int denied,string[] orders,string signal,string eventKind,int victim,string room);
    public Result Attempt(Display d,string key="primary",int victim=0) {
        int before=W.shots.Count,ammo=S.ammo,denials=d.Denials,orders=d.Sent.Count;
        var foe=W.Player(victim); float hp=foe?.hp??0;
        int ev=W.events.LastOrDefault()?.id??0;
        Press(d,key);
        var msg=W.events.LastOrDefault(e=>e.id>ev);
        int kind=-1;
        if(W.shots.Count!=before) {
            var shot=W.shots.Last(); kind=shot.kind;
            Need(W.shots.Count==before+1 && shot.owner==S.id && shot.target==Enemy.id && msg?.who==d.G.Id && msg.ship==S.id,"unexpected launch");
        }
        Need(ammo-S.ammo==(kind>=0 && kind!=4?1:0),"unmatched debit");
        if(kind>=0)History.Add(new{W.frame,who=d.G.Id,post=Actor(d).room.ToString(),Actor(d).slot,kind,S.ammo,signal=msg.id});
        if(foe!=null && hp>foe.hp)Need(msg?.victim==victim && msg.who==d.G.Id,"unattributed strike");
        return new Result(kind,ammo-S.ammo,(int)(hp-(foe?.hp??0)),d.G.Notice,d.Denials-denials,d.Sent.Skip(orders).ToArray(),msg?.text??"",msg?.kind??"",msg?.victim??0,Actor(d).room.ToString());
    }
    public int Open(Display d,int kind) {
        Need(d.G.Self.room==Actor(d).room && d.G.Self.slot==Actor(d).slot,"unconfirmed initial seat");
        var a=Attempt(d);
        Need(a.kind==kind,$"first shot {a.kind} not {kind}: {a.message}");
        return W.frame;
    }
    public Result Read(string id,Display d,int start,string expect,int remaining=0,string action="",string outcome="",int kind=-1,int victim=0) {
        var h=Actor(d); var g=d.G;
        var before=Codec.Print(W);
        var (native,packet)=d.Paint(W.frame);
        Need(Codec.Print(W)==before,"painting changed authority");
        Need(g==Host || (held!=0 && clients[held].G==g) || (g.State.frame<=W.frame && W.frame-g.State.frame<3),"missed packet");
        var state=new {id,view=d.ID,tick=W.frame,age=W.frame-start,expect,remaining=Math.Max(0,remaining),action,outcome,kind,victim,history=History.ToArray(),
            authority=new {who=h.id,room=h.room.ToString(),h.slot,h.rank,h.delay,S.ammo,S.special,S.docked,S.combat},
            snapshot=new {g.State.frame,room=g.Self.room.ToString(),g.Self.slot,g.Self.delay,g.Vessel.ammo,g.Vessel.special,g.Vessel.docked,g.Notice,g.NoticeId},native};
        Result result=action==""?null:Attempt(d,action,victim);
        Console.WriteLine(Codec.Print(state)[..^1]+",\"actual\":"+Codec.Print(result)+",\"packet\":"+packet+"}");
        return result;
    }
}
