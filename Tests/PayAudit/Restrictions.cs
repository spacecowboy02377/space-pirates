using Solar;

static partial class Pay {
    static void RangeAndMagazine() {
        var m=new Match(6); var enemy=m.Join(0); var t=m.W.Find(enemy.Vessel.id);
        var lookout=m.Team[5]; var guns=m.Team.Skip(1).Take(4).ToArray();
        for(int i=0;i<4;i++) m.Press(guns[i],"gun:"+Slots[i]);
        m.Press(lookout,"look:0"); m.Tick(183);
        foreach(var g in guns) m.Order(g,"fire",t.id,7,ok:false);
        m.Order(guns[0],"fire",t.id,1,-1,ok:false);
        // Turn the other ship to port and sail it out of the lookout envelope.
        for(int i=0;i<5;i++) { m.Order(enemy,"move",x:-1); m.Tick(12); }
        for(int i=0;i<3;i++) { m.Order(enemy,"move",z:1); m.Tick(12); }
        float Distance()=>V.Distance(m.S.p,t.p);
        m.Until(()=>Distance()>200,240,"opponent failed to open range");
        m.Press(enemy,"brake"); m.Tick(90); float near=Distance();
        Check(near>110 && near<300 && t.v.Length()<1 && m.S.ammo==70,"need a midrange stationary rival");
        m.Order(lookout,"fire",t.id,1,ok:false); m.Order(lookout,"spot",t.id);
        // Deliberately trim down below the keel. Only real successful launches consume ammo.
        for(int i=0;i<70;i++) {
            if(i!=0 && i%4==0) m.Tick(36);
            var g=guns[i%4];
            m.Order(g,"fire",t.id,(int)Area.Keel,2,y:-1);
            Check(m.S.ammo==69-i && m.W.shots[^1].kind==2,"magazine miscount");
        }
        m.Tick(70);
        Check(!t.Lost() && t.hull==100 && t.mode==Mode.Sailing && m.S.ammo==0 && guns.All(g=>g.Self.delay==0),"empty magazine fixture");
        m.Order(guns[0],"fire",t.id,1,ok:false);
        Check(guns[0].Notice.Contains("Magazine empty"),"not an ammo refusal");
        m.Order(m.Host,"special",t.id,(int)Area.Keel,y:-1);
        Check(m.S.ammo==0 && m.S.special>0,"lance should use no magazine");
        m.Order(m.Host,"dock",ok:false);
        for(int i=0;i<3;i++) { m.Order(enemy,"move",z:1); m.Tick(12); }
        m.Until(()=>Distance()>555,480,"rival did not leave battery range");
        m.Press(enemy,"brake");
        m.Until(()=>m.S.combat==0,980,"rearming did not unlock");
        m.Press(m.Host,"dock"); m.Sync();
        Check(m.S.ammo==70 && m.S.docked,"failed to rearm");
        m.Order(guns[0],"fire",t.id,1,ok:false);
        m.Press(m.Host,"dock"); m.Sync();
        var mount=World.Muzzle(m.S.design,0);
        Check(World.Enemy(m.S,t) && World.Sight(m.S.p,t.p) && World.InBatteryArc(m.S,mount,t.p-m.S.p) && Distance()>540,"far fixture not visible or facing");
        m.Order(guns[0],"fire",t.id,1,ok:false); m.Order(m.Host,"special",t.id,1,ok:false);
        Check(m.S.ammo==70 && m.S.combat==0 && m.S.special==0 && m.S.cargo==0 && m.Team.All(g=>g.Self.credits==250),"dry fire cost money or ammo");
        Console.WriteLine($"  lookout denied, mark+batteries allowed at {near:F1}m; 70 rounds, empty blocked, lance independent, dock restocked; gun+lance denied at {Distance():F1}m");
    }
}
