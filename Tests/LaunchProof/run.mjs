// From the game root: node Tests/LaunchProof/run.mjs
// Menu only. Never attach to an existing host, submit the form, or rebuild a stage.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createHash} from 'node:crypto';
import {once} from 'node:events';
import {existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmdirSync, writeFileSync} from 'node:fs';
import {createServer} from 'node:net';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url));
const out=join(root,'Evidence/LaunchProof'), stage=join(root,'Evidence/Builds/Stage-R');
const site=join(stage,'Flight'), ip='127.0.0.1', port=39523, origin=`http://${ip}:${port}`;
const boats=[
  ['02','Keelwing','Inverted cutter',44,'#57efff'], ['05','Silk Knife','Solar clipper',48,'#ff89be'],
  ['10','Shearwater','Siege frigate',38,'#ff9965'], ['24','Secondhand Ghost','Signal galleon',41,'#c899ff']
];
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
const manifest=JSON.parse(readFileSync(join(stage,'flight-build.json'),'utf8'));
const heroes={}, miniatures={};
for(const [id] of boats){
  miniatures[id]=digest(readFileSync(join(root,`Art/HullPortraits/${id}-broadside.png`)));
  heroes[id]=digest(readFileSync(join(root,`Unity/Assets/Resources/Cards/${id}.jpg`)));
  assert.equal(heroes[id],manifest[`cards/${id}.jpg`],`wrong hero in manifest: ${id}`);
}
for(const map of [miniatures,heroes]) assert.equal(new Set(Object.values(map)).size,4);
mkdirSync(out,{recursive:true});
// Playwright's ephemeral profile and the child processes' temp files also stay under the evidence root.
Object.assign(process.env,{TEMP:out,TMP:out,TMPDIR:out});
const {chromium}=await import('../../Playtest/node_modules/playwright-core/index.mjs');
const report={origin,stage,when:new Date().toISOString(),bundle:manifest['flight.js'],miniatures,heroes,views:[],errors:[]};

async function freePort(){
  const probe=createServer();
  await once(probe.listen(port,ip),'listening');
  await new Promise(resolve=>probe.close(resolve));
}
function ready(child){
  return new Promise((resolve,reject)=>{
    let log='';
    const timer=setTimeout(()=>reject(new Error(`Host start timed out: ${log}`)),15000);
    const read=b=>{
      log+=b;
      if(log.includes(`SOLAR CUTTHROATS   /   ${origin}`)){clearTimeout(timer);resolve();}
    };
    child.stdout.on('data',read);child.stderr.on('data',read);
    child.once('error',e=>{clearTimeout(timer);reject(e);});
    child.once('exit',code=>{clearTimeout(timer);reject(new Error(`Host exited ${code}: ${log}`));});
  });
}

