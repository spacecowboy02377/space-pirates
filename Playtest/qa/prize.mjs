// Exercise both resolutions of a raid exclusively through the visible HUD. No debug state or clock override.
import {chromium} from 'playwright-core';
import {fileURLToPath} from 'node:url';
import {resolve} from 'node:path';
import {mkdirSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
const root=fileURLToPath(new URL('../../Evidence/QA/',import.meta.url)),url=process.argv.find(a=>a.startsWith('http'))||'http://127.0.0.1:39175/';
assert.equal(new URL(url).hostname,'127.0.0.1');mkdirSync(root,{recursive:true});
const errors=[],trials=[];
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--mute-audio']});
const page=await browser.newPage({viewport:{width:1600,height:900}});
page.on('pageerror',e=>errors.push(String(e)));page.on('response',r=>{if(!r.ok())errors.push(r.status()+' '+r.url());});page.on('console',m=>{if(m.type()==='error'&&errors.length<10)errors.push(m.text().slice(0,800));});
const text=async css=>(await page.locator(css).first().textContent()).trim();
const until=async(css,word,timeout=9000)=>page.waitForFunction(([sel,w])=>document.querySelector(sel)?.textContent.toLowerCase().includes(w),[css,word.toLowerCase()],{timeout});
const snap=async name=>page.screenshot({path:resolve(root,'Prize-'+name+'.png'),timeout:14000});
const press=key=>page.keyboard.press(key), button=key=>page.locator(`[data-key="${key}"]`).first().click({timeout:4500});
async function trial(design,choice){
 await page.click(`[data-design="${design}"]`);await page.click('[data-raid="1"]');await page.click('#launch');
 await page.waitForFunction(()=>!document.querySelector('#game').hidden&&document.getElementById('sky').dataset.craft,undefined,{timeout:70000});
 await until('#ownCode','Hull '+String(design).padStart(2,'0'));await until('#berth','helm');
 await press('k');await button('area:4');await until('#sector','ion drive');await press('k');
 const initial=await text('#target');await press('Space');await until('#detail','disabled');await press('Enter');
 await page.waitForFunction(()=>parseFloat(document.querySelector('#dist').textContent)<62,undefined,{timeout:15000});
 const metres=await text('#dist'),land=performance.now(),shots=[];await press('b');await until('#berth','Boarding');
 // The fight does not pause while Chrome encodes PNGs. Keep the same 420/745 ms
 // drill as DefendWatch and capture the first riposte inside its recovery window.
 await page.waitForTimeout(Math.max(0,420-(performance.now()-land)));
 for(let i=0;i<10;i++){
  if((await text('#primary')).includes('Review terms'))break;
  const fired=performance.now();shots.push(Math.round(fired-land));await press('f');
  if(i===0&&choice==='accept')await snap('Boarding');
  await page.waitForTimeout(Math.max(0,745-(performance.now()-fired)));
  assert(!(await text('#berth')).includes('Medbay'),`Captain down on ${design}; F times: ${shots}`);
 }
 await until('#primary','Review terms',2500);await press('Space');
 await page.waitForSelector('[data-key="execute"]',{timeout:4000});assert(await page.locator('[data-key="accept"]').isVisible());
 if(choice==='accept')await snap('Terms');await button(choice);await until('#primary','Assign captain');
 await until('#wallet',choice==='accept'?'160 hold':'205 hold');const offer=page.locator('#choices button[data-key^="appoint:"]');
 const nominee=await offer.innerText(),pinned=await offer.getAttribute('data-key');
 const [,handID,prizeID]=pinned.match(/^appoint:(-?\d+):(\d+)$/);
 assert.equal(prizeID,initial.match(/^#(\d+) /)[1]);
 assert.ok(nominee.startsWith(`Promote ${Number(handID)<0?'B':'P'}${Math.abs(Number(handID))} `),nominee);
 if(choice==='accept')await snap('Prize');await button(pinned);await until('#detail','Under sail');await until('#berth','helm');
 await press('j');await page.waitForSelector('[data-key^="command:"]',{timeout:4000});
 const cmd=await page.locator('[data-key^="command:"]').first().getAttribute('data-key'),escort=cmd.split(':')[1];
 const shipCommand=`[data-key^="command:${escort}:"]`,release=`[data-key="release:${escort}"]`;
 await until(shipCommand,'Recall');await button('release:'+escort);await page.waitForSelector(release,{state:'detached',timeout:3500});
 await press('n');await until(shipCommand,'Order');const patrol=await text(shipCommand);const next=await page.locator(shipCommand).getAttribute('data-key');assert.notEqual(next,cmd);await button(next);
 await page.waitForSelector(release,{timeout:3500});await button('target:'+escort);await until(shipCommand,'Recall');
 assert.equal(await page.locator(shipCommand).getAttribute('data-key'),cmd);await button(cmd);await until('#primary','Fleet orders');
 trials.push({design,initial,metres,choice,shots,nominee,hold:await text('#wallet'),patrol,command:await text(shipCommand)});console.log(trials.at(-1));
 if(choice==='accept')await snap('Fleet');await press('Escape');await page.click('#leave');await page.waitForSelector('#menu');
}
try{
 await page.goto(url);await page.waitForSelector('#launch:enabled',{timeout:9000});
 const list=process.argv.includes('all')?[2,5,10,24]:[24,2];for(const d of list)await trial(d,d===2||d===10?'execute':'accept');assert.deepEqual(errors,[]);
}catch(e){errors.push(String(e));console.log((await page.locator('body').innerText()).slice(0,2100));await snap('Investigation').catch(()=>{});throw e;}
finally{writeFileSync(resolve(root,'Prize.json'),JSON.stringify({trials,errors},null,2));await browser.close();}
