using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Solar {
    // Top-left screen pixels, not CanvasHud units. Match Playtest/src/placards.js.
    internal sealed class Placards {
        internal struct Pin {
            internal int id,rank;
            internal float x,y,w,h;
            internal bool repair;
            internal string text;
            internal Color tint;
            internal Rect frame,box,stem;
        }
        readonly List<Pin> items=new List<Pin>(24),placed=new List<Pin>(6);
        readonly List<Rect> blocked=new List<Rect>(32);
        // Top, right, left, bottom, two sliding rows and two sliding sides. Only a lock or personal job may extend.
        static readonly int[] gaps={9,9,9,9,9,9,9,9,4,4,19,19,30,30,40,40};
        float width,height;
        Vector2 hat,boots;
        bool hasSelf,hasCompany;
        internal void Begin(float w,float h){
            width=w;height=h;hasSelf=hasCompany=false;items.Clear();placed.Clear();blocked.Clear();
        }
        internal void Avoid(float x,float y,float w,float h){if(w>0&&h>0)blocked.Add(new Rect(x,y,w,h));}
        static bool Hits(Rect a,Rect b)=>a.x<b.x+b.width+4&&b.x<a.x+a.width+4&&a.y<b.y+b.height+4&&b.y<a.y+a.height+4;
        // No feet = repair pin. No text = protect the local hand, with no caption.
        internal void Add(int id,int rank,Vector2 head,Vector2? feet,string text,float advance,Color tint){
            var end=feet??head;
            float x=FloorToInt((head.x+end.x)*.5f+.5f),y=FloorToInt((head.y+end.y)*.5f+.5f);
            if(!(x>=6&&x<=width-6&&y>=6&&y<=height-6&&advance>=0&&advance<float.PositiveInfinity))return;
            if(feet.HasValue){
                if(string.IsNullOrEmpty(text)){hasSelf=true;hat=head;boots=feet.Value;}
                else hasCompany=true;
            }
            float rx=feet.HasValue?Ceil(Abs(head.x-end.x)*.5f)+10:4;
            float ry=feet.HasValue?Max(12,Ceil(Abs(head.y-end.y)*.5f)+6):4;
            // Only crop decoration, never clamp the pivot to a different deck position.
            float l=Max(5,x-rx),t=Max(5,y-ry),r=Min(width-5,x+rx),b=Min(height-5,y+ry);
            foreach(var m in blocked){
                if(!Hits(new Rect(l,t,r-l,b-t),m))continue;
                if(m.y+m.height+4<=y)t=Ceil(m.y+m.height+4);
                else if(m.y>=y+4)b=FloorToInt(m.y-4);
                else if(m.x+m.width+4<=x)l=Ceil(m.x+m.width+4);
                else if(m.x>=x+4)r=FloorToInt(m.x-4);
                else return;
            }
            if(r-l<(feet.HasValue?10:8)||b-t<(feet.HasValue?10:8))return;
            items.Add(new Pin{id=id,rank=rank,x=x,y=y,frame=new Rect(l,t,r-l,b-t),text=text,tint=tint,
                              repair=!feet.HasValue,w=Ceil(advance)+18,h=rank==0?22:20});
        }
        // The local hand never consumes a caption. Try the hat first and the boots
        // second, after the HUD, lock, repair timers and leaders have first pick.
        internal bool Beacon(out Rect mark,out bool below){
            mark=default;below=false;
            if(!hasSelf||!hasCompany)return false;
            for(int i=0;i<4;i++){
                below=i>=2;
                var anchor=below?boots:hat;
                float x=FloorToInt(anchor.x+.5f),y=FloorToInt(anchor.y+.5f);
                float inset=(i&1)*6;
                mark=new Rect(x-8,below?y+1-inset:y-12+inset,17,11);
                if(!Clear(mark,masks))continue;
                // Only locks and repairs actually draw a frame. In a crowd the
                // local hand can project inside another pirate's empty frame.
                bool busy=false;
                foreach(var p in placed){
                    if(((p.repair||p.rank==0)&&Hits(mark,p.frame))||
                       (p.box.width>0&&(Hits(mark,p.box)||Hits(mark,p.stem)))){busy=true;break;}
                }
                if(!busy)return true;
            }
            return false;
        }
        int masks;
        bool Clear(Rect r)=>Clear(r,blocked.Count);
        bool Clear(Rect r,int n){
            if(r.x<5||r.y<5||r.x+r.width>width-5||r.y+r.height>height-5)return false;
            for(int j=0;j<n;j++)if(Hits(r,blocked[j]))return false;
            return true;
        }
        // Slide perpendicular to the fixed stem, keeping it inside the label.
        static Rect Slide(Rect box,Rect m,float x,float y,bool side){
            if(!Hits(box,m))return box;
            if(side)return new Rect(box.x,m.y<y?Ceil(m.y+m.height+4):FloorToInt(m.y-box.height-4),box.width,box.height);
            return new Rect(m.x<x?Ceil(m.x+m.width+4):FloorToInt(m.x-box.width-4),box.y,box.width,box.height);
        }
        bool Fit(ref Pin p,bool relax){
            var f=p.frame;float x=p.x,y=p.y,w=p.w,h=p.h;
            for(int i=0;i<(relax?gaps.Length:8);i++){
                bool right=i==1||i==6,side=right||i==2||i==7,above=i%2==0;
                float gap=gaps[i];
                float a=right?f.x+f.width:f.x-9,b=above?f.y-gap:f.y+f.height;
                var box=side?new Rect(right?a+9:a-w,Clamp(y-FloorToInt(h/2),5,height-h-5),w,h):
                             new Rect(Clamp(x-FloorToInt(w/2),5,width-w-5),above?b-h:b+gap,w,h);
                var stem=side?new Rect(a,y-1,9,2):new Rect(x-1,b,2,gap);
                if(i>=4){
                    foreach(var m in blocked)box=Slide(box,m,x,y,side);
                    foreach(var o in items)if(!o.repair)box=Slide(box,o.frame,x,y,side);
                    if(side?box.y>y-5||box.y+h<y+5:box.x>x-5||box.x+w<x+5)continue;
                }
                if(!Clear(box)||!Clear(stem))continue;
                bool busy=false;
                foreach(var o in items){
                    if(relax&&o.repair)continue;
                    if(Hits(o.frame,box)||!Hits(f,o.frame)&&Hits(o.frame,stem)){busy=true;break;}
                }
                if(busy)continue;
                blocked.Add(box);blocked.Add(stem);p.box=box;p.stem=stem;return true;
            }
            return false;
        }
        internal List<Pin> Layout(){
            masks=blocked.Count;
            items.Sort((a,b)=>a.rank==b.rank?a.id.CompareTo(b.id):a.rank.CompareTo(b.rank));
            int attempts=0;
            foreach(var item in items){
                var p=item;
                if(string.IsNullOrEmpty(p.text)||!Clear(p.frame))continue;
                if(++attempts>24)break;
                bool caption=Fit(ref p,false)||p.rank<=1&&Fit(ref p,true);
                if(!caption&&p.rank!=0)continue; // No safe row: keep the lock, HP remains in the duel strip.
                placed.Add(p);blocked.Add(p.frame);
                if(placed.Count==6)break;
            }
            return placed;
        }
    }
}
