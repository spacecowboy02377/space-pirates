import { $, all, say, ships, Readout } from './hud.js';
import { Foley } from './audio.js';
import { Ocean } from './stage.js';
const readout=new Readout();
const choices=['Lean','High','Cinema'];
let quality=Number(localStorage.getItem('sc-quality')??1), muted=localStorage.getItem('sc-muted')==='1';
let mode='solo',crew=4,design=2,raid=true,started=false,inGame=false,loading=false,pause=false;
let state,hand,ship,scene,ws,alive=false,run=0,errors='',lastVersion=0,lastTime=0,delta=0,recentFrame=0,fps=0,frames=0,hudTime=0,uiRefresh=true,mouseTrack=false;
const held=new Set(),captures=new Set(),trim={x:0,y:0};
const axes=new Set(['KeyA','KeyD','KeyS','KeyW','KeyQ','KeyE']);
const axis=(a,b)=>Number(held.has(b))-Number(held.has(a));
let renewal,joinTimer,opener,trimAt=0,blurred=false,hudHidden=false,entryNotice='';
const send=(d)=>{if(ws?.readyState===1)ws.send(d instanceof Uint8Array?d:JSON.stringify(d));};
const sound=new Foley(send,(s)=>readout.message(s));
function settings(){quality=Number.isFinite(quality)?Math.max(0,Math.min(quality|0,2)):1;all('.quality').forEach(e=>e.textContent='Graphics · '+choices[quality]);all('.sound').forEach(e=>e.textContent=muted?'Sound off':'Sound on');sound.setMute(muted);localStorage.setItem('sc-quality',quality);localStorage.setItem('sc-muted',muted?'1':'0');}
function note(msg,bad=false){if(ws===null&&!bad)return;say('note',msg);$('note').classList.toggle('bad',bad);}
function numbered(){return mode==='join'&&$('join').value==='1';}
function rivalCaptain(){return mode==='join'&&$('join').value==='0';}
function hint(){
 const berth=numbered()?'Held hand first. Over 90 s away (host time): new hand, no transfer.':
  rivalCaptain()?'Held hand first for 90 s (host time).':'Use the same code and port as your host';
 note(!alive?'Connecting to local flight deck… If stuck, reload.':mode==='host'?'Private match • Share your address and code with friends':mode==='join'?berth:'Solo • Auto-loads this hull’s last port save, if any. F1: guide.');
}
function report(message){
 if(mode==='join'&&message.startsWith('Cannot connect:'))message='Cannot connect. Check the host address and port.';
 errors=message;console.error(message);leave(false);note(message,true);
 if(numbered()&&message.startsWith('No open berth')){$('joinId').focus();$('joinId').select();}
}
function modeSelect(m){
 mode=m;$('menu').className=m;all('[data-mode]').forEach(b=>b.classList.toggle('chosen',b.dataset.mode===mode));
 $('code').required=m!=='solo';$('code').disabled=m==='solo';$('port').disabled=m==='solo';$('address').required=m==='join';
 $('numberLabel').hidden=$('joinId').disabled=!numbered();$('joinId').required=numbered();
 // Keep one stepper in tab order: after Callsign at home, after Berth on a rival launch.
 const home=$('crewHome'),rival=$('rivalCrew');
 rival.hidden=!rivalCaptain();
 if(!rival.hidden&&home.firstElementChild)rival.append(home.firstElementChild);
 if(rival.hidden&&rival.firstElementChild)home.append(rival.firstElementChild);
 say('action',m==='join'?'Join voyage':m==='host'?'Open match':'Set sail');hint();
}
function select(id){
 const model=ships.find(v=>v[0]===id);if(!model)return;
 if(id!==design&&mode==='solo'&&alive&&errors.startsWith('Solo design ')){errors='';hint();}
 design=id;const [n,name,kind,speed,color]=model;
 const code=String(n).padStart(2,'0');const img=$('portrait');img.src=`cards/${code}.jpg`;img.alt=name+' above Earth';img.classList.remove('swap');void img.offsetHeight;img.classList.add('swap');
 document.documentElement.style.setProperty('--ship',color);say('class',`${code}   /   ${kind}`);say('vesselName',name);say('registryData',`${speed} m/s cruise   •   8 cannon ports   •   3–12 hands`);
 all('[data-design]').forEach(b=>b.classList.toggle('chosen',Number(b.dataset.design)===id));
}
function starfield(){const c=$('stars'),w=c.width=innerWidth,h=c.height=innerHeight,ctx=c.getContext('2d');for(let i=0;i<w*h/2600;i++){let x=Math.random()*w,y=Math.random()*h;if(x>w*.45&&x<w*.94&&y>h*.1&&y<h*.76)continue;ctx.globalAlpha=.1+Math.random()*.48;ctx.fillStyle=i%7?'#c6e6ff':'#ffe3aa';ctx.fillRect(x,y,i%12?.85:1.65,i%12?.85:1.65);}}
const portraits=typeof __HULL_PORTRAITS__==='undefined'?{}:__HULL_PORTRAITS__;
for(const [n,name,kind,speed,color] of ships){let code=String(n).padStart(2,'0'),b=document.createElement('button');b.type='button';b.dataset.design=n;b.style.setProperty('--tone',color);b.innerHTML=`<img alt="" src="${portraits[code]??'cards/'+code+'.jpg'}"><div><small>${code}  /  ${speed} M/S</small>${name}</div>`;$('ships').append(b);}
function connect(){
 ws=new WebSocket(`ws://${location.host}/flight`);ws.binaryType='arraybuffer';
 ws.onopen=()=>{if(!ws)return;alive=true;$('launch').disabled=false;hint();};
 ws.onmessage=({data})=>{
  if(!alive)return;
  if(data instanceof ArrayBuffer){if(inGame&&state.online)sound.hear(data);return;}
  const packet=JSON.parse(data);
  if(packet.version!==lastVersion){lastVersion=packet.version;if(packet.status&&packet.status!=='Joining the crew…'){
   if(loading&&started&&!packet.world){report(packet.status);return;}
   if(inGame)readout.message(packet.status);
  }}
  if(!started)return;
  const self=packet.world?.people?.find(p=>p.id===packet.id);
  const vessel=self&&packet.world.ships?.find(s=>s.id===self.ship);
  // A live local socket is not evidence that the remote crew still exists.
  if(!packet.ui||!vessel){
   if(inGame){leave(false);note(packet.notice||packet.status||'Connection ended. Check with the host before rejoining.',true);}
   else if(loading&&!packet.world&&packet.notice)report(packet.notice);
   return;
  }
  const wasLost=signalLost(),wasRecovering=recovering();
  // Accept authority changes before drawing the corresponding world labels. A local
  // key can repaint once before the server has processed the shot or surrender.
  if(inGame){
   const a=state.ui,b=packet.ui;
   if(a.duel!==b.duel||a.foe!==b.foe||a.readiness!==b.readiness||hand.hp!==self.hp||
      a.primaryKey!==b.primaryKey||a.primary!==b.primary||a.secondary!==b.secondary)uiRefresh=true;
  }
  hand=self;ship=vessel;state=packet;
  const lost=signalLost(),down=recovering();
  if(!inGame){stopJoinTimer();inGame=true;loading=false;$('menu').inert=false;$('menu').hidden=true;$('loading').hidden=true;$('game').hidden=false;$('sky').focus();readout.reset();recentFrame=0;frames=fps=0;
   entryNotice=packet.online&&!packet.host?packet.notice||'':'';
   // A wreck hides the normal toast behind the rescue dialog.
   say('lossEntry',lost&&entryNotice?`On entry: ${entryNotice} `:'');
   sound.start();scene.reset();uiRefresh=true;
   if(foreground()&&!down)publishMove();}
  if(lost!==wasLost||down!==wasRecovering){
   if(wasLost&&!lost)say('lossEntry','');
   if(down)resetInput();
   syncPanels();paintHud(lastTime);
   if(!down&&!pause)$('sky').focus();
  }
  scene.snapshot(packet,ship,hand);sound.update(packet.world,ship,hand,packet.ui);
 };
 ws.onerror=()=>bridgeClosed();
 ws.onclose=e=>bridgeClosed(e.code);
}
function recoveryHint(){
 if(!state)return 'Reload to return to the menu and choose a voyage.';
 if(!state.online)return `Choose hull ${String(design).padStart(2,'0')} after reloading. The last successful port save, if any, keeps credits, equipment and any accepted contract, not cargo, contract progress or position.`;
 const saved='Reload keeps your callsign and settings. Private matches are not saved here. ';
 if(state.host)return saved+'Choose Host match to start a new one.';
 return saved+'If the host is still online, choose Join crew and enter the code again. Your old berth is not guaranteed.';
}
function bridgeClosed(code,offerReload=true){
 if(!ws)return; // An error is usually followed by a close event.
 const connected=alive,message=recoveryHint();
 ws=null;alive=false;$('launch').disabled=true;$('code').value='';
 leave(false);
 // The bridge cannot be reused. Discard incoming voice already queued on the audio clock.
 sound.ctx?.close();
 if(!offerReload)return;
 note(!connected?'Local flight deck unavailable.':code===1000?'Local flight deck closed.':'Local flight deck disconnected.',true);
 const status=$('note');
 for(const panel of all('#commission .manifest')){
  for(const field of panel.children)if(field!==status)field.hidden=true;
  panel.classList.add('slab');
  const detail=document.createElement('p'),reload=document.createElement('button'),tip=document.createElement('small');
  detail.id='recoveryInfo';detail.textContent=message;
  reload.id='reloadFlight';reload.type='button';reload.className='gold';reload.textContent='Reload flight deck';
  reload.setAttribute('aria-describedby',detail.id);
  reload.onclick=async()=>{
   if(reload.disabled)return;
   // A dead server or a reused port must not replace recovery advice with a browser error.
   reload.disabled=true;reload.textContent='Checking…';
   try{
    const page=await fetch('/',{cache:'no-store',redirect:'error',signal:AbortSignal.timeout(3500)});
    if(page.ok&&(await page.text()).includes('id="commission"')){location.reload();return;}
   }catch{ /* Keep the current page if Flight has not restarted. */ }
   note('Not running here. Start PLAY.cmd and use its new window.',true);
   reload.textContent='Reload flight deck';reload.disabled=false;status.focus();
  };
  tip.textContent='If Flight has closed, run PLAY.cmd again.';
  panel.append(detail,reload,tip);
  // A held Enter or Space must not activate a newly focused reload button.
  status.style.height='auto';status.style.fontSize='.92em';status.tabIndex=-1;status.focus();
 }
}
async function launch(e){
 e.preventDefault();if(loading||inGame||!alive)return;
 const berth=$('join').value,field=$('joinId');
 let join=-1;
 if(numbered()){
  join=field.valueAsNumber;
  if(!/^[0-9]{1,10}$/.test(field.value)||!Number.isInteger(join)||join<1||join>2147483647){
   note('Enter the HUD ship number: 1–2147483647, digits only.',true);field.focus();field.select();return;
  }
 }else if(mode==='join'){
  if(berth==='0')join=0; // Only the explicit rival option may launch a hull.
  else if(berth!=='-1'){note('Choose a berth.',true);return;}
 }
 const n=++run;loading=true;errors='';$('menu').inert=true;$('loading').hidden=false;
 say('loadTitle','Raising solar curtains');say('progress','Connecting to the shipyard…');
 $('loading').querySelector?.('button')?.focus();
 const config={op:'start',mode,design,crew,raid,address:$('address').value,code:$('code').value,port:Number($('port').value),name:$('callsign').value,join};localStorage.setItem('sc-client',config.name);
 try{
  scene??=new Ocean($('sky'),$('scope'),quality);
  const progress=text=>{if(loading&&!started)say('progress',text);};
  await Promise.all([scene.prepare(progress),sound.begin()]);if(n!==run)return;
  started=true;send(config);say('progress',join===0?'Joining the match…':mode==='join'?'Joining your captain…':'Clearing the mooring ring…');
  joinTimer=setTimeout(()=>{
   if(started&&n===run&&loading)report(mode==='join'?'Join timed out. Confirm the address, crew code and port.':
    mode==='host'?'Host timed out. Check the port and retry.':'Solo timed out. Retry or restart PLAY.cmd.');
  },18000);
 }catch(err){if(n===run){
  console.error(err);
  const message=String(err?.message||'');
  const path=err?.response?.url||err?.target?.src||'';
  const file=err?.asset||path.match(/\/([\w.-]+\.(?:glb|hdr|png|json))$/i)?.[1];
  let hint='Launch failed. Reload (F5) or re-extract the full game.';
  if(/WebGL/i.test(message))hint='WebGL 2 failed. Enable graphics acceleration or try another browser.';
  else if(/audio|Foley/i.test(message))hint='Audio failed. Restore files and retry, or reload (F5).';
  else if(file)hint=`Could not load ${file}. Restore the files and retry.`;
  report(hint);
 }}
}
function hiddenPage(){return document.hidden||document.visibilityState==='hidden';}
function foreground(){return !blurred&&!hiddenPage()&&document.hasFocus?.()!==false;}
function acceptingInput(){return inGame&&alive&&ws?.readyState===1&&foreground();}
// A skiff or medbay returns automatically. Only a wreck allows manual relaunch.
function signalLost(){return !hand?.exiled&&(ship?.mode===3||ship?.mode===4);}
function recovering(){return signalLost()||!!state?.ui?.recovering||!!hand?.exiled||hand?.hp<=0;}
function stopRenewal(){if(renewal!=null){clearInterval(renewal);renewal=undefined;}}
function resetInput(notify=renewal!=null||held.size>0||captures.size>0){
 stopRenewal();held.clear();trim.x=trim.y=0;sound.release();
 if(scene)scene.drag=false;
 const sky=$('sky');
 for(const id of captures)if(sky.hasPointerCapture(id))sky.releasePointerCapture(id);
 captures.clear();
 if(inGame&&notify)send({op:'move',x:0,y:0,z:0});
}
// Aim uses elapsed hold time, not the renderer's capped animation delta.
function updateTrim(){
 const now=globalThis.performance?.now()??lastTime,dt=(now-trimAt)/1000;
 trimAt=now;
 // Match the single-precision vector clamp used to launch the native shot.
 const f=Math.fround,step=f(dt);
 const x=f(trim.x+step*axis('ArrowLeft','ArrowRight')),y=f(trim.y+step*axis('ArrowDown','ArrowUp'));
 const radius=f(Math.sqrt(f(f(x*x)+f(y*y)))),scale=radius>1?f(1/radius):1;
 trim.x=f(x*scale);trim.y=f(y*scale);
}
// Key edges are commands. Drawing can stall longer than the host's 12-tick lease.
function publishMove(edge){
 if(!acceptingInput()||pause||recovering()){resetInput();return;}
 const x=axis('KeyA','KeyD'),z=axis('KeyS','KeyW'),y=axis('KeyQ','KeyE');
 // The ordered Bridge, not the displayed frame, decides whether E is lift or use.
 // A lift sample with y=0 means both keys are held; an ordinary move releases both.
 const lift=held.has('KeyE')||held.has('KeyQ');
 send(lift?{op:'lift',x,y,z,n:edge==='KeyE'?1:edge==='KeyQ'?-1:0}:{op:'move',x,y,z});
 if(x||lift||z)renewal??=globalThis.setInterval?.(publishMove,80);
 else stopRenewal();
}
function syncPanels(){
 const lost=signalLost(),down=recovering();
 $('pause').hidden=!pause;
 $('sky').inert=$('scope').inert=pause||down;
 $('hud').inert=pause;$('hud').hidden=hudHidden&&!down;$('scope').hidden=hudHidden||down;
 for(const panel of all('#hud > :not(#loss)'))panel.inert=lost;
}
function paintHud(now){
 readout.paint(state,ship,hand,sound.status,fps,trim);uiRefresh=false;hudTime=now;
 if(signalLost()){
  $('tray').hidden=true;
  // Readout owns the rescue countdown. Focus the card until the button is enabled.
  const target=all('#loss button:enabled')[0]||$('loss');
  if(!pause&&foreground()&&document.activeElement!==target)target.focus();
 }
}
function stopJoinTimer(){if(joinTimer!=null){clearTimeout(joinTimer);joinTimer=undefined;}}
function leave(reset=true){
 const cancelled=loading;
 run++;stopJoinTimer();resetInput(true);started=loading=inGame=pause=false;mouseTrack=hudHidden=false;opener=null;
 if(scene?.packet)scene.reset();
 send({op:'stop'});sound.end();state=ship=hand=null;
 $('game').hidden=true;$('loading').hidden=true;$('menu').hidden=false;$('menu').inert=false;$('loss').hidden=true;
 syncPanels();recentFrame=0;if(reset)hint();
 if(cancelled&&alive)$('launch').focus?.();
}
function options(){
 if(!inGame)return;
 if(!pause){opener=document.activeElement;resetInput(!recovering());}
 pause=!pause;syncPanels();
 if(!state.online)send({op:'pause'});
 if(pause){
  say('pauseTitle',state.online?'Ship still live':'Drifting');
  const tip=state.online?'The crew keeps sailing while options are open.':'Solo simulation paused. Loadouts save at Anchorage.';
  say('pauseTip',entryNotice?`On entry: ${entryNotice} ${tip}`:tip);
  say('leave',state.online&&state.host?'End hosted match':'Leave voyage');
  all('#pause [data-ui="pause"]')[0]?.focus();
 }else{
  if(recovering())paintHud(lastTime);
  else{
   if(foreground())publishMove();
   const restore=opener?.isConnected&&opener!==document.body&&!opener.disabled&&opener.getClientRects().length;
   (restore?opener:$('sky')).focus();
   uiRefresh=true;
  }
  opener=null;
 }
}
function cycleFocus(e,selector){
 e.preventDefault();
 const buttons=all(selector).filter(b=>b.getClientRects().length),index=buttons.indexOf(document.activeElement);
 if(index<0)buttons.at(e.shiftKey?-1:0)?.focus();
 else buttons[(index+(e.shiftKey?-1:1)+buttons.length)%buttons.length].focus();
}
// The helm owns plain Tab. Shift+Tab enters a visible panel; Left gives it back.
function panelKey(e){
 const k=e.code,active=document.activeElement,inside=active?.closest?.('#tray');
 const page=['PageUp','PageDown','Home','End'].includes(k);
 if(!inside&&!page&&!(k==='Tab'&&e.shiftKey))return false;
 const tray=$('tray');
 if(tray.hidden||tray.closest('[inert]')||!tray.getClientRects().length)return false;
 if(page){
  e.preventDefault();
  if(inside)tray.focus({preventScroll:true});
  const list=$('choices'),step=Math.max(1,list.clientHeight-32);
  list.scrollTop=k==='Home'?0:k==='End'?list.scrollHeight:list.scrollTop+(k==='PageUp'?-step:step);
  return true;
 }
 // Native buttons click on Enter down or Space up. Never also dispatch a helm action.
 if(k==='Enter'||k==='NumpadEnter'||k==='Space'){
  if(e.repeat||active.localName!=='button')e.preventDefault();
  return true;
 }
 if(k==='Tab'||k==='ArrowDown'||k==='ArrowUp'){
  e.preventDefault();
  const rows=[...all('#choices button:enabled'),tray.querySelector('.cap button')]
   .filter(b=>!b.disabled&&!b.closest('[inert]')&&b.getClientRects().length);
  const i=rows.indexOf(active),step=k==='ArrowUp'||k==='Tab'&&e.shiftKey?-1:1;
  rows[i<0?0:(i+step+rows.length)%rows.length]?.focus();
  return true;
 }
 if(k==='ArrowLeft'||k==='ArrowRight'){
  e.preventDefault();
  if(k==='ArrowLeft')$('sky').focus();
  return true;
 }
 if(k==='F2')$('sky').focus();
 return false;
}
function doUi(id){
 switch(id){
  case 'pause':options();break;
  case 'quality':quality=(quality+1)%3;scene?.quality(quality);settings();break;
  case 'sound':muted=!muted;settings();if(!muted&&alive)sound.play('click');break;
  case 'screen':(document.fullscreenElement?document.exitFullscreen():document.documentElement.requestFullscreen()).catch(()=>note('Use F11 for full screen.'));break;
  case 'leave':leave();break;
 }
}
function press(key){
 if(!inGame||pause||(key==='relaunch'?!signalLost()||ship.wreck>25:recovering()))return;
 updateTrim();
 // Preserve a painted Hold or Confirm across a snapshot, not across a new post or lock.
 if(key==='secondary'&&!hudHidden&&readout.fireKey)key=readout.fireKey;
 if(/^(helm|cabin|deck|gun|look|belly|board|dock|market|next|target|ore|home)(:|$)/.test(key))readout.fireKey='';
 if(key==='next'||key==='ore'||key.startsWith('target:'))trim.x=trim.y=0;
 if(key.startsWith('tab:'))sound.play('click',.28);
 send({op:'press',key,x:trim.x,y:trim.y});uiRefresh=true;
}
let pressedKey='';
window.addEventListener('click',e=>{
 const b=e.target.closest('button');if(!b)return;
 if(inGame&&(!acceptingInput()||b.closest?.('[inert]')))return;
 if((b.id==='pilot'||b.id==='primary')&&e.detail>0&&pressedKey!==b.dataset.key)return;
 const d=b.dataset;if(d.mode)modeSelect(d.mode);if(d.design)select(+d.design);
 if(d.count){crew=Math.max(3,Math.min(12,crew+Number(d.count)));say('count',crew+' / 12');}
 if(d.raid){raid=+d.raid===1;all('[data-raid]').forEach(t=>t.classList.toggle('chosen',t===b));}
 if(d.ui)doUi(d.ui);if(d.key){press(d.key);if(inGame&&!pause&&!signalLost()&&(e.detail!==0||!b.closest('#tray')))b.blur();}
});
const bindings={Digit1:'helm',Digit2:'cabin',Digit3:'deck',Digit4:'gun',Digit5:'look',Digit6:'belly',KeyT:'next',KeyZ:'sector',KeyX:'round',KeyC:'brake',KeyF:'secondary',Space:'primary',KeyB:'board',KeyR:'repair',KeyL:'flare',KeyN:'ore',KeyM:'mine',KeyP:'home',KeyO:'dock',KeyG:'market',Enter:'course',Tab:'tab:1',KeyI:'tab:2',KeyK:'tab:3',KeyH:'tab:4',KeyJ:'tab:5',KeyU:'tab:6',F1:'tab:7'};
window.addEventListener('keydown',e=>{
 if(!inGame&&e.repeat&&(e.code==='Enter'||e.code==='Space')&&e.target?.tagName==='BUTTON'){e.preventDefault();return;}
 if(loading){
  if(e.code==='Tab'&&!e.ctrlKey&&!e.metaKey&&!e.altKey)cycleFocus(e,'#loading button:enabled');
  if(e.code==='Escape'){e.preventDefault();if(!e.repeat)leave();}
  return;
 }
 if(!acceptingInput()||e.ctrlKey||e.metaKey||e.altKey)return;
 if(e.code==='Escape'){e.preventDefault();if(!e.repeat)options();return;}
 if(pause||recovering()){
  if(e.code==='Tab')cycleFocus(e,pause?'#pause button:enabled':signalLost()?'#loss button:enabled':'#pauseToggle');
  if(e.repeat&&(e.code==='Enter'||e.code==='Space'))e.preventDefault();
  return;
 }
 if(panelKey(e))return;
 if(bindings[e.code]||e.code.startsWith('Arrow')||['F2','Backspace','KeyV'].includes(e.code))e.preventDefault();
 if(e.repeat)return;
 if(axes.has(e.code)){
  if(e.code==='KeyE'){e.preventDefault();uiRefresh=true;}
  held.add(e.code);publishMove(e.code);return;
 }
 if(e.code.startsWith('Arrow')){updateTrim();held.add(e.code);return;}
 if(bindings[e.code])press(bindings[e.code]);else if(e.code==='KeyY')mouseTrack=!mouseTrack;
 else if(e.code==='KeyV'&&state.online)sound.push();else if(e.code==='F2'){hudHidden=!hudHidden;syncPanels();}
 else if(e.code==='Backspace'){updateTrim();trim.x=trim.y=0;}
});
window.addEventListener('keyup',e=>{
 if(e.code.startsWith('Arrow')&&held.has(e.code))updateTrim();
 if(held.delete(e.code)&&axes.has(e.code))publishMove();
 if(e.code==='KeyV')sound.release();
});
// Ocean captures on pointerdown. Record pending capture before gotpointercapture,
// and distinguish an interrupted drag from the ordinary loss after pointerup.
window.addEventListener('pointerdown',e=>{
 const button=e.target.closest?.('button')||e.target;
 pressedKey=button===$('pilot')||button===$('primary')?button.dataset.key:'';
 if(e.target!==$('sky')||!e.target.hasPointerCapture(e.pointerId))return;
 captures.add(e.pointerId);
 if(!foreground())resetInput();
});
window.addEventListener('pointerup',e=>captures.delete(e.pointerId));
function interrupted(e){if(captures.has(e.pointerId))resetInput();}
window.addEventListener('pointercancel',interrupted);
window.addEventListener('lostpointercapture',interrupted);
window.addEventListener('blur',e=>{if(e?.target===window)blurred=true;resetInput();});
window.addEventListener('focus',()=>{blurred=false;});
document.addEventListener?.('visibilitychange',()=>{if(hiddenPage())resetInput();});
window.addEventListener('pagehide',({persisted})=>{
 const socket=ws;if(!socket)return;
 // A cached page may return, but its old bridge and match cannot.
 bridgeClosed(1000,persisted);socket.close(1000);
});
window.addEventListener('resize',()=>{starfield();scene?.resize();});
$('join').onchange=()=>modeSelect(mode);$('commission').onsubmit=launch;
$('joinId').oninput=()=>{if(numbered())hint();};
$('loss').tabIndex=-1;
$('launch').disabled=true;$('callsign').value=localStorage.getItem('sc-client')||'Rook';
function frame(now){
 requestAnimationFrame(frame);delta=Math.min(.14,(now-lastTime)/1000);lastTime=now;
 if(!inGame||!scene||!state?.ui)return;
 if(!pause){
  if(held.size)updateTrim();
  if(uiRefresh||now-hudTime>80)paintHud(now);
 }
 if(!pause||state.online){
  scene.draw(delta,mouseTrack,trim);if(!recentFrame||delta>=.14){recentFrame=now;frames=0;}else frames++;
  if(now-recentFrame>600){fps=frames*1000/(now-recentFrame);frames=0;recentFrame=now;}
 }
}
select(2);modeSelect('solo');settings();starfield();connect();requestAnimationFrame(frame);
