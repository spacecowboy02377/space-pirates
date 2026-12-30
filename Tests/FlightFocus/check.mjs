// node --test Tests/FlightFocus/check.mjs — trusted Chromium keys and mouse, manual frames, virtual timers.
import assert from 'node:assert/strict';
import {before, after, test} from 'node:test';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {mkdirSync, mkdtempSync, rmSync} from 'node:fs';
import {inspect} from '../ViewAccess/layout.mjs';

const root=fileURLToPath(new URL('../../', import.meta.url)), src=join(root,'Playtest/src');
const require=createRequire(join(root,'Playtest/package.json'));
const out=join(root,'Evidence/FlightFocus'), origin='http://flight.invalid';
let browser, script, temp;
const zero={op:'move',x:0,y:0,z:0};
const focus=p=>p.evaluate(()=>document.activeElement.id||document.activeElement.dataset.key||document.activeElement.dataset.ui);
const sent=p=>p.evaluate(()=>sent.splice(0));
const paint=p=>p.evaluate(()=>drawFrame());
const frame=(p,patch={})=>p.evaluate(patch=>receive(patch),patch);

before(async()=>{
  mkdirSync(out,{recursive:true});temp=mkdtempSync(join(out,'browser-'));
  process.env.TEMP=process.env.TMP=process.env.TMPDIR=temp;
  const {build}=require('esbuild'), {chromium}=require('playwright-core');
  const bundle=await build({absWorkingDir:src,entryPoints:['flight.js'],bundle:true,format:'esm',write:false,
    plugins:[{name:'offline',setup(b){
      // Retain Ocean's actual orbit/capture handlers, but no renderer, assets or devices.
      b.onResolve({filter:/stage\.js$/},a=>a.importer.endsWith('flight.js')?{path:'view',namespace:'mock'}:null);
      b.onLoad({filter:/^view$/,namespace:'mock'},()=>({resolveDir:src,contents:`
        import {Ocean as Stage} from './stage.js';
        export class Ocean {
          constructor(canvas){window.camera=this;this.canvas=canvas;Stage.prototype.bind.call(this);}
          reset(){this.drag=false;this.az=this.el=0;} prepare(){} snapshot(){} resize(){} quality(){}
          draw(dt,track,aim){window.aim=aim;window.draws++;}
        }`}));
      b.onLoad({filter:/[/\\]audio\.js$/},()=>({contents:`
        export class Foley {
          constructor(){window.radio=this;this.pushes=0;} begin(){} start(){} end(){} play(){} setMute(){} update(){}
          push(){this.pushes++;this.active=true;} release(){this.active=false;}
        }`}));
    }}]});
  script=bundle.outputFiles[0].contents;
  browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args:['--disable-background-networking','--host-resolver-rules=MAP * ~NOTFOUND','--mute-audio','--use-fake-device-for-media-stream']});
});
after(async()=>{await browser?.close();if(temp)rmSync(temp,{recursive:true,force:true});});

