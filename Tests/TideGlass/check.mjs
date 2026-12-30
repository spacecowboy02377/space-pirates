// Offline QA only. Never pass a running game URL or a player's save directory.
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {copyFileSync,cpSync,mkdirSync,mkdtempSync,rmSync,writeFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {run,staleTip} from '../ViewAccess/check.mjs';
import {inspect} from '../ViewAccess/layout.mjs';
import {covered,occlusions,screenContrast} from '../ViewAccess/metrics.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const require=createRequire(new URL('../../Playtest/package.json',import.meta.url));
const {chromium}=require('playwright-core');
const {PNG}=require('playwright-core/lib/utilsBundle');
const sizes=[[800,520],[1280,720],[2560,1080]];
const full=process.argv.includes('--full'), sweep=process.argv.includes('--sweep');
if(process.argv.slice(2).some(a=>!['--full','--sweep'].includes(a)&&!a.startsWith('--stage=')))throw Error('Expected --full, --sweep or --stage=Stage-H');
const views=sweep?[...sizes,[800,600],[900,520],[980,640],[981,641],[1024,768],[1152,648],[1366,768],[1600,900],[1920,1080],[2560,520]]:sizes;
const stageName=process.argv.find(a=>a.startsWith('--stage='))?.slice(8) || 'Stage-H';
if(!/^Stage-[A-Za-z0-9_-]+$/.test(stageName))throw Error('Use only an Evidence/Builds stage name');
const stage=resolve(root,'Evidence/Builds',stageName);
const out=join(root,'Evidence/TideGlass');
mkdirSync(out,{recursive:true});
const folder=mkdtempSync(join(out,full?'full-':'check-'));
const scratch=process.env.TMPDIR || (process.env.HERMES_HOME ? join(process.env.HERMES_HOME,'cache','scratch') : folder);
const scratchCopy=mkdtempSync(join(scratch,'TideGlass-'));
const saves=join(folder,'saves');
const errors=[];
let host,browser;

async function start() {
  // This private stage is the only served copy. Only HTML / CSS differ from the input bundle.
  cpSync(stage,scratchCopy,{recursive:true,filter:file=>!/[\\/]saves$/i.test(file)});
  for(const name of ['index.html','style.css']) copyFileSync(join(root,'Playtest/src',name),join(scratchCopy,'Flight',name));
  mkdirSync(saves);
  host=spawn('dotnet',['SolarCutthroats.dll','--site',join(scratchCopy,'Flight'),'--no-browser','--port','0','--saves',saves],
    {cwd:scratchCopy,windowsHide:true,stdio:['ignore','pipe','inherit']});
  const origin=await new Promise((ok,fail)=>{
    let log='';
    const timer=setTimeout(()=>fail(Error('No private Flight startup banner')),20000);
    host.once('error',e=>{ clearTimeout(timer); fail(e); });
    host.once('exit',n=>{ clearTimeout(timer); fail(Error(`Private Flight exited ${n}: ${log}`)); });
    host.stdout.on('data',chunk=>{
      log+=chunk;
      const match=log.match(/SOLAR CUTTHROATS\s+\/\s+(http:\/\/127\.0\.0\.1:\d+)\s/);
      if(match){ clearTimeout(timer); ok(match[1]); }
    });
  });
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    env:{...process.env,TMP:scratchCopy,TEMP:scratchCopy,TMPDIR:scratchCopy},
    args:['--mute-audio','--disable-audio-input','--disable-background-networking','--no-proxy-server',
      '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--enable-webgl','--ignore-gpu-blocklist']});
  const page=await browser.newPage({viewport:{width:800,height:520},permissions:[],serviceWorkers:'block'});
  await page.route('**/*',route=>{
    if(new URL(route.request().url()).origin===origin)return route.continue();
    errors.push('Unexpected request blocked'); return route.abort();
  });
  await page.routeWebSocket('**/*',ws=>{
    if(ws.url()===`ws://${new URL(origin).host}/flight`)return ws.connectToServer();
    errors.push('Unexpected socket blocked'); return ws.close();
  });
  page.on('pageerror',e=>errors.push(e.message));
  page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,300));});
  page.on('response',r=>{if(r.status()>=400)errors.push(`${r.status()} ${r.url()}`);});
  page.setDefaultTimeout(9000);
  await page.goto(origin);
  await page.waitForSelector('#launch:enabled');
  await page.click('#menu .sound');
  await page.locator('#menu .sound').filter({hasText:/sound off/i}).waitFor();
  await page.locator('#menu .quality').dblclick({delay:85});
  await page.locator('#menu .quality').filter({hasText:/lean/i}).waitFor();
  return {page,folder,info:{source:stage,origin,chrome:browser.version(),errors}};
}

