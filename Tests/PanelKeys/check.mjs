// node --test Tests/PanelKeys/check.mjs — offline Chromium. Real DOM, trusted keys and manual HUD frames.
import {test,before,after} from 'node:test';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join,resolve} from 'node:path';
import {mkdirSync,mkdtempSync,rmSync} from 'node:fs';
import {inspect} from '../ViewAccess/layout.mjs';
const root=fileURLToPath(new URL('../../',import.meta.url)),play=join(root,'Playtest');
const src=resolve(process.env.PANEL_KEYS_SRC||join(play,'src')),out=join(root,'Evidence/PanelKeys');
const require=createRequire(join(play,'package.json')),origin='http://127.0.0.1:39492';
let temp,browser,script;
before(async()=>{
  mkdirSync(out,{recursive:true});temp=mkdtempSync(join(out,'offline-'));process.env.TMP=process.env.TEMP=process.env.TMPDIR=temp;
  const {build}=require('esbuild'),{chromium}=require('playwright-core');
  const bundle=await build({absWorkingDir:src,entryPoints:['flight.js'],bundle:true,format:'esm',write:false,
    plugins:[{name:'device-free',setup(b){
      b.onLoad({filter:/[/\\]stage\.js$/},()=>({contents:`export class Ocean {prepare(){return window.preparation;} reset(){} snapshot(){} draw(){} resize(){} quality(){}}`}));
      b.onLoad({filter:/[/\\]audio\.js$/},()=>({contents:`export class Foley {begin(){} start(){} end(){} setMute(){} update(){} release(){} play(){}}`}));
    }}]});
  script=Buffer.from(bundle.outputFiles[0].contents);
  browser=await chromium.launch({executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,
    args:['--disable-background-networking','--disable-audio-input','--mute-audio','--host-resolver-rules=MAP * ~NOTFOUND']});
});
after(async()=>{await browser?.close();if(temp)rmSync(temp,{recursive:true,force:true});});
const focus=p=>p.evaluate(()=>document.activeElement.id||document.activeElement.dataset.key||document.activeElement.dataset.ui);
const sent=p=>p.evaluate(()=>sent.splice(0).map(c=>c.key||c.op));
const frame=(p,args={})=>p.evaluate(args=>receive(args),args);
const row=(key,text=key,sub='')=>({key,text,sub,tone:0});
const items=[row('','Stand by'),row('target:7','Iron · 7','200 m'),row('target:4','Gold · 4','450 m')];
async function keys(p,...seq){for(const key of seq)await p.keyboard.press(key);}
async function deck(t,load=true){
  const p=await browser.newPage({offline:true,permissions:[],serviceWorkers:'block',viewport:{width:1280,height:720}}),errors=[];
  t.after(async()=>{await p.context().close();assert.deepEqual(errors,[]);});
  p.on('pageerror',e=>errors.push(e.message));p.on('websocket',s=>errors.push(s.url()));p.setDefaultTimeout(3000);
  await p.route('**/*',route=>{
    const u=new URL(route.request().url());assert.equal(u.origin,origin);
    if(u.pathname==='/flight.js')return route.fulfill({body:script,contentType:'application/javascript'});
    if(['/','/style.css','/mark.svg'].includes(u.pathname))return route.fulfill({path:join(src,u.pathname==='/'?'index.html':u.pathname)});
    const font=u.pathname.match(/^\/fonts\/(.+)\.woff2$/)?.[1];
    if(font)return route.fulfill({path:join(play,'node_modules/@fontsource',font,'files',`${font}-latin-${font==='ibm-plex-mono'?400:600}-normal.woff2`)});
    if(/^\/cards\/\d\d\.jpg$/.test(u.pathname))return route.fulfill({path:join(src,'mark.svg')});
    errors.push(u.pathname);return route.abort();
  });
  await p.addInitScript(items=>{
    let draw,now=0;window.requestAnimationFrame=f=>{draw=f;return 1;};window.sent=[];
    window.WebSocket=class {
      constructor(){window.ws=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(text){sent.push(JSON.parse(text));}
      close(){this.readyState=3;}
    };
    const hand={id:1,ship:1,name:'Kit',room:1,rank:2,hp:240,tank:30,credits:250};
    const ship={id:1,design:2,name:'Keelwing',p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1},mode:0,hull:100,air:100,pressure:100,throttle:0,ammo:70,flares:6,special:0,cargo:0,gold:0,wreck:0};
    const ui={room:1,tab:1,rankName:'Captain',roomName:'Helm',speed:0,sail:1,hpMax:240,tankMax:30,warning:'',tip:'',port:ship.p,heading:'Chart',items};
    const state={id:1,version:1,online:false,ui,world:{frame:1,people:[hand],ships:[ship],nodes:[],events:[],holes:[]}};
    window.receive=({mode=0,wreck=0,recovery='',dt=100,hp=240,...next})=>{
      Object.assign(ship,{mode,wreck});hand.exiled=recovery==='skiff';hand.hp=recovery?0:hp;
      Object.assign(ui,{recovering:!!recovery},next);state.world.frame++;
      ws.onmessage({data:JSON.stringify(state)});draw(now+=dt);
    };
  },items);
  await p.goto(origin);await p.evaluate(()=>document.fonts.ready);
  if(load){await p.focus('#launch');await keys(p,'Enter');await frame(p);assert.equal(await focus(p),'sky');await sent(p);}
  return p;
}

