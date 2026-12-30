// Render unchanged 04.4 Flight locally, replacing only the socket by recorded managed session packets.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {alarms} from './levels.mjs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
const root=fileURLToPath(new URL('../../',import.meta.url)),base=join(root,'Evidence/AirWindow');
const [after,before]=process.argv.slice(2);assert(after&&before&&[after,before].every(s=>/^[A-Za-z0-9-]+$/.test(s)));
const out=join(base,after),release=join(root,'Evidence/Release044/Staging/Flight'),prefix='Builds/Playtest/Flight/';
const origin='http://127.0.0.1:39862',sha=b=>createHash('sha256').update(b).digest('hex');
const json=p=>JSON.parse(readFileSync(p,'utf8'));
const audit=json(join(out,'audit.json')),control=json(join(base,before,'audit.json'));
assert.equal(audit.exit,0);assert.deepEqual(audit.changedDuringRun,[]);assert.deepEqual(control.changedDuringRun,[]);
assert.equal(audit.roster,control.roster);if(audit.roster)assert.equal(sha(readFileSync(join(out,'air-after-roster.patch'))),audit.afterRoster);
assert.deepEqual(audit.inputs,control.inputs);assert.deepEqual(Object.keys(audit.frames),Object.keys(control.frames));
assert(!control.patch);assert.equal(sha(readFileSync(join(root,'Tests/AirWindow/air.patch'),'utf8').replaceAll('\r\n','\n')),audit.patch);
const report={after,before,patch:audit.patch,files:{},paired:[],commands:[],samples:[],screens:{},errors:[],pass:false};
const frames=new Map(),resources=new Map();
function packet(label,file,digest){const data=readFileSync(join(base,label,file));assert.equal(sha(data),digest);return JSON.parse(data);}
function unchanged(data){
  const clone=structuredClone(data),u=clone.ui;
  // A changed triage line is never actionable. For the dry job only the verb, not the time, may change.
  if(u.tab===4&&u.items[0]?.key===''&&u.items[0].text.startsWith('Reserve '))u.items[0].text='<triage>';
  delete u.warning;delete u.advice;return clone;
}
for(const [file,hash] of Object.entries(audit.frames)){
  const a=packet(after,file,hash),b=packet(before,file,control.frames[file]);
  const now=unchanged(a),was=unchanged(b);
  if(file==='dry-panel.frame.json'){
    const row=now.ui.items.find(i=>i.key===''&&i.sub==='Placing 2s'&&i.text.includes('Keel'));
    assert(row);row.sub='Hold 2s';
  }
  assert.deepEqual(now,was,'world / command / non-oxygen change: '+file);
  const name=file.split('.')[0];frames.set(name,a);frames.set('old-'+name,b);report.paired.push(name);
}
for(const line of readFileSync(join(release,'SHA256SUMS.txt'),'utf8').split(/\r?\n/)){
  const [hash,file]=line.split('  ');if(!file?.startsWith(prefix)||file.startsWith(prefix+'licenses/'))continue;
  const body=readFileSync(join(release,file));assert.equal(sha(body),hash,file);resources.set(file.slice(prefix.length),body);
}
const levels=packet(after,'levels.json',audit.levels);assert.deepEqual(levels,packet(before,'levels.json',control.levels));
report.alarms=alarms(resources.get('flight.js'),levels,frames);
const work=mkdtempSync(join(base,'browser-'));process.env.TMP=process.env.TEMP=process.env.TMPDIR=work;
const require=createRequire(join(root,'Playtest/package.json')),{chromium}=require('playwright-core');
let browser,page;
async function commands(...expected){
  const sent=await page.evaluate(()=>window.actions.splice(0));assert.deepEqual(sent,expected);report.commands.push(sent);
}
async function frame(name,shot=false){
  const data=frames.get(name);assert(data,name);const hand=data.world.people.find(h=>h.id===data.id),u=data.ui;
  await page.evaluate(d=>window.replay.onmessage({data:JSON.stringify(d)}),data);
  try{await page.waitForFunction(({u,h})=>{
    const $=id=>document.getElementById(id);
    if($('game').hidden||$('alarm').textContent!==u.warning||$('advice').textContent!==u.advice||$('tray').hidden!==!u.tab)return false;
    if($('suit').querySelector('span')?.textContent!==h.tank.toFixed(1)+' s'||$('health').querySelector('span')?.textContent!==Math.ceil(h.hp)+' HP')return false;
    if(!$('berth').textContent.includes(u.roomName)||$('activity').hidden!==!u.activity||$('primary').dataset.key!==(u.primaryKey||'primary'))return false;
    if(u.duel&&!u.recovering&&!$('readiness').textContent.includes(u.duel))return false;
    if(!u.tab)return true;
    const rows=[...$('choices').children];return rows.length===u.items.length&&rows.every((e,i)=>e.dataset.key===u.items[i].key&&e.firstElementChild.textContent===u.items[i].text&&e.lastElementChild.textContent===u.items[i].sub);
  },{u,h:hand});}catch(err){console.error(name,await page.locator('#hud').innerText());throw err;}
  await page.evaluate(async n=>{await document.fonts.ready;for(let i=0;i<n;i++)await new Promise(requestAnimationFrame);},shot?7:1);
  const info=await page.evaluate(u=>{
    const $=s=>document.querySelector(s),rects={},problems=[];
    for(const id of ['alarm','advice','activity','vitals','vessel','lock','dockbar']){
      const el=$('#'+id);if(!el||!el.textContent||el.hidden||!el.offsetWidth)continue;
      const r=el.getBoundingClientRect();rects[id]=[r.x,r.y,r.width,r.height];
      if(r.left<-.5||r.top<-.5||r.right>innerWidth+.5||r.bottom>innerHeight+.5||el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1)problems.push(id+' clipping');
    }
    for(const a of ['alarm','advice','activity'])for(const b of ['vitals','vessel','lock','dockbar','activity','advice']){
      if(a===b||!rects[a]||!rects[b])continue;
      const [x,y,w,h]=rects[a],[l,t,r,d]=rects[b];
      if(x<l+r-1&&y<t+d-1&&l<x+w-1&&t<y+h-1)problems.push(a+' overlaps '+b);
    }
    if(!u.recovering)for(const selector of ['#stations [data-key="cabin"]','#primary','#secondary']){
      const el=$(selector),r=el.getBoundingClientRect();if(!el.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)))problems.push(selector+' obstructed');
    }
    if(u.tab===4){const e=$('#choices .row');if(e.scrollWidth>e.clientWidth+1||e.firstElementChild.scrollWidth>e.firstElementChild.clientWidth+1)problems.push('H clipped');}
    return {width:innerWidth,height:innerHeight,rects,problems,alarm:$('#alarm').textContent,advice:$('#advice').textContent,gas:$('#gauges').children[1].firstElementChild.textContent,suit:$('#suit span').textContent};
  },u);
  report.samples.push({name,...info});
  if(shot){
    const file=`${info.width}-${name}.png`;report.screens[file]=sha(await page.screenshot({path:join(out,file)}));
    if(name.endsWith('dry-panel')){
      await page.keyboard.press('End');
      const job=page.locator('#choices .row').filter({hasText:/Keel.*(?:Hold|Placing) 2s/});
      assert.equal(await job.count(),1);assert(await job.evaluate(e=>{const r=e.getBoundingClientRect(),s=e.parentElement.getBoundingClientRect();return r.top>=s.top-1&&r.bottom<=s.bottom+1;}));
      const end=`${info.width}-${name}-job.png`;report.screens[end]=sha(await page.screenshot({path:join(out,end)}));
    }
  }
  if(info.problems.length)console.error(name,JSON.stringify(info));
}
try{
  browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
    args:['--disable-background-networking','--disable-component-update','--disable-audio-input','--mute-audio','--no-proxy-server','--enable-webgl','--host-resolver-rules=MAP * ~NOTFOUND']});
  report.chrome=browser.version();page=await browser.newPage({offline:true,viewport:{width:1280,height:720},permissions:[],serviceWorkers:'block'});
  page.setDefaultTimeout(15000);page.on('pageerror',e=>report.errors.push(e.message));page.on('websocket',ws=>report.errors.push(ws.url()));
  page.on('console',m=>{if(m.type()==='error')report.errors.push(m.text());});
  const types={js:'application/javascript',css:'text/css',html:'text/html',json:'application/json',jpg:'image/jpeg',png:'image/png',glb:'model/gltf-binary',woff2:'font/woff2',wav:'audio/wav',svg:'image/svg+xml'};
  await page.route('**/*',async route=>{
    const url=new URL(route.request().url()),file=url.pathname.slice(1)||'index.html';
    if(url.origin!==origin||!resources.has(file)){report.errors.push('Blocked '+url);return route.abort();}
    const body=resources.get(file);report.files[file]=sha(body);return route.fulfill({body,contentType:types[file.split('.').pop()]||'application/octet-stream'});
  });
  await page.addInitScript(()=>{
    localStorage.setItem('sc-quality','0');localStorage.setItem('sc-muted','1');window.actions=[];window.edges=[];
    window.WebSocket=class {
      constructor(){window.replay=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(data){const order=JSON.parse(data);if(order.op==='start')window.ready=true;
        if(order.op==='press')window.actions.push(order.key);
        if(['press','move','lift'].includes(order.op))window.edges.push(order);}
      close(){this.readyState=3;}
    };
  });
  await page.goto(origin);assert.deepEqual(await page.locator('[data-design]').evaluateAll(es=>es.map(e=>+e.dataset.design)),[2,5,10,24]);
  await page.locator('[data-design="2"]').click();await page.locator('#launch').click();
  await page.waitForFunction(()=>window.ready||document.querySelector('#note').classList.contains('bad'),null,{timeout:120000});
  assert(await page.evaluate(()=>window.ready),'renderer failed: '+report.errors.join('; '));
  await frame('board-ready');await page.keyboard.press('b');await commands('board');
  await frame('board-critical');await page.keyboard.press('f');await commands('secondary');await page.keyboard.press('2');await commands('cabin');
  await frame('board-below');await page.keyboard.press('b');await commands('board');
  await frame('keel-offer');await page.keyboard.press('h');await commands('tab:4');await frame('keel-panel');
  await page.keyboard.press('Shift+Tab');assert.equal(await page.evaluate(()=>document.activeElement.dataset.key),'repair');
  await page.keyboard.press('Enter');await commands('repair');await frame('keel-hold');
  await frame('dry-start');await page.locator('#stations [data-key="cabin"]').click();await commands('cabin');
  await frame('keel-offer');await page.keyboard.press('r');await commands('repair');
  await page.mouse.move(2,2);await page.evaluate(()=>window.edges.length=0);
  await page.keyboard.press('e');await commands();
  report.use=await page.evaluate(()=>window.edges.splice(0));
  assert.equal(report.use.filter(o=>o.op==='lift'&&o.n===1&&o.y===1).length,1);
  assert.deepEqual(report.use.at(-1),{op:'move',x:0,y:0,z:0});
  await frame('gun');await page.keyboard.down('ArrowRight');
  await page.waitForFunction(()=>document.querySelector('#readiness').textContent.includes('AIM '));
  await page.keyboard.up('ArrowRight');await page.keyboard.press('Space');await commands('primary');
  await page.keyboard.press('Backspace');await page.keyboard.press('Space');await commands('primary');
  report.aim=await page.evaluate(()=>window.edges.splice(0).filter(o=>o.op==='press'));
  assert(report.aim[0].x>0&&report.aim[0].x<=1&&report.aim[0].y===0);
  assert.equal(report.aim[1].x,0);assert.equal(report.aim[1].y,0);
  const compare=['dry-hurt','keel-offer','keel-hold','keel-free','board-dry','board-terms','dry-panel','foreign-below'];
  const more=['keel-panel','keel-below','board-below','board-critical','dry-return','edge-149','edge-150','last','empty','pressure-tie','pressure-tie-hold','pressure-win','intruder','guest-hold','split','pressure-lost','pressure-cap','gun','terms-hold','pair','defending','foreign-gas','home-low-abroad','pressure-win-below','high-offer','walk-short','dry-last','watch'];
  for(const [width,height] of [[1280,720],[800,500]]){
    await page.setViewportSize({width,height});
    for(const name of compare)await frame('old-'+name,true);
    for(const name of report.paired)await frame(name,compare.includes(name)||more.includes(name)&&width===800);
    await commands();
  }
  report.webgl=await page.evaluate(()=>{const gl=document.getElementById('sky').getContext('webgl2'),ext=gl.getExtension('WEBGL_debug_renderer_info');return {version:gl.getParameter(gl.VERSION),renderer:gl.getParameter(ext?ext.UNMASKED_RENDERER_WEBGL:gl.RENDERER),lost:gl.isContextLost(),width:gl.drawingBufferWidth,height:gl.drawingBufferHeight};});
  assert(!report.webgl.lost&&report.webgl.width>0&&report.webgl.height>0);
  for(const file of ['flight.js','hull/02.glb','hull/05.glb','hull/10.glb','hull/24.glb','hull/robot.json','hull/cabin.json','surface/Sky.hdr','fonts/ibm-plex-mono.woff2'])assert(report.files[file],file);
  assert.deepEqual(report.errors,[]);assert.deepEqual(report.samples.filter(s=>s.problems.length).map(s=>[s.name,s.width,s.problems]),[]);
  report.pass=true;console.log(`${report.paired.length} paired packets; ${report.samples.length} offline renders; ${Object.keys(report.files).length} files; ${Object.keys(report.screens).length} screenshots; ${report.webgl.renderer}`);
}finally{
  await browser?.close();rmSync(work,{recursive:true,force:true,maxRetries:3});
  writeFileSync(join(out,'browser.json'),JSON.stringify(report,null,2)+'\n');if(!report.pass)console.error(report.errors);
}