async function click(p,sel){
  const b=await p.locator(sel).boundingBox();assert(b,'missing '+sel);
  await p.mouse.click(b.x+b.width/2,b.y+b.height/2);
}
async function deck(t,online=false){
  const p=await browser.newPage({offline:true,serviceWorkers:'block',viewport:{width:1280,height:720}});
  const errors=[];
  t.after(async()=>{await p.context().close();assert.deepEqual(errors,[]);});
  p.on('pageerror',e=>errors.push(e.message));p.setDefaultTimeout(3500);
  await p.route('**/*',route=>{
    const u=new URL(route.request().url());assert.equal(u.origin,origin);
    if(u.pathname==='/flight.js')return route.fulfill({body:Buffer.from(script),contentType:'application/javascript'});
    if(['/','/style.css','/mark.svg'].includes(u.pathname))return route.fulfill({path:join(src,u.pathname==='/'?'index.html':u.pathname)});
    const font=u.pathname.match(/^\/fonts\/(.+)\.woff2$/)?.[1];
    if(font)return route.fulfill({path:join(root,'Playtest/node_modules/@fontsource',font,'files',`${font}-latin-${font==='ibm-plex-mono'?400:600}-normal.woff2`)});
    if(/^\/cards\/\d\d\.jpg$/.test(u.pathname))return route.fulfill({path:join(src,'mark.svg')});
    errors.push(u.pathname);return route.abort();
  });
  await p.clock.install({time:new Date('2025-01-01T00:00:00Z')});
  await p.clock.pauseAt(new Date('2025-01-01T00:00:05Z'));
  await p.addInitScript(online=>{
    let raf;
    window.requestAnimationFrame=f=>{raf=f;return 1;};window.draws=0;
    window.drawFrame=()=>{raf(performance.now());};
    window.sent=[];window.sockets=0;window.untrusted=0;
    for(const name of ['keydown','keyup'])addEventListener(name,e=>{if(!e.isTrusted)untrusted++;});
    window.WebSocket=class {
      constructor(){window.sockets++;window.link=this;this.readyState=1;queueMicrotask(()=>this.onopen());}
      send(text){sent.push(JSON.parse(text));}
      close(code=1006){this.readyState=3;this.onclose({code});}
    };
    const hand={id:1,ship:1,name:'Kit',room:1,rank:2,hp:240,tank:30,credits:250};
    const hull={id:1,design:2,name:'Keelwing',p:{x:0,y:1250,z:0},f:{x:0,y:0,z:1},mode:0,hull:100,air:100,pressure:100,
      throttle:0,ammo:70,flares:6,special:0,cargo:0,gold:0,wreck:0};
    const ui={room:1,tab:1,rankName:'Captain',roomName:'Helm',speed:0,sail:1,hpMax:240,tankMax:30,warning:'',tip:'',port:hull.p,
      heading:'Chart',items:[{key:'target:-1',text:'Anchorage',sub:'Port'}]};
    const packet={id:1,version:1,online,host:true,ui,world:{frame:1,people:[hand],ships:[hull],nodes:[],events:[],holes:[]}};
    window.receive=({mode=hull.mode,wreck=hull.wreck,room=ui.room,recovery,...patch})=>{
      if(recovery!==undefined){
        hand.hp=recovery?0:240;hand.exiled=recovery==='skiff';ui.recovering=!!recovery;
        ui.warning=hand.exiled?'Rescue skiff • 8 s':recovery?'Medbay · 6 s':'';
        ui.tip=recovery?'Automatic return':'';ui.tab=recovery?0:1;
      }
      Object.assign(hull,{mode,wreck});ui.room=hand.room=room;packet.world.frame++;
      link.onmessage({data:JSON.stringify({...packet,...patch})});
    };
  },online);
  await p.goto(origin);await p.evaluate(()=>document.fonts.ready);
  if(online){await click(p,'[data-mode="host"]');await p.fill('#code','test-only-crew');}
  await click(p,'#launch');assert.equal((await sent(p)).at(-1)?.op,'start');
  await frame(p);await paint(p);await sent(p);
  assert.equal(await focus(p),'sky');assert(await p.isVisible('#tray'));
  return p;
}

test('Options focuses Resume, wraps both ways, retains settings focus and returns to the opener',async t=>{
  const p=await deck(t);
  await p.keyboard.down('d');await p.keyboard.press('Escape');
  assert.equal(await focus(p),'pause');
  assert.deepEqual(await p.evaluate(()=>['sky','scope','hud'].map(id=>document.getElementById(id).inert)),[true,true,true]);
  assert.deepEqual(await sent(p),[{...zero,x:1},zero,{op:'pause'}]);
  for(const [key,id] of [['Shift+Tab','leave'],['Tab','pause'],['Tab','quality'],['Enter','quality'],['Shift+Tab','pause']]){
    await p.keyboard.press(key);assert.equal(await focus(p),id,key);
  }
  await p.keyboard.press('3');await p.keyboard.press('o');await p.keyboard.up('d');await p.clock.runFor(1100);
  assert.deepEqual(await sent(p),[]);
  await p.keyboard.press('Enter');assert.equal(await focus(p),'sky');
  assert.deepEqual(await sent(p),[{op:'pause'},zero]);
  await click(p,'#pauseToggle');assert.equal(await focus(p),'pause');
  await p.keyboard.press('Escape');assert.equal(await focus(p),'pauseToggle');
  assert(await p.isVisible('#tray'));
});

