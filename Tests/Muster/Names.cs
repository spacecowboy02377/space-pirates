using System;
using System.Linq;
using Solar;

static partial class Muster {
    static string LabelFor(int id,string name,int width){
        string prefix="P"+id+" ";
        int budget=width-prefix.Length;
        int Cells(string value)=>value.Sum(c=>c>127||"DHMNQWmw".Contains(c)?2:1);
        if(Cells(name)<=budget)return prefix+name;
        while(name.Length>0&&Cells(name)>=budget)name=name.Substring(0,name.Length-1);
        return name.Length==0?prefix.TrimEnd():prefix+name.TrimEnd()+"…";
    }
    static void NameRange() {
        string[] calls={"Q","霧鳥","波の帆","Мрак","Brûlé","바다의검은돛","عاصفة٢٩","Κύμα_404","Ägir-北海07",
            "Salt Spray","帆船隊_七つの海-９５","Harbour_夜-12","Blackwake-207","Железный Парус","Havsalt_Sølv-04",
            "Corail de Nuit07","Северный Ветер-07","北海の黒い稲妻と白い帆の海賊船第七号"};
        Need(calls.Select(s=>s.Length).SequenceEqual(Enumerable.Range(1,18)),"Length coverage");
        int sameCrew=0,samePrize=0,sameButton=0;
        foreach(var name in calls){
            var v=new Voyage(name,name);
            foreach(var p in new[]{v.cap,v.left,v.right,v.m.host}){
                var first=p.State.Player(v.a); var second=p.State.Player(v.b);
                Need(first.name==name && second.name==name,"Name changed: "+name);
                // Candidate prefix uses only the stable, already public player ID; no name mutation.
                Need(first.id==v.a && second.id==v.b && $"#{first.id} {first.name}"!=$"#{second.id} {second.name}","Player ID not usable as a display prefix");
            }
            var left=Pick(v.roster,v.a); var right=Pick(v.roster,v.b);
            Need(left.text==LabelFor(v.a,name,18) && right.text==LabelFor(v.b,name,18),"J name missing: "+name);
            if(Label(left)==Label(right) && left.tone==right.tone)sameCrew++;
            var prize=v.Capture();
            if(Label(Pick(prize,v.a))==Label(Pick(prize,v.b)))samePrize++;
            var initial=Give(prize); var alternate=v.Select(v.b);
            if(Label(initial)==Label(alternate))sameButton++;
            Need(initial.text=="Promote "+LabelFor(v.a,name,11) && alternate.text=="Promote "+LabelFor(v.b,name,11),"Missing promotion name");
            int id=name.Length%2==0?v.a:v.b;
            var choice=id==v.a?v.Select(v.a):alternate;
            v.Confirm(choice,id);
            Console.WriteLine($"PASS length={name.Length,2} '{name}' | #1 host + #2 remote captain + two officer snapshots | chosen #{id} -> sent #{v.m.lastOrder.m} -> captain #{v.m.host.State.Captain(v.target).id}");
        }
        Console.WriteLine($"Same-named pair ({calls.Length} voyages): identical J text/sub/tone={sameCrew}; identical eligible text/sub={samePrize}; unchanged Promote text/sub after selection={sameButton}");
        Expect(sameCrew==0,"J gives duplicate officers identical labels");
        Expect(samePrize==0,"Prize shortlist gives duplicate officers identical labels");
        Expect(sameButton==0,"Promotion button does not identify which namesake is selected");

        var distinct=new Voyage("Nightwatch-Corsai1","Nightwatch-Corsai2");
        var p1=distinct.Capture(); var p2=distinct.Select(distinct.b);
        Need(Label(Give(p1))!=Label(p2) && Label(Pick(p1,distinct.a))!=Label(Pick(p1,distinct.b)),"Last character lost");
        distinct.Confirm(p2,distinct.b);
        Console.WriteLine($"PASS final-character control: {Show(Give(p1))} -> {Show(p2)}");
        var local=new Voyage("Rook"," Rook ",true);
        Need(local.left.Self.name=="Rook" && local.right.Self.name=="Rook","Space trimming");
        Console.WriteLine("Host J, 'Rook' + ' Rook ': "+ListRows(local.roster));
        var localPrize=local.Capture();
        Console.WriteLine("Host prize: "+ListRows(localPrize));
        local.Confirm(local.Select(local.b),local.b);
        Console.WriteLine($"PASS host captain, pick #{local.b} -> captain #{local.m.host.State.Captain(local.target).id}");
        Stations();
    }
    static void Stations() {
        var v=new Voyage("潮風","潮風");
        var port=new Instruments(v.left); var starboard=new Instruments(v.right);
        port.Press(Row(Panel(port,2),"gun:0").key);
        starboard.Press(Row(Panel(starboard,2),"gun:1").key);
        v.m.Sync();
        var view=Panel(v.ui,2);
        var left=view.items.Single(x=>x.text=="Port 1"); var right=view.items.Single(x=>x.text=="Starboard 1");
        Need(left.key=="" && right.key=="", "Occupied human stations must not offer a takeover");
        Need(v.left.Self.room==Room.Gun && v.right.Self.room==Room.Gun && v.left.Self.slot==0 && v.right.Self.slot==1,"Wrong station");
        Need(Row(port.View(),"gun:0").sub=="YOU" && Row(starboard.View(),"gun:1").sub=="YOU","Station self marker");
        Console.WriteLine($"I from captain: {Show(left)}; {Show(right)}. Each officer sees YOU at their own gun.");
        Console.WriteLine("J while at different stations: "+ListRows(Panel(v.ui,5)));
        Expect(left.sub!=right.sub,"I gives distinct officers the same occupant label at separate guns");
    }
}
