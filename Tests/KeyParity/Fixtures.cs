using Solar;

// Free and Raid keep the stock spawns and watches. Else remove AI scheduling only;
// arrange geometry, then use World commands for each actionable precondition.
static class Fixtures {
    static void Require(bool ok,string what){if(!ok)throw new Exception("Fixture: "+what);}
    public static Ship Configure(Voyage run,string kind){
        var w=run.W;var s=run.S;var h=run.H;
        if(kind=="raid")return w.ships[1];
        if(kind=="free")return null;
        w.automated=kind=="broadside";
        var t=w.Launch(301,"Rival",5,4);
        t.p=s.At(79,0,0);t.f=s.f;
        void Act(int id,string op,int n=0,int m=0)=>Require(w.Act(id,new Order{op=op,n=n,m=m}),kind+": "+op);
        void Sit(Room room,int k=0)=>Act(h.id,"room",(int)room,k);
        void OtherAt(Room room,int slot){
            var other=w.Enlist(202,"Other",s.id);Require(other!=null,"free human berth");
            Act(other.id,"room",(int)room,slot);
        }
        void Disable(Ship target){w.Hit(target,Area.Drive,40);Require(target.mode==Mode.Drifting,"drive disabled");}
        void Invade(){t.p=s.At(49,0,0);Disable(s);Act(301,"board",s.id);}
        void Board(){t.p=s.At(49,0,0);Disable(t);Act(h.id,"board",t.id);}
        switch(kind){
            case "combat":case "broadside":break;
            case "two":
                var target=w.Launch(302,"Second rival",10,4);target.p=s.At(-112,0,0);target.f=s.f;break;
            case "far":t.p=s.At(800,0,0);break;
            case "ore":w.nodes[0].p=s.At(0,0,47);break;
            case "claimed":w.nodes[0].p=s.At(42,0,0);Act(301,"mine",w.nodes[0].id);break;
            case "gun-busy":OtherAt(Room.Gun,1);break;
            case "gun-cycle-busy":Sit(Room.Gun,1);OtherAt(Room.Gun,3);break;
            case "watch-busy":OtherAt(Room.Lookout,0);break;
            case "watch-cycle-busy":Sit(Room.Lookout,0);OtherAt(Room.Lookout,1);break;
            case "leak":w.Hit(s,Area.Hull,10);break;
            case "patch":Sit(Room.Cabin);w.Hit(s,Area.Hull,10,0,default(V));break;
            case "breach":w.Hit(s,Area.Keel,10);break;
            case "sail":w.Hit(s,Area.ForeSail,10);break;
            case "suit":Sit(Room.Deck);h.tank=3;break;
            case "drifting":Disable(s);break;
            case "disabled":t.p=s.At(49,0,0);Disable(t);break;
            case "boarded":Board();break;
            case "duel":Board();Act(301,"room",2);w.Player(301).z=3;break;
            case "terms":Board();Act(301,"yield");break;
            case "invader":Invade();Sit(Room.Lookout);break;
            case "yield":Invade();break;
            case "surrender":Invade();Act(h.id,"yield");break;
            case "exiled":Invade();Act(h.id,"yield");Act(301,"execute",s.id);break;
            case "medbay":h.hp=0;h.respawn=8;break;
            case "escort":s.leader=t.id;Act(301,"command",s.id,t.id);break;
            case "docked":Act(w.Captain(s.id).id,"dock");break;
            case "market":Act(w.Captain(s.id).id,"dock");Sit(Room.Market);break;
            case "combat-lock":s.combat=15;break;
            case "loss":case "ready":w.Hit(s,Area.Hull,101);if(kind=="ready")s.wreck=24;break;
            case "air":s.air=0;w.Step();Require(s.mode==Mode.Suffocated,"loss by lack of air");break;
            case "dry":Sit(Room.Lookout);s.flares=0;break;
            case "empty":Sit(Room.Gun,1);s.ammo=0;break;
            default:throw new Exception("Unknown situation: "+kind);
        }
        return t;
    }
}