test('trusted key edges and a single 80 ms renewal stream survive 1/2 FPS and dropped draws',async t=>{
  const p=await deck(t);
  for(const period of [1000,500]){
    await p.keyboard.down('d');
    for(let elapsed=0;elapsed<6000;elapsed+=period){await p.clock.runFor(period);await paint(p);}
    await p.keyboard.up('d');
    const packets=await sent(p);assert.deepEqual(packets.pop(),zero);
    assert.deepEqual(packets,Array(76).fill({...zero,x:1}));
  }
  await p.clock.runFor(41);await p.keyboard.down('d');await p.clock.runFor(98);await p.keyboard.up('d');
  assert.deepEqual(await sent(p),[{...zero,x:1},{...zero,x:1},zero]);
  for(const k of ['w','e','d','a'])await p.keyboard.down(k);
  await p.keyboard.down('a'); // OS repeat, not another edge or timer
  await p.keyboard.down('Control');
  for(const k of ['a','w','d','e','Control'])await p.keyboard.up(k);
  assert.deepEqual((await sent(p)).map(m=>[m.x,m.y,m.z]),[
    [0,0,1],[0,1,1],[1,1,1],[0,1,1],[1,1,1],[1,1,0],[0,1,0],[0,0,0]]);
  await p.clock.runFor(1300);assert.deepEqual(await sent(p),[]);
  assert.deepEqual(await p.evaluate(()=>[draws,untrusted]),[19,0]);
});

test('lift edges stay distinct from renewals across delayed room updates',async t=>{
  const p=await deck(t);
  await p.keyboard.down('e');await frame(p,{room:2});await p.keyboard.up('e');
  await p.keyboard.down('e');await p.keyboard.down('q');await frame(p,{room:1});
  await p.clock.runFor(800);await p.keyboard.up('e');await p.keyboard.up('q');
  // Bridge.Lift resolves E against ordered commands; a re-sent axis cannot trigger use.
  const lift=(y,n)=>({op:'lift',x:0,y,z:0,n});
  assert.deepEqual(await sent(p),[lift(1,1),zero,lift(1,1),lift(0,-1),
    ...Array.from({length:10},()=>lift(0,0)),lift(-1,0),zero]);
});

test('trim integrates short holds up to key-up or fire even between draws',async t=>{
  const p=await deck(t);
  await p.keyboard.down('ArrowRight');await p.clock.runFor(98);await p.keyboard.up('ArrowRight');
  await p.keyboard.down('ArrowDown');await p.clock.runFor(510);await p.keyboard.press('Space');
  await p.clock.runFor(490);await p.keyboard.up('ArrowDown');await paint(p);await p.keyboard.press('Space');
  await p.keyboard.press('Backspace');await p.keyboard.press('Space');
  const shots=await sent(p),radius=Math.hypot(.098,1);
  assert.deepEqual(shots.map(m=>m.key),['primary','primary','primary']);
  assert(Math.abs(shots[0].x-.098)<1e-6&&Math.abs(shots[0].y+.51)<1e-6);
  assert(Math.abs(shots[1].x-.098/radius)<1e-6&&Math.abs(shots[1].y+1/radius)<1e-6);
  assert.deepEqual([shots[2].x,shots[2].y],[0,0]);
});

test('blur followed by hide and late key-up sends only one emergency neutral',async t=>{
  const p=await deck(t,true);await p.keyboard.down('d');await p.keyboard.down('e');await sent(p);
  await p.evaluate(()=>{
    dispatchEvent(new Event('blur'));
    Object.defineProperty(document,'hidden',{value:true});document.dispatchEvent(new Event('visibilitychange'));
  });
  await p.keyboard.up('d');await p.keyboard.up('e');await p.clock.runFor(1000);await paint(p);
  assert.deepEqual(await sent(p),[zero]);
});

