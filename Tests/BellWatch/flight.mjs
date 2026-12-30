// Full CSS/font layout checks, followed by two independently running Flight clients.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {readFileSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {runClients} from './clients.mjs';
const [dest,assets,kind]=process.argv.slice(2),before=kind==='before';
const modules=fileURLToPath(new URL('../../Playtest/',import.meta.url)),load=createRequire(join(modules,'package.json'));
const play=resolve('Playtest'),src=join(play,'src'),url='http://bell.invalid/';
const read=name=>JSON.parse(readFileSync(join(dest,name+'.json'),'utf8'));
const save=(name,value)=>writeFileSync(join(dest,name+'.json'),JSON.stringify(value,null,1));
const pack=read('frames'),native=read('draw');
const build=async code=>(await load('esbuild').build({absWorkingDir:play,bundle:true,minify:true,write:false,target:'chrome110',platform:'browser',nodePaths:[join(modules,'node_modules')],stdin:{resolveDir:src,contents:code}})).outputFiles[0].text;
const [hud,flight]=await Promise.all([build("import {Readout} from './hud.js';window.Readout=Readout;"),build("import './flight.js';")]);
const browser=await load('playwright-core').chromium.launch({headless:true,
 executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
 args:['--enable-webgl','--ignore-gpu-blocklist','--disable-background-networking','--mute-audio']});
