// Chromium handles selection, validation, default actions, focus, inert panels and HUD layout.
// No server or game build: all allowed resources come from local files or these two stubs.
import assert from 'node:assert/strict';
import {existsSync, mkdirSync, mkdtempSync} from 'node:fs';
import {createRequire} from 'node:module';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../../',import.meta.url));
const play=join(root,'Playtest'), src=join(play,'src');
const {chromium}=createRequire(join(play,'package.json'))('playwright-core');
const origin='http://startfresh.invalid';
const modules={
  '/stage.js':`export class Ocean {prepare(){return window.preparation;} reset(){} snapshot(){} draw(){} resize(){}}`,
  '/audio.js':`export class Foley {setMute(){} begin(){} start(){} end(){} update(){} release(){} play(){}}`
};

export async function boot(work,proposal,capture){
  const executablePath=process.env.GAME_BROWSER||['C:/Program Files/Google/Chrome/Application/chrome.exe',
    'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',chromium.executablePath()].find(p=>existsSync(p));
  assert(executablePath,'Set GAME_BROWSER to an installed Chromium executable. No download is attempted.');
  const files=new Map(['index.html','style.css','mark.svg','hud.js','flight.js'].map(name=>['/'+name,join(src,name)]));
  if(proposal)files.set('/flight.js',join(work,'flight.js'));
  for(const font of ['barlow-condensed','cinzel','ibm-plex-mono']){
    files.set(`/fonts/${font}.woff2`,join(play,'node_modules/@fontsource',font,'files',
      `${font}-latin-${font==='ibm-plex-mono'?400:600}-normal.woff2`));
  }
  let out;
  if(capture){
    const review=join(root,'Evidence/StartFresh/Review');mkdirSync(review,{recursive:true});
    out=mkdtempSync(join(review,proposal?'proposal-':'current-'));console.log('CROPS '+out);
  }
  const browser=await chromium.launch({headless:true,executablePath,args:['--disable-background-networking',
    '--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio','--disable-audio-input']});
  try{
    const page=await browser.newPage({viewport:{width:1280,height:720},offline:true,serviceWorkers:'block',permissions:[]});
    console.log(`OFFLINE Chromium ${browser.version()} — ${proposal?'PROPOSAL (temporary copies only)':'CURRENT sources'}`);
    page.setDefaultTimeout(4500);
    const errors=[],consoleErrors=[];
    page.on('pageerror',e=>errors.push(e.stack||e.message));
    page.on('console',m=>{if(m.type()==='error')consoleErrors.push(m.text());});
    page.on('websocket',()=>errors.push('Unexpected real WebSocket'));
    await page.context().route('**/*',route=>{
      const u=new URL(route.request().url());
      if(u.origin===origin){
        if(Object.hasOwn(modules,u.pathname))return route.fulfill({body:modules[u.pathname],contentType:'application/javascript'});
        const path=files.get(u.pathname==='/'?'/index.html':u.pathname);
        if(path)return route.fulfill({path});
        if(/^\/cards\/(02|05|10|24)\.jpg$/.test(u.pathname))return route.fulfill({path:files.get('/mark.svg')});
      }
      errors.push('Unexpected request: '+u.href);return route.abort();
    });
    await page.clock.install({time:new Date('2025-01-01T00:00:00Z')});
    await page.clock.pauseAt(new Date('2025-01-01T00:00:05Z'));
    await page.addInitScript(()=>{
      window.outgoing=[];
      window.WebSocket=class {
        constructor(){window.link=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
        send(text){outgoing.push(JSON.parse(text));}
        close(){this.readyState=3;}
      };
    });
    await page.goto(origin);await page.evaluate(()=>document.fonts.ready);
    assert.deepEqual(errors,[]);assert(await page.isEnabled('#launch'));
    const seen=new Set();
    async function shot(name,selector){
      if(!out||seen.has(name))return;
      seen.add(name);
      // A wrapping status line can extend below the form's fixed-height note box.
      const clip=await page.locator(selector).evaluate(el=>{
        const b=el.getBoundingClientRect(),content=document.createRange();content.selectNodeContents(el);
        const x=Math.max(0,Math.floor(b.left)-8),y=Math.max(0,Math.floor(b.top)-8);
        const bottom=Math.max(b.bottom,content.getBoundingClientRect().bottom);
        return {x,y,width:Math.min(innerWidth,Math.ceil(b.right)+8)-x,height:Math.min(innerHeight,Math.ceil(bottom)+8)-y};
      });
      await page.screenshot({path:join(out,`${name}.png`),clip});
    }
    return {page,shot,consoleErrors,errors,close:()=>browser.close(),
      take:()=>page.evaluate(()=>outgoing.splice(0)),
      deliver:packet=>page.evaluate(data=>{link.onmessage({data});return outgoing.splice(0);},JSON.stringify(packet))};
  }catch(e){await browser.close();throw e;}
}