for(const reason of ['hidden','blur','focus check'])test(`${reason} clears controls without waiting for paint; repeat cannot rearm`,async t=>{
  const p=await deck(t,true);
  for(const k of ['w','v','ArrowUp'])await p.keyboard.down(k);
  await p.clock.runFor(110);await paint(p);
  assert(await p.evaluate(()=>radio.active&&aim.y>0));await sent(p);
  await p.evaluate(reason=>{
    if(reason==='hidden'){
      Object.defineProperty(document,'hidden',{value:true,configurable:true});
      document.dispatchEvent(new Event('visibilitychange'));
    }else if(reason==='blur')dispatchEvent(new Event('blur'));
    else document.hasFocus=()=>false;
  },reason);
  if(reason==='focus check')await p.clock.runFor(80);
  assert.deepEqual(await sent(p),[zero]);
  assert.deepEqual(await p.evaluate(()=>[radio.active,aim.x,aim.y]),[false,0,0]);
  await p.keyboard.press('d');await p.keyboard.press('3');await p.keyboard.press('Escape');
  await p.clock.runFor(13214);await paint(p);
  await p.evaluate(reason=>{
    if(reason==='hidden'){delete document.hidden;document.dispatchEvent(new Event('visibilitychange'));}
    else {delete document.hasFocus;dispatchEvent(new Event('focus'));}
  },reason);
  for(const k of ['w','v','ArrowUp']){await p.keyboard.down(k);await p.keyboard.up(k);}
  await p.clock.runFor(1100);await paint(p);
  assert.deepEqual(await sent(p),[]);
  assert.deepEqual(await p.evaluate(()=>[radio.pushes,aim.y]),[1,0]);
  await p.keyboard.press('w');assert.deepEqual(await sent(p),[{...zero,z:1},zero]);
});

async function drag(p,move=true){
  await p.evaluate(()=>addEventListener('pointerdown',e=>window.ptr=e.pointerId,{once:true}));
  await p.mouse.move(620,335);await p.mouse.down({button:'right'});
  if(move)await p.mouse.move(650,340);
  assert(await p.evaluate(()=>camera.drag&&camera.canvas.hasPointerCapture(ptr)));
}
async function released(p){
  const [dragging,captured,az]=await p.evaluate(()=>[camera.drag,camera.canvas.hasPointerCapture(ptr),camera.az]);
  assert.deepEqual([dragging,captured],[false,false]);
  await p.mouse.move(660,360);await p.mouse.up({button:'right'});
  assert.equal(await p.evaluate(()=>camera.az),az);
}
test('pause releases even a pending capture; normal pointerup does not cancel independent steering',async t=>{
  const p=await deck(t,true);
  await p.keyboard.down('d');await drag(p);await p.mouse.up({button:'right'});
  await p.clock.runFor(80);assert.deepEqual(await sent(p),[{...zero,x:1},{...zero,x:1}]);
  await drag(p,false);await p.keyboard.press('Escape');await released(p);
  await p.clock.runFor(900);assert.deepEqual(await sent(p),[zero]);
  await p.keyboard.up('d');await click(p,'#pause [data-ui="pause"]');
  assert.equal(await focus(p),'sky');assert.deepEqual(await sent(p),[zero]);
});

for(const reason of ['cancel','capture lost','blur'])test(`orbit ${reason} cancels the drag and all held input`,async t=>{
  const p=await deck(t,true);
  await p.keyboard.down('d');await p.keyboard.down('v');await drag(p);
  assert(await p.evaluate(()=>camera.az!==0));await sent(p);
  if(reason==='cancel')await p.evaluate(()=>camera.canvas.dispatchEvent(new PointerEvent('pointercancel',{bubbles:true,pointerId:ptr})));
  else if(reason==='blur')await p.evaluate(()=>dispatchEvent(new Event('blur')));
  else {await p.evaluate(()=>camera.canvas.releasePointerCapture(ptr));await p.mouse.move(650,350);}
  await released(p);await p.clock.runFor(1000);
  assert.deepEqual(await sent(p),[zero]);assert.equal(await p.evaluate(()=>radio.active),false);
});