// Compare the real composited screenshot to the decoded art. A valid src on a hidden,
// blank or covered image is not enough. Sample the hero inside its intentional edge fades.
async function measure(png){
  const frame=await createImageBitmap(new Blob([Uint8Array.from(atob(png),c=>c.charCodeAt(0))],{type:'image/png'}));
  const $=s=>document.querySelector(s), text=e=>e.textContent.replace(/\s+/g,' ').trim();
  const box=e=>e.getBoundingClientRect();
  const inside=(r,b)=>r.left>=b.left-.05 && r.top>=b.top-.05 && r.right<=b.right+.05 && r.bottom<=b.bottom+.05;
  const viewport={left:0,top:0,right:innerWidth,bottom:innerHeight};
  const ink=e=>{const range=document.createRange();range.selectNodeContents(e);return range.getBoundingClientRect();};
  const canvas=document.createElement('canvas');canvas.width=32;canvas.height=24;
  const c=canvas.getContext('2d',{willReadFrequently:true});c.imageSmoothingQuality='high';
  function sample(source,x,y,w,h){
    c.fillStyle='#091828';c.fillRect(0,0,32,24);c.drawImage(source,x,y,w,h,0,0,32,24);
    const pixels=c.getImageData(0,0,32,24).data, values=[];
    for(let i=0;i<pixels.length;i+=4) values.push(pixels[i]+2*pixels[i+1]+pixels[i+2]);
    const mean=values.reduce((s,v)=>s+v,0)/values.length;
    const norm=Math.sqrt(values.reduce((s,v)=>s+(v-mean)**2,0));
    return values.map(v=>(v-mean)/(norm||1));
  }
  function match(img,inset=0){
    const r=box(img),w=img.naturalWidth,h=img.naturalHeight,scale=Math.min(r.width/w,r.height/h);
    const f=1-2*inset, dx=w*f*scale,dy=h*f*scale;
    const actual=sample(frame,r.left+(r.width-dx)/2,r.top+(r.height-dy)/2,dx,dy);
    const ref=sample(img,w*inset,h*inset,w*f,h*f);
    return +ref.reduce((s,v,i)=>s+v*actual[i],0).toFixed(4);
  }
  const buttons=await Promise.all([...document.querySelectorAll('#ships button')].map(async b=>{
    const img=b.querySelector('img'),label=b.querySelector('div'),s=getComputedStyle(img),p=box(b),r=box(img);
    const chosen=b.classList.contains('chosen'),bar=chosen?parseFloat(getComputedStyle(b,'::after').height):0;
    const gap=p.bottom-parseFloat(getComputedStyle(b).borderBottomWidth)-r.bottom;
    const src=img.currentSrc, prefix='data:image/png;base64,';
    const hash=src.startsWith(prefix)?Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',
      Uint8Array.from(atob(src.slice(prefix.length)),c=>c.charCodeAt(0)))),v=>v.toString(16).padStart(2,'0')).join(''):null;
    return {id:b.dataset.design.padStart(2,'0'),chosen,hash,alt:img.alt,size:[img.naturalWidth,img.naturalHeight],
      name:label.lastChild.textContent.trim(),speed:text(b.querySelector('small')),tone:getComputedStyle(b).getPropertyValue('--tone').trim(),
      fit:s.objectFit,mask:s.maskImage,width:r.width,height:r.height,gap,bar,match:match(img),
      contained:inside(p,viewport)&&inside(r,p)&&r.right<=box(label).left+.05&&r.width>0&&r.height>0,
      labelFits:inside(ink(label),p),clickable:document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)?.closest('button')===b};
  }));
  const hero=$('#portrait'),registry=$('#registry');
  const result={buttons,hero:{url:hero.currentSrc,alt:hero.alt,size:[hero.naturalWidth,hero.naturalHeight],match:match(hero,.24)},
    name:text($('#vesselName')),kind:text($('#class')),stats:text($('#registryData')),tone:getComputedStyle(document.documentElement).getPropertyValue('--ship').trim(),
    registryFits:inside(box(registry),viewport)&&box(registry).bottom<=box($('#selection')).top&&
      ['#class','#vesselName','#registryData'].every(s=>ink($(s)).width>0&&inside(ink($(s)),viewport)),
    menuOnly:!$('#menu').hidden&&$('#game').hidden&&$('#loading').hidden};
  // The Ghost's highest spar is column 348 in its 850px card. Locate the first
  // continuous stroke rather than treating cropped background sky as a defect.
  if(hero.currentSrc.endsWith('/cards/24.jpg')&&hero.naturalWidth===850){
    c.drawImage(hero,348,0,1,24,0,0,1,24);
    const column=c.getImageData(0,0,1,24).data;
    const stroke=y=>column[y*4]+column[y*4+1]+column[y*4+2]>120;
    const sourceY=Array.from({length:20},(_,i)=>i).find(i=>[0,1,2,3,4].every(d=>stroke(i+d)));
    const rect=box(hero);
    if(sourceY!==undefined){
      const tipY=rect.top+sourceY*rect.height/hero.naturalHeight;
      result.hero.mast={sourceX:348,sourceY,top:rect.top,height:rect.height,tipY,
        proposedTipY:innerHeight*.42-rect.height/2+sourceY*rect.height/hero.naturalHeight};
    }
  }
  frame.close();return result;
}

function check(state,boat,checkThat){
  const [id,name,kind,speed,tone]=boat;
  const eq=(actual,expected,what)=>checkThat(actual===expected,`${what}: expected ${expected}, got ${actual}`);
  eq(state.buttons.length,4,'button count');
  for(const [index,[key,title,,rate,color]] of boats.entries()){
    const b=state.buttons[index];if(!b)continue;
    eq(b.id,key,'hull');eq(b.chosen,key===id,`${key} chosen`);eq(b.name,title,`${key} label`);
    eq(b.speed,`${key} / ${rate} M/S`,`${key} speed`);eq(b.tone,color,`${key} accent`);
    eq(b.hash,miniatures[key],`${key} inline broadside SHA-256`);eq(b.size.join('x'),'392x284',`${key} PNG`);
    eq(b.fit,'contain',`${key} fit`);eq(b.mask,'none',`${key} mask`);eq(b.alt,'',`${key} duplicate alt`);
    checkThat(b.contained&&b.clickable&&b.labelFits,`${key} image or label clipped/obstructed`);
    checkThat(b.gap>=1.98&&(!b.chosen||(b.bar===2&&b.gap>=b.bar-.02)),`${key} underline clearance ${b.gap}`);
    checkThat(b.match>.80,`${key} painted miniature correlation ${b.match}`);
  }
  eq(state.hero.url,`${origin}/cards/${id}.jpg`,'hero source');eq(state.hero.alt,`${name} above Earth`,'hero alt');
  eq(state.hero.size.join('x'),'850x850','hero dimensions');checkThat(state.hero.match>.88,`painted hero correlation ${state.hero.match}`);
  eq(state.name,name,'registry');eq(state.kind,`${id} / ${kind}`,'class');eq(state.tone,tone,'selection accent');
  eq(state.stats,`${speed} m/s cruise • 8 cannon ports • 3–12 hands`,'registry data');
  checkThat(state.registryFits,'registry clipped or overlaps selection');checkThat(state.menuOnly,'left menu');
}

