// Three isolated renderers and one TCP battle. Only Chromium's synthetic microphone is enabled.
// Observe WebSocket frames on arrival; drive all player actions through normal UI events.
import {chromium} from 'playwright-core';
import {createServer} from 'node:net';
import {randomUUID} from 'node:crypto';
import {writeFileSync,mkdirSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
const dir=fileURLToPath(new URL('../../Evidence/QA/',import.meta.url));mkdirSync(dir,{recursive:true});
const origin=process.argv[2]||'http://127.0.0.1:39175/';
assert.equal(new URL(origin).hostname,'127.0.0.1');
const reserve=createServer();await new Promise(done=>reserve.listen(0,'127.0.0.1',done));const port=reserve.address().port;await new Promise(done=>reserve.close(done));
const key=randomUUID();const args=['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream','--mute-audio'];
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args});
const flags=await (await browser.newBrowserCDPSession()).send('Browser.getBrowserCommandLine');
assert(flags.arguments.includes('--use-fake-device-for-media-stream'));
const errors=[],results=[],crew=[];
const text=(p,sel,re,timeout=13500)=>p.waitForFunction(([sel,reg])=>new RegExp(reg,'i').test(document.querySelector(sel)?.textContent||''),[sel,re.source],{timeout});
function pass(message){console.log('PASS',message);results.push(message);}
async function client(name,mode,design,join){
 const page=await browser.newPage({viewport:{width:1280,height:720}});page.setDefaultTimeout(15000);
 const q={name,page,voice:0,peaks:0,ptt:0,errors:[]};crew.push(q);
 page.on('websocket',s=>{
  s.on('framereceived',({payload})=>{if(Buffer.isBuffer(payload)&&payload.length===652){q.voice++;for(let i=12;i<payload.length;i+=2)q.peaks=Math.max(q.peaks,Math.abs(payload.readInt16LE(i)));}});
  s.on('framesent',({payload})=>{if(Buffer.isBuffer(payload)&&payload[0]===250&&payload.length===641)q.ptt++});
 });
 page.on('pageerror',e=>errors.push(name+': '+e.message));
 page.on('console',m=>{if(m.type()==='error')errors.push(name+': '+m.text().slice(0,250));});
 await page.context().grantPermissions(['microphone'],{origin:new URL(origin).origin});
 await page.goto(origin);await page.waitForSelector('#launch:enabled');
 assert(await page.evaluate(async()=> (await navigator.mediaDevices.enumerateDevices()).some(d=>d.kind==='audioinput'&&/fake/i.test(d.label))));
 await page.click(`[data-design="${design}"]`);await page.click('[data-raid="0"]');
 await page.locator('#menu .quality').dblclick({delay:115});await text(page,'#menu .quality',/Lean/);
 await page.click(`[data-mode="${mode}"]`);await page.fill('#callsign',name);await page.fill('#port',String(port));await page.fill('#code',key);
 if(mode==='join'){await page.fill('#address','127.0.0.1');await page.selectOption('#join',String(join));}
 q.key=async key=>{await page.bringToFront();await page.keyboard.press(key);};
 q.shot=async tag=>{assert(await page.locator('#game').isVisible());await page.screenshot({path:dir+'Crew-'+tag+'.png'});};
 q.launch=async()=>{await page.click('#launch');await page.waitForFunction(()=>!document.querySelector('#game').hidden||document.querySelector('#note').classList.contains('bad'),undefined,{timeout:62000});assert(await page.locator('#game').isVisible(),await page.locator('#note').innerText());};
 q.leave=async()=>{await q.key('Escape');await page.click('#leave');await page.waitForSelector('#menu');};
 await q.launch();return q;
}
try{
 const host=await client('Cirrus','host',2,0);await text(host.page,'#berth',/captain/);
 const gun=await client('Bishop','join',5,-1);await text(gun.page,'#berth',/officer/);
 const rival=await client('Rime','join',24,0);await text(rival.page,'#ownName',/secondhand ghost/);await text(host.page,'#radio',/2 link/);
 await text(gun.page,'#ownName',/keelwing/);await text(rival.page,'#berth',/captain/);
 pass('Host, officer and rival see the correct hulls, ranks and connection count');
 await gun.key('1');await text(gun.page,'#toast',/only the captain/i);await text(gun.page,'#berth',/lower deck/);
 pass('Remote officer cannot take the helm');
 await gun.page.keyboard.down('v');await text(gun.page,'#radio',/transmitting/);
 await gun.page.waitForTimeout(720);await gun.page.keyboard.up('v');await text(gun.page,'#radio',/hold to talk/);
 assert(rival.voice>0,'At berth the two ships are within the 54 m speaking radius');
 await gun.key('5');await text(gun.page,'#berth',/bow watch/);await gun.page.waitForTimeout(550);
 const startNear=host.voice,startFar=rival.voice,startSent=gun.ptt;
 await gun.page.keyboard.down('v');await text(gun.page,'#radio',/transmitting/);
 await gun.page.waitForTimeout(1400);await gun.page.keyboard.up('v');await text(gun.page,'#radio',/hold to talk/);await gun.page.waitForTimeout(260);
 const end=gun.ptt;await gun.page.waitForTimeout(390);assert.equal(end,gun.ptt);assert(end>startSent+6&&host.voice>startNear+6&&host.peaks>100&&rival.voice===startFar,`Frames: sent ${end} near ${host.voice}, peak ${host.peaks} far ${rival.voice}`);
 pass(`Generated audio: ${startFar} frames overheard at berth. From bow: ${end-startSent} sent, ${host.voice-startNear} nearby, ${rival.voice-startFar} outside the radius; key-up ends capture`);
 await rival.key('h');await rival.page.click('[data-key="assist"]');await text(rival.page,'[data-key="assist"]',/standby/);await rival.key('h');
 await gun.key('t');await text(gun.page,'#target',/Secondhand Ghost/);await gun.key('4');await text(gun.page,'#berth',/port 1/);
 await gun.key('k');await gun.page.click('[data-key="area:5"]');await gun.key('k');await text(gun.page,'#sector',/fore curtain/);
 await rival.page.waitForTimeout(6200);await gun.key('Space');await text(gun.page,'#readiness',/69 rounds/);
 await text(rival.page,'#log',/damaged/);await text(host.page,'#log',/hit/);await rival.shot('Tear');await gun.shot('Gunner');
 pass('Player-operated port battery tears a rival curtain; both crews see the impact');
 await rival.key('o');await text(rival.page,'#toast',/port closed/);await rival.key('r');await text(rival.page,'#alarm',/deploying/);await rival.shot('Deploy');
 await text(rival.page,'#meterText',/hands free/);await rival.key('2');await text(rival.page,'#berth',/lower deck/);await rival.shot('Nanites');
 await rival.page.waitForFunction(()=>document.querySelector('#activity').hidden,undefined,{timeout:20000});
 await text(rival.page,'#gauges .scale:last-child',/100%/);
 pass('Combat denies docking; 3-second placement, return below deck and autonomous 15-second sail fix');
 await gun.leave();await text(host.page,'#radio',/1 link/);await gun.launch();await text(gun.page,'#berth',/officer/);await text(host.page,'#radio',/2 link/);
 pass('Reconnect restores the returning crew member');
 await host.key('j');await text(host.page,'#choices',/Bishop/);await host.shot('Manifest');
 await host.leave();await Promise.all([gun.page.waitForSelector('#menu'),rival.page.waitForSelector('#menu')]);await text(gun.page,'#note',/disconnected|rejoin|connection ended/);
 pass('Ending the host sends both peers back to the menu instead of freezing input');assert.deepEqual(errors,[]);
}catch(e){
 for(const c of crew){try{if(await c.page.locator('#game').isVisible())await c.shot('Fault-'+c.name);console.log(c.name,await c.page.evaluate(()=>['note','berth','radio','target','log','alarm','toast','readiness','sector'].map(k=>document.getElementById(k)?.textContent).join(' / ')));}catch{}}
 errors.push(String(e));throw e;
}finally{writeFileSync(dir+'Private.json',JSON.stringify({results,errors},null,2));await browser.close();}
