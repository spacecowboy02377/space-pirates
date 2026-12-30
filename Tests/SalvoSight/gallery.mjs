import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {existsSync} from 'node:fs';
import {join} from 'node:path';
const pageURL=new URL('../../Evidence/SalvoSight/index.html',import.meta.url);
const {chromium}=createRequire(new URL('../../Playtest/package.json',import.meta.url))('playwright-core');
const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--disable-gpu','--disable-background-networking','--disable-sync','--host-resolver-rules=MAP * ~NOTFOUND']});
try {
 const context=await browser.newContext({offline:true,permissions:[],serviceWorkers:'block'}),issues=[];
 const page=await context.newPage();
 page.on('pageerror',e=>issues.push(e.message));page.on('console',m=>{if(m.type()==='error')issues.push(m.text());});
 page.on('request',r=>{if(!r.url().startsWith('file:'))issues.push(r.url());});
 await page.goto(pageURL.href);
 const sizes=await page.evaluate(async()=>Promise.all([...document.images].map(async i=>{await i.decode();return [i.naturalWidth,i.naturalHeight];})));
 assert.deepEqual(sizes,[[1120,1570],[1248,1104],[1120,1570],[1120,1570],[1160,611]]);
 const urls=await page.locator('a').evaluateAll(all=>all.map(a=>a.href));
 for(const path of urls)assert(existsSync(fileURLToPath(path)),path);
 for(const width of [1440,390]) {
  await page.setViewportSize({width,height:850});
  for(const [id,figure] of Object.entries({a:'overview',b:'launch',c:'day',d:'night',e:'curve'})){
   await page.locator(`label[for="${id}"]`).click();
   const now=await page.locator('figure:visible').evaluate(f=>[f.id,f.querySelector('img').clientWidth===f.querySelector('img').naturalWidth,document.documentElement.scrollWidth<=innerWidth]);
   assert.deepEqual(now,[figure,true,true]);
   if(width===1440&&id==='a')await page.screenshot({path:join(process.env.TMPDIR,'gallery.png')});
  }
 }
 await page.locator('summary').click();assert(await page.locator('details p').first().isVisible());
 assert.deepEqual(issues,[]);
 console.log(`${sizes.length} plates, ${new Set(urls).size} local targets, desktop + narrow layouts, no page errors`);
}finally{await browser.close();}
