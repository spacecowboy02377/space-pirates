// Real player input. Add a passive position sampler to an in-memory build only;
// no button, snapshot, rule or lifecycle callback is replaced with a fake.
import { chromium } from 'playwright-core';
import { build } from 'esbuild';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import { mkdirSync } from 'node:fs';
import assert from 'node:assert/strict';
const origin=process.argv[2]||'http://127.0.0.1:39175/';
assert.equal(new URL(origin).hostname,'127.0.0.1');
const src=fileURLToPath(new URL('../src/',import.meta.url));
const out=fileURLToPath(new URL('../../Evidence/QA/Watch/',import.meta.url));mkdirSync(out,{recursive:true});
const probe=`
import {Ocean} from './stage.js';
import './flight.js';
const draw=Ocean.prototype.draw, samples=window.trace=[];
Ocean.prototype.draw=function(...args){
 draw.apply(this,args);
 const h=this.hand;if(!h||!this.packet)return;
 const rig=this.people.get(h.id),eye=this.camera.position,carrier=this.fleet.get(this.s.id)?.root;
 const pos=carrier?eye.clone().sub(carrier.position).applyQuaternion(carrier.quaternion.clone().invert()):null;
 samples.push({room:h.room,x:h.x,z:h.z,yaw:rig?.rotation.y,scale:rig?.scale.y,
  facing:rig?2*(rig.quaternion.x*rig.quaternion.z+rig.quaternion.w*rig.quaternion.y):0,
  mount:this.packet.ui.mount,eye:pos,slot:h.slot,note:this.packet.ui.sightNote});if(samples.length>220)samples.shift();
};`;
const bundle=await build({stdin:{contents:probe,resolveDir:src},bundle:true,write:false,format:'esm',platform:'browser',target:'chrome110'});
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--mute-audio','--disable-background-timer-throttling','--disable-renderer-backgrounding']});
const page=await browser.newPage({viewport:{width:1366,height:768}}),errors=[];
page.on('pageerror',e=>errors.push(String(e)));
page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,340));});
const snap=tag=>page.screenshot({path:join(out,tag+'.png')});
const wait=(sel,pat)=>page.waitForFunction(([s,v])=>document.querySelector(s)?.textContent?.toLowerCase().includes(v),[sel,pat],{timeout:4600});
const key=k=>page.keyboard.press(k);
const walk=async(k,duration)=>{await page.keyboard.down(k);await page.waitForTimeout(duration);await page.keyboard.up(k);};
try{
 await page.route('**/flight.js',r=>r.fulfill({status:200,contentType:'application/javascript',body:bundle.outputFiles[0].text}));
 await page.goto(origin,{timeout:10000});await page.waitForSelector('#launch:enabled');
 await page.click('[data-design="2"]');await page.click('[data-raid="0"]');await page.click('#launch');
 await page.waitForFunction(()=>window.trace.length>4,undefined,{timeout:60000});
 await key('2');await wait('#guide','climb to deck');await key('e');await wait('#berth','top deck');
 await walk('d',550);await wait('#guide','starboard lookout');
 const right=await page.evaluate(()=>Math.min(...window.trace.filter(p=>p.room===2&&p.x>1).map(p=>p.facing)));
 assert(right<-.65,`A walking captain should face starboard, minimum rendered X direction was ${right}`);
 console.log('PASS local gait follows actual starboard movement',right);
 await snap('Starboard');await key('e');await wait('#berth','starboard watch');await wait('#guide','leave station');
 await key('e');await wait('#guide','starboard lookout');await wait('#berth','top deck');
 assert((await page.evaluate(()=>window.trace.at(-1).x))>2.5,'return to the station not the centre');
 await key('2');await wait('#guide','climb to deck');
 await walk('a',410);await walk('s',350);await wait('#guide','man port 3');await key('e');await wait('#berth','port 3');
 await page.waitForTimeout(510);const shot=await page.evaluate(()=>window.trace.at(-1));
 assert.equal(shot.slot,4);assert(shot.mount,'No measured muzzle in C# readout');
 const {eye,mount}=shot;const separation=Math.hypot(eye.x+mount.x,eye.y-mount.y,eye.z-mount.z);
 assert(Math.abs(separation-2.4)<.06,`Camera is ${separation} from muzzle`);
 await snap('Port-3');
 assert(eye.x+mount.x>2.25,`Port scope crosses own hull at local offset ${eye.x+mount.x}`);
 assert.match(shot.note,/hostile/,'Navigation lock must not display a hull targeting solution');
 await key('e');await wait('#guide','man port 3');
 console.log('PASS hatch, starboard lookout, battery Port 3, measured eye offset',separation,'return on foot');
 await key('Escape');await page.click('#leave');await page.waitForSelector('#menu');assert.deepEqual(errors,[]);
}catch(e){console.log(errors.slice(0,3),await page.locator('#guide').textContent());await snap('Issue');throw e;}
finally{await browser.close();}