const errors=[],served=new Set();
async function context(script,width,height,hook){
 const c=await browser.newContext({viewport:{width,height},offline:true,serviceWorkers:'block',deviceScaleFactor:1});
 c.on('page',p=>{p.on('pageerror',e=>errors.push(e.stack));p.on('console',m=>{if(m.type()==='error')errors.push(m.text());});});
 await c.route('**/*',async route=>{
  const u=new URL(route.request().url()),name=u.pathname.slice(1)||'index.html';
  if(u.origin!=='http://bell.invalid'||!/^(?:(?:hull\/(?:lod\/)?|fx\/|surface\/|cards\/|fonts\/)?[\w-]+\.(?:html|css|js|svg|glb|json|woff2|png|jpg|hdr|wav))$/.test(name)){
   errors.push(`unexpected resource ${u}`);return route.abort();
  }
  served.add(name);
  if(name==='flight.js')return route.fulfill({contentType:'text/javascript',body:script});
  return route.fulfill({path:join(['index.html','style.css'].includes(name)?src:assets,name)});
 });
 if(hook)await c.routeWebSocket('ws://bell.invalid/flight',hook); // No connectToServer and no listener.
 const page=await c.newPage();page.setDefaultTimeout(20000);
 await page.addInitScript(()=>{localStorage.setItem('sc-muted','1');});
 await page.goto(url);
 return {page,c};
}
try{
 const {page,c}=await context(hud,800,520);
 await page.evaluate(async data=>{
  const $=key=>document.getElementById(key);
  $('menu').hidden=true;$('game').hidden=false;
  const view=new window.Readout(),trim={x:0,y:0};
  await Promise.all([document.fonts.load('14px Plex'),document.fonts.load('600 18px Barlow'),document.fonts.load('600 20px Cinzel')]);
  const cases={};
  for(const [name,p] of Object.entries(data)){
   const h=p.world.people.find(a=>a.id===p.id),s=p.world.ships.find(a=>a.id===h.ship);
   cases[name]=()=>view.paint(p,s,h,'Hold to talk',0,trim);
  }
  window.sample=name=>{
   if(name==='refusal')view.reset();
   cases[name]();
   const first=$('log').firstChild;
   cases[name]();if(first!==$('log').firstChild)throw Error('recreated rail '+name);
   const rect=e=>{const r=e.getBoundingClientRect();return [r.x,r.y,r.width,r.height];};
   const avoid=['vessel','radarwrap','dockbar','vitals','tray','lock','alarm','advice','navigation','activity'];
   const boxes=avoid.filter(id=>!$(id).hidden&&$(id).getClientRects().length).map(id=>[id,rect($(id))]);
   function inspect(e){
    const box=rect(e),[x,y,w,h]=box;
    const overlap=boxes.filter(([,r])=>w&&h&&r[2]&&r[3]&&x<r[0]+r[2]&&y<r[1]+r[3]&&x+w>r[0]&&y+h>r[1]).map(([id])=>id);
    return {text:e.textContent,red:e.classList.contains('red'),box,overlap,overflow:e.scrollWidth>e.clientWidth||e.scrollHeight>e.clientHeight,off:x<0||y<0||x+w>innerWidth+.1||y+h>innerHeight+.1};
   }
   const panel=[...$('choices').children].filter(row=>row.textContent.includes('boarded')||row.textContent.includes('breached'));
   return {name,width:innerWidth,height:innerHeight,warning:$('alarm').textContent,toast:$('toast').textContent,
    rows:[...$('log').children].map(inspect),panelOverflow:panel.filter(row=>row.scrollWidth>row.clientWidth).length,
    rank:$('berth').textContent,primary:$('primary').dataset.key,pilot:$('pilot').disabled};
  };
  window.cost=()=>{
   const names=['leak','one','twelve','captain','captain','intruder','withdrawn','age-169','age-170','24-deck'];
   const loop=()=>{for(const name of names){cases[name]();void $('log').offsetHeight;}};
   for(let i=0;i<5;i++)loop();
   const batches=[];for(let i=0;i<31;i++){const start=performance.now();loop();batches.push((performance.now()-start)/names.length);}
   batches.sort((a,b)=>a-b);return {batches,p50:batches[15],p95:batches[29],calls:batches.length*names.length};
  };
 },pack);
 const rows=[],measure=[];
 for(const [width,height] of [[800,520],[960,600],[1280,720],[1920,1080]]){
  await page.setViewportSize({width,height});
  rows.push(...await page.evaluate(names=>names.map(window.sample),Object.keys(pack)));
  if(width===800||width===1280)measure.push({width,height,...await page.evaluate(()=>window.cost())});
 }
 await c.close();save('layout',{rows,measure,errors});
 const mismatch=[];
 for(const r of rows){
  const f=pack[r.name],matched=native.find(d=>d.name===r.name&&d.width===r.width);
  let expected=matched.rail.map(o=>o.text);
  if(r.name.startsWith('age-'))expected=r.name==='age-169'?expected.slice(0,before?4:1):[];
  assert.deepEqual(r.rows.map(o=>o.text),expected,`Flight / managed rail mismatch: ${r.name} ${r.width}`);
  assert.equal(r.warning,f.ui.warning);assert.equal(r.primary,f.ui.primaryKey);assert.equal(r.pilot,!f.ui.canPilot);
  if(r.name==='refusal')assert.equal(r.toast,f.notice);
  if(!before&&r.name.startsWith('log-'))assert.equal(r.panelOverflow,0,r.name+' clipped name');
  if(!before&&f.ui.boarding){
   assert.ok(r.rows[0].box[2]>0,r.name+' invisible summary');
   for(const [i,item] of r.rows.entries()){
    if(item.box[2]&&(item.off||item.overflow||item.overlap.length))mismatch.push({name:r.name,width:r.width,i,...item});
    assert.equal(item.red,['alarm','breach'].includes(f.ui.boarding[i].kind));
   }
   if(['captain','lookout','refusal','twelve'].includes(r.name))assert.ok(r.rows.some(t=>t.text==='Hull breached • losing air'&&t.red&&t.box[2]),'hidden breach');
  }
 }
 console.log('Flight:',rows.length,'layouts; conflicts',mismatch.length,JSON.stringify(mismatch.slice(0,3)));
 save('conflicts',mismatch);
 console.log('Readout.paint + layout ms:',measure.map(r=>[r.width,r.p50.toFixed(3),r.p95.toFixed(3)]));
 assert.equal(rows.length,native.length);
 assert.deepEqual(errors,[]);
 const clients=await runClients({context,flight,pack,dest,before,errors});
 save('clients',{...clients,errors,served:[...served].sort(),browser:browser.version(),bundle:createHash('sha256').update(flight).digest('hex')});
 assert.deepEqual(errors,[]);assert.equal(mismatch.length,0,'a visible grouped rail rectangle overlaps or clips');
 console.log('PASS paired in-memory controllers, WebGL, keyboard and pointer dispatch, log, withdrawal');
}finally{
 if(errors.length)console.error(errors);
 await browser.close();
}
