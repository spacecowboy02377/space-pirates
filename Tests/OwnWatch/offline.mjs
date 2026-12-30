// Only the far end of /flight is synthetic. Chrome gets the full source graph and local art.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {copyFileSync,cpSync,mkdirSync,mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import {dirname,join} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const require=createRequire(join(play,'package.json')),modules=join(play,'node_modules');
const resources=join(root,'Unity/Assets/Resources'),origin='http://own-watch.invalid';
const out=join(root,'Evidence/OwnWatch/source');
const sha=b=>createHash('sha256').update(b).digest('hex');
const report={source:{},shots:{},orders:[],views:[],expectedDenials:0,errors:0,unexpectedRequests:0,realSockets:0};
const expectedDenial=new WeakMap();
let scratch,browser;
const files=new Map();
function assets(){
  files.set('/mark.svg',join(root,'Art/Insignia/framed.svg'));
  for(const [name,weight] of [['cinzel',600],['barlow-condensed',600],['ibm-plex-mono',400]])
    files.set(`/fonts/${name}.woff2`,join(modules,'@fontsource',name,'files',`${name}-latin-${weight}-normal.woff2`));
  for(const id of ['02','05','10','24']){
    files.set(`/cards/${id}.jpg`,join(resources,'Cards',id+'.jpg'));
    files.set(`/hull/${id}.glb`,join(root,'Art/Shipyard/Web',id+'.glb'));
    files.set(`/hull/lod/${id}.glb`,join(root,'Art/ShipLOD/Web',id+'.glb'));
  }
  for(const name of ['Captain','Crew','Officer','Port','Market'])files.set(`/hull/${name}.glb`,join(root,'Art/Harbor/Web',name+'.glb'));
  for(const name of ['robot','cabin','deck'])files.set(`/hull/${name}.json`,join(root,'Art/Fitout',name+'.json'));
  for(const name of ['Earth','Moon','Night','Clouds',...['glass','gold','metal','cloth','wood','rock'].flatMap(x=>[x,x+'_N',x+'_M'])])
    files.set(`/surface/${name}.png`,join(resources,'Surface',name+'.png'));
  files.set('/surface/Sky.hdr',join(resources,'Surface/Sky.hdr'));
  for(const name of 'cannon missile laser bullet impact tear explosion breach alarm patch seal dock cutlass hurt flare ore buy click wind engine'.split(' '))
    files.set(`/fx/${name}.wav`,join(resources,'Foley',name+'.wav'));
}
export async function boot(){
  mkdirSync(out,{recursive:true});scratch=mkdtempSync(join(out,'work-'));
  Object.assign(process.env,{TMP:scratch,TEMP:scratch,TMPDIR:scratch});
  const src=join(scratch,'Playtest/src');cpSync(join(play,'src'),src,{recursive:true});
  for(const f of ['Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs']){
    mkdirSync(dirname(join(scratch,f)),{recursive:true});copyFileSync(join(root,f),join(scratch,f));
  }
  for(const f of ['index.html','style.css','flight.js'])report.source[f]=sha(readFileSync(join(src,f)));
  const lock=require('./package-lock.json').packages;
  for(const name of Object.keys({...lock[''].dependencies,...lock[''].devDependencies}))
    assert.equal(require(join(modules,name,'package.json')).version,lock['node_modules/'+name].version,name);
  const {build}=require('esbuild'),{chromium}=require('playwright-core');
  const portraits=Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+readFileSync(join(resources,'HullPortraits',id+'.png')).toString('base64')]));
  const bundle=await build({absWorkingDir:src,entryPoints:['flight.js','pcm.js'],bundle:true,write:false,nodePaths:[modules],
    platform:'browser',target:'chrome110',format:'esm',minify:true,outdir:join(scratch,'site'),legalComments:'eof',define:{__HULL_PORTRAITS__:JSON.stringify(portraits)}});
  for(const f of bundle.outputFiles)files.set('/'+f.path.split(/[\\/]/).at(-1),Buffer.from(f.contents));
  report.bundle=sha(files.get('/flight.js'));
  files.set('/',join(src,'index.html'));files.set('/style.css',join(src,'style.css'));assets();
  browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:[
    '--disable-background-networking','--disable-component-update','--disable-sync','--no-proxy-server','--disable-audio-input',
    '--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio','--enable-webgl','--ignore-gpu-blocklist']});
  report.browser=browser.version();
}
export async function close(){
  try{await browser?.close();}
  finally{if(scratch)rmSync(scratch,{recursive:true,force:true,maxRetries:4});}
  writeFileSync(join(out,'audit.json'),JSON.stringify(report,null,2)+'\n');
  for(const [f,digest] of Object.entries(report.source))assert.equal(sha(readFileSync(join(play,'src',f))),digest,'source changed: '+f);
  assert.deepEqual([report.errors,report.unexpectedRequests,report.realSockets],[0,0,0]);
}
export async function cold(t,width,height){
  const page=await browser.newPage({viewport:{width,height},permissions:[],acceptDownloads:false,offline:true,serviceWorkers:'block'});
  t.after(()=>page.context().close());page.setDefaultTimeout(6000);
  page.on('pageerror',()=>report.errors++);
  page.on('console',m=>{
    if(m.type()!=='error')return;
    if(expectedDenial.get(page)===m.text()){expectedDenial.delete(page);report.expectedDenials++;}
    else report.errors++;
  });
  page.on('websocket',()=>report.realSockets++);
  await page.route('**/*',route=>{
    const u=new URL(route.request().url()),f=u.origin===origin&&files.get(u.pathname);
    if(!f){report.unexpectedRequests++;return route.abort();}
    return route.fulfill(Buffer.isBuffer(f)?{body:f,contentType:'application/javascript'}:{path:f});
  });
  await page.addInitScript(()=>{
    const privateCode=Array.from(crypto.getRandomValues(new Uint8Array(12)),x=>String.fromCharCode(65+x%26)).join('');
    window.fillPrivate=()=>{document.getElementById('code').value=privateCode;};
    window.matchesPrivate=()=>document.getElementById('code').value===privateCode;
    window.orders=[];
    window.WebSocket=class {
      constructor(url){
        if(url!==`ws://${location.host}/flight`)throw Error('Unexpected socket');
        window.link=this;this.readyState=1;queueMicrotask(()=>this.onopen());
      }
      send(text){
        const {code,...packet}=JSON.parse(text);
        if(packet.op==='start'&&packet.mode!=='solo'&&code!==privateCode)throw Error('Private field changed');
        orders.push(packet);
      }
      close(){this.readyState=3;}
    };
  });
  const [js,css,html]=await Promise.all([page.waitForResponse(origin+'/flight.js'),page.waitForResponse(origin+'/style.css'),page.goto(origin+'/')]);
  for(const [r,digest] of [[js,report.bundle],[css,report.source['style.css']],[html,report.source['index.html']]])assert.equal(sha(await r.body()),digest);
  await page.waitForSelector('#launch:enabled');
  assert(await page.evaluate(async()=>{
    await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode()));
    return !navigator.onLine&&document.querySelectorAll('#ships img').length===4&&document.fonts.check('400 14px Plex');
  }));
  return page;
}
export async function shot(p,label){
  await p.mouse.move(1,1);
  await p.evaluate(async()=>{
    if(document.getElementById('code').value)throw Error('Only blank private fields may be pictured');
    await document.fonts.ready;await document.getElementById('portrait').decode();
    await Promise.all(document.getAnimations().map(a=>a.finished.catch(()=>{})));
  });
  report.shots[label]=sha(await p.screenshot({path:join(out,label+'.png')}));
}
export async function start(p,expected,key=false,refusal=''){
  assert.deepEqual(await p.evaluate(()=>orders),[]);
  if(key)await p.keyboard.press('Enter');else await p.click('#launch');
  await p.waitForFunction(()=>orders.length||document.querySelector('#note.bad'),null,{timeout:90000});
  assert(!await p.isVisible('#note.bad'),await p.textContent('#note'));
  const packets=await p.evaluate(()=>orders.splice(0));
  assert.deepEqual(packets,[{op:'start',mode:'join',design:2,crew:4,raid:true,address:'127.0.0.1',port:28777,name:'Rook',join:0,...expected}]);
  const {mode,join,crew,design,raid}=packets[0];report.orders.push({mode,join,crew,design,raid});
  assert(await p.isVisible('#loading [data-ui="leave"]:focus'));
  if(mode==='join')assert.equal(await p.textContent('#progress'),join===0?'Joining the match…':'Joining your captain…');
  if(refusal){
    expectedDenial.set(p,refusal);
    await p.evaluate(status=>link.onmessage({data:JSON.stringify({version:1,status,world:null})}),refusal);
    assert.equal(await p.textContent('#note.bad'),refusal);
    assert(!expectedDenial.has(p),'Expected denial should be the only console error');
  }else await p.keyboard.press('Escape');
  assert.deepEqual(await p.evaluate(()=>orders.splice(0)),[{op:'stop'}]);
  assert(await p.isVisible('#menu #launch:focus'));
}
export const record=view=>report.views.push(view);
