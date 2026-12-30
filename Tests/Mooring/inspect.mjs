// Read the actual Flight controls and CPU-visible scene graph. No browser, WebGL, I/O from the client, or start-up code.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {runInNewContext} from 'node:vm';
import {createHash} from 'node:crypto';

const label=process.argv[2];
const nop=()=>{};
class Element {
  constructor(localName){Object.assign(this,{localName,textContent:'',dataset:{},children:[],style:{setProperty:nop},classList:{toggle:nop}});}
  append(...nodes){for (const n of nodes){n.parent=this;this.children.push(n);}}
  prepend(node){node.parent=this;this.children.unshift(node);}
  replaceChildren(...nodes){this.children=[];this.append(...nodes);}
  replaceWith(n){n.parent=this.parent;this.parent.children[this.parent.children.indexOf(this)]=n;}
  remove(){this.parent.children.splice(this.parent.children.indexOf(this),1);}
  get firstElementChild(){return this.children[0];}
  getContext(){return new Proxy({},{get:(obj,key)=>obj[key]??nop});}
}
const elements=new Map();
function get(id){if(!elements.has(id))elements.set(id,new Element('div'));return elements.get(id);}
const document={getElementById:get,createElement:t=>new Element(t),createTextNode:textContent=>({textContent})};
get('meter').append(new Element('i'));
async function load(){
  if(!label.startsWith('Stage-')){
    globalThis.document=document;
    const {Readout}=await import(pathToFileURL(resolve('hud.mjs')));
    const {Berth}=await import('../../Playtest/src/berth.js');
    const {Group}=await import('../../Playtest/node_modules/three/build/three.module.js');
    return {Readout,Berth,Group};
  }
  const js=readFileSync('flight.js','utf8');
  function unique(pattern){const matches=[...js.matchAll(pattern)];assert.equal(matches.length,1,'bundle seam changed: '+pattern);return matches[0];}
  // Stop before the application entry, not merely before it tries to connect. Expose the two
  // bundled classes, including their original Three helpers, without reimplementing a signal.
  const boot=unique(/var [\w$]+=new ([\w$]+),[\w$]+=\["Lean","High","Cinema"\]/g);
  const berth=unique(/this\.berth=new ([\w$]+)\(this\.system\.home\)/g);
  const group=unique(/this\.root=new ([\w$]+),this\.root\.name="Moonside \/ berth lights"/g);
  const code=js.slice(0,boot.index)+`;({Readout:${boot[1]},Berth:${berth[1]},Group:${group[1]}})`;
  return runInNewContext(code,{document,performance:{now:()=>1},TextEncoder,TextDecoder,URL,Blob,atob,btoa},{timeout:5000,filename:'staged-flight-cpu.js'});
}
const {Readout,Berth,Group}=await load();
const hud=new Readout(), port=new Group(), light=new Berth(port);
port.rotation.x=-.05;
const rows=[], rings={}, issues={};
const text=id=>get(id).textContent;
function frame(data,native){
  const w=data.world,u=data.ui,h=w.people.find(p=>p.id===data.id),s=w.ships.find(q=>q.id===h.ship);
  assert.equal(u.ship,s.id);assert.equal(u.room,h.room);assert(!h.bot);
  const shown=w.ships.find(q=>q.id===(h.aboard||h.ship));
  hud.paint(data,s,h,'',0,{x:0,y:0});
  const buttons=get('tray').hidden?[]:get('choices').children;
  assert.deepEqual(buttons.map(b=>[b.dataset.key,...b.children.map(c=>c.textContent)]),u.items.map(b=>[b.key,b.text,b.sub]));
  for(const b of buttons)assert.equal(b.localName,b.dataset.key?'button':'div');
  const keys=buttons.map(b=>b.dataset.key).filter(Boolean);
  assert.equal(text('alarm'),u.warning);
  port.position.set(-u.port.x,u.port.y,u.port.z);
  light.draw(w,shown,h,1/30);port.updateMatrixWorld(true);
  const {r,g,b}=light.glow.color, gate=light.gate, on=gate.visible&&light.root.visible;
  const signal=!light.root.visible?'Dark':r>g*4?'Barred':on?g>4*r&&b>3*r?'Clear':'Approach':r>1?'Moored':'Standby';
  assert.equal(signal,native,'lamp, gate and managed Berth.Read');
  const range=Math.hypot(shown.p.x-u.port.x,shown.p.y-u.port.y,shown.p.z-u.port.z);
  assert.equal(on,h.room===1&&h.rank===2&&['Approach','Barred','Clear'].includes(native)&&range>=1,'pilot gate');
  let axisDot=null;
  if(on){
    const dir=port.position.clone().set(-shown.p.x,shown.p.y,shown.p.z).sub(port.position).normalize();
    axisDot=dir.dot(dir.clone().set(0,0,1).transformDirection(gate.matrixWorld));
    assert(axisDot>.9999,'gate on wrong side');
    assert.equal(gate.geometry,signal==='Barred'?light.stop:light.run);
    const verts=gate.geometry.attributes.position, pt=port.position.clone();
    let n=0,min=Infinity,max=0,sum=0;
    for(let i=0;i<verts.count;i++){
      const radius=pt.fromBufferAttribute(verts,i).applyMatrix4(gate.matrixWorld).distanceTo(port.position);
      if(radius>=105)continue; // the separate outbound tails are not part of the threshold
      min=Math.min(min,radius);max=Math.max(max,radius);sum+=radius;n++;
    }
    const k=signal==='Barred'?'stop':'run',ring=rings[k];
    assert(n>0 && n===ring.vertices && min>98.5 && max<99.5 && Math.abs(sum/n-99)<.01);
    for(const [key,val] of Object.entries({min,max,mean:sum/n}))assert(Math.abs(ring[key]-val)<.0001,'gate radius parity');
    ring.flightSamples++;
  }
  return {s,h,u,w,screen:{signal,axisDot,alarm:text('alarm'),advice:text('advice'),primary:get('primary').dataset.label,
    detail:text('detail'),distance:text('dist'),readiness:text('readiness'),tip:text('guide'),toast:text('toast'),wallet:text('wallet'),
    keys,rows:u.items.filter(i=>!i.key||i.key==='dock').map(i=>i.text)},keys};
}
const same=(a,b)=>JSON.stringify(a)===JSON.stringify(b);
function inspect(sample){
  const {design,name,kind,info}=sample;
  const id=design+'/'+name;
  const faults=[];
  function check(ok,key){if(ok)return;faults.push(key);const issue=issues[key]??={count:0,first:id};issue.count++;}
  // Do not reset the live controls between the last refusal and first legal click.
  const follows=name.endsWith('/in')?name.replace(/\/in$/,'/out'):name==='capture/first-clear'?'capture/last-lock':null;
  const previous=rows.at(-1);
  if(follows)assert.equal(previous.id,design+'/'+follows);
  else {hud.reset();light.reset();}
  const origin=sample.origin&&frame(sample.origin.data,sample.origin.signal);
  const pre=frame(sample.before,sample.signal),post=frame(sample.after,sample.afterSignal);
  const {s,h,u,w,keys,screen}=pre,t=post.s,p=post.h;
  const service=a=>/Anchorage.*serviced/i.test(a.screen.alarm);
  for(const state of [pre,post])if(service(state)&&!state.s.docked)assert.fail('false service alarm '+id);
  const row={id,kind,frame:w.frame,info,screen,after:{signal:post.screen.signal,alarm:post.screen.alarm,
    toast:post.screen.toast,docked:t.docked,credits:p.credits,room:p.room,order:t.order}};
  if(kind==='dock'){
    const ok=info.expected==='Clear';
    assert.equal(s.design,design); assert(!s.docked);assert.equal(u.tab,6);
    if(info.ore){
      assert(w.nodes.some(n=>n.id===u.locked) && u.primary!=='Dock' && !keys.includes('market'));
      assert(same(origin.w,w) && /dock.*market/i.test(screen.toast),id+' G before O must not give shore access');
      assert(!keys.some(k=>/^(buy|quest):/.test(k)));
      row.origin={target:u.target,range:u.distance,marketRefusal:screen.toast};
    }else{
      assert.equal(u.locked,-1);assert(Math.abs(info.range-u.distance)<.00001,id);
    }
    assert.equal(screen.signal,info.expected,id);assert.equal(info.accepted,ok,id+' World.Act');
    assert.equal(t.docked,ok,id+' actual click');
    Object.assign(row,{position:s.p,speed:u.speed,combat:s.combat,cargo:s.cargo,gold:s.gold,credits:h.credits,order:s.order});
    Object.assign(row.after,{speed:post.u.speed,cargo:t.cargo,gold:t.gold,ammo:t.ammo});
    check(keys.includes('dock')===ok,'trade-dock-eligibility');
    if(!ok){
      assert(same(pre.w,post.w),'denial changed world '+id);
      check(!/·Dock$/.test(screen.primary),'primary-promises-dock');
      const reason={combat:/combat|lock/i,range:/99 m|range/i,helm:/helm/i,away:/away|recall/i,board:/board|repel|hostile/i}[info.cause];
      check(reason.test(post.screen.toast),'denial-reason');
      if(!keys.includes('dock'))check(screen.rows.some(r=>reason.test(r)),'missing-blocked-row-reason');
      if(info.cause==='combat')check(/combat|lock/i.test(screen.alarm),'silent-combat-alarm');
      if(!info.ore && info.cause==='range' && screen.distance==='99 m')
        check(/outside|beyond|out of range/i.test([screen.detail,screen.alarm].join(' ')),'rounds-outside-to-99');
      check(!/O to dock|Dock now/i.test(screen.advice),'false-dock-advice');
    } else {
      if(follows){
        assert(w.frame>previous.frame && w.frame-previous.frame<=5 && previous.after.toast,id+' requires a recent refusal');
        check(screen.toast!==previous.after.toast,'prior-denial-on-clear-gate');
        assert(!post.screen.toast,id+' stale denial after service');
      }
      assert(t.ammo===70&&t.air===100&&t.hull===100&&t.nav===0&&t.throttle===0&&post.u.speed===0,id+' service');
      assert.equal(post.screen.signal,'Moored');
      if(info.corrupt){
        const intact=w.people.every(a=>{
          const b=post.w.people.find(q=>q.id===a.id);
          return a.credits===b.credits && a.contract===b.contract && a.progress===b.progress;
        });
        check(intact && t.gold===s.gold && t.cargo===s.cargo,'malformed-hold-not-quarantined');
        check(/hold|cargo/i.test(post.screen.alarm)&&/invalid|check|error/i.test(post.screen.alarm),'silent-invalid-hold');
        check(!screen.rows.some(r=>/-\d+ IN HOLD/.test(r))&&!/-\d+ hold/.test(screen.wallet),'negative-hold-display');
        row.accounts=w.people.filter(a=>!a.bot).map(a=>({id:a.id,before:a.credits,after:post.w.people.find(q=>q.id===a.id).credits}));
      }else{
        assert(service(post),id+' missing anchorage alarm');
        const earned=post.w.people.reduce((n,a)=>n+(a.credits-w.people.find(b=>b.id===a.id).credits),0);
        assert.equal(earned,s.cargo+s.gold,id+' sum of human deltas'); assert(t.cargo===0&&t.gold===0);
      }
    }
  } else if(kind==='fleet'){
    assert(service(pre)&&s.docked&&h.room===5&&p.room===1&&!t.docked&&post.screen.signal==='Clear');
    if(info.target===-1)check(t.order===0&&t.nav===0&&t.throttle>0,'fulfilled-home-still-locks-helm');
    else assert(t.order===info.target&&t.nav===info.target,'non-home flagship order should persist');
    Object.assign(row.after,{throttle:t.throttle,nav:t.nav});
  } else {
    assert(s.docked && t.docked && h.room===5 && p.room===5 && screen.signal==='Dark' && post.screen.signal==='Dark' && service(pre));
    const title=['Shipwright','Armourer','Factor'][info.stall];
    if(kind==='cross'||(kind==='shop'&&!info.accepted)){
      const denial=post.screen.toast;
      check(denial.toLowerCase().includes(title.toLowerCase()) && /visit|walk|reach|go to|stall/i.test(denial),'stale-key-only-names-vendor');
    }
    Object.assign(row,{x:h.x,z:h.z,use:u.useLabel});Object.assign(row.after,{x:p.x,z:p.z,kit:p.kit,plates:t.plates,contract:p.contract});
    if(kind==='cross'){
      assert(origin.u.tab===6 && origin.u.useLabel===title && origin.keys.includes(info.key) && origin.w.frame+35===w.frame);
      row.origin={x:origin.h.x,z:origin.h.z,use:origin.u.useLabel,keys:origin.keys};
      assert(u.tab===6 && u.useLabel===['Shipwright','Armourer','Factor'][info.dest]);
      assert(keys.includes(['buy:1','buy:4','quest:1'][info.dest]) && !keys.includes(info.key));
      assert(same(pre.w,post.w) && post.screen.toast,id+' stale prior merchant order');
    }else if(kind==='reopen'){
      assert(u.useLabel===title && u.tab!==6 && post.u.tab===6 && post.u.useLabel==='' && p.x===0 && p.z===0
        && !post.keys.some(k=>/^(buy|quest):/.test(k)),id+' G must re-enter at the entrance (ShopActions)');
      check(/G\s+(?:market )?(?:entrance|reset|return)/i.test(screen.tip) && /E\s+/.test(screen.tip),'G-unannounced-reentry');
    }else{
      assert.equal(kind,'shop');
      const active=info.vendor===info.stall, listed=keys.filter(k=>/^(buy|quest):/.test(k));
      assert.equal(info.opened,active);assert.equal(u.useLabel,active?title:'');
      assert.equal(listed.includes(info.key),info.accepted);assert.equal(info.accepted,active);
      if(!active){assert.equal(listed.length,0);assert(same(pre.w,post.w)&&post.screen.toast,id+' stale purchase');}
      else if(info.stall===2)assert(p.contract===1 && h.contract===0 && h.credits===p.credits);
      else if(info.stall===1)assert(p.kit===1 && h.kit===0 && h.credits-p.credits===85);
      else assert(t.plates===1 && s.plates===0 && h.credits-p.credits===110);
      check(active===info.inside,'stall-inclusive-edge');
      if(active){
        check(!/walk to a stall/i.test(screen.readiness),'at-stall-still-walk');
        check(!screen.rows.some(r=>/walk forward/i.test(r)),'at-stall-trade-directions');
      }else if(name.endsWith('/gap')){
        check(!screen.rows.some(r=>/walk forward/i.test(r)),'gap-forward-will-miss');
      }
    }
  }
  rows.push({...row,faults});
}
const raw=readFileSync('frames.ndjson','utf8');
for(const l of raw.trim().split(/\r?\n/)){
  const sample=JSON.parse(l);
  if(sample.kind==='ring'){rings[sample.barred?'stop':'run']={...sample,flightSamples:0};continue;}
  try{inspect(sample);}catch(e){console.error(sample.design,sample.name);throw e;}
}
assert.equal(new Set(rows.map(r=>r.id)).size,rows.length);
const hulls={};
for(const d of [2,5,10,24]){
  const block=rows.filter(r=>r.id.startsWith(d+'/'));
  assert.equal(block.filter(r=>r.id.includes('/axis/')).length,24);
  for(const kind of ['dock','fleet','shop','reopen','cross'])assert(block.some(r=>r.kind===kind));
  hulls[d]=block.length;
}
light.dispose();
const count=kind=>rows.filter(r=>r.kind===kind).length;
const summary={hulls,probes:rows.length,affected:rows.filter(r=>r.faults.length).length,findings:Object.keys(issues).length,
  dockAttempts:count('dock'),dockDenied:rows.filter(r=>r.kind==='dock'&&!r.info.accepted).length,
  shopAttempts:count('shop'),staleCrossings:count('cross'),reentries:count('reopen'),castOffs:count('fleet'),issues};
process.stdout.write(JSON.stringify({label,summary,rings,framesSha256:createHash('sha256').update(raw).digest('hex'),rows}));
