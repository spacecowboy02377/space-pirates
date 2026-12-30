// Separate, ordinary solo loadouts: observe a real incoming hit, then route its repair.
import assert from 'node:assert/strict';
import {existsSync,writeFileSync,readFileSync,readdirSync} from 'node:fs';
import {join,dirname,basename} from 'node:path';
import {fileURLToPath} from 'node:url';
import {setTimeout as delay} from 'node:timers/promises';
import {chromium} from '../../../Playtest/node_modules/playwright-core/index.mjs';
import switches from '../../../Playtest/node_modules/playwright-core/lib/server/chromium/chromiumSwitches.js';
const phase=process.argv[2],home=process.cwd(),work=dirname(home),out=join(dirname(work),phase);
assert.equal(dirname(dirname(work)),fileURLToPath(new URL('../../../Evidence/LongHaul',import.meta.url)));
assert.equal(basename(home),phase);assert(['plate','crawl'].includes(phase));assert.equal(process.env.TEMP,join(home,'tmp'));
const {altitude,yaw}=JSON.parse(readFileSync(join(work,'trim.json'))),crawl=phase==='crawl';assert.deepEqual(readdirSync(join(work,'bank')),[]);
const origin='http://127.0.0.1:39751',bridge='ws://127.0.0.1:39751/flight';
const report={phase,altitude,yaw,ok:false,sockets:0,errors:[],photos:[],keys:[],events:[],shots:[],hits:[],trace:[]};
const error=e=>{if(report.errors.length<5)report.errors.push(String(e).slice(0,500));};
const keep=['--disable-background-networking','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows','--disable-component-update','--disable-renderer-backgrounding'];
const ignoreDefaultArgs=switches.chromiumSwitches(false).filter(s=>(s.startsWith('--disable-')&&!keep.includes(s))||s.startsWith('--unsafely-')||s.startsWith('--password-store=')||s==='--use-mock-keychain');
const browser=await chromium.launch({executablePath:process.env.GAME_BROWSER,headless:true,chromiumSandbox:true,ignoreDefaultArgs,args:['--mute-audio','--use-fake-device-for-media-stream','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--no-pings','--disable-sync']});
let page,w,h,s,u,paused;
const keys=new Set();
function read(ws){
  report.sockets++;if(ws.url()!==bridge)error(ws.url());ws.on('socketerror',error);
  ws.on('framereceived',({payload})=>{try{
    const packet=JSON.parse(payload);w=packet.world;if(!w)return;
    assert(!packet.online&&!packet.channels);h=w.people.find(p=>p.id===packet.id);s=w.ships.find(t=>t.id===h.ship);u=packet.ui;paused=packet.paused;
    for(const [k,rows] of [['events',w.events],['shots',w.shots],['hits',w.holes.filter(b=>b.ship===s.id)]])for(const r of rows){
      if(!keys.has(k+r.id)){keys.add(k+r.id);report[k].push({f:w.frame,...r});if(k==='hits')console.log('Hit',w.frame,r.zone,r.loss);}
    }
    if(w.frame%6===0||h.job||h.walk)report.trace.push({f:w.frame,room:h.room,hold:s.hold,air:s.air,hull:s.hull,credits:h.credits,alt:u.altitude,bearing:u.bearing,distance:u.distance,crawl:s.crawl,plates:s.plates,job:h.job,walk:h.walk,holes:w.holes.filter(b=>b.ship===1)});
  }catch(e){error(e);}});
}
async function until(test,tag,max=6500){const stop=performance.now()+max;while(!test()){if(report.errors.length)throw Error(report.errors.join('; '));if(performance.now()>stop)throw Error('Timed out '+tag+' at '+w?.frame);await delay(16);}}
const key=async k=>{assert.notEqual(k,'v');report.keys.push([w?.frame,k]);await page.keyboard.press(k);};
async function hold(k,test,ms=5000){report.keys.push([w.frame,'down '+k]);await page.keyboard.down(k);try{await until(test,k,ms);}finally{await page.keyboard.up(k);report.keys.push([w.frame,'up '+k]);}}
async function row(k){report.keys.push([w.frame,'click '+k]);await page.locator(`#choices button[data-key="${k}"]`).click();}
async function snap(name){const path=join(out,name+'.png');assert(!existsSync(path));report.photos.push({name,frame:w?.frame,text:await page.locator('body').innerText()});await page.screenshot({path});}
const mine=()=>w.holes.filter(b=>b.ship===1);
try{
  const ctx=await browser.newContext({viewport:{width:1600,height:900},permissions:[],serviceWorkers:'block',acceptDownloads:false});
  await ctx.route('**/*',route=>{const req=route.request();if(new URL(req.url()).origin===origin&&req.method()==='GET')return route.continue();error(req.url());return route.abort();});
  await ctx.routeWebSocket(url=>url.href!==bridge,ws=>{error(ws.url());return ws.close();});
  page=await ctx.newPage();page.setDefaultTimeout(7000);page.on('websocket',read);page.on('pageerror',error);
  page.on('console',m=>{if(m.type()==='error')error(m.text());});page.on('response',r=>{if(!r.ok())error(r.url());});
  await page.goto(origin+'/');await page.locator('#launch:enabled').waitFor();await page.click('#menu .sound');
  for(const q of ['[data-mode="solo"]','[data-design="2"]','[data-raid="1"]','#launch'])await page.click(q);
  await page.waitForFunction(()=>!document.querySelector('#game').hidden&&Number(document.querySelector('#sky').dataset.calls)>0,undefined,{timeout:60000});
  await until(()=>w?.frame>0,'start');assert.equal(h.credits,250);assert.equal(s.design,2);assert(w.raiders&&!s.crawl&&s.plates===0);
  await key('o');await until(()=>s.docked,'dock');await key('g');await until(()=>h.room===5,'market');
  await hold('w',()=>h.z>3);await hold('a',()=>h.x< -5.55);await row(crawl?'buy:0':'buy:1');
  await until(()=>crawl?s.crawl:s.plates===1,'fit');assert.equal(h.credits,crawl?95:140);
  report.final={credits:h.credits,design:s.design,crawl:s.crawl,plates:s.plates};
  report.saved=JSON.parse(readFileSync(join(work,'bank/Captain-02.json'),'utf8').replace(/^\uFEFF/,''));
  assert.equal(report.saved.credits,h.credits);await page.locator('#wallet').filter({hasText:new RegExp('^'+h.credits+' cr','i')}).waitFor();await snap('01-banked');
  await key('o');await until(()=>!s.docked&&h.room===1,'helm');
  await hold('e',()=>u.altitude>=altitude,23000);
  if(yaw){const end=w.frame+Math.abs(yaw);await hold(yaw>0?'d':'a',()=>w.frame>=end,7500);}
  await key('2');await until(()=>h.room===0,'lower');await key('h');await until(()=>u.tab===4,'repair watch');
  // Leave the automatic watch active. Check its actual choice of room and worker for the wound.
  await until(()=>mine().some(b=>b.zone===3&&b.open)||w.frame>1840||s.mode>1,'incoming fire',75000);
  const keel=mine().find(b=>b.zone===3&&b.open);await snap('02-hits');
  if(keel){
    const current=()=>mine().find(b=>b.id===keel.id);
    await until(()=>current()?.worker,'assigned to keel',13500);
    const b=current(),p=w.people.find(p=>p.id===b.worker);
    report.job={frame:w.frame,b,p};assert(p.bot&&p.ship===1);assert.equal(p.room,crawl?0:7);assert.equal(b.inside,crawl);
    await snap('03-deployment');await until(()=>current()?.done>0,'robot',5600);report.robot={f:w.frame,b:current()};
    await until(()=>!current()?.open,'seal',21000);report.finish={frame:w.frame,b:current(),text:w.events.filter(e=>e.ship===1)};
    await snap('04-complete');
    if(crawl)assert(current()&&current().skin&&!current().open);else assert(!current());
  }
  const shells=report.hits.filter(b=>b.zone<=3);assert(shells.length);
  for(const b of shells){const bolt=report.shots.filter(z=>z.owner===34&&z.target===1&&z.f<=b.f&&z.f>b.f-105).at(-1);assert(bolt);assert(Math.abs(b.loss-bolt.damage/(1+report.final.plates*.13))<.001);b.projectile=bolt.id;}
  await key('Escape');await until(()=>paused,'pause');await page.click('#leave');await until(()=>!w,'stop');
  assert.equal(report.sockets,1);assert.deepEqual(report.errors,[]);report.ok=true;
}catch(e){error(e);console.log(e.stack);if(page&&!page.isClosed())await snap('failure').catch(error);process.exitCode=1;}
finally{await browser.close();writeFileSync(join(out,'play.json'),JSON.stringify(report)+'\n',{flag:'wx'});console.log('Keel?',report.job?.p.room,'actor',report.job?.p.id,'validation',report.ok);}
