export const $=id=>document.getElementById(id);
export const all=sel=>Array.from(document.querySelectorAll(sel));
export const say=(id,text)=>{const item=$(id);if(item.textContent!==text)item.textContent=text;};
export const ships=[
  [2,'Keelwing','Inverted cutter',44,'#57efff'],[5,'Silk Knife','Solar clipper',48,'#ff89be'],
  [10,'Shearwater','Siege frigate',38,'#ff9965'],[24,'Secondhand Ghost','Signal galleon',41,'#c899ff']
];
export const rooms=['Cabin','Helm','Deck','Gun','Watch','Market','Boarding','Keel'];
const keys=[['1','Helm','helm',1],['2','Cabin','cabin',0],['3','Deck','deck',2],['4','Gun','gun',3],['5','Watch','look',4],['6','Keel','belly',7]];
const panels=[['Tab','Chart'],['I','Stations'],['K','Gunnery'],['H','Repairs'],['J','Crew'],['U','Trade'],['F1','Guide']];
const $el=(tag,cls,txt='')=>{let e=document.createElement(tag);e.className=cls;e.textContent=txt;return e};
function label(button,key,text){const name=`${key}·${text}`;if(button.dataset.label===name)return;button.dataset.label=name;button.replaceChildren($el('kbd','',key),document.createTextNode(text));}
function command(text,key,kbd){let b=$el('button','');b.type='button';b.dataset.key=key;label(b,kbd,text);return b;}
const bar=(label,val,max,suffix,col)=>{
 let el=$el('div','scale',label),f=$el('b',''),fill=$el('i','');el.style.setProperty('--c',col);fill.style.width=Math.max(0,Math.min(100,100*val/max))+'%';f.append(fill);el.prepend($el('span','',suffix));el.append(f);return el;
};
// Same public signed Hand.id and cell budget as Solar.Callsigns.Pirate.
export function callsign(p,cells=16){
 const tag=pirateTag(p.id),name=p.name||'';
 let room=cells-tag.length-1,n=0;
 for(const c of name){
  const size=c.charCodeAt(0)>127||'DHMNQWmw'.includes(c)?2:1;
  if(room<size+(n+1<name.length?1:0))break;
  room-=size;n++;
 }
 return n?tag+' '+name.slice(0,n).trimEnd()+(n<name.length?'…':''):tag;
}
const pirateTag=id=>id<0?'B'+(-id):'P'+id;
const service='Anchorage • repairs and supplies • +';
export function signalText(e){
 if(e.who&&e.victim&&(e.kind==='bullet'||e.kind==='cutlass')){
  const from=pirateTag(e.who),to=pirateTag(e.victim);
  let width=from.length+to.length+2;
  for(const c of e.text)width+=c!=='…'&&(c.charCodeAt(0)>127||'DHMNQWmw'.includes(c))?2:1;
  return `${from} ${width<=30?e.text:'hit'} ${to}`;
 }
 if(e.kind==='buy'&&e.who>0)return `${pirateTag(e.who)} · ${e.text}`;
 if(e.kind==='dock'&&e.text.startsWith(service))return `Base ${e.text.slice(service.length)} · see Voyage log`;
 return e.text;
}
export class Readout {
 constructor(){
  for(const [k,name,cmd] of keys)$('stations').append(command(name,cmd,k));
  panels.forEach(([k,name],i)=>$('navigation').append(command(name,'tab:'+(i+1),k)));
  this.items='';this.log='';this.signal=0;this.now=0;this.tab=-1;this.pressed=0;
 }
 message(text){if(text){say('toast',text);this.now=performance.now()+3200;}}
 reset(){this.signal=0;this.log='';this.items='';this.tab=-1;this.now=0;this.fireKey='';$('log').replaceChildren();say('toast','');}
 paint(data,ship,hand,radio,fps,trim){
  const {world:w,ui:u}=data;
  $('hud').classList.toggle('recovering',!!u.recovering);
  if(data.signal!==this.signal){this.signal=data.signal;if(data.notice)this.message(data.notice);else this.now=0;}
  if(this.now<performance.now())say('toast','');
  say('ownCode',`Hull ${String(ship.design).padStart(2,'0')}  /  #${ship.id}`);
  say('wallet',`${hand.credits} cr  ·  ${u.invalidHold?'check hold':(ship.gold+ship.cargo)+' hold'}`);
  say('ownName',ship.name);say('berth',`${u.rankName}   /   ${u.roomName}`);
  $('gauges').replaceChildren(bar('Structure',ship.hull,100,Math.ceil(ship.hull)+'%',ship.hull<40?'var(--warning)':'var(--cream)'),bar('Air / pressure',ship.air,100,Math.ceil(ship.air)+'% / '+Math.ceil(ship.pressure)+' kPa',u.leaks?'var(--warning)':'var(--cyan)'),bar('Curtains',u.sail,1,Math.round(u.sail*100)+'%','var(--gold)'));
  $('suit').replaceChildren(bar('EVA tank',hand.tank,u.tankMax,hand.tank.toFixed(1)+' s',hand.tank<8?'var(--warning)':'var(--cyan)'));
  $('health').replaceChildren(bar(callsign(hand,13),hand.hp,u.hpMax,Math.ceil(hand.hp)+' HP','var(--cream)'));
  $('radio').textContent=(data.online?`V  ${radio}`:'SOLO')+(fps>0?'  ·  '+Math.round(fps)+' FPS':'')+(data.online&&data.host?`  ·  ${data.channels} LINK`:'');
  say('bearing',u.bearingLabel);say('dist',u.locked===-1&&u.distance>99&&u.distance<99.5?'>99 m':Math.round(u.distance)+' m');
  say('target',u.target);say('detail',u.details+(Math.abs(u.height)>4?'  /  '+(u.height<0?'−':'+')+Math.round(Math.abs(u.height))+' m':''));
  $('pilot').disabled=!u.canPilot;
  $('pilot').dataset.key=u.courseKey||'course';
  say('pilot',!u.canPilot?u.pilotHint:ship.nav===u.locked?'Cancel ↵':'Set course ↵');$('pilot').classList.toggle('on',ship.nav===u.locked);
  const sol=Math.round(Math.abs(u.windZ)*100);
  say('speeds',`SOL ${sol?(u.windZ<0?'-':'+'):''}${sol}   /   ALT ${Math.round(u.altitude)} m   /   ${u.speed.toFixed(1)} m/s`);
  say('alarm',u.warning);$('alarm').style.color=ship.docked?'var(--cyan)':'';
  say('advice',u.advice||'');
  say('guide',u.tip.replace('Click gun bracket to fire','Arrows trim · Space fires'));
  const clock=u.readiness||'Ready',aim=trim.x||trim.y?`  /  AIM ${Math.round(trim.x*100)}, ${Math.round(trim.y*100)}`:'';
  const trade=u.useLabel?u.useLabel+(u.tab===6?' • Shift+Tab for rows':' • E for Trade'):hand.z<2?'W • approach a stall':'A / D • move across to a stall';
  say('readiness',(hand.room===5?trade:`${clock}   /   ${ship.ammo} rounds   /   ${ship.flares} flare${ship.flares===1?'':'s'}   /   ${Math.round(ship.throttle*100)}% sail${aim}`));
  const holding=!!ship.focus&&ship.focus===u.locked&&u.secondaryKey==='hold:'+u.locked;
  this.fireKey=holding||u.secondaryKey==='confirm:'+u.locked?u.secondaryKey:'';
  $('primary').dataset.key=u.primaryKey||'primary';
  label($('primary'),'Space',u.primary);label($('secondary'),'F',u.secondary);$('secondary').classList.toggle('on',holding);label($('sector'),'Z',u.zoneName);
  if(u.recovering)say('readiness','');
  else if(u.duel)say('readiness',`${u.duel}   ·   ${clock}`);
  keys.forEach((v,i)=>$('stations').children[i].classList.toggle('on',v[3]===u.room||u.room===6&&v[3]===2));
  panels.forEach((v,i)=>$('navigation').children[i].classList.toggle('on',i+1===u.tab));
  this.showPanel(u);
  const entries=w.events.filter(e=>(e.ship===ship.id||hand.aboard&&e.ship===hand.aboard)&&w.frame-e.frame<170).slice(-4).reverse();
  const ev=entries.map(e=>e.id).join('-');if(ev!==this.log){this.log=ev;$('log').replaceChildren(...entries.map(e=>$el('div',e.kind==='breach'||e.kind==='alarm'?'red':'',signalText(e))));}
  $('activity').hidden=!u.activity;
  if(u.activity){$('meter').firstElementChild.style.width=(u.fraction*100)+'%';say('meterText',u.activity+'   /   '+Math.floor(u.fraction*100)+'%');}
  $('loss').hidden=!!hand.exiled||ship.mode!==3&&ship.mode!==4;
  if(!$('loss').hidden){$('loss').querySelector('h2').textContent=ship.mode===3?'Hull split':'Air exhausted';const b=$('loss').querySelector('button');b.disabled=ship.wreck>25;b.textContent=b.disabled?'Rescue in '+Math.ceil(ship.wreck-25)+' s':'Relaunch';}
  this.radar(w,ship,u);
 }
 showPanel(u){
  const tray=$('tray'),active=document.activeElement,inside=active?.closest?.('#tray');
  if(!u.tab){if(inside)$('sky').focus();tray.hidden=true;this.tab=0;return;}
  tray.hidden=false;
  say('sheet',u.heading);let choices=$('choices');
  const code=JSON.stringify(u.items);if(code!==this.items){
   this.items=code;
   const copy=Array.from(choices.children);u.items.forEach(({key,text,sub,tone},i)=>{
    let e=copy[i];const tag=key?'button':'div';if(!e||e.localName!==tag||e.dataset.key!==key){const t=$el(tag,'row');t.dataset.key=key;t.append($el('span',''),$el('em',''));if(e)e.replaceWith(t);else choices.append(t);e=t;}
    e.className='row'+(tone===1?' on':tone===2?' hot':'');e.children[0].textContent=text;e.children[1].textContent=sub;
   });copy.slice(u.items.length).forEach(e=>e.remove());
   // Orders can move as ranges change. Never arm the replacement at the old index.
   if(inside&&this.tab===u.tab&&!active.isConnected){
    const same=Array.from(choices.children).find(b=>b.dataset.key===active.dataset.key);
    (same||tray).focus();
   }
  }
  if(this.tab!==u.tab){choices.scrollTop=0;this.tab=u.tab;if(inside)tray.focus();}
 }
 radar(w,s,u){
  const ctx=$('radar').getContext('2d'),pi=2*Math.PI;
  ctx.setTransform(2,0,0,2,185,185);ctx.clearRect(-93,-93,186,186);
  const circle=(x,y,r,color,fill=false)=>{ctx.beginPath();ctx.arc(x,y,r,0,pi);if(fill){ctx.fillStyle=color;ctx.fill()}else{ctx.strokeStyle=color;ctx.stroke()}};
  circle(0,0,81,'#04101fce',true);ctx.lineWidth=1;for(let r of [32,59,81])circle(0,0,r,'#96d5e34b');
  function line(x,y,X,Y,col){ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(X,Y);ctx.strokeStyle=col;ctx.stroke()}
  for(let i=0;i<60;i++){let a=i*pi/60,r=i%5?81:78;line(r*Math.cos(a),r*Math.sin(a),84*Math.cos(a),84*Math.sin(a),'#aee4ee77');}
  line(-80,0,80,0,'#b3e3ec30');line(0,-80,0,80,'#b3e3ec30');
  let p=s.p,f=s.f,d=Math.hypot(p.x,p.y,p.z),right=[(p.y*f.z-p.z*f.y)/d,(p.z*f.x-p.x*f.z)/d,(p.x*f.y-p.y*f.x)/d];
  const pin=(id,pos,c,r)=>{
   let dx=pos.x-p.x,dy=pos.y-p.y,dz=pos.z-p.z,dist=Math.hypot(dx,dy,dz);
   if(dist>600&&id!==u.locked&&id!==-1)return;
   let x=dx*right[0]+dy*right[1]+dz*right[2],y=-(dx*f.x+dy*f.y+dz*f.z);
   if(dist>600&&Math.hypot(x,y)<.01){x=0;y=-1;}
   const k=Math.min(dist>600?Infinity:.136,74/(Math.hypot(x,y)||1));x*=k;y*=k;
   if(id===u.locked){line(0,0,x,y,c+'66');circle(x,y,r+3,c)}circle(x,y,r,c,true);
  };
  w.nodes.filter(n=>n.cool===0).forEach(n=>pin(n.id,n.p,n.gold?'#f5bd5c':'#9fbcca',2));pin(-1,u.port,'#72deb9',4);
  w.ships.filter(n=>n.id!==s.id&&!n.docked&&n.mode!==3&&n.mode!==4).forEach(t=>pin(t.id,t.p,(t.leader||t.id)===(s.leader||s.id)?'#68fcda':'#ff836c',4));
  ctx.lineWidth=2;
  const flow=Math.hypot(u.windX,u.windZ);
  if(flow>=.005){
   const scale=Math.max(33,10/flow);
   line(0,0,u.windX*scale,-u.windZ*scale,'#7bffe8');
  }
  line(0,-6,-4,5,'#ffffff');line(0,-6,4,5,'#ffffff');
  say('radarcap',s.nav?'Pilot engaged':'Tactical  /  600 m');
 }
}
