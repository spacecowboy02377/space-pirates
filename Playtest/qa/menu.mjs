import { chromium } from 'playwright-core';
import {fileURLToPath} from 'node:url';
import {dirname,resolve} from 'node:path';
import {mkdirSync} from 'node:fs';
import assert from 'node:assert/strict';
const base=resolve(dirname(fileURLToPath(import.meta.url)),'../../Evidence/QA');mkdirSync(base,{recursive:true});const errors=[];
// Use the same background policy as voyage: headless Edge can suspend the compositor before a menu capture.
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows']});
try{
 const page=await browser.newPage({viewport:{width:1600,height:900}});
 page.on('pageerror',e=>{console.log(String(e));errors.push(e.message);});page.on('console',m=>{if(m.type()==='error'){console.log(m.text().slice(0,600));errors.push(m.text());}});
 await page.goto(process.argv[2]||'http://127.0.0.1:39175/');await page.waitForSelector('#launch:enabled',{timeout:7000});await page.evaluate(()=>document.fonts.ready);
 const stats=[];for(const [width,height,design,mode] of [[1600,900,2,'solo'],[1366,768,5,'join'],[1280,720,10,'host'],[1920,1080,24,'solo'],[960,720,2,'solo'],[810,960,10,'join']]){
  await page.setViewportSize({width,height});await page.click(`[data-design="${design}"]`);await page.click(`[data-mode="${mode}"]`);
  await page.evaluate(async()=>{await document.querySelector('#portrait').decode();await Promise.all(document.getAnimations().map(a=>a.finished.catch(()=>{})));});
  const data=await page.evaluate(()=>{const box=id=>document.getElementById(id).getBoundingClientRect();let note=box('note'),head=document.querySelector('header').getBoundingClientRect(),title=document.querySelector('.wordmark').getBoundingClientRect(),footer=box('selection');return {title:document.getElementById('vesselName').textContent,bottomGap:Math.round(footer.top-note.bottom),topGap:title.height>0?Math.round(title.top-head.bottom):null};});
  console.log(width,mode,data);stats.push(data);await page.screenshot({path:resolve(base,`Launch-${design}-${width}.png`)});
 }
 assert.equal(new Set(stats.map(t=>t.title)).size,4);assert.equal(errors.length,0);assert(!stats.some(d=>d.bottomGap<0||d.topGap!==null&&d.topGap<0),'Menu overlap');
}finally{await browser.close();}
