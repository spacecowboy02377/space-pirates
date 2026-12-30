import {register} from 'node:module';
import {createHash} from 'node:crypto';
import {createInterface} from 'node:readline';
import assert from 'node:assert/strict';
import {Vector3} from '../../Playtest/node_modules/three/build/three.module.js';
register('./loader.mjs',import.meta.url);
const {recorder}=await import('./flight.mjs');
const observe=recorder(),v=p=>new Vector3(p.x,p.y,p.z),sub=(a,b)=>v(a).sub(v(b));
const rad=Math.PI/180,wrap=a=>Math.atan2(Math.sin(a*rad),Math.cos(a*rad))/rad;
const short=n=>+n.toFixed(4),gap=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1]);
const report={frames:0,checks:0,failed:0,totals:{},failures:{},hulls:{},witness:{}};
const orderHash=createHash('sha256');
const stimulusHash=createHash('sha256');
report.focus={};report.sectionDriftMax={};report.offscreenStationFrames={};
let id,group,hull,previous;
function check(key,ok,detail={}){
 report.checks++;report.totals[key]=(report.totals[key]??0)+1;
 if(ok)return;
 report.failed++;
 const issue=report.failures[key]??={count:0,byGroup:{},first:{id,...detail}};
 issue.count++;issue.byGroup[group]=(issue.byGroup[group]??0)+1;
}
const witness=(key,example)=>report.witness[key]??={id,...example};
function coords(view,goal){
 const d=sub(goal,view.eye.p),{right,up,front}=view.eye;
 const dx=d.dot(v(right)),dy=d.dot(v(up)),z=d.dot(v(front));
 const f=view.h/(2*Math.tan(view.fov*rad/2));
 return {dx,dy,z,f,x:view.w/2+dx*f/z,y:view.h/2-dy*f/z};
}
function decoded(client,view){
 if(client==='Flight'){
  const arrow=view.arrows[0],marker=view.labels.find(t=>t.text.endsWith(' m'))?.origin;
  const sign=arrow&&[arrow[0][0]-(arrow[1][0]+arrow[2][0])/2,arrow[0][1]-(arrow[1][1]+arrow[2][1])/2];
  return {marker,sign,arrow:arrow?.[0],cross:view.circles[0],bearing:view.card.bearing,distance:view.card.distance};
 }
 const card=view.labels[0].text.split('/').at(-1).trim(),distance=view.labels[2].text.split('/').at(-1).trim();
 const diamond=view.labels.find(t=>t.text==='◇');
 const direction={'◀':[-1,0],'▶':[1,0],'▲':[0,-1],'▼':[0,1]};
 const edge=view.labels.find(t=>direction[t.text]);
 const cross=view.boxes.find(b=>b.width===15&&b.height===2&&b.col===2);
 return {marker:diamond&&[diamond.x,diamond.y],sign:edge&&direction[edge.text],arrow:edge&&[edge.x,edge.y],
         cross:cross&&[cross.x+7,cross.y+1],bearing:card,distance};
}
function cardChecks(client,view,out,p,ship,lock){
 const d=sub(lock,ship.p),forward=v(ship.f),right=v(ship.p).normalize().cross(forward).normalize();
 const x=d.dot(right),z=d.dot(forward),span=Math.hypot(x,z),angle=Math.atan2(x,z)/rad;
 const {bearing,distance}=out,u=p.ui,info={bearing,x:short(x),z:short(z),angle:short(angle)};
 check(client+' hull-centre metres',Math.abs(parseInt(distance)-d.length())<=.501&&Math.abs(u.distance-d.length())<.002,{distance,expected:d.length()});
 if(span<.01){
  check(client+' vertical label has no fictitious azimuth',!bearing.includes('°')&&new RegExp(u.height>0?'above':'below','i').test(bearing),info);
 }else{
  const printed=Number(bearing.match(/(\d+)°/)?.[1]);
  check(client+' signed bow-relative degrees',Math.abs(wrap(u.bearing-angle))<Math.max(.003,.0004/span*60)&&Math.abs(printed-Math.abs(u.bearing))<=.501,info);
  if(Math.abs(x)>.01)check(client+' hull side',new RegExp(x<0?'port':'starboard','i').test(bearing),info);
  if(Math.abs(x)<.001&&span>5)check(client+' centreline label',new RegExp(z<0?'astern':'ahead','i').test(bearing),info);
 }
 if(group==='drag'&&p.sample.dx){
  const relative=v(view.eye.front),yaw=Math.atan2(relative.dot(right),relative.dot(forward))/rad;
  const delta=wrap(yaw-previous[client]);
  witness(client+' drag '+Math.sign(p.sample.dx),{dx:p.sample.dx,change:short(delta),yaw:short(yaw)});
  check(client+' horizontal drag turns view with pointer',Math.sign(delta)===Math.sign(p.sample.dx),{dx:p.sample.dx,change:short(delta)});
 }
 if(group==='drag'&&p.sample.wheel){
  const limits=client==='Flight'?[32,152,-53,78]:[35,132,-58,80],i=+(p.sample.wheel>0);
  check(client+' real scroll and elevation stops',view.zoom===limits[i]&&view.elevation===limits[i+2]);
 }
 return Math.atan2(v(view.eye.front).dot(right),v(view.eye.front).dot(forward))/rad;
}
function projection(client,view,out,p,ship,other){
 const flight=client==='Flight',u=p.ui,q=p.sample,gun=u.room===3||u.room===4;
 const goal=view.target? v(view.target.p):v(u.point);
 if(gun&&view.target){
  const off=sub(p.aim,other.p),up=v(other.p).normalize(),front=v(other.f),right=up.clone().cross(front).normalize();
  for(const [name,dir] of [['right',right],['up',up],['front',front]])goal.addScaledVector(v(view.target[name]),off.dot(dir));
 }
 const drift=v(view.goal).distanceTo(goal);
 report.sectionDriftMax[client]=Math.max(report.sectionDriftMax[client]??0,short(drift));
 check(client+' follows interpolated section',drift<.003,{drift:short(drift),section:u.zoneName});
 const {dx,dy,z,x,y}=coords(view,view.goal),{w,h}=view;
 const edgeX=flight?.03*w:56,top=flight?.07*h:185,bottom=flight?.07*h:235;
 const visible=z>(flight?.14:.1)&&z<12000&&x>edgeX&&x<w-edgeX&&y>top&&y<h-bottom;
 const eye=v(view.eye.p),segment=sub(view.goal,view.eye.p);
 const closest=eye.clone().addScaledVector(segment,Math.min(1,Math.max(0,-eye.dot(segment)/segment.lengthSq())));
 assert.ok(closest.length()>967,'eye is outside this clear-sight suite: '+id);
 const info={dx:short(dx),dy:short(dy),depth:short(z),zoom:view.zoom,ndc:[short(2*x/w-1),short(1-2*y/h)],
             marker:out.marker?.map(short),arrow:out.arrow?.map(short),cross:out.cross?.map(short)};
 const axes=[v(view.eye.right),v(view.eye.up),v(view.eye.front)];
 check(client+' finite orthonormal lens',axes.every(a=>Math.abs(a.length()-1)<.00002)&&axes[0].clone().cross(axes[1]).dot(axes[2])>.99995&&
       Number.isFinite(dx+dy+z)&&view.labels.every(t=>Number.isFinite(t.x+t.y)),info);
 if(!gun&&q.focus&&q.reset){
  const sample=report.focus[client]??={frames:0,outsideScreen:0,outsideTagArea:0};
  sample.frames++;
  if(!visible)sample.outsideTagArea++;
  if(z<=0||x<0||y<0||x>w||y>h)sample.outsideScreen++;
  check(client+' target camera retains sight at zoom limits',visible,info);
  if(!visible)witness(client+' lost focus',info);
 }
 if(!gun&&!q.focus&&q.reset){
  const a=q.az*rad,b=q.el*rad;
  const expected=v(ship.f).multiplyScalar(Math.cos(a)*Math.cos(b)).addScaledVector(v(ship.p).normalize(),-Math.sin(b))
                     .addScaledVector(v(ship.p).normalize().cross(v(ship.f)),Math.sin(a)*Math.cos(b));
  check(client+' settled orbital axis',axes[2].distanceTo(expected)<.00005,info);
 }
 if(u.sightNote){
  check(client+' parked lock actually refused',p.accepted===false,{note:u.sightNote});
  if(group==='park'){
   const reason=q.tag==='park/friendly'?/friendly/i:q.tag==='park/opposite'?/bears/i:q.tag==='park/axial'?/arc/i:/no hostile/i;
   check(client+' correct parked reason',reason.test(u.sightNote),{note:u.sightNote});
  }
  check(client+' parked note instead of target',!out.marker&&!out.arrow&&!out.cross&&view.labels.some(t=>t.text.toUpperCase()===u.sightNote.toUpperCase()),info);
  const axis=v(view.home.right).multiplyScalar(u.watchAxis.x).addScaledVector(v(view.home.up),u.watchAxis.y).addScaledVector(v(view.home.front),u.watchAxis.z).normalize();
  check(client+' outward parked axis',axis.dot(axes[2])>.998,info);
  return;
 }
 if(gun){
  const printed=view.labels.slice(flight?0:3).map(t=>t.text);
  const message=printed.join(' ');
  const range=u.room===3?sub(p.aim,p.from).length():sub(u.point,ship.p).length();
  const label=message.match(/(?:^|\s)([<>]?)(\d+)\s*m\b/i);
  const detail={accepted:p.accepted,centre:short(u.distance),range:short(range),printed,advice:u.advice,trim:[q.tx,q.ty]};
  if(group==='pole')witness(`${client} ${q.tag}`,{...detail,...info,trimVelocityDelta:p.trimVelocityDelta});
  if((group==='range'||group==='lead'||group==='watch')&&!q.tag.includes('limit-'))witness(`${client} ${q.tag}`,detail);
  if(!visible)report.offscreenStationFrames[client]=(report.offscreenStationFrames[client]??0)+1;
  if(q.reset){
   check(client+' settled station centres physical lock',visible&&gap([x,y],[w/2,h/2])<.25,info);
   if(group!=='park')check(client+' station lens FOV',Math.abs(view.fov-(u.room===3?34:47))<.001,info);
  }
  if(visible){
   const boundary=q.tag==='range/muzzle-510.2'?'>510':q.tag==='watch/range-109.99'?'<110':null;
   if(boundary)check(client+' rounded metres preserve strict fire limit',message.toLowerCase().includes(boundary+' m'),detail);
   // Check the exact selected section / warning and range in addition to the
   // independent shot and physical-range oracles below. A legal countertrim
   // can restore the bore, so only a refused arc may replace the caption.
   const warning=u.sightWarning||(!p.accepted&&u.arcStop>0?'Arc blocked · adjust trim':'');
   const caption=flight?((warning||((u.verticalSight?'Vertical · ':'')+u.zoneName))+'  /  '+u.sightMetres).toUpperCase():
    (warning?warning+' / ':u.verticalSight?'Vertical / ':'')+u.sightMetres;
   check(client+' single current station caption',printed.filter(t=>t===caption).length===1&&printed.length===(flight?1:2)&&
    (flight||printed.includes('◇'))&&!out.arrow,{...detail,caption});
   // A refused lookout prints both the limit and the measured distance:
   // 'Close to <110 m / 212 m'. Only the last field is a distance.
   if(!p.accepted){
    const measured=message.match(/(?:^|\s)([<>]?)(\d+)\s*m$/i);
    check(client+' displayed metres on refused locks',!!measured&&Math.abs(+measured[2]-range)<=.501,detail);
   }
   if(p.accepted){
    const df=.11*h/Math.tan(view.fov*rad/2);
    const vertical=q.tag.startsWith('pole/lookout-');
    if(vertical){
     check(client+' vertical station trim is not a false lateral cue',!!out.cross&&gap(out.cross,[x,y])<.2&&/vertical|no trim/i.test(message),{...info,...detail});
    }else{
     const aimX=x+q.tx*df,aimY=y-q.ty*df,radar=view.radar;
     const overlaps=(a,b,r)=>a+r>radar.x&&a-r<radar.x+radar.width&&b+r>radar.y&&b-r<radar.y+radar.height;
     if(!flight&&overlaps(aimX,aimY,8)){
      // A real occupied radar rectangle warrants an offset corner, not a false precision cross.
      const amber=view.boxes.filter(b=>b.col===3&&Math.min(b.width,b.height)===2);
      check(client+' radar-constrained trim is an amber corner',!out.cross&&amber.length===2&&
       amber.every(b=>!overlaps(b.x+b.width/2,b.y+b.height/2,1)&&gap([b.x,b.y],[aimX,aimY])<45),{...info,amber,radar});
     }else check(client+' legal shot has correct unclamped crosshair',!!out.cross&&gap(out.cross,[aimX,aimY])<.2,info);
    }
    check(client+' rangefinder follows actual fire gate metres',!!label&&Math.abs(+label[2]-range)<=.501,detail);
   }else{
    const why=q.tag.endsWith('grace')?/protect|grace/i:q.tag.endsWith('empty')?/ammo|empty|magazine/i:q.tag.endsWith('reload')?/reload/i:
     group==='lead'?/arc|trim|traverse/i:/range|close|under|within/i;
    check(client+' refused lock has a sight warning',why.test(message),detail);
    check(client+' no live crosshair on refused shot',!out.cross,detail);
   }
  }
 }
 if(visible){
  if(!gun){
   check(client+' actual on-screen lock position',!!out.marker&&gap(out.marker,[x,y])<.12&&!out.arrow,info);
   check(client+' on-screen tag metres',view.labels.some(t=>/^\d+ m$/.test(t.text)&&Math.abs(parseInt(t.text)-u.distance)<=.501),info);
  }
 }else{
  const edge=out.arrow??out.marker;
  check(client+' direction cue present offscreen',!!edge,info);
  check(client+' no stale target or range on edge cue',!!out.arrow&&!out.marker&&view.labels.slice(flight?0:3).length===(flight?0:1),info);
  if(edge){
   check(client+' finite edge cue',edge[0]>0&&edge[0]<w&&edge[1]>0&&edge[1]<h,info);
   if(Math.abs(dx)>Math.max(.01,Math.abs(dy)*.05)){
    const side=Math.sign(dx),tip=Math.sign(edge[0]-w/2);
    check(client+' correct side before perspective divide',tip===side&&(!out.sign||Math.abs(dx)<Math.abs(dy)||Math.sign(out.sign[0])===side),info);
    if(z<0){hull.rear[client][side<0?'left':'right']++;witness(client+' rear '+side,info);}
   }
   if(Math.abs(dy)>Math.max(1,Math.abs(dx)*4)){
    const vertical=dy>0?edge[1]<h*.35:edge[1]>h*.65;
    check(client+' vertical cue points above or below',vertical&&(!out.sign||Math.sign(out.sign[1])===-Math.sign(dy)),info);
   }
  }
  if(gun||q.tx||q.ty)check(client+' no reticle on invisible lock',!out.cross,info);
 }
 if(group==='crossing'){
  check(client+' moving stern pass behind lens',z<0,info);
  if(Math.abs(dx)<5)witness(client+' crossing '+Math.sign(dx),info);
 }
 if(group==='trim'&&(!other||u.friendly))check(client+' no aim trim over non-hostile helm lock',!out.cross,info);
}
for await(const line of createInterface({input:process.stdin,crlfDelay:Infinity})){
 const p=JSON.parse(line),{world,ui:u,sample:q,native}=p;
 const hand=world.people.find(x=>x.id===p.id),ship=world.ships.find(x=>x.id===hand.ship),other=world.ships.find(x=>x.id===u.locked);
 const lock=other?.p??world.nodes.find(n=>n.id===u.locked)?.p??u.port;
 id=`${ship.design}:${q.tag}:${world.frame}:${q.az}/${q.el}/${q.zoom}`;group=q.tag.split('/')[0];
 hull=report.hulls[ship.design]??={frames:0,groups:{},rear:{Flight:{left:0,right:0},Native:{left:0,right:0}},wraps:0,fired:0,refused:0};
 if(p.accepted!==null){hull[p.accepted?'fired':'refused']++;orderHash.update(JSON.stringify([id,p.accepted,p.bolt]));}
 stimulusHash.update(JSON.stringify([p.sample,p.id,world,u.locked,u.zone,u.kind,p.aim,p.from]));
 if(p.accepted&&q.tx&&group==='lead')check('legal countertrim is not described as blocked',!/arc blocked/i.test(u.advice)||/zero trim|untrimmed|no trim/i.test(u.advice),{advice:u.advice,tx:q.tx});
 if(group==='park')check('friendly, wrong arc and nonhostile park the station',!!u.sightNote);
 hull.frames++;hull.groups[group]=(hull.groups[group]??0)+1;report.frames++;
 check('authoritative centre and selected point',sub(u.point,lock).length()<.001&&sub(u.aimPoint,p.aim).length()<.001);
 const flight=observe(p,ship,hand),frame={bearing:u.bearing};
 if(group==='yaw'&&!q.reset){
  if(Math.abs(previous.bearing-u.bearing)>300)hull.wraps++;
  check('yaw crosses signed seam continuously',Math.abs(wrap(previous.bearing-u.bearing))<6.1);
 }
 const names=[];
 for(const [client,view] of Object.entries({Flight:flight,Native:native})){
  const out=decoded(client,view);
  frame[client]=cardChecks(client,view,out,p,ship,lock);
  names.push(out.bearing.toLowerCase().replaceAll(' ',''));
  projection(client,view,out,p,ship,other);
 }
 check('same label on both clients',names[0]===names[1],{names,raw:u.bearing});
 if(group==='drag'&&q.dx)check('equal angular drag through wrap',Math.abs(wrap(frame.Flight-frame.Native))<.01,{flight:frame.Flight,native:frame.Native});
 if(q.reset&&!q.focus&&u.room===1){
  check('reflected settled orientation parity',sub(flight.eye.front,native.eye.front).length()<.0001);
  if(native.zoom===flight.zoom)check('matched zoom eye parity',sub(flight.eye.p,native.eye.p).length()<.002);
 }
 previous=frame;
}
assert.deepEqual(Object.keys(report.hulls),['2','5','10','24']);
for(const h of Object.values(report.hulls)){
 assert.ok(h.wraps>0&&h.groups.crossing>0&&h.groups.focus>0&&h.groups.pitch>0&&h.fired>0&&h.refused>0);
 for(const side of Object.values(h.rear))assert.ok(side.left>0&&side.right>0);
}
report.fireOrderSHA256=orderHash.digest('hex');
report.stimulusSHA256=stimulusHash.digest('hex');
console.log(JSON.stringify(report));