async function quick({page,info}) {
  const frames=[];
  const save=(name)=>page.screenshot({path:join(folder,`${name}.png`),timeout:15000});
  const show=async (stage,[width,height],capture)=>{
    await page.setViewportSize({width,height});
    await page.mouse.move(1,1);
    await page.evaluate(async()=>{await document.fonts.ready;await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));});
    const f={stage,...await page.evaluate(inspect)};
    f.flags.push(...occlusions(f));
    if(staleTip(f.text))f.flags.push({what:'stale-launch-tip',id:'toast'});
    if(capture)f.contrast=screenContrast(f.text,PNG.sync.read(await save(`${stage}-${width}`)));
    frames.push(f);
  };
  const across=async stage=>{
    for(const size of views)await show(stage,size,sizes.includes(size));
  };
  // Only switch the menu tabs; never submit a network form.
  const menus=[];
  for(const mode of ['solo','host','join']){
    await page.click(`[data-mode="${mode}"]`);
    if(mode==='join')await page.selectOption('#join','1');
    for(const [width,height] of views){
      await page.setViewportSize({width,height});
      await page.evaluate(()=>document.fonts.ready);
      const issues=await page.evaluate(()=>{
        const flags=[];
        for(const e of document.querySelectorAll('#menu button,#menu input,#menu select,#menu label,#note,#ships small')){
          if(!e.getClientRects().length)continue;
          const r=e.getBoundingClientRect(),px=parseFloat(getComputedStyle(e).fontSize);
          const id=e.id||e.dataset.ui||e.dataset.mode||e.getAttribute('aria-label')||e.innerText.slice(0,20);
          if(px<10)flags.push({what:'small-menu-text',id,px});
          if(r.top<0||r.left<0||r.bottom>innerHeight||r.right>innerWidth)flags.push({what:'menu-offscreen',id});
          if(e.matches('button,input,select')&&!e.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)))flags.push({what:'menu-blocked',id});
        }
        for(const [a,b] of [['header','#commission .wordmark'],['#note','#selection']]){
          const x=document.querySelector(a),y=document.querySelector(b);
          if(x.getClientRects().length&&y.getClientRects().length&&x.getBoundingClientRect().bottom>y.getBoundingClientRect().top)flags.push({what:'menu-overlap',id:a,by:b});
        }
        return flags;
      });
      menus.push({mode,width,height,issues});
      if(width===800&&height===520)await save(`${mode}-800`);
      if(issues.length)await save(`${mode}-${width}x${height}`);
    }
  }
  await page.setViewportSize({width:800,height:520});
  await page.click('[data-mode="solo"]');
  await page.click('[data-design="24"]');
  await page.click('[data-raid="0"]');
  await page.evaluate(()=>document.fonts.ready);
  await page.locator('#portrait').evaluate(img=>Promise.all(img.getAnimations().map(a=>a.finished)));
  await save('menu-800');
  await Promise.all([page.waitForSelector('#loading .launch-keys:visible'),page.click('#launch')]);
  await save('launch-800');
  await page.locator('#berth').filter({hasText:/helm/i}).waitFor({timeout:65000});
  await page.keyboard.press('o');
  await page.locator('#alarm').filter({hasText:/serviced/i}).waitFor();
  await page.click('[data-key="tab:1"]');
  await page.locator('#sheet').filter({hasText:/chart/i}).waitFor();
  await across('chart');
  await page.setViewportSize({width:800,height:520});
  if(await page.isVisible('#pauseToggle'))await page.click('#pauseToggle');
  else await page.keyboard.press('Escape');
  await page.waitForSelector('#pause:visible');
  await show('options',sizes[0],true);
  await page.click('#leave');
  await page.click('[data-raid="1"]');
  if(sweep)await page.fill('#callsign','North Star Pioneer');
  await page.click('#launch');
  await page.locator('#berth').filter({hasText:/helm/i}).waitFor({timeout:65000});
  await page.keyboard.press('4');
  await page.locator('#primary').filter({hasText:/cannon/i}).waitFor();
  await page.keyboard.down('ArrowRight');
  await page.locator('#readiness').filter({hasText:/AIM/i}).waitFor();
  await page.keyboard.up('ArrowRight');
  await across('gun');
  await page.keyboard.press('k');
  await page.waitForSelector('#tray:visible');
  await across('gunnery');
  if(sweep){
    await page.setViewportSize({width:800,height:520});
    await page.click('[data-key="tab:0"]');
    await page.waitForSelector('#tray',{state:'hidden'});
    for(const [group,key] of [['stations','look'],['stations','belly'],['stations','cabin'],['stations','deck'],['stations','helm'],
      ['navigation','tab:2'],['navigation','tab:4'],['navigation','tab:5'],['navigation','tab:6'],['navigation','tab:7']]){
      const button=`#${group} [data-key="${key}"]`;
      await page.click(button);
      await page.waitForSelector(`${button}.on`);
      for(const size of sizes)await show(key.replace(':','-'),size,size[0]===800);
    }
  }
  await page.keyboard.press('Escape');
  await page.click('#leave');
  const record={...info,frames,menus,complete:true};
  writeFileSync(join(folder,'layout.json'),JSON.stringify(record,null,2));
  return record;
}