test('incoming melee and surrender replace obsolete actions before the next draw',async t=>{
  const p=await deck(t), readiness=()=>p.locator('#readiness').textContent();
  const duel='B4 Briar  /  240 HP  /  3.1 m';
  await frame(p,{tab:0,foe:-4,duel,readiness:'Ready',primary:'Cutlass',secondary:'Sidearm'});
  await keys(p,'f');
  // A refresh after the input itself can still show the old packet, before the hit lands.
  await frame(p,{dt:8});assert.match(await readiness(),/240 HP.*Ready/);
  await frame(p,{dt:17,duel:duel.replace('240','191'),readiness:'0.7 s'});
  assert.match(await readiness(),/191 HP.*0\.7 s/);
  await frame(p,{dt:17,foe:5,duel:'P5 Briar  /  191 HP  /  3.1 m'});
  assert.match(await readiness(),/^P5 Briar/);
  await frame(p,{dt:8,duel:'',foe:0,readiness:'Stand down',primary:'Review terms'});
  assert.match(await readiness(),/^Stand down/);
  assert.equal(await p.locator('#primary').getAttribute('data-label'),'Space·Review terms');
  assert.deepEqual(await sent(p),['secondary']);
});

test('health, cooldown and Ready respond to packets without repainting on unchanged ticks',async t=>{
  const p=await deck(t), readiness=()=>p.locator('#readiness').textContent();
  await frame(p,{readiness:'0.1 s'});await frame(p,{dt:8,readiness:'Ready'});
  assert.match(await readiness(),/^Ready/);
  await frame(p,{dt:9,hp:191});assert.equal(await p.locator('#health span').textContent(),'191 HP');
  await p.evaluate(()=>{window.lastDial=document.querySelector('#health span');});
  for(let i=0;i<6;i++)await frame(p,{dt:8,hp:191});
  assert.ok(await p.evaluate(()=>lastDial.isConnected),'unchanged 48 ms must not force six HUD repaints');
  assert.deepEqual(await sent(p),[]);
});

test('Shift+Tab enters visible actions; Tab and arrows wrap through Close without steering',async t=>{
  const p=await deck(t);
  for(const [key,id] of [['Shift+Tab','target:7'],['Tab','target:4'],['ArrowDown','tab:0'],['Tab','target:7'],['Shift+Tab','tab:0'],['ArrowUp','target:4'],['ArrowLeft','sky']]){
    await keys(p,key);assert.equal(await focus(p),id,key);
  }
  assert.deepEqual(await sent(p),[]);await keys(p,'Tab','Enter','Space');assert.deepEqual(await sent(p),['tab:1','course','primary']);
});

test('native Enter and Space activate once per press, not a course or gun; pointer stays a single action',async t=>{
  const p=await deck(t);await keys(p,'Shift+Tab');
  for(const k of ['Enter','Space','NumpadEnter']){
    for(let i=0;i<3;i++)await p.keyboard.down(k);
    await p.keyboard.up(k);assert.deepEqual(await sent(p),['target:7'],k);assert.equal(await focus(p),'target:7');
  }
  await p.locator('#choices button').last().click();assert.deepEqual(await sent(p),['target:4']);
  await keys(p,'Space');assert.deepEqual(await sent(p),['primary']);
});

test('key identity survives repaint, reorder and renaming; a missing action parks focus without authorising its successor',async t=>{
  const p=await deck(t);await keys(p,'Shift+Tab');
  await frame(p,{items:[items[0],items[2],row('target:7','Iron · 7','499 m')]});assert.equal(await focus(p),'target:7');
  await keys(p,'Enter');assert.deepEqual(await sent(p),['target:7']);
  await p.keyboard.down('Space');await frame(p,{items:[items[2],row('execute','Claim bounty')]});await p.keyboard.up('Space');
  assert.equal(await focus(p),'tray');await keys(p,'Enter','Space');assert.deepEqual(await sent(p),[]);
  await keys(p,'Tab');assert.equal(await focus(p),'target:4');
  await frame(p,{items:[row('','Nothing to do')]});assert.equal(await focus(p),'tray');
  await keys(p,'Tab');assert.equal(await focus(p),'tab:0');await keys(p,'Space');assert.deepEqual(await sent(p),['tab:0']);
  await frame(p,{tab:0});assert.equal(await focus(p),'sky');
});

