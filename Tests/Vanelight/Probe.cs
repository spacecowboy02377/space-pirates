using Solar;
using System;
using System.Linq;
using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Globalization;
using static System.MathF;
using static Solar.V;

// Original lesson data, rebuilt in memory against this stage. No courses, exports or save code.
static partial class Bench {
    internal static void CheckSightCard() {
        string card=File.ReadAllText("Docs/Fire-control.html");
        var data=Regex.Match(card,"<script type=\"application/json\" id=\"measurements\">(.*?)</script>",RegexOptions.Singleline);
        var examples=JsonNode.Parse(data.Groups[1].Value)["passes"].AsObject();
        int count=0;
        foreach(int design in Fleet) foreach(var (phase,frame) in new[]{("head",3570),("tail",5670)})
        for(int round=0;round<4;round++) foreach(int range in SchoolRanges) foreach(int speed in new[]{-24,0,24})
        for(int mark=0;mark<2;mark++) {
            string id=$"{design:00}/{phase}/{round}/{range}/{speed}/{mark}";
            var test=Exercise(design,frame,round,range,speed,mark!=0);
            var expected=examples[id];
            Check(test.hint==expected["hint"].ToString() && JsonNode.DeepEquals(JsonNode.Parse(Codec.Print(test.offset)),expected["offset"]),"Guide hint/trim mismatch: "+id);
            foreach(var (name,pass) in new[]{("neutral",test.neutral),("trimmed",test.trimmed)}){
                var recorded=expected[name];
                Check(JsonNode.DeepEquals(JsonNode.Parse(Codec.Print(pass.path)),recorded["path"]) && pass.height==recorded["height"].GetValue<float>() && pass.target==recorded["target"].GetValue<float>(),"Guide path mismatch: "+id);
            }
            count++;
        }
        Check(count==examples.Count,"Extra lesson");
        Console.WriteLine($"Card: {count} K sights, suggested trims and {2*count} paths reproduced");
    }
}