async function view(browser,width,height){
  const record={width,height,states:[],requests:[],console:[],csp:[],sockets:[],sent:0};report.views.push(record);
  const ctx=await browser.newContext({viewport:{width,height},deviceScaleFactor:1,serviceWorkers:'block',acceptDownloads:false});
  const page=await ctx.newPage(), bodies=[];
  let selected='02';
  const verify=(ok,msg)=>{if(!ok)report.errors.push(`${width} / ${selected}: ${msg}`);};
  page.setDefaultTimeout(10000);
  page.on('pageerror',e=>verify(false,e.message));
  page.on('console',m=>{if(['error','warning'].includes(m.type())){
    record.console.push(m.text().slice(0,300));verify(m.type()!=='error'&&!/content.security.policy|\bCSP\b/i.test(m.text()),m.text().slice(0,300));
  }});
  page.on('websocket',ws=>{record.sockets.push(ws.url());ws.on('framesent',()=>record.sent++);});
  page.on('requestfailed',r=>verify(false,`request failed: ${r.url().slice(0,150)}`));
  await page.addInitScript(()=>{
    window.proofCsp=[];
    document.addEventListener('securitypolicyviolation',e=>window.proofCsp.push([e.effectiveDirective,e.blockedURI.slice(0,100)]));
    document.addEventListener('submit',e=>{e.preventDefault();e.stopImmediatePropagation();console.error('Unexpected submit');},true);
  });
  await ctx.route('**/*',route=>{
    const req=route.request(),url=new URL(req.url());
    if(url.origin!==origin){verify(false,`off-host request: ${url.origin}`);return route.abort();}
    const path=url.pathname+url.search;
    record.requests.push({selected,path,type:req.resourceType()});
    verify(['/','/style.css','/flight.js','/mark.svg',`/cards/${selected}.jpg`].includes(path)||/^\/fonts\/[\w-]+\.woff2$/.test(path),`unexpected request ${path}`);
    return route.continue();
  });
  page.on('response',res=>{
    const path=new URL(res.url()).pathname.slice(1)||'index.html';
    verify(res.ok(),`${res.status()} ${path}`);
    if(['index.html','flight.js','style.css'].includes(path)||path.startsWith('cards/')){
      if(path.startsWith('cards/'))verify(res.headers()['content-type']==='image/jpeg',`not a JPEG: ${path}`);
      bodies.push(res.body().then(bytes=>verify(digest(bytes)===manifest[path],`${path} differs from Stage-R manifest`)).catch(e=>verify(false,e.message)));
    }
  });
  try{
    const response=await page.goto(origin+'/');
    record.policy=response.headers()['content-security-policy'];
    verify(/img-src [^;]*data:/.test(record.policy),'missing CSP data: image permission');
    await page.waitForSelector('#launch:enabled');
    for(const [i,boat] of [...boats,boats[0]].entries()){
      selected=boat[0];
      if(i) await page.locator(`#ships button[type=button][data-design="${+selected}"] img`).click();
      await page.evaluate(async()=>{
        await Promise.all([document.fonts.ready,...[...document.querySelectorAll('#portrait,#ships img')].map(img=>img.decode())]);
        await Promise.all(document.getAnimations().filter(a=>a.effect.getComputedTiming().iterations!==Infinity).map(a=>a.finished));
        await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
      });
      const file=`${width}x${height}-${selected}${i===boats.length?'-return':''}.png`;
      const shot=await page.screenshot({path:join(out,file)});
      const state=await page.evaluate(measure,shot.toString('base64'));
      record.states.push({selected,file,...state});check(state,boat,verify);
      console.log(file,state.name,'match',state.hero.match,'rail',state.buttons.map(b=>b.match).join(' '));
    }
    await Promise.all(bodies);
    record.csp=await page.evaluate(()=>window.proofCsp);verify(!record.csp.length,'CSP violation');
    verify(record.sockets.length===1&&record.sockets[0]===`ws://${ip}:${port}/flight`&&!record.sent,'unexpected control traffic');
    for(const [id] of boats){
      const requests=record.requests.filter(r=>r.path===`/cards/${id}.jpg`);
      verify(requests.length>=1&&requests.length<=(id==='02'?2:1)&&requests.every(r=>r.selected===id&&r.type==='image'),`unexpected JPG requests for ${id}`);
    }
  }finally{await ctx.close();}
}

