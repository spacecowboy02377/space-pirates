// No site or socket. Exercise the actual integrated Flight source + real assets offline.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url)),out=join(root,'Evidence/Placards');
const src=join(root,'Playtest/src'),load=createRequire(join(root,'Playtest/package.json'));
const run='Evidence/ScreenQA/2026-12-29T10-49-32-794Z-WqyXYk';
const reference=JSON.parse(readFileSync(join(root,run,'screen.json'),'utf8'));
const frames=readFileSync('frames.jsonl','utf8').trim().split(/\r?\n/).map(JSON.parse);
const pageSource=readFileSync(join(src,'index.html'),'utf8').replace('src="flight.js"','src="isolated.js"');
const js=`
import {Readout} from './hud.js';import {Ocean} from './stage.js';
const el=id=>document.getElementById(id);
el('menu').hidden=true;el('game').hidden=false;
const scene=new Ocean(el('sky'),el('scope'),0),hud=new Readout();
Object.assign(window,{scene,hud});`;
const bundle=await load('esbuild').build({absWorkingDir:src,bundle:true,platform:'browser',write:false,format:'esm',
 stdin:{contents:js,resolveDir:src,loader:'js'},target:'chrome110'});
const styles=new Map([['ibm-plex-mono',400],['barlow-condensed',600],['cinzel',600]]);
function asset(path){
 if(path==='style.css')return join(src,path);
 if(path==='mark.svg')return join(root,'Art/Insignia/framed.svg');
 if(/^cards\/\d+.jpg$/.test(path))return join(root,'Unity/Assets/Resources',path);
 if(/^surface\/\w+\.(png|hdr)$/.test(path))return join(root,'Unity/Assets/Resources',path);
 if(/^hull\/\w+\.json$/.test(path))return join(root,'Art/Fitout',path.slice(5));
 if(/^hull\/lod\/\d+\.glb$/.test(path))return join(root,'Art/ShipLOD/Web',path.slice(9));
 if(/^hull\/\w+\.glb$/.test(path))return join(root,/\d/.test(path)?'Art/Shipyard/Web':'Art/Harbor/Web',path.slice(5));
 for(const [name,weight] of styles)if(path===`fonts/${name}.woff2`)return join(root,`Playtest/node_modules/@fontsource/${name}/files/${name}-latin-${weight}-normal.woff2`);
 throw Error('not a mapped asset: '+path);
}
const browser=await load('playwright-core').chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 headless:true,args:['--disable-gpu','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND','--disable-extensions']});
const errors=[];
try{
 const context=await browser.newContext({offline:true,viewport:{width:960,height:600},serviceWorkers:'block',deviceScaleFactor:1});
 await context.route('**/*',async route=>{
  try{
   const url=new URL(route.request().url());assert.equal(url.origin,'https://placards.invalid');const path=url.pathname.slice(1);
   if(!path)return await route.fulfill({contentType:'text/html',body:pageSource});
   if(path==='isolated.js')return await route.fulfill({contentType:'text/javascript',body:bundle.outputFiles[0].text});
   return await route.fulfill({path:asset(path)});
  }catch(e){errors.push(e.message);await route.abort();}
 });
 const page=await context.newPage();page.on('pageerror',e=>errors.push(e.message));
 page.on('console',e=>{if(e.type()==='error')errors.push(e.text().slice(0,350));});
 await page.goto('https://placards.invalid/');assert.deepEqual(errors,[]);
 const renderer=await page.evaluate(()=>{const gl=scene.r.getContext();return gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL);});
 console.log(renderer);assert.match(renderer,/SwiftShader/);
 await page.evaluate(async()=>{await Promise.all([document.fonts.load('14px Plex'),document.fonts.load('600 13px Barlow'),document.fonts.load('600 17px Cinzel'),scene.prepare(()=>{})]);});
 assert.deepEqual(errors,[]);
 const rows=[];
 for(const frame of frames){
  const {tag,width,height,packet,target,visible,ops,labels,nativeProjection}=frame;
  await page.setViewportSize({width,height});
  const result=await page.evaluate(async ({tag,packet})=>{
   const {world:w,id,ui:u}=packet,h=w.people.find(x=>x.id===id),home=w.ships.find(x=>x.id===h.ship);
   document.querySelector('#hud').hidden=false;scene.reset();scene.resize();hud.reset();scene.snapshot(packet,home,h);
   hud.paint(packet,home,h,'',0,{x:0,y:0});await document.fonts.ready;
   // In the proofs scroll like a Crew user, without changing the stage or panel behaviour.
   if(u.tab===5&&u.foe===u.pick)document.querySelector(`[data-key="pick:${u.foe}"]`)?.scrollIntoView({block:'center'});
   scene.draw(1/60,false,{x:0,y:0});
   const marks=scene.placards.placed;
   const masks=Array.from(document.querySelectorAll('#hud > :not([hidden])'),el=>el.getBoundingClientRect().toJSON()).filter(m=>m.width&&m.height);
   const pressure=document.querySelector('#gauges .scale:nth-child(2) span');
   if(pressure.textContent!==`${Math.ceil(home.air)}% / ${Math.ceil(home.pressure)} kPa`||!pressure.getClientRects().length)throw Error('wrong home pressure');
   const meter=scene.manometer,shown=h.room===0;
   if(meter.root.visible!==shown)throw Error('stale pressure dial');
   let dial=null;
   if(shown){
    const kpa=scene.s.pressure,angle=meter.needle.rotation.z*180/Math.PI;
    if(meter.flag.visible!==(kpa<=28)||Math.abs(angle-(125-2.5*kpa))>1e-5)throw Error('wrong pressure needle');
    const pt=meter.root.getWorldPosition(scene.camera.position.clone()).project(scene.camera);
    dial={x:(1+pt.x)*innerWidth/2,y:(1-pt.y)*innerHeight/2,kpa,angle,flag:meter.flag.visible};
    if(['pressure','low','cabin'].includes(tag)){
     // Use the actual projected vertices of the half-metre bezel, not a nominal screen radius.
     const rim=meter.root.children[0].geometry.getAttribute('position'),xs=[],ys=[];
     for(let i=0;i<rim.count;i++){
      const p=scene.camera.position.clone().fromBufferAttribute(rim,i);
      if(Math.abs(Math.hypot(p.x,p.y)-.5)>.001)continue;
      meter.root.localToWorld(p).project(scene.camera);xs.push((1+p.x)*innerWidth/2);ys.push((1-p.y)*innerHeight/2);
     }
     const left=Math.floor(Math.min(...xs)),top=Math.floor(Math.min(...ys)),right=Math.ceil(Math.max(...xs)),bottom=Math.ceil(Math.max(...ys));
     if(!xs.length||left<0||top<0||right>innerWidth||bottom>innerHeight)throw Error('off-screen cabin manometer');
     const pixels=scene.ctx.getImageData(left,top,right-left,bottom-top).data;
     if(pixels.some((v,i)=>i%4===3&&v))throw Error('placard over cabin manometer');
     const strip=document.getElementById('compass').getBoundingClientRect();
     dial.bezel={left,top,right,bottom};dial.compassGap=top-strip.bottom;
     if(tag!=='cabin'&&dial.compassGap<0)throw Error('obstructed fore lock');
    }
   }
   const projected=[];
   for(const p of marks){
    if(!p.box)continue;
    const ctx=scene.ctx;ctx.save();ctx.font=(p.rank===0?'14':'13')+'px Plex,monospace';
    const measured=ctx.measureText(p.text).width;ctx.restore();
    if(measured>p.box.width-16)throw Error('clipped: '+p.text);
    for(const b of masks)for(const a of [p.frame,p.box,p.stem]){
     if(a.x<b.right&&b.x<a.x+a.width&&a.y<b.bottom&&b.y<a.y+a.height)throw Error('HUD overlap: '+p.text);
    }
    if(p.rank===0){
     const actor=scene.people.get(p.id),q=actor.parent.quaternion;
     for(const lift of [0,1.06,2.12]){
      const v=actor.getWorldPosition(scene.camera.position.clone());
      v.add(v.clone().set(0,h.room===7?-lift:lift,0).applyQuaternion(q)).project(scene.camera);
      const pt={x:(1+v.x)*innerWidth/2,y:(1-v.y)*innerHeight/2};projected.push(pt);
      const f=p.frame;if(lift===1.06&&(pt.x<f.x||pt.x>f.x+f.width||pt.y<f.y||pt.y>f.y+f.height))throw Error('displaced reticle');
     }
    }
   }
   const timing=[];let repairAnchor=null;
   if(tag==='board'){
    // Keep the ScreenQA contact witness even if the defence renderer switches to the deck outlet.
    const cut=w.holes.find(b=>b.ship===home.id&&b.done>w.frame),scar=scene.fx.scars.get(cut.id);
    const pin=marks.find(p=>p.repair&&p.id===cut.id),root=scene.fleet.get(home.id).root;
    const local=q=>scar.position.clone().set(-q.x,q.y,q.z);
    const contact=local(cut.at),outlet=local(cut.outlet);
    const project=pos=>{
     const p=pos.clone();p.y+=1.18;root.localToWorld(p).project(scene.camera);
     return {x:(1+p.x)*innerWidth/2,y:(1-p.y)*innerHeight/2};
    };
    const source=scar.position.distanceTo(outlet)<.001?'outlet':'contact';
    if(source==='contact'&&scar.position.distanceTo(contact)>.001)throw Error('unrecognised repair origin');
    repairAnchor={contact:project(contact),outlet:project(outlet),source};
    const at=repairAnchor[source];
    if(!pin||pin.x!==Math.round(at.x)||pin.y!==Math.round(at.y))throw Error('detached nanite marker');
    const paint=()=>scene.scopePaint(w,scene.s,h,{x:0,y:0},scene.fleet.get(scene.s.id).root);
    const actor=scene.people.get(u.foe),original=actor.position.clone(),first=marks[0].x;
    actor.position.z+=.6;paint();
    if(Math.abs(marks[0].x-first)<5)throw Error('used stale packet instead of rendered fighter');
    actor.position.copy(actor.parent.worldToLocal(scene.camera.localToWorld(original.clone().set(0,0,6))));paint();
    if(marks.some(p=>p.rank===0))throw Error('mirrored target');
    actor.position.copy(original);paint();if(marks[0].x!==first)throw Error('lock did not return');
    for(let i=0;i<13;i++){
     const start=performance.now();for(let j=0;j<25;j++)paint();
     if(i)timing.push((performance.now()-start)/25);
    }
   }
   return {marks,projected,timing,dial,repairAnchor,pressure:pressure.textContent,calls:scene.r.info.render.calls,heading:u.heading,readiness:document.getElementById('readiness').textContent};
  },{tag,packet});
  const focus=result.marks.find(p=>p.rank===0);
  console.log(tag,width,result.marks.map(p=>p.box?p.text:'bracket only').join(' | '));
  if(visible){
   assert.equal(focus?.text,target);assert(focus.box);assert.equal(focus.id,packet.ui.foe);
   assert.equal(focus.tint,'#ffce81');assert(result.readiness.startsWith(packet.ui.duel));
  }else assert(!focus);
  if(tag==='repair')assert(result.marks.some(p=>p.text==='ENGAGING'));
  if(['board','sidearm','repel'].includes(tag)){
   const recorded=reference.frames[tag].Beacon.readiness.match(/ROOK\s*\/\s*(\d+) HP/);
   assert.equal(target,`› P2 Rook  ${recorded[1]} HP`);
  }
  if(tag==='board'&&width===960){
   const [feet,,head]=result.projected;assert(Math.hypot(head.x-187,head.y-295)<1);
   assert(Math.hypot(feet.x-209,feet.y-331)<1);
   const wound=result.marks.find(p=>p.text==='FILLING  3 s');assert(wound);
   const {contact,outlet,source}=result.repairAnchor;
   assert(Math.hypot(contact.x-163,contact.y-265)<1);assert(Math.hypot(outlet.x-141,outlet.y-263)<1);
   assert.deepEqual([wound.x,wound.y],source==='outlet'?[141,263]:[163,265]);
  }
  const nativeMarks=ops.filter(o=>o.kind==='text'&&o.scale===1).map(({text,rect,size})=>({text,rect,size}));
  assert.equal(result.projected.length,nativeProjection.length);
  for(const [i,[x,y]] of nativeProjection.entries()){
   const p=result.projected[i];
   // Walking cabin/keel booms differ in pitch and length; check each client's own projected body above.
   if(!['cabin','keel'].includes(tag))assert(Math.hypot(p.x-x,p.y-y)<1,`${tag} ${width}: different projections at ${i}`);
  }
  rows.push({tag,width,height,nativeText:labels,nativeMarks,nativeProjection,...result});
  if(!['board','crew','attack','switch','repair','hatch','mutiny','redflag','keel','pressure','low','cabin'].includes(tag))continue;
  const save=name=>page.screenshot({path:join(out,`${name}-${width}x${height}.png`)});
  await save('flight-'+tag);
  // Existing legacy-board images are immutable pre-integration captures, not rerenders.
  if(['repair','pressure','low','cabin','keel'].includes(tag))continue; // No shared backdrop on unequal cameras.
  // Same settled cross-deck camera. Replay the managed UI draw list, NOT Unity rendering.
  await page.evaluate(ops=>{
   const c=scene.ctx;c.clearRect(0,0,innerWidth,innerHeight);document.getElementById('hud').hidden=true;
   for(const op of ops){
    if(op.kind==='button')continue;
    c.save();c.scale(op.scale,op.scale);const [x,y,w,h]=op.rect,[r,g,b,a]=op.rgba;
    c.fillStyle=`rgba(${r*255},${g*255},${b*255},${a})`;
    if(op.visible){c.beginPath();c.rect(...op.visible);c.clip();}
    if(op.kind==='fill')c.fillRect(x,y,w,h);
    else if(op.text){
     c.font=op.size+'px '+op.font;c.textBaseline='middle';
     c.textAlign=op.anchor==='MiddleCenter'?'center':op.anchor==='MiddleRight'?'right':'left';
     if(op.scale===1&&c.measureText(op.text).width>w)throw Error('native text overflow: '+op.text);
     c.beginPath();c.rect(x,y,w,h);c.clip();c.fillText(op.text,x+(c.textAlign==='center'?w/2:c.textAlign==='right'?w:0),y+h/2);
    }
    c.restore();
   }
  },ops);
  await save('managed-'+tag);
 }
 assert.deepEqual(errors,[]);assert.equal(rows.length,frames.length);
 writeFileSync(join(out,'placements.json'),JSON.stringify({renderer,reference:run+'/board-Beacon.jpg',rows},null,2)+'\n');
}finally{await browser.close();if(errors.length)console.error(errors);}
