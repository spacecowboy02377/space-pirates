import { chromium } from 'playwright-core';
import {fileURLToPath} from 'node:url';
import {dirname,resolve} from 'node:path';
import {mkdirSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
const args=process.argv.slice(2),dir=resolve(dirname(fileURLToPath(import.meta.url)),'../../Evidence/QA');mkdirSync(dir,{recursive:true});
const address=args.find(a=>a.startsWith('http'))||'http://127.0.0.1:39175/';
const errors=[],messages=[],stats=[];
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows']});
let page;
const capture=async name=>{await page.screenshot({path:resolve(dir,name+'.png'),timeout:15000});};
const press=async key=>{await page.keyboard.press(key);};
const waitUI=async predicate=>page.waitForFunction(predicate,undefined,{timeout:12000});
async function launch(design,raid=true){
 await page.click(`[data-design="${design}"]`);await page.click(`[data-raid="${Number(raid)}"]`);await page.click('#launch');
 await page.waitForFunction(()=>!document.getElementById('game').hidden&&document.getElementById('sky').dataset.craft||document.getElementById('note').classList.contains('bad'),undefined,{timeout:65000});
 assert(await page.locator('#game').isVisible(),await page.locator('#note').innerText());
 await page.waitForFunction(n=>document.querySelector('#ownCode').textContent.startsWith('Hull '+String(n).padStart(2,'0')),design);await page.waitForTimeout(825);
 assert.equal(await page.locator('#log').innerText(),'','Previous voyage history leaked into launch');
}
async function leave(){await press('Escape');await page.click('#leave');await page.waitForSelector('#menu');}
async function profile(type){
 const details=await page.evaluate(async()=>{
  const c=document.getElementById('sky'),gl=c.getContext('webgl2');
  let times=[],start=performance.now(),t=start;
  while(t-start<1800){const n=await new Promise(requestAnimationFrame);if(n>t)times.push(n-t);t=n;}
  times.sort((a,b)=>a-b);return {fps:Math.round(times.length*10000/(t-start))/10,p50:+times[Math.floor(times.length*.5)]?.toFixed(1),p95:+times[Math.floor(times.length*.95)]?.toFixed(1),resolution:[c.width,c.height],renderer:gl.getParameter(gl.getExtension('WEBGL_debug_renderer_info').UNMASKED_RENDERER_WEBGL),draws:+c.dataset.calls,triangles:+c.dataset.tris,vessels:+c.dataset.craft,room:document.getElementById('berth').textContent};
 });stats.push({type,...details});console.log(type,JSON.stringify(details));
}
try{
 page=await browser.newPage({viewport:{width:args.includes('wide')?1920:1440,height:args.includes('wide')?1080:810}});
 page.on('pageerror',e=>{if(errors.length<8){console.log('Exception',e.message.slice(0,350));errors.push(e.stack||String(e));}});
 page.on('response',r=>{if(!r.ok()&&errors.length<8)errors.push(r.status()+' '+r.url())});
 page.on('console',m=>{if(m.type()==='error'&&errors.length<8){console.log('Error',m.text().slice(0,700));errors.push(m.text());}else if(m.type()==='warning'&&messages.length<6)messages.push(m.text());});
 await page.goto(address);await page.waitForSelector('#launch:enabled',{timeout:8000});await page.evaluate(()=>document.fonts.ready);
 if(args.includes('lean'))await page.locator('#menu .quality').dblclick({delay:130});
 if(args.includes('cinema'))await page.click('#menu .quality');
 for(let design of args.includes('smoke')?[2]:[2,5,10,24]){
  await launch(design);await capture('Orbit-'+design);await profile('Raid '+design);
  await press('F2');await page.waitForTimeout(230);await capture('Hull-'+design);await press('F2');
  if(design===2){
   await waitUI(()=>/^Lance Ready\b/i.test(document.querySelector('#readiness').innerText));
   await press('Space');await waitUI(()=>/^Lance [0-9]+\.[0-9] s\b/i.test(document.querySelector('#readiness').innerText));
   await press('f');await waitUI(()=>document.getElementById('secondary').textContent.includes('Hold fire'));await page.waitForTimeout(930);await capture('Broadside');
   await press('4');await waitUI(()=>/Starboard|Port/.test(document.querySelector('#berth').textContent));await page.waitForTimeout(275);await capture('Battery');
   await press('5');await press('l');await waitUI(()=>document.querySelector('#readiness').textContent.includes('5 flares'));
   await press('3');await waitUI(()=>document.querySelector('#alarm').innerText.includes('EVA'));await page.waitForTimeout(330);await capture('Deck');
   await press('2');await waitUI(()=>document.querySelector('#berth').textContent.includes('Lower deck'));await page.waitForTimeout(420);await capture('Below');
   await waitUI(()=>document.getElementById('guide').textContent.includes('Climb to deck'));await press('e');
   await waitUI(()=>document.getElementById('berth').textContent.includes('Top deck'));await press('e');
   await waitUI(()=>document.getElementById('berth').textContent.includes('Lower deck'));
   await press('h');await waitUI(()=>document.getElementById('sheet').textContent==='Repairs');await capture('DamageControl');await press('h');
   await press('1');await page.keyboard.down('w');await page.waitForTimeout(670);await page.keyboard.up('w');await waitUI(()=>/\b[1-9]\d*% sail/.test(document.getElementById('readiness').textContent));
   await press('Tab');await waitUI(()=>document.getElementById('sheet').textContent==='Chart');await capture('Chart');
  }
  await leave();
  if(errors.length)break;
 }
 if(!errors.length&&!args.includes('smoke')){
  await launch(24,false);await press('o');await waitUI(()=>document.querySelector('#alarm').textContent.includes('serviced'));await press('g');
  await waitUI(()=>document.querySelector('#berth').textContent.includes('Anchorage'));await page.keyboard.down('w');await page.waitForTimeout(690);await page.keyboard.up('w');await waitUI(()=>document.querySelector('[data-key="buy:4"]')!=null);await capture('Market');
  await page.click('[data-key="buy:4"]');await page.waitForTimeout(230);await capture('Suit');
  await press('o');await press('n');await press('Enter');await page.waitForFunction(()=>parseInt(document.querySelector('#dist').innerText)<42,undefined,{timeout:17000});
  await page.waitForTimeout(1250);await press('m');await waitUI(()=>!document.getElementById('activity').hidden);await capture('Mine');
  await waitUI(()=>document.getElementById('wallet').textContent.includes('84 hold'));await press('p');await page.waitForFunction(()=>document.getElementById('target').textContent==='Anchorage'&&parseInt(document.getElementById('dist').innerText)<90,undefined,{timeout:21000});
  await press('o');await waitUI(()=>document.querySelector('#alarm').textContent.includes('serviced'));await waitUI(()=>document.getElementById('wallet').textContent.endsWith('0 hold'));await capture('Delivered');await leave();
 }
 assert.equal(errors.length,0,'Client console errors');
} catch(e){if(page)await capture('Investigation').catch(()=>{});errors.push(String(e));throw e;}
finally{let name=(args.includes('lean')?'Lean':args.includes('cinema')?'Cinema':'High')+(args.includes('smoke')?'-smoke':'');writeFileSync(resolve(dir,'Flight-'+name+'.json'),JSON.stringify({stats,errors,messages},null,2));await browser.close();}