test('scroll without losing control; visible focus and named help at compact, standard and wide sizes',async t=>{
  const p=await deck(t),long=Array.from({length:32},(_,i)=>row(`target:${i}`,`Iron · ${i}`,`${i*100} m`));
  await frame(p,{items:long});
  for(const [width,height] of [[800,520],[1280,720],[2560,1080]]){
    await p.setViewportSize({width,height});
    const scroll=()=>p.evaluate(()=>document.querySelector('#choices').scrollTop);
    await keys(p,'PageDown');assert(await scroll()>0);assert.equal(await focus(p),'sky');
    await keys(p,'End');const end=await scroll();await keys(p,'PageUp');assert(await scroll()<end);
    await keys(p,'Home');assert.equal(await scroll(),0);await keys(p,'Shift+Tab','Shift+Tab','ArrowUp');
    assert.equal(await focus(p),'target:31');
    const check=await p.evaluate(()=>{
      const b=document.activeElement,s=getComputedStyle(b),r=b.getBoundingClientRect(),c=document.querySelector('#choices').getBoundingClientRect();
      return [b.matches(':focus-visible'),s.outlineStyle==='solid'&&parseFloat(s.outlineWidth)>=2,r.top>=c.top-1&&r.bottom<=c.bottom+1];
    });
    assert.deepEqual(check,[true,true,true]);const layout=await p.evaluate(inspect);
    assert.deepEqual(layout.flags.filter(f=>/blocked|offscreen|clipped|overflow/.test(f.what)),[]);
    await keys(p,'Home');assert.equal(await focus(p),'tray');assert.equal(await scroll(),0);
    await keys(p,'Space','Enter','ArrowLeft');assert.equal(await focus(p),'sky');assert.deepEqual(await sent(p),[]);
  }
  const ax=await p.context().newCDPSession(p);await keys(p,'Shift+Tab');
  const {nodes}=await ax.send('Accessibility.getFullAXTree');
  const region=nodes.find(n=>n.role.value==='region'&&/^chart$/i.test(n.name.value));
  assert.match(region.description.value,/Shift\+Tab.*Enter.*Space.*helm/i);
  assert(nodes.some(n=>n.role.value==='button'&&n.name.value.includes('Iron · 0')&&n.properties.some(x=>x.name==='focused'&&x.value.value)));
  assert(nodes.some(n=>n.role.value==='button'&&n.name.value==='Close panel'));
});

test('hidden HUD, modals, and recovery cannot accidentally activate a row',async t=>{
  const p=await deck(t);await keys(p,'Shift+Tab','Escape');assert.equal(await focus(p),'pause');
  await keys(p,'Shift+Tab');assert.equal(await focus(p),'leave');await keys(p,'Tab','Escape');assert.equal(await focus(p),'target:7');
  await keys(p,'F2');assert.equal(await focus(p),'sky');await sent(p);
  await keys(p,'Shift+Tab','F2');assert.deepEqual(await sent(p),['tab:1']);
  for(const recovery of ['medbay','skiff']){
    await keys(p,'Shift+Tab');assert.equal(await focus(p),'target:7');
    await frame(p,{recovery,mode:recovery==='skiff'?3:0,tab:0});await sent(p);
    await keys(p,'Shift+Tab');assert.equal(await focus(p),'pauseToggle');
    await keys(p,'i','ArrowDown','e','q');assert.deepEqual(await sent(p),[]);
    await frame(p,{tab:1});assert.equal(await focus(p),'sky');
  }
  await keys(p,'Shift+Tab');await p.keyboard.down('Space');await frame(p,{mode:4,tab:0,wreck:33});
  assert.equal(await focus(p),'loss');await frame(p,{mode:4,tab:0,wreck:23});await p.keyboard.up('Space');
  await keys(p,'Shift+Tab','Tab');assert.equal(await focus(p),'relaunch');assert.deepEqual(await sent(p),[]);
  await keys(p,'Enter');assert.deepEqual(await sent(p),['relaunch']);
});

test('compact: sequential Tab keeps full focus in view during a live activity and long labels',async t=>{
  const p=await deck(t);await p.setViewportSize({width:800,height:500});
  const rows=Array.from({length:14},(_,i)=>row(`pick:${i}`,`Officer ${i} · Long name`,'Starboard watch'));
  await frame(p,{items:rows,activity:'Filling breach',fraction:.4,advice:'Try a different station when this post is in use.'});
  await keys(p,'Shift+Tab');
  for(const item of rows){
    assert.equal(await focus(p),item.key);
    const info=await p.evaluate(()=>{
      const b=document.activeElement,r=b.getBoundingClientRect(),c=document.querySelector('#choices').getBoundingClientRect();
      return {top:r.top-c.top,bottom:c.bottom-r.bottom,height:c.height,hit:document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)?.closest('button')===b};
    });
    assert(info.top>=-1&&info.bottom>=-1&&info.hit,JSON.stringify(info));await keys(p,'Tab');
  }
});