test('Signal lost suspends Chart before the next draw, focuses rescue and needs an explicit relaunch',async t=>{
  const p=await deck(t,true);await p.setViewportSize({width:800,height:520});
  await drag(p);for(const key of ['w','v','Enter','Space'])await p.keyboard.down(key);
  await sent(p);await frame(p,{mode:4,wreck:28});
  assert.deepEqual(await sent(p),[zero]);await released(p);
  assert(await p.isHidden('#tray')&&await p.isVisible('#loss')&&await p.isDisabled('#loss button'));
  assert.equal(await focus(p),'loss');
  assert.deepEqual(await p.evaluate(()=>[radio.active,sky.inert,document.getElementById('navigation').inert]),[false,true,true]);
  await p.evaluate(()=>document.querySelector('button[data-key="tab:4"]').click());
  for(const key of ['Tab','Shift+Tab','h','3','d','F2'])await p.keyboard.press(key);
  await p.clock.runFor(3000);await frame(p,{wreck:25});await paint(p);
  assert.equal(await focus(p),'relaunch');
  for(const key of ['w','v','Enter','Space']){await p.keyboard.down(key);await p.keyboard.up(key);}
  await p.keyboard.press('Tab');await p.keyboard.press('Shift+Tab');
  assert.equal(await focus(p),'relaunch');assert.deepEqual(await sent(p),[]);
  await p.keyboard.press('Escape');assert.equal(await focus(p),'pause');
  await p.keyboard.press('Escape');assert.equal(await focus(p),'relaunch');
  await p.keyboard.press('Enter');assert.deepEqual(await sent(p),[{op:'press',key:'relaunch',x:0,y:0}]);
  await frame(p,{mode:0,wreck:0});await p.clock.runFor(850);await paint(p);
  assert(await p.isHidden('#loss')&&await p.isVisible('#tray'));assert.equal(await focus(p),'sky');
  assert.deepEqual(await sent(p),[]);
  await p.keyboard.press('d');await p.keyboard.press('Tab');
  assert.deepEqual(await sent(p),[{...zero,x:1},zero,{op:'press',key:'tab:1',x:0,y:0}]);
});

for(const recovery of ['medbay','skiff'])test(`${recovery} stops live controls, shows recovery over F2 and returns without held input`,async t=>{
  const p=await deck(t,true);
  await p.keyboard.press('F2');await p.keyboard.down('w');await p.keyboard.down('v');await p.keyboard.down('ArrowLeft');
  assert(await p.isHidden('#hud')&&await p.evaluate(()=>radio.active));await sent(p);
  await frame(p,{recovery,mode:recovery==='skiff'?3:0,wreck:12});
  assert.deepEqual(await sent(p),[zero]);assert.equal(await p.evaluate(()=>radio.active),false);
  assert(await p.isVisible('#alarm')&&await p.isVisible('#guide')&&await p.isHidden('#loss'));
  assert(await p.isHidden('#tray')&&await p.isHidden('#navigation'));
  assert.match(await p.innerText('#alarm'),recovery==='skiff'?/skiff/i:/medbay/i);
  for(const key of ['4','k','d','Space','Enter','F2'])await p.keyboard.press(key);
  await p.clock.runFor(1000);await paint(p);assert.deepEqual(await sent(p),[]);
  await click(p,'#pauseToggle');assert.equal(await focus(p),'pause');await p.keyboard.press('Escape');
  assert.equal(await p.isVisible('#alarm'),true);assert.deepEqual(await sent(p),[]);
  await frame(p,{recovery:'',mode:0,wreck:0});await p.clock.runFor(500);await paint(p);
  assert(await p.isHidden('#hud'));assert.equal(await focus(p),'sky');
  for(const key of ['w','v','ArrowLeft']){await p.keyboard.down(key);await p.keyboard.up(key);}
  assert.deepEqual(await sent(p),[]);assert.deepEqual(await p.evaluate(()=>[radio.active,aim.x,aim.y]),[false,0,0]);
  await p.keyboard.press('F2');await p.keyboard.press('w');assert.deepEqual(await sent(p),[{...zero,z:1},zero]);
});