async function run(){
  await freePort();
  const saves=mkdtempSync(join(out,'saves-'));
  const child=spawn('dotnet',[join(stage,'SolarCutthroats.dll'),'--site',site,'--no-browser','--port',String(port),'--saves',saves],
    {cwd:out,windowsHide:true,stdio:['ignore','pipe','pipe']});
  let browser;
  try{
    await ready(child);
    browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--disable-gpu','--disable-webgl','--disable-accelerated-2d-canvas','--disable-background-networking','--disable-breakpad','--no-proxy-server']});
    report.chromium=browser.version();
    for(const [w,h] of [[1366,768],[800,520]]) await view(browser,w,h);
  }finally{
    try{await browser?.close();}finally{
      if(child.pid&&child.exitCode===null&&child.signalCode===null){const exited=once(child,'exit');child.kill();await exited;}
      report.saveEntries=readdirSync(saves);rmdirSync(saves);report.savesRemoved=!existsSync(saves);
      await freePort();report.portReleased=true;
    }
  }
}
try{await run();}catch(e){report.errors.push(e.stack);}
const rows=[],clips=[];
for(const v of report.views){
  const buttons=v.states.flatMap(s=>s.buttons),ghost=v.states.find(s=>s.selected==='24');
  const size=`${v.width}×${v.height}`,mast=ghost?.hero.mast;
  if(ghost&&!mast)report.errors.push(`${size}: cannot identify Ghost mast tip`);
  if(mast?.tipY<0) clips.push(`[${size}](${ghost.file}): ${(-mast.tipY).toFixed(2)} px cut; estimated ${mast.proposedTipY.toFixed(2)} px clear at 42%.`);
  const shots=v.states.map(s=>`[${s.selected}](${s.file})`).join(' → ');
  rows.push(`| ${size} | ${shots} | ${buttons.length} | ${buttons.length?Math.min(...buttons.map(b=>b.gap)):'–'} | ${v.requests.filter(r=>/\.png/i.test(r.path)).length} | ${v.csp.length} | ${v.console.length} | ${v.sent} |`);
}
report.passed=report.errors.length===0;
report.advisories=clips.length?[{issue:'Ghost hero mainmast clipped at viewport top',severity:'low',evidence:clips}]:[];
report.status=!report.passed?'FAIL':clips.length?'PASS with framing advisory':'PASS';
writeFileSync(join(out,'report.json'),JSON.stringify(report,null,2)+'\n');
writeFileSync(join(out,'report.md'),[
  `# Stage-R · Flight ship selection — ${report.status}`,'',
  `${report.when} · CPU/headless Chromium ${report.chromium} · ${origin} · menu only.`,
  'Run from the game root: `node Tests/LaunchProof/run.mjs`. [Detailed evidence](report.json).','',
  '| View | Selections (screenshots) | Miniatures checked | Min. bar space (px) | PNG requests | CSP events | Console warnings/errors | Commands sent |',
  '|---|---|---:|---:|---:|---:|---:|---:|',...rows,'',
  'Checks: inlined PNG bytes against the four original broadsides; button and label bounds; unmasked containment; painted pixels against decoded images; selected JPEG responses against original cards and stage manifest; ship name, class, speed, crew, ports, accent and alt text. Only the selected hero may request a card.','',
  ...report.errors.map(e=>`- Error: ${e}`),
  ...(clips.length?['**Low — Ghost hero only.** The top of the mainmast falls above the viewport. The miniature is unaffected.',...clips.map(s=>`- ${s}`),
    'Suggested only: in `Playtest/src/style.css` change the landscape `#portrait[src$="24.jpg"]` rule from `top:41%` to `top:42%`. Estimates use measured geometry; no CSS was changed.','']:[]),
  `Port released: ${report.portReleased}; disposable saves removed: ${report.savesRemoved}.`,''
].join('\n'));
console.log(`${report.status}: ${join(out,'report.md')}`);
if(!report.passed){console.error(report.errors.join('\n'));process.exitCode=1;}
