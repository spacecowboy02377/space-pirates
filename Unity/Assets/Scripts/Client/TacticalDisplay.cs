using UnityEngine;
using static UnityEngine.Mathf;
namespace Solar {
    public sealed partial class OrbitalStage {
        // Project the displayed/interpolated transform, not the incoming network sample.
        internal bool TryLabel(int id,bool isBreach,Vector3 offset,out Vector3 position){
            position=default;
            if(!(isBreach?wounds:people).TryGetValue(id,out var visual)||!visual.activeInHierarchy)return false;
            position=visual.transform.position+offset;return true;
        }
        internal Vector3 Stall(int index)=>market.transform.TransformPoint(new Vector3((index-1)*7,2.55f,5.25f));
        internal Vector3 Tracked(Readout u,bool precision){
            if(fleet.TryGetValue(u.locked,out var boat))
                return precision?boat.root.TransformPoint(StageKit.P(u.aimLocal)):boat.root.position;
            return StageKit.P(precision?u.aimPoint:u.point);
        }
    }
    public sealed partial class CanvasHud {
        static readonly string[] stalls={"SHIPWRIGHT","ARMOURER","FACTOR"};
        static readonly string[] postKeys={"helm","cabin","deck","gun","look","belly"};
        static readonly string[] postLabels={"1 Helm","2 Cabin","3 Deck","4 Gun","5 Watch","6 Keel"};
        static readonly int[] postRooms={1,0,2,3,4,7};
        static readonly string[] tabKeys={"","Tab","I","K","H","J","U","F1"};
        void Radar(World world,Ship ship,Readout u){
            const float x=22,extent=78;float y=h-404,cx=x+95,cy=y+88;
            Box(x,y,190,192,ink);Box(x,y,3,192,line);
            Box(cx-extent,cy,2*extent,1,line);Box(cx,cy-extent,1,2*extent,line);
            for(int i=0;i<32;i++){
                float angle=i*PI/16,dx=Cos(angle),dy=Sin(angle);
                Box(cx+dx*extent-1,cy+dy*extent-1,2,2,i%4==0?muted:line);
                if(i%2==0)Box(cx+dx*39-1,cy+dy*39-1,2,2,line);
            }
            var right=ship.Right();
            void Pin(int id,V point,Color tint,float radius){
                V d=point-ship.p;
                if(id!=u.locked&&id!=-1&&d.Length()>600)return;
                var tangent=new Vector2(V.Dot(d,right),-V.Dot(d,ship.f));
                float length=Sqrt(tangent.x*tangent.x+tangent.y*tangent.y);
                var v=d.Length()>600
                    ? (length<.01f?new Vector2(0,4-extent):tangent*((extent-4)/length))
                    : Vector2.ClampMagnitude(tangent*(extent/600),extent-4);
                float px=cx+v.x,py=cy+v.y;
                if(id==u.locked){Box(px-7,py-7,14,14,tint);Box(px-6,py-6,12,12,ink);}
                Box(px-radius,py-radius,radius*2,radius*2,tint);
            }
            foreach(var node in world.nodes)if(node.cool<=0)Pin(node.id,node.p,node.gold?gold:muted,1.8f);
            Pin(-1,u.port,aqua,4);
            foreach(var other in world.ships)if(other!=ship&&!other.docked&&!other.Lost())
                Pin(other.id,other.p,other.Faction()==ship.Faction()?aqua:danger,3.2f);
            // Flow-to, bow up. Centre the dots and clear the helm glyph even in steep wind.
            float flow=Sqrt(u.windX*u.windX+u.windZ*u.windZ);
            if(flow>=.005f){
                float step=Max(30f,10f/flow)/6f;
                for(int i=1;i<=6;i++)Box(cx+u.windX*step*i-1,cy-u.windZ*step*i-1,2,2,aqua);
            }
            Box(cx-1,cy-5,3,9,white);Box(cx-3,cy,7,3,white);
            Text(ship.nav!=0?"PILOT ENGAGED":"TACTICAL   /   600 M",x+4,y+164,183,25,12,aqua,2,TextAnchor.MiddleCenter);
        }
        void Marker(Vector3 position,string label,Color tint,bool selected=false){
            var p=f.Lens.WorldToViewportPoint(position);
            float x=p.x*w,y=(1-p.y)*h;
            if(p.z<=0||x<77||x>w-77||y<68||y>h-160)return;
            if(x<330&&y<228||x>w-330&&y<179)return;
            float width=Clamp(Callsigns.Cells(label)*7.8f+16,72,221);
            // Leave the dot at its projected location; move only the nameplate.
            var u=f.Info;float top=(string.IsNullOrEmpty(u.warning)?74:120)+(string.IsNullOrEmpty(u.advice)?0:41)+(f.Toast==""?0:35);
            float floor=Abs(x-w*.5f)<292+width*.5f?top+4:0;
            if(x+width*.5f>w-327)floor=Max(floor,171);
            if(x-width*.5f<336)floor=Max(floor,229);
            float labelY=y-26<floor?Max(floor,y+5):y-26;
            Box(x-width*.5f,labelY,width,21,ink);
            Text(label,x-width*.5f,labelY,width,21,13,tint,2,TextAnchor.MiddleCenter);
            Box(x-2,y-2,4,4,tint);if(selected)Box(x-width*.5f,labelY+21,width,2,tint);
        }
        readonly Placards deck=new Placards();
        readonly GUIContent metric=new GUIContent();
        void PaintBeacon(){
            if(!deck.Beacon(out var m,out bool below))return;
            var mint=new Color(.384f,1,.957f);
            for(int pad=1;pad>=0;pad--)for(int i=0;i<4;i++){
                int top=i==0?1:2+2*i,height=i==0?3:2;
                Box(m.x+1+i*2-pad,m.y+(below?11-top-height:top)-pad,15-i*4+2*pad,height+2*pad,pad==1?ink:mint);
            }
            Box(m.x+5,m.y+(below?8:2),7,1,white);
        }
        void PaintPin(Placards.Pin p){
            var a=p.frame;var b=p.box;var r=p.stem;
            void Tick(float x,float y,float width,float height){
                Box(x-1,y-1,width+2,height+2,ink);Box(x,y,width,height,p.tint);
            }
            if(p.rank==0)for(int pad=1;pad>=0;pad--)for(int i=0;i<4;i++){
                float x=a.x+((i&1)!=0?a.width-8:0)-pad,y=a.y+((i&2)!=0?a.height-8:0)-pad;
                var col=pad==1?ink:p.tint;
                Box(x,y+((i&2)!=0?6:0),8+2*pad,2+2*pad,col);Box(x+((i&1)!=0?6:0),y,2+2*pad,8+2*pad,col);
            }
            if(b.width<=0)return;
            Tick(r.x,r.y,r.width,r.height);
            if(p.repair){Tick(a.x,a.y,a.width,a.height);Box(a.x+2,a.y+2,a.width-4,a.height-4,ink);}
            Box(b.x,b.y,b.width,b.height,ink);Box(b.x,b.y,p.rank==0?3:2,b.height,p.tint);
            Text(p.text,b.x+2,b.y,b.width-2,b.height,p.rank==0?14:13,p.tint,2,TextAnchor.MiddleCenter);
        }
        void DeckMarkers(World world,Hand self,Ship ship,Readout u,int notices,float guideBottom){
            var stage=f.Stage;if(stage==null||self.hp<=0||ship.Lost())return;
            if(self.room==Room.Market){
                for(int i=0;i<stalls.Length;i++)Marker(stage.Stall(i),stalls[i],gold,World.Vendor(self)==i);
                return;
            }
            if(!u.defending&&(self.room==Room.Helm||self.room==Room.Gun||self.room==Room.Lookout)){Tag(u);return;}
            var place=world.Find(World.On(self));if(place==null)return;
            var up=StageKit.P(place.Up())*(self.room==Room.Underbelly?-1:1);
            float k=Screen.width/w,cx=w*.5f;
            deck.Begin(Screen.width,Screen.height);
            void Mask(float x,float y,float width,float height)=>deck.Avoid(k*x,k*y,k*width,k*height);
            Mask(22,22,310,203);Mask(22,240,303,29*notices);Mask(w-323,22,300,145);
            Mask(cx-288,22,576,guideBottom-22);Mask(22,h-404,190,192);Mask(22,h-198,295,171);
            Mask(cx-292,h-190,584,163);Mask(w-160,h-288,137,288);
            if(!string.IsNullOrEmpty(u.activity))Mask(cx-162,h-242,324,44);
            if(u.tab!=0)Mask(w-361,180,337,Max(238,h-507));
            bool Project(Vector3 pos,out Vector2 result){
                var a=f.Lens.WorldToViewportPoint(pos);result=new Vector2(a.x*Screen.width,(1-a.y)*Screen.height);
                return a.z>f.Lens.nearClipPlane&&a.z<f.Lens.farClipPlane;
            }
            void Add(int id,int rank,Vector2 head,Vector2? feet,string text,Color tint){
                metric.text=text;
                float pixels=text==null?0:Type(rank==0?14:13,2,TextAnchor.MiddleCenter).CalcSize(metric).x;
                deck.Add(id,rank,head,feet,text,pixels,tint);
            }
            foreach(var hand in world.people){
                if(hand.hp<=0||World.On(hand)!=place.id||World.Layer(self)!=World.Layer(hand))continue;
                if(!stage.TryLabel(hand.id,false,default,out var pos)||!Project(pos,out var feet)||!Project(pos+up*2.12f,out var head))continue;
                bool focus=u.foe==hand.id,other=world.Opposed(self,hand);
                string label=hand==self?null:(focus?"› ":"")+Callsigns.Pirate(hand,16)+"  "+CeilToInt(hand.hp)+" HP";
                Add(hand.id,focus?0:other?2:5,head,feet,label,focus?gold:other?danger:aqua);
            }
            if(self.aboard==0)foreach(var b in world.holes){
                if(b.ship!=ship.id||!stage.TryLabel(b.id,true,up*(self.room==Room.Underbelly?.6f:1.18f),out var pos)||!Project(pos,out var pin))continue;
                string text=b.done>0?"FILLING  "+CeilToInt((b.done-world.frame)*World.Dt)+" s":b.worker!=0?"DEPLOYING":
                    b.open?"AIR LEAK":(int)b.zone>4?"TORN SAIL":b.zone==Area.Drive?"DRIVE":"OUTER SKIN";
                bool working=b.worker!=0||b.done>0;
                Add(b.id,b.worker==self.id||b.id==self.walk?1:working?4:b.open?3:6,pin,null,text,working?aqua:danger);
            }
            var prior=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(1,1,1));
            try{foreach(var pin in deck.Layout())PaintPin(pin);PaintBeacon();}finally{GUI.matrix=prior;}
        }
        void Activity(Readout u){
            if(string.IsNullOrEmpty(u.activity))return;
            float x=w*.5f-162,y=h-242;
            Box(x,y,324,44,ink);Gauge(u.activity,u.fraction,1,FloorToInt(100*u.fraction)+"%",x+12,y+7,300,aqua);
        }
    }
}