function grade({frames,menus=[]}) {
  const findings=[],external=[];
  for(const {mode,width,height,issues} of menus){
    for(const issue of issues)findings.push({tag:`${mode}/${width}x${height}`,...issue});
  }
  const floors={air:11,health:11,suit:11,radarcap:10,readiness:11,alarm:12,meterText:11,guide:12,close:14,key:10};
  for(const f of frames){
    const tag=`${f.stage}/${f.width}x${f.height}`;
    for(const flag of f.flags){
      const target=['stale-launch-tip','focus-behind-options'].includes(flag.what)?external:findings;
      target.push({tag,...flag});
    }
    if(f.surfaces.tray && f.surfaces.tray[0]-f.width/2<75)findings.push({tag,what:'tray-inside-gunsight'});
    if(!f.modal){
      for(const id of ['air','suit','health','guide','readiness','radarcap'])if(!f.text[id])findings.push({tag,what:'missing',id});
      if(!f.buttons.some(b=>b.id==='pauseToggle'))findings.push({tag,what:'no-pointer-options'});
      for(const [a,b] of [['vitals','dockbar'],['activity','tray'],['lock','tray'],['compass','tray'],['navigation','tray'],['navigation','dockbar'],['vessel','compass'],['lock','compass']]){
        const s=f.surfaces;
        if(s[a]&&s[b]&&covered(s[a],s[b]))findings.push({tag,what:'overlap',id:a,by:b});
      }
    }
    for(const [id,t] of Object.entries(f.text))if(t.px<(floors[id]||10))findings.push({tag,what:'undersized',id,px:t.px});
    for(const b of f.buttons)if(Math.min(b.width,b.height)<24||b.px<11||b.sub<10)findings.push({tag,what:'small-control',...b});
    if(f.contrast?.radarcap?.ratio<4.5)findings.push({tag,what:'radar-contrast',...f.contrast.radarcap});
  }
  const summary={frames:frames.length,hits:frames.reduce((n,f)=>n+f.buttons.length,0),errors,findings,external};
  writeFileSync(join(folder,'checks.json'),JSON.stringify(summary,null,2));
  console.log(`${folder}: ${summary.frames} frames, ${summary.hits} button checks, ${findings.length} layout flags, ${external.length} launch/focus flags, ${errors.length} errors`);
  if(findings.length||errors.length)process.exitCode=1;
  else if(external.length)process.exitCode=2;
}

const stop=()=>{if(host?.pid&&host.exitCode===null&&!host.signalCode)host.kill();};
process.once('exit',stop);
try {
  const client=await start();
  grade(full?await run(client,{shots:true,loss:true}):await quick(client));
} finally {
  try{await browser?.close();}
  finally{
    if(host?.pid&&host.exitCode===null&&!host.signalCode){const done=once(host,'exit');stop();await done;}
    rmSync(scratchCopy,{recursive:true,force:true,maxRetries:4});
  }
}
