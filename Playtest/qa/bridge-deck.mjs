// A contract, a HUD inspection and a defensive launch using regular controls.
// Supply the URL of a NEW disposable save area. --probe adds a read-only scene sampler.
import {chromium} from 'playwright-core';
import {build} from 'esbuild';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {mkdirSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
const url=new URL(process.argv[2]);
assert(url.hostname==='127.0.0.1'&&url.protocol==='http:'&&url.port&&url.pathname==='/'&&!url.username&&!url.password,'Use an isolated local QA player');
const probe=process.argv.includes('--probe'), mode=probe?'scene':'release';
const src=fileURLToPath(new URL('../src/',import.meta.url));
const out=fileURLToPath(new URL('../../Evidence/BridgeDeck/'+mode+'/',import.meta.url));mkdirSync(out,{recursive:true});
const sample=`import {Ocean} from './stage.js';import './flight.js';
 const draw=Ocean.prototype.draw;
 Ocean.prototype.draw=function(...args){
  draw.apply(this,args);if(!this.packet||!this.hand)return;
  const boat=this.fleet.get(this.s.id),root=boat?.root,port=this.system.home;
  if(this.slipstream?.mesh?.visible)this.windFrames=(this.windFrames||0)+1;
  const lode=this.system.nodes.get(this.packet.ui.locked);
  window.reading={frame:this.packet.world.frame,design:this.s.design,
    cloth:boat?.canvasWind?.panels?.length,revision:boat?.canvasWind?.panels[0]?.live?.attributes.position.version,
    windFrames:this.windFrames||0,far:boat?.distant,
    seals:this.market.visible&&!!this.market.getObjectByName('Moonside / trade seals')?.visible,
    crew:[...this.people.values()].filter(o=>o.parent&&o.visible&&o.getObjectByName('Livery')).length,
    crest:!!root?.getObjectByName('Heraldry'),beacons:!!port.getObjectByName('Moonside / berth lights')?.visible,
    port:port.visible,lode:lode?.name,cut:this.cutter?.used||0,shield:this.field?.count||0,
    draws:this.r.info.render.calls,triangles:this.r.info.render.triangles};
 };`;
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--mute-audio','--enable-webgl','--disable-renderer-backgrounding','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows']});
const p=await browser.newPage({viewport:{width:1536,height:864}}),errors=[],frames={};
p.on('pageerror',e=>{if(errors.length<5)errors.push(e.stack||String(e));});
p.on('console',m=>{if(m.type()==='error'&&errors.length<5)errors.push(m.text().slice(0,270));});
p.on('response',r=>{if(!r.ok()&&errors.length<5)errors.push([r.status(),r.url()]);});
const key=k=>p.keyboard.press(k),click=k=>p.click('#choices button[data-key="'+k+'"]',{timeout:4000});
const text=(selector,contains,timeout=6000)=>p.waitForFunction(([q,t])=>document.querySelector(q)?.innerText?.toLowerCase().includes(t.toLowerCase()),[selector,contains],{timeout});
const ready=async k=>{await p.waitForSelector(k,{timeout:4000});};
async function walk(letter,button){await p.keyboard.down(letter);try{await ready(`[data-key="${button}"]`);}finally{await p.keyboard.up(letter);}}
async function snap(name){
 const item=await p.evaluate(()=>{
  const t=id=>document.getElementById(id).textContent;
  const advice=document.querySelector('#advice'),a=advice.getBoundingClientRect();
  const overlaps=[];
  for(const q of ['#vessel','#lock','#dockbar','#tray','#activity','#navigation','#alarm','#toast']){
   const el=document.querySelector(q);if(!el||el.hidden||!el.innerText)continue;
   const b=el.getBoundingClientRect();if(Math.min(a.right,b.right)>Math.max(a.left,b.left)+2&&Math.min(a.bottom,b.bottom)>Math.max(a.top,b.top)+2)overlaps.push(q);
  }
  return {...(window.reading||{}),advice:t('advice'),overlaps,alarm:t('alarm'),tip:t('guide'),distance:parseFloat(t('dist')),primary:t('primary'),pilot:t('pilot'),wallet:t('wallet'),sheet:t('sheet'),tray:document.querySelector('#choices').innerText};
 });frames[name]=item;
 await p.screenshot({path:join(out,name+'.png')});
 assert.deepEqual(item.overlaps,[],`${name}: advice overlaps ${item.overlaps}`);return item;
}
async function launch(raid,design){
 await p.click(`[data-design="${design}"]`);await p.click(`[data-raid="${+raid}"]`);await p.click('#launch');
 await p.waitForFunction(()=>!document.querySelector('#game').hidden&&document.querySelector('#sky').dataset.craft||document.querySelector('#note').classList.contains('bad'),null,{timeout:60000});
 assert(await p.locator('#game').isVisible(),await p.locator('#note').innerText());await text('#berth','Helm');
 if(probe)await p.waitForFunction(d=>window.reading?.design===d,design,{timeout:6000});
}
async function leave(){await key('Escape');await p.click('#leave');await ready('#menu');}
try{
 if(probe){const bundle=await build({stdin:{contents:sample,resolveDir:src},bundle:true,write:false,format:'esm',platform:'browser',target:'chrome110'});await p.route('**/flight.js',r=>r.fulfill({status:200,contentType:'application/javascript',body:bundle.outputFiles[0].text}));}
 await p.goto(url.href);await ready('#launch:enabled');await launch(false,2);await text('#advice','O to dock');
 const start=await snap('01-Home');if(probe){assert(start.crest,'Missing ship ornament');assert(start.beacons,'No docking approach');assert.equal(start.lode,'Iron lode');assert.equal(start.cloth,8);assert.equal(start.far,false);}
 await key('F1');await text('#choices','First Watch');await click('mentor');await text('[data-key="mentor"]','Off');
 await p.waitForFunction(()=>!document.querySelector('#advice').textContent);await snap('02-Guide');
 await click('mentor');await text('#advice','O to dock');await key('F1');await key('o');await text('#alarm','serviced');
 await key('g');await text('#berth','Anchorage');await walk('w','buy:4');await walk('d','quest:1');await text('#advice','Choose Iron run');
 const stalls=await snap('03-Factor');if(probe){assert(stalls.seals,'No merchant signs');assert(stalls.crew>0,'No visible uniformed crew');}await click('quest:1');await text('#advice','cast off');await key('o');await text('#berth','Helm');
 await key('n');await key('Tab');await text('#choices','Iron #');await snap('04-Contract');await key('Tab');
 await key('Enter');await text('#advice','M to mine',22000);await key('m');await text('#meterText','Extract iron');
 await p.waitForFunction(()=>parseInt(document.querySelector('#meterText').innerText.split('/').at(-1))>=25,null,{timeout:9000});
 const coal=await snap('05-Cutting');assert.match(coal.primary,/stop mining/i);
 assert(coal.distance>=37&&coal.distance<=54,'Keelwing must clear the first iron lode and stay in cutter range');
 if(probe){assert.equal(coal.lode,'Iron lode');assert.equal(coal.cut,1);assert(coal.revision>start.revision,'Keelwing cloth is frozen');assert(coal.windFrames>0,'Missing wind tracers in flight');}
 await text('#wallet','84 hold',12500);await text('#pilot','Recharging');assert(await p.locator('#pilot').isDisabled());
 const cooling=await snap('06-Recharging');if(probe)assert.equal(cooling.cut,0);
 await key('p');await text('#advice','O to dock',23000);await key('o');await text('#alarm','serviced');await text('#advice','Iron run paid');
 await key('F1');await click('tab:8');await text('#choices','Deliveries 1');await text('#choices','Contracts 1');
 const log=await snap('07-Receipt');assert.match(log.tray,/Pay 259 cr/);await leave();
 await launch(true,24);await text('#advice','Ion drive');await key('k');await text('#choices','Wind');const raid=await snap('08-Gunnery');if(probe){assert.equal(raid.cloth,6);assert.equal(raid.cut,0);assert.equal(raid.far,false);}
 assert.equal(await p.locator('#choices [data-key=flare],#choices [data-key=spot]').count(),0);
 await click('look');await text('#berth','watch');await ready('#choices [data-key=flare]');
 assert.equal(await p.locator('#choices [data-key=spot]').count(),1);
 await click('flare');await text('#readiness','5 flares');assert.equal(await p.locator('#choices [data-key=flare]').count(),0);
 await key('k');
 await key('1');await text('#berth','Helm');if(probe)await p.waitForFunction(()=>window.reading.shield>0,null,{timeout:3000});
 await snap('09-Intercept');await leave();assert.deepEqual(errors,[]);
 console.log('PASS mentor / real factor contract / autopilot / extraction / receipt / firing solution / interception',mode);
}catch(e){errors.push(String(e));await p.screenshot({path:join(out,'problem.png')}).catch(()=>{});console.error('Last capture',Object.keys(frames).at(-1),errors);throw e;}
finally{writeFileSync(join(out,'voyage.json'),JSON.stringify({mode,errors,frames},null,2));await browser.close();}
