// Run the real Ocean.snapshot and frame with the one-line constructor handoff.
import assert from 'node:assert/strict';
import {writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {gunzipSync} from 'node:zlib';
import {prepare,sha,chromium,root,routeLocal} from '../FleetPerf/site.mjs';
import {install} from '../Breakup/witness.mjs';
import {tape,managed} from '../Breakup/input.mjs';
const site=await prepare(managed.stage,process.argv[2]),rows=gunzipSync(tape).toString().trim().split('\n').map(JSON.parse);
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
 args:['--enable-webgl','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-background-networking','--disable-component-update','--host-resolver-rules=MAP * ~NOTFOUND']});
const errors=[],records=[];
try{
 const ctx=await browser.newContext({viewport:{width:960,height:540},offline:true,serviceWorkers:'block'});
 await routeLocal(ctx,site,null,null,errors);await ctx.addInitScript(install);
 const page=await ctx.newPage();page.on('pageerror',e=>errors.push(e.message));page.on('websocket',()=>errors.push('socket'));
 await page.goto('https://fleet.invalid/');
 for(const name of ['coast','hit','air']){
  const meta=await page.evaluate(()=>window.enter());assert.match(meta.driver,/SwiftShader/);
  const data=rows.filter(r=>r.name===name);
  const test=await page.evaluate(({name,data})=>{
   const o=window.__fleetOcean;
   const shot=(tag,far=false,first=false)=>{
    const {subject,eye:packet}=data.find(r=>r.tag===tag),w=packet.world;
    const own=w.people.find(h=>h.id===packet.id).ship;
    // Only the observer is displaced for the full-cull control, not the casualty.
    if(far)w.ships.find(s=>s.id===own).p.x-=1150;
    const frame=window.record({name,view:'eye',tag,packet,first,id:far?own:subject});
    return {w,frame,ship:w.ships.find(s=>s.id===subject),boat:o.fleet.get(subject)};
   };
   shot(name==='coast'?'approach21':'boarded',false,true);
   const start=shot('lost'),id=start.ship.id,radius=start.frame.cut[3];
   const away=shot('age3',true),detached=!away.boat&&!start.boat.root.parent;
   const back=shot('age153'),v=start.ship.v,p=back.ship.p,t=back.ship.mode===3?(back.w.frame-start.w.frame)/30:0;
   const center=back.boat.model.getWorldPosition(back.boat.root.position.clone());
   const error=center.distanceTo(center.clone().set(-p.x-t*v.x,p.y+t*v.y,p.z+t*v.z));
   const regrown=back.boat!==start.boat&&back.boat.root.parent===o.scene;
   const returned=shot('returned'),retired=!o.wreckage.witnesses.has(id)&&!back.boat.root.parent;
   window.leave();
   return {name,radius,detached,regrown,error,back:back.frame.cut[3],plates:back.frame.fragmentIndices,retired,
     clean:returned.frame.cut[3]===0,afterLeave:o.wreckage.witnesses.size};
  },{name,data});
  console.log(test);records.push(test);
  assert(test.detached&&test.regrown&&test.retired&&test.clean&&test.radius>1&&test.back===test.radius);
  assert(test.error<.001&&test.plates===0&&test.afterLeave===0);
 }
 assert.deepEqual(errors,[]);
 writeFileSync(join(root,'Evidence/Aftermath/cull.json'),JSON.stringify({bundle:sha(site.original),errors,records},null,2));
}finally{await browser.close();}
