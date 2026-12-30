using Solar;
using UnityEngine;

// The only transport in this executable is RadioWatch's in-memory Wire.
static class Probe {
    static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static Flight Menu(){
        var f=new GameObject().AddComponent<Flight>();f.InvokeEvent("Awake");
        f.Callsign="Saffron";f.Code="test-only";f.Address="example.invalid";f.PortText="30109";f.JoinId="2147483647";
        return f;
    }
    static void Paint(Flight f){GUI.Begin(0);f.InvokeEvent("OnGUI");}
    static Op Button(string label){
        var matches=GUI.Ops.Where(o=>o.Kind=="button"&&o.Text==label).ToArray();
        Need(matches.Length==1&&matches[0].Full,$"Expected one visible '{label}' button, saw {matches.Length}");
        return matches[0];
    }
    static void Click(Flight f,string label){Paint(f);Tap(f,Button(label).Raw.centre);}
    static void Tap(Flight f,Vector2 centre){
        float Pixel(float x)=>(MathF.Floor(x*GUI.Scale)+.5f)/GUI.Scale;
        var at=new Vector2(Pixel(centre.x),Pixel(centre.y));
        var before=(f.ModeIndex,f.JoinType,f.Size,f.Session);
        GUI.Begin(0);Event.current.type=EventType.MouseDown;Event.current.mousePosition=at;f.InvokeEvent("OnGUI");
        Need((f.ModeIndex,f.JoinType,f.Size,f.Session)==before,"Action on down");
        Paint(f);GUI.Begin(0,at);f.InvokeEvent("OnGUI");
    }
    static readonly (int,int)[] views={(800,600),(1024,768),(1260,780),(1280,720),(1280,800),
        (1366,768),(1920,1080),(2560,1080),(1280,1024),(1080,1920)};
    static readonly Dictionary<string,object> samples=new();
    static int repaints, pairs;
    // Compare actual draws before/after, excluding the recorder's C# caller name.
    static void UnchangedMenus(){
        using var digest=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        int count=0;
        foreach(var (w,h) in views)foreach(var (mode,berth) in new[]{(0,0),(1,0),(2,0),(2,2)})foreach(int n in new[]{3,4,12}){
            Screen.width=w;Screen.height=h;var f=Menu();f.ModeIndex=mode;f.JoinType=berth;f.Size=n;Paint(f);
            foreach(var op in GUI.Ops)op.Owner=null;
            digest.AppendData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(GUI.Ops.Select(op=>op.Pack())));
            count++;
        }
        Console.WriteLine($"Solo/Host match/Host crew/By ship ID: {count} draw lists SHA256 {Convert.ToHexString(digest.GetHashAndReset())}");
    }
    static bool Touch(Rect a,Rect b){var r=a.Intersect(b);return r.width>.01f&&r.height>.01f;}
    static void Audit(Flight f,int mode,int berth,int size){
        Paint(f);repaints++;
        Need(f.ModeIndex==mode&&f.JoinType==berth&&f.Size==size&&f.Session==null,$"Expected mode {mode}, berth {berth}, crew {size}; got {f.ModeIndex}/{f.JoinType}/{f.Size}");
        Need(f.Callsign=="Saffron"&&f.Code=="test-only"&&f.Address=="example.invalid"&&f.PortText=="30109"&&f.JoinId=="2147483647","Lost prefilled fields");
        bool own=mode==2&&berth==1,stepper=mode!=2||own,number=mode==2&&berth==2;
        var controls=GUI.Ops.Where(o=>o.Kind is "field" or "button" or "masked").ToList();
        var labels=GUI.Ops.Where(o=>o.Kind=="text"&&o.Text!="").ToList();
        foreach(var op in controls.Concat(labels))Need(op.Full&&op.Raw.area>0,"Clipped: "+op.Text);
        for(int i=0;i<controls.Count;i++)foreach(var other in controls.Skip(i+1)){
            pairs++;Need(!Touch(controls[i].Raw,other.Raw),"Overlapping controls: "+controls[i].Text+" / "+other.Text);
        }
        float formTop=Button("Solo").Raw.y;
        foreach(var op in labels){
            foreach(var other in controls)if(other.Kind!="button"||other.Text!=op.Text)
                Need(!Touch(op.Raw,other.Raw),"Label over control: "+op.Text+" / "+other.Text);
            // Only the voyage form: the two decorative masthead words intentionally share a margin.
            if(op.Raw.y<formTop)continue;
            foreach(var later in GUI.Ops.Skip(GUI.Ops.IndexOf(op)+1))
                if(later.Kind=="fill"&&later.Tint.a>=.7f||later.Kind=="text"&&later.Text!="")
                    Need(!Touch(later.Raw,op.Raw),"Overpainted label: "+op.Text+" / "+later.Text);
        }
        void Count(string kind,string name,bool visible){
            Need(GUI.Ops.Count(o=>o.Kind==kind&&o.Text==name)==(visible?1:0),"Missing/duplicate/unexpected "+kind+": "+name);
        }
        Count("field","CALLSIGN",true);Count("field","HOST ADDRESS",mode==2);
        Count("masked","PRIVATE CODE  /  8+",mode>0);Count("field","TCP PORT",mode>0);
        Count("field","HUD SHIP #",number);Count("text","HUD SHIP #",number);
        Count("button","JOIN VOYAGE",mode==2);Count("button","SET SAIL     ›",mode!=2);
        foreach(string name in new[]{"Host crew","Own ship","By ship ID"})Count("button",name,mode==2);
        foreach(string name in new[]{"−","+"}){Count("button",name,stepper);Count("text",name,stepper);}
        Need(labels.Count(o=>o.Text.StartsWith("HANDS"))==(stepper?1:0),"Crew label visibility");
        Need(labels.Count(o=>o.Text.Contains("4+"))==(stepper?1:0),"Crew recommendation visibility");
        Need(labels.Count(o=>o.Text.EndsWith(" / 12"))==(stepper?1:0),"Crew count visibility");
        if(!stepper)return;
        Count("text",size+" / 12",true);
        var advice=labels.Single(o=>o.Text.Contains("4+")).Text.ToUpperInvariant();
        Need(advice.Contains("ADVISED")||advice.Contains("RECOMMENDED"),"Missing 4+ recommendation");
        if(!own)return;
        var launch=Button("JOIN VOYAGE").Raw;
        var slot=new Rect(launch.x+288,labels.Single(o=>o.Text=="TCP PORT").Raw.y,128,48);
        foreach(var o in new[]{Button("−"),Button("+")})
            Need(o.Raw.Full(slot.Intersect(o.Raw))&&o.Raw.width>=29&&o.Raw.height>=29,"Crew button outside available column: "+o.Text);
        foreach(var op in labels.Where(o=>o.Text is "−" or "+"||o.Text.StartsWith("HANDS")||o.Text.Contains("4+")||o.Text.EndsWith(" / 12"))){
            Need(op.Raw.x>=slot.x&&op.Raw.right<=slot.right&&op.Raw.y>=slot.y&&op.Raw.bottom<launch.y,"Crew label outside column: "+op.Text);
            samples[op.Text]=op.Pack();
        }
    }
    static void Sweep(){
        foreach(var (w,h) in views){
            Screen.width=w;Screen.height=h;var f=Menu();
            Click(f,"Join crew");Click(f,"Own ship");
            Need(f.ModeIndex==2&&f.JoinType==1&&f.Size==4,"Expected Own ship with four hands by default");
            Click(f,"+");Audit(f,2,1,5);
            var minus=Button("−").Raw.centre;var plus=Button("+").Raw.centre;
            foreach(int n in new[]{4,3,3}){Click(f,"−");Audit(f,2,1,n);}
            for(int n=4;n<=12;n++){Click(f,"+");Audit(f,2,1,n);}
            Click(f,"+");Audit(f,2,1,12);
            foreach(var label in new[]{"By ship ID","Host crew"}){
                Click(f,label);int berth=label=="Host crew"?0:2;Audit(f,2,berth,12);
                foreach(var p in new[]{minus,plus}){Tap(f,p);Audit(f,2,berth,12);}
            }
            Click(f,"Own ship");Click(f,"Host match");Audit(f,1,1,12);
            Click(f,"−");Audit(f,1,1,11);Click(f,"Solo");Audit(f,0,1,11);
            Click(f,"+");Audit(f,0,1,12);Click(f,"Join crew");Audit(f,2,1,12);
            for(int n=11;n>=3;n--){Click(f,"−");Audit(f,2,1,n);}
        }
        File.WriteAllText("labels.json",System.Text.Json.JsonSerializer.Serialize(samples.Values));
        Console.WriteLine($"PASS {views.Length} viewports; {repaints} static menu audits; {pairs} disjoint control pairs; 3..12 both directions, bounds, mode switches, hidden targets and prefill");
    }
    static void Launch(){
        Screen.width=1280;Screen.height=720;
        var host=Menu();Click(host,"Host match");Click(host,"+");Click(host,"Raid   /   Rival captains");
        Need(!host.Raid,"Free sail toggle");Click(host,"SET SAIL     ›");
        Need(host.Playing&&host.Session.Hosting&&host.Session.State.Count(host.Session.Vessel.id)==5,"Host match launch");
        try{
            foreach(int size in Enumerable.Range(3,10)){
                var f=Menu();Click(f,"24");Click(f,"Join crew");Click(f,"Own ship");
                for(int n=4;n<size;n++)Click(f,"+");if(size==3)Click(f,"−");
                Click(f,"JOIN VOYAGE");Need(!f.Playing&&f.Session!=null,"Expected pending admission");
                if(size==3){Click(f,"CANCEL JOIN");Need(f.Session==null&&f.Size==3,"Cancel/reset");Click(f,"JOIN VOYAGE");}
                f.InvokeEvent("Update");
                Need(f.Playing&&!f.Session.Hosting&&f.Session.Self.rank==2&&f.Session.Vessel.design==24,"Own ship captain: "+f.Error);
                int id=f.Session.Vessel.id;
                Need(id!=host.Session.Vessel.id&&host.Session.State.Count(id)==size&&f.Session.State.Count(id)==size,"Crew mismatch on captain admission: "+size);
                if(size==12)Numbered(host,id);
                f.EndGame();
            }
            var crew=Menu();Click(crew,"Join crew");Click(crew,"Host crew");Click(crew,"JOIN VOYAGE");crew.InvokeEvent("Update");
            Need(crew.Playing&&crew.Session.Self.rank==1&&crew.Session.Vessel.id==host.Session.Vessel.id,"Host crew routed to own ship");
            crew.EndGame();
        }finally{host.EndGame();}
        Console.WriteLine("PASS real Flight > Direct (memory Wire) > GameSession: host, cancel, own captains 3..12, host crew, numbered rival, oversized ID rejection and correction");
    }
    static void Numbered(Flight host,int rival){
        var f=Menu();Click(f,"Join crew");Click(f,"Own ship");Click(f,"−");Click(f,"By ship ID");
        GUI.ShipText="21474836470";Paint(f);int count=host.Session.Connections;
        Click(f,"JOIN VOYAGE");Need(f.JoinId=="21474836470"&&f.Session==null&&f.Error.Contains("2147483647")&&host.Session.Connections==count,"Oversized HUD # accepted or trimmed");
        GUI.ShipText=rival.ToString();Paint(f);Need(f.Error==""&&f.Size==3,"Editing HUD # lost size or retained error");
        Click(f,"JOIN VOYAGE");f.InvokeEvent("Update");
        Need(f.Playing&&f.Session.Self.rank==1&&f.Session.Vessel.id==rival&&host.Session.State.Count(rival)==12,"Numbered crew created or resized a ship");
        f.EndGame();
    }
    static int Main(){
        try{UnchangedMenus();Sweep();Launch();return 0;}
        catch(Exception e){Console.WriteLine("FAIL Join crew > Own ship: "+e.GetBaseException().Message);return 2;}
    }
}