test('online hull loss during Options respects the active dialog and overrides F2 until relaunch',async t=>{
  const p=await deck(t,true);await p.keyboard.press('F2');assert(await p.isHidden('#hud'));
  await p.keyboard.press('Escape');await sent(p);
  await frame(p,{mode:3,wreck:10});await p.clock.runFor(1200);await paint(p);
  assert.equal(await focus(p),'pause');assert.deepEqual(await sent(p),[]);
  await click(p,'#pause [data-ui="pause"]');assert.equal(await focus(p),'relaunch');
  await click(p,'#loss button');assert.deepEqual(await sent(p),[{op:'press',key:'relaunch',x:0,y:0}]);
  await frame(p,{mode:0});await paint(p);assert(await p.isHidden('#hud'));assert.equal(await focus(p),'sky');
  await p.keyboard.press('F2');assert(await p.isVisible('#tray'));
});

test('ViewAccess modal hit tests and keyboard navigation at compact, standard and wide sizes',async t=>{
  const p=await deck(t);
  for(const [width,height] of [[800,520],[1280,720],[2560,1080]]){
    await p.setViewportSize({width,height});await p.mouse.click(width/2,height/2);
    await p.keyboard.press('Escape');const options=await p.evaluate(inspect);
    assert.equal(options.modal,'pause');assert.equal(await focus(p),'pause');
    assert.deepEqual(options.flags.filter(f=>/blocked|click-through|offscreen/.test(f.what)),[]);
    for(const key of ['Tab','Shift+Tab','Shift+Tab']){
      await p.keyboard.press(key);assert(await p.evaluate(()=>!!document.activeElement.closest('#pause')));
    }
    await p.keyboard.press('Escape');assert.equal(await focus(p),'sky');
    await frame(p,{mode:4,wreck:20});const loss=await p.evaluate(inspect);
    assert.equal(loss.modal,'loss');assert.equal(loss.panel,'');
    assert.deepEqual(loss.buttons.map(b=>b.id),['relaunch']);
    assert.deepEqual(loss.flags.filter(f=>/blocked|offscreen/.test(f.what)),[]);
    await click(p,'#loss button');assert.equal((await sent(p)).at(-1).key,'relaunch');
    await frame(p,{mode:0});assert(await p.isVisible('#tray'));
  }
});

for(const [name,missing] of Object.entries({
  captain:{world:null,online:true},'ended session':{world:null,online:false},'removed seat':{id:404},'missing controls':{ui:null},
}))test(`${name}: stop immediately, ignore late snapshots and require manual start`,async t=>{
  const p=await deck(t,true);await p.keyboard.down('s');await p.keyboard.down('v');await drag(p);await sent(p);
  await frame(p,{...missing,notice:'Session ended'});
  assert.deepEqual(await sent(p),[zero,{op:'stop'}]);await released(p);
  assert(await p.isVisible('#menu')&&await p.isEnabled('#launch'));assert.equal(await p.innerText('#note'),'Session ended');
  await frame(p);await p.clock.runFor(2300);await paint(p);
  await p.keyboard.up('s');await p.keyboard.up('v');await p.keyboard.press('Enter');
  assert.deepEqual(await sent(p),[]);assert.deepEqual(await p.evaluate(()=>[sockets,radio.active]),[1,false]);
  await click(p,'#launch');assert.equal((await sent(p))[0].op,'start');
  await frame(p);await p.clock.runFor(950);assert.deepEqual(await sent(p),[zero]);
  await p.keyboard.press('s');assert.deepEqual(await sent(p),[{...zero,z:-1},zero]);
});

test('a closing socket cannot accept new controls or voice, nor auto-recover after late events',async t=>{
  const p=await deck(t,true);await p.keyboard.down('a');await drag(p);await sent(p);
  await p.evaluate(()=>{link.readyState=2;});await p.clock.runFor(100);
  await p.keyboard.down('v');assert.equal(await p.evaluate(()=>radio.pushes),0);
  await p.evaluate(()=>{link.onerror();link.close();});await released(p);
  await frame(p);await p.clock.runFor(4000);await paint(p);
  assert.deepEqual(await sent(p),[]);assert.equal(await p.evaluate(()=>sockets),1);
  assert.equal(await focus(p),'note');assert(await p.isDisabled('#launch')&&await p.isVisible('#reloadFlight'));
});
