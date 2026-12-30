using Solar;
using static Deck;

static partial class Trial {
    static readonly string[] Actions={"buy:1","buy:4","quest:1"};
    static Deck Ashore(int design) {
        var d=At(design,new V(99,0,0)); d.Press("dock"); d.Press("market");
        Need(d.H.room==Room.Market && d.S.docked && d.H.x==0 && d.H.z==0,"market entrance");
        return d;
    }
    static void Shop(Deck d,string label,int stall,bool inside) {
        if (d.UI.Tab==6) d.Press("tab:6");
        var spot=(d.H.x,d.H.z);
        d.Press("use"); bool opened=d.UI.Tab==6;
        Need((d.H.x,d.H.z)==spot,"E moved a buyer");
        d.Trade();
        var key=Actions[stall]; var parts=key.Split(':');
        var info=new {stall,inside,key,opened,vendor=World.Vendor(d.H),accepted=d.WouldAccept(parts[0],int.Parse(parts[1]))};
        d.Record(label,"shop",info,()=>d.Press(key));
    }
    static void Market(int design) {
        for (int stall=0;stall<3;stall++) {
            int dir=stall-1; string id="stall/"+stall+"/";
            // The closest representable single to each inclusive design edge, and 1 cm either side.
            foreach (int side in new[]{-1,1}) foreach (int cm in new[]{-1,0,1}) {
                var d=Ashore(design);
                d.H.z=2; d.H.x=(float)(dir*7+side*(2.8+.01*cm));
                Shop(d,id+$"x{side}/{cm}",stall,cm<=0);
            }
            foreach (int cm in new[]{-1,0,1}) {
                var d=Ashore(design); d.H.x=dir*7; d.H.z=2+cm*.01f;
                Shop(d,id+"z/"+cm,stall,cm>=0);
            }
            // Never warp these runs: WASD uses Bridge.Dispatch, the 12-tick lease and real movement.
            Deck Walk() {
                var d=Ashore(design);
                if (dir!=0) d.Move(dir,0,35);
                d.Move(0,1,10); Need(Math.Abs(d.H.z-2)<.001,"manual front edge");
                return d;
            }
            Shop(Walk(),id+"walk/front",stall,true);
            var stale=Walk();
            Need(stale.UI.View().items.Any(c=>c.key==Actions[stall]),"no live key before leaving");
            stale.Move(0,-1,1); Shop(stale,id+"walk/back-away",stall,false);
            var gap=Walk(); gap.Move(dir==1?-1:1,0,17);
            Need(gap.H.z>=2 && Math.Abs(Math.Abs(gap.H.x)-3.5f)<.2f,"between stalls");
            Shop(gap,id+"walk/gap",stall,false);
            // Keep U open while crossing: confirm fresh rows replace the old ones and try
            // the stale key straight away without a panel toggle or a second E press.
            var cross=Walk();
            var key=Actions[stall]; int dest=dir==1?1:stall+1;
            Need(cross.UI.View().items.Any(i=>i.key==key),"missing key for crossing");
            var origin=cross.Origin(); cross.Move(dir==1?-1:1,0,35);
            cross.Record(id+"walk/cross","cross",new {stall,dest,key},()=>cross.Press(key),origin);
            var reopen=Walk(); reopen.Press("tab:6");
            reopen.Record(id+"walk/G","reopen",new {stall},()=>reopen.Press("market"));
        }
    }
}