class Vanelight {
    record Key(string op,string key,float x,float y,float z);
    record Cmd(string op,int seed,int design,int ticks,Key[] keys);
    GameSession g;
    Instruments panel;
    World w=>g.State;
    Ship s=>g.Vessel;
    Ship t;
    static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}

    // Formation and clock are the fixture. Both crews build speed from rest at the helm.
    // The orbital latitude axis is X (Orbit.Point), not graphics-world Y.
    void Begin(int seed,int design){
        g=new GameSession();g.Begin(new Passage{name="Mara",design=design,crew=4,raid=seed==-1});
        if(seed==-1){panel=new Instruments(g,true);t=w.Find(panel.View().locked);return;}
        t=w.Launch(2,"Crossing",design==5?24:5,4);
        panel=new Instruments(g,true);
        w.frame=405+seed*201;
        s.p=Orbit.Point(.27f+seed*.911f,1250,(seed%2==0?1:-1)*.54f);
        var flow=Orbit.Wind(s.p,(w.frame+60)*World.Dt).Plane(s.Up()).Unit();
        s.f=Cross(flow,s.Up())*((seed&2)==0?1:-1);
        var ray=(s.f*(seed>=48?-.84f:.84f)+s.Right()*((seed&4)==0?-.54f:.54f)).Unit();
        var course=Cross(s.Up(),ray).Unit()*((seed&8)==0?1:-1);
        float forward=seed<16||seed>=48?285:seed<32?385:210;
        t.p=s.p+ray*forward+s.f*30-course*42;
        t.f=course.Plane(t.Up()).Unit();
        for(int tick=0;tick<60;tick++){
            if(tick%3==0){
                Need(g.Input(new Order{op="move",z=tick<15?1:0}),"Helm");
                Need(w.Act(2,new Order{op="move",z=tick<21?1:0}),"Rival helm");
            }
            g.Tick();
        }
        Need(s.v.Length()>10 && t.v.Length()>10 && s.p.x*t.p.x>0 && panel.View().locked==t.id,"Not a moving pair");
    }
    void Keys(Key[] orders){
        foreach(var a in orders??Array.Empty<Key>()){
            if(a.op=="press")panel.Press(a.key,a.x,a.y);
            else Need(a.op=="move"&&g.Input(new Order{op="move",x=a.x,y=a.y,z=a.z}),"unexpected control: "+a);
        }
    }
    void Tick(int n){for(int i=0;i<n;i++)g.Tick();}
    object Packet()=>new {ui=panel.View(),world=w,id=g.Id,online=false,host=true,channels=0,signal=g.NoticeId,notice=g.Notice};
    record Outcome(bool contact,float across,float rise,float gap,int ticks,float windSide,V velocity,float atHint,float firstPass,int firstTick,float muzzleRange);
    Outcome Resolve(int eta=0){
        var shot=w.shots.Single();Need(shot.owner==s.id && shot.target==t.id,"No deliberate shot");
        var ray=World.Aim(t,shot.area)-shot.p;var dir=ray.Unit();
        var right=Cross(s.Up(),dir).Unit();var up=Cross(dir,right);
        var start=shot.v;var wind=Dot(Orbit.Wind(shot.p,w.Time()),right);
        int frame=w.frame,closest=0,firstTick=0;float gap=float.MaxValue,atHint=0,firstPass=0;V near=default;
        while(w.shots.Count>0){
            g.Tick();Need(w.frame-frame<180,"Shot never cleared");
            var delta=shot.p-World.Aim(t,shot.area);
            if(w.frame-frame<=eta)atHint=Dot(delta,right);
            if(firstTick==0&&delta.Length()>gap){firstTick=closest;firstPass=Dot(near,right);}
            if(delta.Length()<gap||w.holes.Count!=0){gap=delta.Length();near=delta;closest=w.frame-frame;}
        }
        bool touch=w.holes.Any(a=>a.ship==t.id);
        return new Outcome(touch,Dot(near,right),Dot(near,up),gap,closest,wind,start,atHint,firstTick==0?Dot(near,right):firstPass,firstTick==0?closest:firstTick,ray.Length());
    }
    static int Axis(string field,string signs){
        var match=Regex.Match(field,$@"([{signs}])(\d+)m");
        return match.Success?(match.Groups[1].Value[0]==signs[0]?-1:1)*int.Parse(match.Groups[2].Value):0;
    }
    void Study(string dest){
        Bench.CheckSightCard();
        using var file=new StreamWriter(Path.Combine(dest,"crossings.jsonl"));
        int pairs=0,returns=0,turns=0,aft=0;
        foreach(int design in new[]{2,5,10,24}) for(int seed=0;seed<64;seed++){
            Begin(seed,design);var helm=panel.View();
            if(Abs(helm.windX)<.5f||Abs(helm.windZ)>.25f)continue;
            var init=s.p;var aim=t.p;
            foreach(int steer in new[]{-1,1}){
                Begin(seed,design);
                Need(g.Input(new Order{op="move",x=steer}),"Rudder");Tick(9);
                var z=panel.View().windZ;
                Need((z-helm.windZ)*Sign(helm.windX)*steer>.03f,"Rudder changed SOL in wrong direction");
                turns++;
            }
            for(int kind=0;kind<=4;kind++)foreach(bool mark in new[]{false,true}){
                Readout Take(){
                    Begin(seed,design);
                    if(mark){panel.Press("look");panel.Press("spot");Need(t.spot>0,"Mark not accepted");}
                    if(kind<4){panel.Press("gun");panel.Press("kind:"+kind);}else if(mark)panel.Press("helm");
                    panel.Press("tab:3");var ui=panel.View();
                    Need(ui.items.Any(a=>a.text==ui.solution),"K omitted solution "+ui.solution);
                    return ui;
                }
                var u=Take();var fields=u.solution.Split(" · ");
                if(fields.Length<3||!fields[1].StartsWith("Wind "))continue;
                int X(string signs)=>Axis(fields[2],signs)-Axis(fields[1],signs);
                int x=X("LR"),y=X("DU");float range=float.Parse(fields[0].Split('m')[0]);
                var own=s.v.Length();var target=t.v.Length();int side=Sign(u.bearing);
                int eta=(int)Round(float.Parse(fields[0].Split('~')[1].TrimEnd('s'))/World.Dt);
                panel.Press("primary");var zero=Resolve(eta);
                Need(Take().solution==u.solution && Distance(s.p,init)<.001f && Distance(t.p,aim)<.001f,"Unequal pairs");
                panel.Press("primary",x/(range*.22f),y/(range*.22f));var trim=Resolve(eta);
                if(!zero.contact&&Abs(x)>=3&&zero.across*Sign(x)>3){
                    Need(kind==1&&zero.atHint*Sign(x)<0&&zero.firstPass*Sign(x)<0&&zero.firstTick<zero.ticks,"Wrong direction at indicated time");
                    returns++;
                }
                Need(zero.contact||Abs(y)<3||zero.rise*Sign(y)<=3,"Reversed height cue");
                if(u.windX*zero.windSide<0){Need(Abs(u.bearing)>90,"unexpected sight reversal");aft++;}
                file.WriteLine(Codec.Print(new{seed,design,kind,mark,latitude=Asin(init.Unit().x),side,own,target,u.bearing,u.windX,u.windZ,u.solution,x,y,range,eta,zero,trim}));
                pairs++;
            }
        }
        Need(pairs>0&&aft>0&&turns>0,"No crosswind trials");
        Console.WriteLine($"Moving crosswind: {turns} rudders, {pairs} pairs ({aft} aft flow reversals); {returns} late missile reversals after a correctly signed first pass");
    }
    static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var test=new Vanelight();
        if(args.Length>0){test.Study(args[1]);return;}
        string line;
        while((line=Console.ReadLine())!=null){
            var cmd=Codec.Read<Cmd>(line);
            if(cmd.op=="new")test.Begin(cmd.seed,cmd.design);
            test.Keys(cmd.keys);test.Tick(cmd.ticks);
            object result=cmd.op=="resolve"?test.Resolve():test.Packet();
            Console.WriteLine(Codec.Print(result));
        }
    }
}