test('inert or disabled controls are skipped; a changed panel cannot retain a matching but unrelated key',async t=>{
  const p=await deck(t);await p.evaluate(()=>document.querySelector('#choices button').disabled=true);
  await keys(p,'Shift+Tab');assert.equal(await focus(p),'target:4');
  await frame(p,{heading:'Crew',tab:5,items:[row('target:4','Flag: Silk Knife')]});
  assert.equal(await focus(p),'tray');await keys(p,'Enter','Space');assert.deepEqual(await sent(p),[]);
  await keys(p,'ArrowLeft');await p.evaluate(()=>document.querySelector('#choices').inert=true);
  await keys(p,'Shift+Tab');assert.equal(await focus(p),'tab:0');await keys(p,'ArrowLeft');
  await p.evaluate(()=>document.querySelector('#tray').inert=true);
  await keys(p,'Shift+Tab');assert.equal(await focus(p),'sky');assert.deepEqual(await sent(p),['tab:1']);
});

test('holding Space cannot transfer consent across Tab, pause, hotkey or HUD hide; repeated Enter cannot rearm',async t=>{
  const p=await deck(t);await keys(p,'Shift+Tab');
  await p.keyboard.down('Space');await keys(p,'Tab');await p.keyboard.up('Space');
  assert.equal(await focus(p),'target:4');assert.deepEqual(await sent(p),[]);
  await p.keyboard.down('Space');await keys(p,'Escape');await p.keyboard.up('Space');
  assert.equal(await focus(p),'pause');await keys(p,'Escape');await sent(p);
  await p.keyboard.down('Space');await keys(p,'F2');await p.keyboard.up('Space');await keys(p,'F2');
  assert.equal(await focus(p),'sky');assert.deepEqual(await sent(p),[]);
  await keys(p,'Shift+Tab');await p.keyboard.down('Space');await keys(p,'j');
  await frame(p,{tab:5,items:[row('execute','Claim bounty')]});await p.keyboard.up('Space');
  assert.deepEqual(await sent(p),['tab:5']);assert.equal(await focus(p),'tray');
  await keys(p,'Tab');await p.keyboard.down('Enter');await frame(p,{tab:0});
  await p.keyboard.down('Enter');await p.keyboard.up('Enter');assert.deepEqual(await sent(p),['execute']);
});

test('all row arrows are safe for aim; E/Q edges reach lift and resume stays bound to the original order',async t=>{
  const p=await deck(t);await keys(p,'Shift+Tab');await p.keyboard.press('ArrowRight',{delay:90});
  await keys(p,'Enter');const [first]=await p.evaluate(()=>sent.splice(0));
  assert.deepEqual(first,{op:'press',key:'target:7',x:0,y:0});
  await frame(p,{items:[row('assist','Repair watch','Auto')]});await keys(p,'Tab');
  await p.keyboard.press('ArrowRight',{delay:90});await keys(p,'Space');
  assert.deepEqual(await p.evaluate(()=>sent.splice(0)),[{op:'press',key:'assist',x:0,y:0}]);
  await keys(p,'e','q');assert.deepEqual(await p.evaluate(()=>sent.splice(0).filter(m=>m.op==='lift'&&m.n).map(m=>[m.y,m.n])),[[1,1],[-1,-1]]);
  await keys(p,'Escape','Enter');assert.equal(await focus(p),'assist');
});

test('visible setup focus, then the canvas announces how to enter a panel',async t=>{
  const p=await deck(t,false);
  for(const selector of ['[data-mode=host]','[data-mode=join]','[data-count="-1"]','[data-count="1"]','#launch']){
    for(let i=0;i<20&&!await p.evaluate(s=>document.activeElement.matches(s),selector);i++)await keys(p,'Tab');
    const ring=await p.locator(selector).evaluate(b=>[b.matches(':focus-visible'),getComputedStyle(b).outlineStyle,parseFloat(getComputedStyle(b).outlineWidth)>=2]);
    assert.deepEqual(ring,[true,'solid',true],selector);
  }
  await keys(p,'Enter');await frame(p);const ax=await p.context().newCDPSession(p);
  const {nodes}=await ax.send('Accessibility.getFullAXTree');
  const canvas=nodes.find(n=>n.name?.value==='3D orbit and decks');assert.match(canvas?.description?.value||'',/Shift\+Tab/);
});
