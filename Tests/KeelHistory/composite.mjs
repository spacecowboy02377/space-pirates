// Install each Optics as Ocean.post, so Ocean itself owns all cuts. Compare
// composited live HUD on a hidden WebGL canvas without touching its HUD layers.
import {lab,out,save,tape,sha} from './lab.mjs';
import {setup} from './start.mjs';
import {join} from 'node:path';
import {mkdirSync} from 'node:fs';
import assert from 'node:assert/strict';
const name=process.argv[2]||'composite';assert(/^[\w-]+$/.test(name));const dir=join(out,name);mkdirSync(dir);
const shots=[28,32,45,70,82,102,112,120,136,166],rows=[];
for(const variant of ['stock','trial'])await lab('both',async(page,meta)=>{
  const env=await page.evaluate(setup);
  await page.evaluate(({packets,variant})=>{
    const {o,p,b,reset}=window.lab;
    if(variant==='trial'){o.post=b;p.size(1280,720,0);}
    reset(1,88,30,54);window.tape=packets;
  },{packets:tape().slice(0,84),variant});
  let start=0;
  for(const frame of shots){
    const info=await page.evaluate(({start,frame})=>{
      const {o,push,check}=window.lab;o.canvas.style.visibility='';
      for(let i=start;i<=frame;i++){
        if(i>=10&&i<30){o.az-=2;o.el+=1.15;}if(i===102){o.az=85;o.el=55;o.zoom=56;}
        const packet=i%2===0?window.tape[i/2]:null;
        if(packet){
          const hand=packet.world.people.find(p=>p.id===packet.id),ship=packet.world.ships.find(s=>s.id===hand.ship);
          const lost=!hand.exiled&&(ship.mode===3||ship.mode===4);
          o.scope.hidden=lost||!!packet.ui.recovering||!!hand.exiled||hand.hp<=0;
          for(const panel of document.querySelectorAll('#hud > :not(#loss)'))panel.inert=lost;
        }
        push(i,packet,1/60,i>=112&&i<120);
      }
      check();return {frame,step:o.post.step,hold:o.post.taa.uniforms.hold.value,shutter:o.post.taa.uniforms.shutter.value,loss:!document.getElementById('loss').hidden,scopeHidden:o.scope.hidden,room:o.hand.room,ui:document.getElementById('hud').innerHTML};
    },{start,frame});
    start=frame+1;info.ui=sha(info.ui);
    async function shot(tag){const file=variant+'-'+frame+tag+'.png';return sha(await page.screenshot({path:join(dir,file),animations:'disabled'}));}
    const screen=await shot('');await page.evaluate(()=>window.lab.o.canvas.style.visibility='hidden');const hud=await shot('-hud');
    rows.push({variant,...info,screen,hud});
  }
  save(join(dir,variant+'.json'),{env,meta,rows:rows.filter(x=>x.variant===variant)});
});
const pairs=shots.map(frame=>{const [a,b]=rows.filter(r=>r.frame===frame);return {frame,step:a.step,ui:a.ui===b.ui,hud:a.hud===b.hud,screen:a.screen===b.screen,loss:b.loss,matched:a.step===b.step&&a.hold===b.hold&&a.shutter===b.shutter,cut:!b.hold&&!b.shutter};});
console.table(pairs);save(join(dir,'result.json'),pairs);
for(const x of pairs){assert(x.matched&&x.ui&&x.hud,'UI or camera cadence');assert(x.cut?x.screen:!x.screen,'compositor mismatch');assert(x.loss===(x.frame>=136));}