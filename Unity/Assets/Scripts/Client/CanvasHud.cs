using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Solar {
    public sealed partial class CanvasHud : IDisposable {
        readonly Flight f;
        readonly Signal[] lastSignals=new Signal[4];
        readonly string[] lastLines=new string[4];
        readonly Texture2D[] cards=new Texture2D[4],miniatures=new Texture2D[4];
        readonly Font head,face,mono;
        Readout pressedView;
        float w,h;
        int tab=-1;
        Vector2 scroll;
        static readonly Color ink=new Color(.017f,.041f,.077f,.92f),shade=new Color(.02f,.06f,.095f,.78f),line=new Color(.34f,.57f,.64f,.33f),
            white=new Color(1,.965f,.87f),muted=new Color(.68f,.79f,.83f),aqua=new Color(.36f,.95f,.91f),gold=new Color(.99f,.78f,.44f),danger=new Color(1,.41f,.32f);
        readonly Dictionary<int,GUIStyle> styles=new Dictionary<int,GUIStyle>();
        public CanvasHud(Flight flight){
            f=flight;
            for(int i=0;i<4;i++){
                string code=Flight.Designs[i].ToString("00");
                cards[i]=Resources.Load<Texture2D>("Cards/"+code);
                miniatures[i]=Resources.Load<Texture2D>("HullPortraits/"+code);
            }
            head=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","Liberation Serif"},62);
            face=Font.CreateDynamicFontFromOSFont(new[]{"Bahnschrift","Segoe UI","Arial"},18);
            mono=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Menlo","Courier New"},16);
        }
        public void Dispose(){foreach(var font in new[]{head,face,mono})if(font!=null)UnityEngine.Object.Destroy(font);}
        GUIStyle Type(int size,int font,TextAnchor anchor){
            int k=size*1000+font*10+(int)anchor;
            if(!styles.TryGetValue(k,out var style)){
                style=new GUIStyle(GUI.skin.label){font=font==1?head:font==2?mono:face,fontSize=size,alignment=anchor,wordWrap=true,richText=false,padding=new RectOffset(),clipping=TextClipping.Clip};styles.Add(k,style);
            }
            return style;
        }
        static void Box(float x,float y,float width,float height,Color c){GUI.color=c;GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);GUI.color=Color.white;}
        void Text(string t,float x,float y,float width,float height,int size,Color col,int font=0,TextAnchor anchor=TextAnchor.MiddleLeft){
            var style=Type(size,font,anchor);style.normal.textColor=col;GUI.Label(new Rect(x,y,width,height),t??"",style);
        }
        bool Button(string title,float x,float y,float width,float height,bool on=false,Color? bright=null,int size=16){
            var rect=new Rect(x,y,width,height);var color=bright??aqua;bool over=rect.Contains(Event.current.mousePosition);
            Box(x,y,width,height,on?color:over?new Color(.11f,.25f,.3f,.94f):shade);Box(x,y+height-1,width,1,over||on?color:line);
            Text(title,x+3,y,width-6,height,size,on?ink:over?color:white,0,TextAnchor.MiddleCenter);return GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }
        string Field(string label,string current,float x,float y,float width,int length,bool secret=false){
            Text(label,x,y,width,17,12,muted,2);var rect=new Rect(x,y+18,width,29);Box(rect.x,rect.y,width,29,shade);
            var type=Type(17,0,TextAnchor.MiddleLeft);type.normal.textColor=white;type.focused.textColor=aqua;
            current=secret?GUI.PasswordField(rect,current,'•',length,type):GUI.TextField(rect,current,length,type);Box(x,y+47,width,1,line);return current;
        }
        public void Paint(){
            var matrix=GUI.matrix;float scale=Min(Screen.width/1260f,Screen.height/780f);if(scale<=0)return;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));w=Screen.width/scale;h=Screen.height/scale;
            var phase=Event.current.type;
            if(phase==EventType.MouseDown)pressedView=f.Info;
            if(!f.Playing||f.Info==null)Title();else if(f.PauseMenu)Pause();else if(!f.Hidden)Sail();
            if(phase==EventType.MouseUp)pressedView=null;
            GUI.matrix=matrix;GUI.color=Color.white;
        }
        void Title(){
            Box(0,0,w,h,new Color(.009f,.021f,.044f));var art=cards[f.ShipIndex];float size=Min(w-420,h*1.07f);
            if(art!=null)GUI.DrawTexture(new Rect(w-size,(h-size)*.5f,size,size),art);
            for(int i=0;i<36;i++)Box(w-size+i*5,0,5,h,new Color(.009f,.021f,.044f,1-i/36f));
            float x=62,y=(h-720)/2;Box(x,y,34,2,gold);Text("SOL   /   3000     +     EARTH ORBIT",x+46,y-10,430,23,14,gold,2);
            Text("SOLAR",x,y+16,580,83,74,white,1);Text("CUTTHROATS",x,y+95,610,64,61,white,1);
            Text("Take the wind. Take the ship.",x+3,y+169,450,29,20,muted);
            Text("01    SELECT A HULL",x,y+218,440,24,14,gold,2);
            for(int i=0;i<4;i++){
                float bx=x+i*106;var mini=miniatures[i]!=null?miniatures[i]:cards[i];
                if(mini!=null)GUI.DrawTexture(new Rect(bx,y+250,98,71),mini,ScaleMode.ScaleToFit);
                if(Button(Flight.Designs[i].ToString("00"),bx,y+321,98,28,i==f.ShipIndex))f.ShipIndex=i;
            }
            Text("02    CHOOSE A VOYAGE",x,y+374,440,24,14,gold,2);
            for(int i=0;i<3;i++)if(Button(new[]{"Solo","Host match","Join crew"}[i],x+i*141,y+403,134,34,f.ModeIndex==i))f.ModeIndex=i;
            f.Callsign=Field("CALLSIGN",f.Callsign,x,y+450,196,18);
            void Hands(float left,float top,bool compact){
                float step=compact?30:44;
                Text(compact?"HANDS  /  3–12":"HANDS  /  4+ ADVISED",left,top,compact?128:216,17,12,muted,2);
                if(Button("−",left,top+19,step,29))f.Size=Max(3,f.Size-1);
                if(Button("+",x+416-step,top+19,step,29))f.Size=Min(12,f.Size+1);
                Text(f.Size+" / 12",left+step+4,top+18,compact?60:106,30,compact?14:18,white,2,TextAnchor.MiddleCenter);
            }
            if(f.ModeIndex!=2){
                Hands(x+215,y+450,false);
                if(Button(f.Raid?"Raid   /   Rival captains":"Free sail   /   No raiders",x,y+509,416,32))f.Raid=!f.Raid;
            }else{
                f.Address=Field("HOST ADDRESS",f.Address,x+214,y+450,204,120);
                for(int i=0;i<3;i++)if(Button(new[]{"Host crew","Own ship","By ship ID"}[i],x+141*i,y+509,134,32,f.JoinType==i))f.JoinType=i;
            }
            if(f.ModeIndex>0){
                f.Code=Field("PRIVATE CODE  /  8+",f.Code,x,y+550,184,48,true);f.PortText=Field("TCP PORT",f.PortText,x+198,y+550,76,5);
                if(f.ModeIndex==2&&f.JoinType==1){
                    Hands(x+288,y+550,true);
                    Text("4+ recommended",x+288,y+598,128,20,14,muted,0,TextAnchor.MiddleCenter);
                }else if(f.ModeIndex==2&&f.JoinType==2){
                    // Do not truncate an overflowing paste to a valid shorter ship ID.
                    f.JoinId=Field("HUD SHIP #",f.JoinId,x+288,y+550,128,11);
                    Text("Held hand first. Over 90 s away (host time): new hand, no transfer.",x,y+598,510,20,14,muted);
                }
            }else Text("Auto-loads this hull’s port save  /  F1: guide",x,y+555,450,32,15,muted,2);
            bool waiting=f.Session!=null;
            if(Button(waiting?"CANCEL JOIN":f.ModeIndex==2?"JOIN VOYAGE":"SET SAIL     ›",x,y+619,416,54,true,gold,20)){if(waiting)f.EndGame();else f.StartGame();}
            Text(f.Error,x,y+678,580,49,15,danger);
            float ax=w-490;Box(ax,h-145,444,103,ink);Box(ax,h-145,3,103,aqua);
            int d=Flight.Designs[f.ShipIndex];Text("HULL   /   "+d.ToString("00")+"      •      "+new Ship{design=d}.Cruise()+" M/S",ax+24,h-137,410,30,14,aqua,2);
            Text(Orbit.Name(d),ax+24,h-104,409,46,34,white,1);
            if(Button("Graphics: "+new[]{"Lean","High","Cinema"}[f.Quality],w-328,25,154,34))f.Settings();
            if(Button(f.Muted?"Unmute":"Mute",w-166,25,115,34))f.Mute();
        }
        void Pause(){
            Box(0,0,w,h,new Color(.01f,.018f,.04f,.74f));float x=w/2-210,y=h/2-213;Box(x,y,420,426,ink);Box(x,y,420,2,gold);
            string receipt=f.Session.EntryNotice;
            if(receipt!=""){
                Text("Ship still live",x+25,y+8,370,46,31,white,1);
                Text("On entry: "+receipt,x+25,y+54,370,49,15,gold);
            }else Text(f.Paused?"Drifting":"Ship still live",x+25,y+22,370,71,38,white,1);
            if(Button("Resume   /   Esc",x+25,y+110,370,50,true))f.Pause();
            if(Button("Graphics: "+new[]{"Lean","High","Cinema"}[f.Quality],x+25,y+172,370,47))f.Settings();
            if(Button(f.Muted?"Unmute":"Mute audio",x+25,y+231,370,47))f.Mute();
            if(Button(f.Online&&f.Session.Hosting?"End hosted match":"Leave voyage",x+25,y+290,370,47))f.EndGame();
            if(Button("Exit game",x+25,y+349,370,47))Application.Quit();
        }
        void Gauge(string label,float value,float max,string detail,float x,float y,float width,Color c){
            Text(label,x,y,width,18,13,muted,2);Text(detail,x,y,width,18,14,c,2,TextAnchor.MiddleRight);
            Box(x,y+22,width,4,line);Box(x,y+22,width*Clamp01(value/max),4,c);
        }
        void Sail(){
            var g=f.Session;var u=f.Info;var s=g.Vessel;var p=g.Self;var world=g.State;float x=22,y=22;
            Box(x,y,310,203,ink);Box(x,y,3,203,aqua);
            Text(s.name,x+17,y+9,278,38,25,white,1);Text("#"+s.id+"   /   "+u.rankName+"   /   "+u.roomName,x+17,y+46,280,24,15,aqua,2);
            Gauge("STRUCTURE",s.hull,100,CeilToInt(s.hull)+"%",x+17,y+79,272,s.hull<40?danger:white);
            Gauge("AIR / CABIN",s.air,100,CeilToInt(s.air)+"%  "+CeilToInt(s.pressure)+" kPa",x+17,y+117,272,u.leaks>0?danger:aqua);
            Gauge("CURTAINS",u.sail,1,RoundToInt(u.sail*100)+"%",x+17,y+155,272,gold);
            Box(w-323,y,300,145,ink);Text("LOCK   /   "+u.bearingLabel.ToUpperInvariant(),w-307,y+8,276,22,14,gold,2);
            Text(u.target,w-307,y+32,278,36,24,white,1);Text(u.details+"   /   "+(u.locked==-1&&u.distance>99&&u.distance<99.5f?">99":u.distance.ToString("0"))+" m",w-307,y+70,276,22,14,muted,2);
            if(!u.recovering&&Button("T   Cycle",w-310,y+101,128,31))f.Press("next");
            if(!u.canPilot)Text(u.pilotHint,w-175,y+101,138,31,15,muted,0,TextAnchor.MiddleCenter);
            else if(Button(s.nav==u.locked?"Enter   Cancel":"Enter   Course",w-175,y+101,138,31,s.nav==u.locked)&&(pressedView==null||pressedView.courseKey==u.courseKey))f.Press(u.courseKey);
            float cx=w*.5f;
            Box(cx-219,22,438,43,ink);Text("SOL WIND   "+(u.windZ*100).ToString("+0;-0;0",System.Globalization.CultureInfo.InvariantCulture)+"    /    ALT "+u.altitude.ToString("0")+" m    /    "+u.speed.ToString("0.0")+" m/s",cx-214,22,428,43,15,aqua,2,TextAnchor.MiddleCenter);
            if(!string.IsNullOrEmpty(u.warning)){Box(cx-226,78,452,37,ink);Text(u.warning,cx-220,78,440,37,18,s.docked?aqua:danger,0,TextAnchor.MiddleCenter);}
            float guideY=string.IsNullOrEmpty(u.warning)?74:120;
            if(!string.IsNullOrEmpty(u.advice)){
                Box(cx-288,guideY,576,40,ink);Box(cx-288,guideY,2,40,aqua);
                Text(u.advice,cx-281,guideY,562,40,16,white,0,TextAnchor.MiddleCenter);guideY+=41;
            }
            if(f.Toast!="")Text(f.Toast,cx-267,guideY,534,35,16,gold,0,TextAnchor.MiddleCenter);
            int count=0;for(int j=world.events.Count-1;j>=0&&count<4;j--){var e=world.events[j];if(e.ship!=s.id&&e.ship!=p.aboard||world.frame-e.frame>200)continue;
                if(lastSignals[count]!=e){lastSignals[count]=e;lastLines[count]=Callsigns.SignalText(e);}
                Box(22,240+count*29,303,28,shade);Text(lastLines[count],32,240+count*29,293,28,14,e.kind=="breach"?danger:white);count++;}
            if(Event.current.type==EventType.Repaint){
                if(!u.recovering&&(u.tab==0||u.defending||p.room==Room.Cabin||p.room==Room.Deck||p.room==Room.Boarding||p.room==Room.Underbelly))
                    DeckMarkers(world,p,s,u,count,guideY+(f.Toast!=""?35:0));
                if(p.room!=Room.Market&&!s.Lost())Radar(world,s,u);
                Activity(u);
            }
            Box(22,h-198,295,171,ink);Text(Callsigns.Pirate(p,11)+"   /   "+p.credits+" cr  •  "+(u.invalidHold?"Check hold":(s.cargo+s.gold)+" hold"),36,h-190,272,26,16,white);
            Gauge("VITALS",p.hp,u.hpMax,CeilToInt(p.hp)+" HP",36,h-156,264,aqua);Gauge("SUIT",p.tank,u.tankMax,p.tank.ToString("0.0")+" s",36,h-118,264,p.tank<8?danger:white);
            Text(f.Online?"V   "+f.Radio:"Solo   /   "+f.Fps.ToString("0")+" fps",36,h-76,264,38,13,muted,2);
            if(u.recovering){
                Box(cx-243,h*.5f-90,486,181,ink);
                Text(u.tip,cx-232,h*.5f-68,464,49,16,white,0,TextAnchor.MiddleCenter);
                if(s.Lost()&&!p.exiled&&s.wreck<=25){
                    if(Button("Relaunch with crew",cx-205,h*.5f+11,410,55,true))f.Press("relaunch");
                }else Text(s.Lost()&&!p.exiled?"Rescue in "+Ceil(s.wreck-25)+" s":u.warning,cx-227,h*.5f,454,56,24,gold,0,TextAnchor.MiddleCenter);
                return;
            }
            float bx=cx-292,by=h-163;Box(bx,by,584,136,ink);
            Text(u.tip,bx+11,by+4,563,28,15,muted,0,TextAnchor.MiddleCenter);
            if(Button("Space   "+u.primary,bx+10,by+37,212,40,true,gold)&&
                (pressedView==null||pressedView.primaryKey==u.primaryKey))f.Press(u.primaryKey);
            bool engaged=s.focus!=0&&s.focus==u.locked&&u.secondaryKey=="hold:"+u.locked;
            if(Event.current.type==EventType.Repaint)f.PaintedFire=u.secondaryKey=="hold:"+u.locked||u.secondaryKey=="confirm:"+u.locked?u.secondaryKey:null;
            if(Button("F    "+u.secondary,bx+228,by+37,178,40,engaged))f.Press("secondary");
            if(Button("Z   "+u.zoneName,bx+412,by+37,162,40))f.Press("sector");
            for(int i=0;i<6;i++)if(Button(postLabels[i],bx+10+94*i,by+85,90,37,u.room==postRooms[i]||u.room==6&&i==2,null,15))f.Press(postKeys[i]);
            string ready=u.duel!=""?u.duel+"  /  "+u.readiness:u.readiness+"   /   "+s.ammo+" RDS   /   "+s.flares+(s.flares==1?" FLARE":" FLARES")+"   /   "+RoundToInt(s.throttle*100)+"% SAIL";
            Text(ready,cx-270,by-27,540,26,15,white,2,TextAnchor.MiddleCenter);
            for(int i=1;i<8;i++)if(Button(tabKeys[i]+"   "+Instruments.Tabs[i],w-160,h-330+42*i,137,36,u.tab==i))f.Press("tab:"+i);
            if(u.tab!=0)Tray(u);
        }
        void Tag(Readout u){
            if(!string.IsNullOrEmpty(u.sightNote)){
                Box(w*.5f-182,h*.5f-17,364,34,ink);
                Text(u.sightNote,w*.5f-177,h*.5f-17,354,34,16,gold,2,TextAnchor.MiddleCenter);return;
            }
            bool station=u.room==(int)Room.Gun||u.room==(int)Room.Lookout;
            var aim=f.Stage.Tracked(u,station);
            // The interpolated chase camera can dip below a clear helm sightline.
            var eye=f.Lens.transform.position;
            if(!World.Sight(new V(eye.x,eye.y,eye.z),new V(aim.x,aim.y,aim.z)))return;
            Vector3 loc=f.Lens.WorldToViewportPoint(aim);float sx=loc.x*w,sy=(1-loc.y)*h;
            bool ship=f.Session.State.Find(u.locked)!=null;
            var accent=u.friendly?aqua:ship?danger:gold;
            // Match the occupied event rail, radar, seven tabs and transient guide.
            int lines=0;var state=f.Session.State;var hand=f.Session.Self;
            for(int i=state.events.Count-1;i>=0&&lines<4;i--){
                var e=state.events[i];
                if((e.ship==hand.ship||e.ship==hand.aboard)&&state.frame-e.frame<=200)lines++;
            }
            float guide=(string.IsNullOrEmpty(u.warning)?74:120)+(string.IsNullOrEmpty(u.advice)?0:41)+39;
            void Clear(ref float x,ref float y,float half,float above,float below){
                x=Clamp(x,half+4,w-half-4);y=Clamp(y,above+4,h-202-below);
                if(y-above<229)x=Max(x,336+half);
                if(lines>0&&y+below>236&&y-above<243+29*lines)x=Max(x,329+half);
                if(y+below>h-408)x=Max(x,216+half);
                if(y+below>h-292)x=Min(x,w-164-half);
                if(x+half>w-327)y=Max(y,171+above);
                if(Abs(x-w*.5f)<292+half)y=Max(y,guide+above);
                if(!string.IsNullOrEmpty(u.activity)&&Abs(x-w*.5f)<166+half)y=Min(y,h-246-below);
            }
            if(loc.z<=f.Lens.nearClipPlane||loc.z>=f.Lens.farClipPlane||sx<=56||sx>=w-56||sy<=185||sy>=h-235){
                // Never draw a fictitious crosshair on a clamped or rear-facing target.
                var d=f.Lens.transform.InverseTransformPoint(aim);
                if(d.x*d.x+d.y*d.y<.0001f)d=new Vector3(1,0,0);
                float k=1/Max(Abs(d.x)/(.23f*w),Abs(d.y)/(.19f*h));
                string arrow=Abs(d.x)>=Abs(d.y)?(d.x<0?"◀":"▶"):(d.y>0?"▲":"▼");
                float edgeX=w*.5f+d.x*k,edgeY=h*.5f-d.y*k;
                Clear(ref edgeX,ref edgeY,16,16,16);
                Text(arrow,edgeX-16,edgeY-16,32,32,22,accent,0,TextAnchor.MiddleCenter);return;
            }
            string warning=u.sightWarning;
            if(u.arcStop>0){
                var bore=u.bore+u.trimRight*f.Trim.x+new V(0,f.Trim.y,0);
                if((u.mount.x<0?-bore.x:bore.x)<u.arcStop*bore.Length())warning="Arc blocked · adjust trim";
            }
            string label=station?u.sightMetres:(u.locked==-1&&u.distance>99&&u.distance<99.5f?">99":u.distance.ToString("0"))+" m";
            if(warning!="")label=warning+" / "+label;
            else if(u.verticalSight)label="Vertical / "+label;
            bool trim=warning==""&&(station||ship&&!u.friendly&&f.Trim!=Vector2.zero);
            float unit=trim&&!u.verticalSight?.11f*h/Tan(f.Lens.fieldOfView*Deg2Rad*.5f):0;
            float rawX=sx+f.Trim.x*unit,rawY=sy-f.Trim.y*unit,tx=rawX,ty=rawY;
            if(trim)Clear(ref tx,ref ty,8,8,8);
            float half=warning!=""||u.verticalSight?151:51;
            float mx=sx,my=sy;
            Clear(ref mx,ref my,20,20,20);
            Clear(ref sx,ref sy,half,43,20);
            bool flip=trim&&Abs(tx-sx)<half+10&&ty>sy-53&&ty<sy-11;
            // Keep a label displaced by the guide rail off the exact projected diamond.
            if(Abs(mx-sx)<half+20&&sy>my+1&&sy<my+63)flip=true;
            if(flip)Clear(ref sx,ref sy,half,20,45);
            float rangeY=flip?sy+23:sy-43;
            Text("◇",mx-20,my-20,40,40,34,accent,0,TextAnchor.MiddleCenter);
            Box(sx-half,rangeY,half*2,22,shade);
            Text(label,sx-half,rangeY,half*2,22,14,warning!=""?gold:accent,2,TextAnchor.MiddleCenter);
            if(trim){
                // A constrained cue is an amber corner, never a false precision cross.
                bool clipped=tx!=rawX||ty!=rawY;var tint=clipped?gold:aqua;
                Box(tx-7,ty-1+(clipped?(rawY<ty?-6:6):0),15,2,tint);
                Box(tx-1+(clipped?(rawX<tx?-6:6):0),ty-7,2,15,tint);
            }
        }
        void Tray(Readout u){
            if(tab!=u.tab){scroll=default;tab=u.tab;}
            float width=337,x=w-width-24,y=180,bottom=h-327,height=Max(238,bottom-y);
            Box(x,y,width,height,ink);Text(u.heading,x+14,y+4,width-64,35,21,gold,1);if(Button("×",x+width-41,y+6,32,29))f.Press("tab:0");
            float total=0;foreach(var item in u.items)total+=item.key==""&&item.text.Length>33?92:37;
            scroll=GUI.BeginScrollView(new Rect(x+10,y+44,width-15,height-52),scroll,new Rect(0,0,width-36,total));float at=0;int index=0;
            foreach(var item in u.items){
                float dh=item.key==""&&item.text.Length>33?92:37;var color=item.tone==2?danger:item.tone==1?aqua:white;
                if(item.key.Length>0){Box(0,at,width-38,dh-3,shade);Box(0,at,2,dh-3,item.tone==0?line:color);}
                Text(item.text,9,at,item.sub==""?width-57:width-149,dh-3,item.key.Length==0?14:16,item.key==""?muted:color);
                Text(item.sub,width-151,at,106,dh-3,13,color,2,TextAnchor.MiddleRight);
                if(item.key!=""&&GUI.Button(new Rect(0,at,width-39,dh-3),GUIContent.none,GUIStyle.none)&&
                    (pressedView==null||pressedView.tab==u.tab&&index<pressedView.items.Count&&pressedView.items[index].key==item.key))f.Press(item.key);
                at+=dh;index++;
            }GUI.EndScrollView();
        }
    }
}
