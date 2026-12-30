// Full Flight renderer. Playwright fulfils local files offline; only the socket is replaced by recorded session frames.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {join,dirname} from 'node:path';
import {fileURLToPath} from 'node:url';
import {mkdirSync,mkdtempSync,readFileSync,readdirSync,rmSync,writeFileSync} from 'node:fs';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const base=join(root,'Evidence/RepairRoster'),label=process.argv[2]||'candidate';
assert(/^[A-Za-z0-9-]+$/.test(label));
const out=join(base,label),release=join(root,'Builds/Milestones/Flight-04-3'),prefix='Builds/Playtest/Flight/';
const origin='http://127.0.0.1:39683',sha=b=>createHash('sha256').update(b).digest('hex');
const json=file=>JSON.parse(readFileSync(file,'utf8'));
const audit=json(join(out,'audit.json'));
assert.equal(audit.exit,0);assert.deepEqual(audit.changedDuringRun,[]);
if(audit.patch)assert.equal(sha(readFileSync(join(base,'roster.patch'))),audit.patch);
assert(process.argv.length<=4&&(!process.argv[3]||process.argv[3]==='--compare'));
const control=process.argv[3]?json(join(base,'baseline/audit.json')):null;
if(control){assert.deepEqual(audit.inputs,control.inputs,'different source revisions');assert.deepEqual(control.changedDuringRun,[]);}
const frames=new Map();
const report={patch:audit.patch,inputs:{},files:{},frames:{},commands:[],samples:[],screens:{},errors:[],pass:false};
for(const [file,hash] of Object.entries(audit.frames)){
  const raw=readFileSync(join(out,file));assert.equal(sha(raw),hash);
  const packet=JSON.parse(raw);frames.set(file.split('.')[0],packet);report.frames[file]=hash;
  if(!control)continue;
  const orig=readFileSync(join(base,'baseline',file));assert.equal(sha(orig),control.frames[file]);
  const prior=JSON.parse(orig),old=prior.ui.items;
  assert.deepEqual(packet.world,prior.world,`world changed: ${file}`);
  assert.deepEqual({...packet.ui,items:null},{...prior.ui,items:null},`non-panel readouts changed: ${file}`);
  assert.equal(packet.ui.items.length,old.length);
  packet.ui.items.forEach((row,i)=>{
    const was=old[i];assert.deepEqual([row.key,row.tone],[was.key,was.tone],file);
    if(!was.sub.endsWith('en route'))assert.equal(row.sub,was.sub,file);
    if(row.key&&row.key!=='repair')assert.equal(row.text,was.text,file);
  });
}
if(control){assert.deepEqual(Object.keys(audit.frames),Object.keys(control.frames));report.controlFrames=Object.keys(control.frames).length;}
const work=mkdtempSync(join(base,'browser-'));process.env.TMP=process.env.TEMP=process.env.TMPDIR=work;
const require=createRequire(join(play,'package.json')),{build}=require('esbuild'),{chromium}=require('playwright-core');
let browser,page;
const resources=new Map();
async function bundle(){
  const sources=[...readdirSync(join(play,'src')).filter(x=>/\.(js|html|css)$/.test(x)).map(n=>'Playtest/src/'+n),
    'Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs'];
  for(const name of sources){
    const bytes=readFileSync(join(root,name)),copy=join(work,name);report.inputs[name]=sha(bytes);
    mkdirSync(dirname(copy),{recursive:true});writeFileSync(copy,bytes);
  }
  const hulls={};
  for(const id of ['02','05','10','24']){
    const name=`Unity/Assets/Resources/HullPortraits/${id}.png`,bytes=readFileSync(join(root,name));
    report.inputs[name]=sha(bytes);hulls[id]='data:image/png;base64,'+bytes.toString('base64');
  }
  const result=await build({absWorkingDir:join(work,'Playtest/src'),entryPoints:['flight.js','pcm.js'],outdir:join(work,'bundle'),
    nodePaths:[join(play,'node_modules')],define:{__HULL_PORTRAITS__:JSON.stringify(hulls)},write:false,bundle:true,
    format:'esm',platform:'browser',target:'chrome110',minify:true,legalComments:'eof'});
  for(const file of result.outputFiles)resources.set(file.path.endsWith('pcm.js')?'pcm.js':'flight.js',Buffer.from(file.contents));
  for(const file of ['index.html','style.css'])resources.set(file,readFileSync(join(work,'Playtest/src',file)));
  for(const line of readFileSync(join(release,'SHA256SUMS.txt'),'utf8').split(/\r?\n/)){
    const [hash,file]=line.split('  ');if(!file?.startsWith(prefix))continue;
    const relative=file.slice(prefix.length);if(resources.has(relative)||relative.startsWith('licenses/'))continue;
    const body=readFileSync(join(release,file));assert.equal(sha(body),hash,relative);resources.set(relative,body);
  }
}
const focus=()=>page.evaluate(()=>document.activeElement.id||document.activeElement.dataset.key);
async function commands(...expected){
  const sent=await page.evaluate(()=>window.actions.splice(0));assert.deepEqual(sent,expected);report.commands.push(sent);
}
async function frame(name,control=false){
  const packet=control?json(join(base,'baseline',name+'.frame.json')):frames.get(name);assert(packet,name);
  await page.evaluate(data=>window.replay.onmessage({data:JSON.stringify(data)}),packet);
  await page.waitForFunction(u=>{
    if(!u.tab)return document.querySelector('#tray').hidden&&!document.querySelector('#game').hidden;
    const rows=[...document.querySelectorAll('#choices .row')];
    return rows.length===u.items.length&&rows.every((e,i)=>e.dataset.key===u.items[i].key&&e.firstElementChild.textContent===u.items[i].text&&e.lastElementChild.textContent===u.items[i].sub);
  },packet.ui);
  if(!packet.ui.tab)return;
  await page.evaluate(()=>document.fonts.ready);
  const info=await page.evaluate(items=>{
    const list=document.getElementById('choices'),tray=document.getElementById('tray');
    const rows=[...list.children],r=tray.getBoundingClientRect(),clip=list.getBoundingClientRect(),problems=[];
    if(r.left<0||r.top<0||r.right>innerWidth||r.bottom>innerHeight||clip.height<=0||list.scrollWidth>list.clientWidth+1)problems.push('tray bounds');
    for(const [i,row] of rows.entries()){
      const item=items[i];if(row.localName!==(item.key?'button':'div')||row.classList.contains('hot')!==(item.tone===2))problems.push('action or tone '+i);
      row.scrollIntoView({block:'center',behavior:'instant'});
      const rect=row.getBoundingClientRect();
      if(!row.contains(document.elementFromPoint(rect.x+rect.width/2,rect.y+rect.height/2)))problems.push('blocked '+i);
      if(rect.height<=clip.height+1&&(rect.top<clip.top-1||rect.bottom>clip.bottom+1))problems.push('scroll '+i);
      for(const n of row.children){
        const q=n.getBoundingClientRect();
        if(q.left<clip.left-1||q.right>clip.right+1||q.top<rect.top-1||q.bottom>rect.bottom+1||n.scrollWidth>n.clientWidth+1)problems.push('overflow '+i);
      }
    }
    const legend=rows.find(e=>e.firstElementChild.textContent.includes('3s')&&e.firstElementChild.textContent.includes('15s')&&e.firstElementChild.textContent.includes('ROBOT'));
    const legendLines=legend?Math.round(legend.firstElementChild.offsetHeight/parseFloat(getComputedStyle(legend).lineHeight)):0;
    return {width:innerWidth,height:innerHeight,tray:r.width,list:clip.height,rows:rows.length,legendLines,problems,
      jobs:rows.filter(e=>e.lastElementChild.textContent.match(/en route|walk |placing |hold |robot /i)).map(e=>[e.firstElementChild.textContent,e.lastElementChild.textContent,e.offsetHeight])};
  },packet.ui.items);
  report.samples.push({name,control,...info});assert.deepEqual(info.problems,[],`${name} ${JSON.stringify(info)}`);
  if(name.startsWith('curtain-pair-')||name.startsWith('curtain-place-')){
    assert.equal(info.jobs.length,2);
    assert(info.jobs.reduce((sum,j)=>sum+j[2],0)<=info.list+1,`cannot see both curtain assignments while scrolled to End: ${JSON.stringify(info)}`);
  }
}
async function shot(name){
  await page.keyboard.press('End');
  const bytes=await page.screenshot({path:join(out,name+'.png')});report.screens[name]=sha(bytes);
}
try{
  await bundle();
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
    args:['--disable-background-networking','--disable-component-update','--disable-audio-input','--mute-audio','--no-proxy-server','--enable-webgl','--host-resolver-rules=MAP * ~NOTFOUND']});
  report.chrome=browser.version();
  page=await browser.newPage({offline:true,viewport:{width:1280,height:720},permissions:[],serviceWorkers:'block'});page.setDefaultTimeout(12000);
  page.on('pageerror',e=>report.errors.push(e.message));page.on('websocket',ws=>report.errors.push(ws.url()));
  page.on('console',m=>{if(m.type()==='error')report.errors.push(m.text());});
  const types={js:'application/javascript',css:'text/css',html:'text/html',json:'application/json',jpg:'image/jpeg',png:'image/png',glb:'model/gltf-binary',woff2:'font/woff2',wav:'audio/wav',svg:'image/svg+xml'};
  await page.route('**/*',async r=>{
    const url=new URL(r.request().url());const file=url.pathname.slice(1)||'index.html';
    if(url.origin!==origin||!resources.has(file)){report.errors.push('Blocked '+url);return r.abort();}
    const body=resources.get(file);report.files[file]=sha(body);
    return r.fulfill({body,contentType:types[file.split('.').pop()]||'application/octet-stream'});
  });
  await page.addInitScript(()=>{
    localStorage.setItem('sc-quality','0');localStorage.setItem('sc-muted','1');window.actions=[];
    window.WebSocket=class {
      constructor(){window.replay=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(data){const order=JSON.parse(data);if(order.op==='start')window.ready=true;if(order.op==='press')window.actions.push(order.key);}
      close(){this.readyState=3;}
    };
  });
  await page.goto(origin);assert.deepEqual(await page.locator('[data-design]').evaluateAll(es=>es.map(e=>+e.dataset.design)),[2,5,10,24]);
  await page.locator('[data-design="24"]').click();await page.locator('#launch').click();
  await page.waitForFunction(()=>window.ready||document.querySelector('#note').classList.contains('bad'),null,{timeout:120000});
  assert(await page.evaluate(()=>window.ready),'renderer failed: '+report.errors.join('; '));
  await frame('closed');await page.keyboard.press('h');await commands('tab:4');await frame('free');
  const [first,second]=frames.get('free').ui.items.filter(x=>x.key.startsWith('repair:')).map(x=>x.key);
  await page.keyboard.press('r');await commands('repair');
  await page.locator(`#choices [data-key="${second}"]`).click();await commands(second);
  await page.keyboard.press('Shift+Tab');assert.equal(await focus(),'repair');
  await page.keyboard.press('Enter');await commands('repair');
  for(let i=0;i<12&&await focus()!==first;i++)await page.keyboard.press('ArrowDown');
  assert.equal(await focus(),first);assert(await page.evaluate(()=>document.activeElement.matches(':focus-visible')&&getComputedStyle(document.activeElement).outlineStyle==='solid'&&parseFloat(getComputedStyle(document.activeElement).outlineWidth)>0));
  const tree=await (await page.context().newCDPSession(page)).send('Accessibility.getFullAXTree');
  assert(tree.nodes.some(n=>n.role.value==='button'&&n.name.value.includes('(1/2)')&&n.properties.some(p=>p.name==='focused'&&p.value.value)));
  await page.keyboard.down('Space');await frame('walking');await page.keyboard.up('Space');await commands();assert.equal(await focus(),'tray');
  for(const [width,height] of [[1280,720],[800,500]]){
    await page.setViewportSize({width,height});
    if(control){await frame('walking',true);await shot(`${width}-old`);}
    for(const name of ['walking','nearing','placing','left','relief','final-hold','weaving','retry','two-weaves','final-weave','skin','walking-guest','placing-guest','resumed','approaches','walk-up','interrupted','curtain-2','curtain-pair-2','curtain-place-2','curtain-10','curtain-pair-10','curtain-place-10']){
      await frame(name);
      if(['walking','placing-guest','relief','retry','two-weaves','curtain-pair-10','curtain-place-10'].includes(name))await shot(`${width}-${name}`);
    }
    await commands();
  }
  report.webgl=await page.evaluate(()=>{const gl=document.getElementById('sky').getContext('webgl2'),ext=gl.getExtension('WEBGL_debug_renderer_info');return {version:gl.getParameter(gl.VERSION),renderer:gl.getParameter(ext?ext.UNMASKED_RENDERER_WEBGL:gl.RENDERER),lost:gl.isContextLost(),width:gl.drawingBufferWidth,height:gl.drawingBufferHeight};});
  assert(!report.webgl.lost&&report.webgl.width>0&&report.webgl.height>0);
  for(const file of ['hull/02.glb','hull/05.glb','hull/10.glb','hull/24.glb','hull/robot.json','hull/cabin.json','surface/Sky.hdr','fonts/ibm-plex-mono.woff2'])assert(report.files[file],file);
  assert.deepEqual(report.errors,[]);
  for(const row of report.samples)if(!row.control)assert.equal(row.legendLines,1,`stage legend wraps at ${row.width} on ${row.name}`);
  for(const [file,hash] of Object.entries(report.inputs))assert.equal(sha(readFileSync(join(root,file))),hash,'source drift '+file);
  report.pass=true;console.log(`${report.samples.length} offline renders; ${Object.keys(report.files).length} files; ${Object.keys(report.screens).length} screenshots; ${report.webgl.renderer}`);
}finally{
  await browser?.close();rmSync(work,{recursive:true,force:true,maxRetries:3});
  writeFileSync(join(out,'browser.json'),JSON.stringify(report,null,2)+'\n');if(!report.pass)console.error(report.errors);
}
