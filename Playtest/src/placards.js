// Screen pixels, top left. Lower priority number wins; signed IDs break ties, never names.
const rect=(x,y,width,height)=>({x,y,width,height});
// Top, right, left, bottom, two sliding rows and two sliding sides. Only a lock or personal job may extend.
const gaps=[9,9,9,9,9,9,9,9,4,4,19,19,30,30,40,40];
const clamp=(n,lo,hi)=>Math.max(lo,Math.min(hi,n));
const hits=(a,b)=>a.x<b.x+b.width+4&&b.x<a.x+a.width+4&&a.y<b.y+b.height+4&&b.y<a.y+a.height+4;
export class Placards {
 constructor(){this.items=[];this.blocked=[];this.placed=[];}
 begin(width,height){
  this.width=width;this.height=height;this.hat=this.boots=null;this.company=false;this.items.length=this.blocked.length=this.placed.length=0;
 }
 avoid(x,y,w,h){if(w>0&&h>0)this.blocked.push(rect(x,y,w,h));}
 // No feet = repair pin. No text = protect the local hand, with no caption.
 add(id,rank,head,feet,text,advance,tint){
  const end=feet||head,x=Math.round((head.x+end.x)/2),y=Math.round((head.y+end.y)/2);
  if(!(x>=6&&x<=this.width-6&&y>=6&&y<=this.height-6&&advance>=0&&Number.isFinite(advance)))return;
  if(feet){
   if(text)this.company=true;else{this.hat=head;this.boots=feet;}
  }
  const rx=feet?Math.ceil(Math.abs(head.x-end.x)/2)+10:4;
  const ry=feet?Math.max(12,Math.ceil(Math.abs(head.y-end.y)/2)+6):4;
  // Crop only the decoration. The pivot (and therefore the leader) never drifts.
  let l=Math.max(5,x-rx),t=Math.max(5,y-ry),r=Math.min(this.width-5,x+rx),b=Math.min(this.height-5,y+ry);
  for(const m of this.blocked){
   if(!hits(rect(l,t,r-l,b-t),m))continue;
   if(m.y+m.height+4<=y)t=Math.ceil(m.y+m.height+4);
   else if(m.y>=y+4)b=Math.floor(m.y-4);
   else if(m.x+m.width+4<=x)l=Math.ceil(m.x+m.width+4);
   else if(m.x>=x+4)r=Math.floor(m.x-4);
   else return;
  }
  if(r-l<(feet?10:8)||b-t<(feet?10:8))return;
  const frame=rect(l,t,r-l,b-t);
  this.items.push({id,rank,x,y,frame,text,tint,repair:!feet,w:Math.ceil(advance)+18,h:rank===0?22:20});
 }
 // These pixels are last in line. The player never displaces a lock, repair or caption.
 beacon(){
  if(!this.hat||!this.company)return null;
  for(let i=0;i<4;i++){
   const below=i>=2,p=below?this.boots:this.hat,inset=(i&1)*6;
   const m=rect(Math.round(p.x)-8,Math.round(p.y)+(below?1-inset:-12+inset),17,11);
   if(!this.clear(m,this.masks))continue;
   // Ordinary crewmates have a caption and a stem, not a painted frame.
   const busy=this.placed.some(a=>((a.repair||!a.rank)&&hits(m,a.frame))||(a.box&&(hits(m,a.box)||hits(m,a.stem))));
   if(!busy)return {x:m.x,y:m.y,below};
  }
  return null;
 }
 clear(r,n=this.blocked.length){
  if(r.x<5||r.y<5||r.x+r.width>this.width-5||r.y+r.height>this.height-5)return false;
  for(let j=0;j<n;j++)if(hits(r,this.blocked[j]))return false;
  return true;
 }
 fit(item,relax){
   const {frame:f,x,y,w,h}=item;
   for(let i=0;i<(relax?gaps.length:8);i++){
    const right=i===1||i===6,side=right||i===2||i===7,above=i%2===0,gap=gaps[i];
    const a=right?f.x+f.width:f.x-9,b=above?f.y-gap:f.y+f.height;
    const box=side?rect(right?a+9:a-w,clamp(y-Math.floor(h/2),5,this.height-h-5),w,h):
     rect(clamp(x-Math.floor(w/2),5,this.width-w-5),above?b-h:b+gap,w,h);
    const stem=side?rect(a,y-1,9,2):rect(x-1,b,2,gap);
    // Slide perpendicular to the fixed stem, keeping it inside the label.
    if(i>=4)for(const m of this.blocked){
     if(!hits(box,m))continue;
     if(side)box.y=m.y<y?Math.ceil(m.y+m.height+4):Math.floor(m.y-h-4);
     else box.x=m.x<x?Math.ceil(m.x+m.width+4):Math.floor(m.x-w-4);
    }
    if(i>=4)for(const {frame:m,repair} of this.items){
     if(repair||!hits(box,m))continue;
     if(side)box.y=m.y<y?m.y+m.height+4:m.y-h-4;
     else box.x=m.x<x?m.x+m.width+4:m.x-w-4;
    }
    if(i>=4&&(side?box.y>y-5||box.y+h<y+5:box.x>x-5||box.x+w<x+5))continue;
    if(!this.clear(box)||!this.clear(stem))continue;
    if(this.items.some(o=>o!==item&&(!relax||!o.repair)&&(hits(o.frame,box)||!hits(f,o.frame)&&hits(o.frame,stem))))continue;
    this.blocked.push(box,stem);return {...item,box,stem};
   }
   return null;
 }
 layout(){
  this.masks=this.blocked.length;
  this.items.sort((a,b)=>a.rank-b.rank||a.id-b.id);
  let attempts=0;
  for(const item of this.items){
   if(!item.text||!this.clear(item.frame))continue;
   if(++attempts>24)break;
   let slot=this.fit(item,false);
   if(!slot&&item.rank<=1)slot=this.fit(item,true);
   if(!slot&&item.rank===0)slot={...item,box:null,stem:null};
   if(slot){this.placed.push(slot);this.blocked.push(item.frame);}
   if(this.placed.length===6)break;
  }
  return this.placed;
 }
}
