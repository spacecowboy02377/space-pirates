import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {join} from 'node:path';
import {createInterface} from 'node:readline';

// Exercise both entire controllers. The only substitute is transport: browser routes
// send to a child over stdio; session packets between the 24 seats use the actual codec.
export async function runClients({context,flight,pack,dest,before,errors}){
 const child=spawn('dotnet',['Bell.dll',dest,'pipe'],{stdio:['pipe','pipe','inherit']});
 const exit=once(child,'exit'),responses=createInterface({input:child.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
 const events=[],seats=[],sockets=[],photos=[],readings=[];let queue=Promise.resolve(),last;
 const dispatch=(seat,op,detail={})=>{
  const request={seat,op,...detail};
  queue=queue.then(async()=>{
   child.stdin.write(JSON.stringify(request)+'\n');
   for(;;){
    const {done,value}=await responses.next();assert.ok(!done,'test engine exited');
    if(!value.startsWith('RESULT '))continue;
    const pair=JSON.parse(value.slice(7));last=pair;
    events.push({request,state:pair.map(p=>({frame:p.world.frame,id:p.id,ship:p.ui.ship,room:p.ui.room,tab:p.ui.tab,rank:p.ui.rank,signals:p.world.events.length}))});
    for(let i=0;i<2;i++)if(sockets[i])sockets[i].send(JSON.stringify(pair[i]));
    return pair;
   }
  });
  queue.catch(e=>errors.push(e.stack));return queue;
 };
 const create=async (seat,w,h)=>{
  const {page,c}=await context(flight,w,h,ws=>{
   ws.onMessage(msg=>{
    assert.equal(typeof msg,'string','unexpected audio');
    const {op,key,x,y,z}=JSON.parse(msg);
    if(op==='start')sockets[seat]=ws;
    if(op!=='stop')dispatch(seat,op,{key,x,y,z});
   });
  });
  seats.push({page,c});
  await page.evaluate(()=>{
   const $=id=>document.getElementById(id);window.timing={};window.marks={};
   window.mark=(name)=>window.marks[name]=performance.now();
   window.addEventListener('keydown',e=>{if(e.code==='KeyJ')window.mark('crew');},true);
   new MutationObserver(()=>{
    const stamp=k=>{if(k in window.marks){window.timing[k]=performance.now()-window.marks[k];delete window.marks[k];}};
    if($('sheet').textContent==='Crew'&&!$('tray').hidden)stamp('crew');
    if($('log').firstElementChild?.textContent===window.wanted)stamp('arrival');
   }).observe($('hud'),{subtree:true,attributes:true,childList:true});
  });
  // Boot without a private credential. The intercepted start attaches the corresponding existing seat.
  await page.locator('#launch').click();await page.locator('#game').waitFor({state:'visible',timeout:60000});
  await page.evaluate(()=>document.fonts.ready);return page;
 };
 const rail=page=>page.locator('#log div').allTextContents();
 async function snap(page,name){
  const {width}=page.viewportSize();const file=`${name}-${width}.png`;
  await page.screenshot({path:join(dest,file)});photos.push(file);
  readings.push(await page.evaluate(name=>{
   const $=id=>document.getElementById(id),gl=$('sky').getContext('webgl2');
   if(!gl||gl.isContextLost()||gl.getError())throw Error('WebGL fault');
   const renderer=gl.getExtension('WEBGL_debug_renderer_info');
   const r=$('log').getBoundingClientRect();
   return {name,width:innerWidth,height:innerHeight,renderer:gl.getParameter(renderer?.UNMASKED_RENDERER_WEBGL||gl.RENDERER),
    code:$('ownCode').textContent,rank:$('berth').textContent,warning:$('alarm').textContent,tab:$('tray').hidden?'':$('sheet').textContent,
    rail:[...$('log').children].filter(e=>e.offsetHeight).map(e=>e.textContent),bounds:[r.x,r.y,r.width,r.height],timing:window.timing};
  },name));
 }
 const until=(page,text)=>page.waitForFunction(t=>document.querySelector('#log div')?.textContent===t,text);
 try{
  const home=await create(0,800,520),guest=await create(1,1280,720);
  await home.waitForFunction(()=>document.getElementById('ownName').textContent==='Secondhand Ghost');
  await guest.waitForFunction(()=>document.getElementById('ownName').textContent==='Keelwing');
  await queue;
  const expected=before?'W'.repeat(18)+' boarded Secondhand Ghost':'12 boarded #1 from #45';
  const one='Rook boarded Lee boarded Secondhand Ghost';
  await guest.bringToFront();await guest.locator('#sky').focus();await guest.keyboard.press('b');
  await until(home,one);await queue;
  assert.equal(last[1].ui.room,1);assert.notEqual((await rail(guest))[0],one,'predicted board');
  await home.evaluate(t=>{window.wanted=t;window.mark('arrival');},expected);
  const initial=await dispatch(0,'party');await until(home,expected);
  assert.equal(initial[0].world.frame,initial[1].world.frame);assert.equal(initial[1].ui.room,1);
  await guest.evaluate(t=>{window.wanted=t;window.mark('arrival');},expected);
  const pair=await dispatch(0,'tick');await until(guest,expected);
  assert.equal(pair[0].world.frame,initial[0].world.frame+3);
  assert.deepEqual(pair[0].world,pair[1].world);assert.equal(pair[1].ui.room,6);
  assert.equal(pair[0].world.people.filter(h=>h.aboard===1).length,12);
  assert.equal(pair[0].world.people.filter(h=>!h.bot).length,24);
  assert.deepEqual(pair[0].world,pack.captain.world,'pipe and recorded orders diverged');
  const first=await rail(home),second=await rail(guest);
  if(!before){
   assert.deepEqual(first,[expected,'Hull breached • losing air','Drive damaged','Disabled • boarding possible']);
   assert.equal(second[0],expected);assert.ok(second.includes('Hull breached • losing air'));
  }else assert.ok(first.every(t=>t.endsWith(' boarded Secondhand Ghost'))&&first.length===4);
  await snap(home,'captain');await snap(guest,'intruder');
  await home.setViewportSize({width:1280,height:720});
  await home.bringToFront();await home.locator('#sky').focus();await home.keyboard.press('3');
  await home.waitForFunction(()=>document.getElementById('berth').textContent.includes('Top deck'));
  await snap(home,'deck');
  for(const [seat,page] of [home,guest].entries()){
   await page.bringToFront();await page.locator('#sky').focus();
   await page.keyboard.press('F2');assert.ok(await page.locator('#hud').isHidden());
   await page.keyboard.press('F2');assert.ok(await page.locator('#hud').isVisible());
   if(seat===0)await page.setViewportSize({width:800,height:520});
   await page.keyboard.press('j');const log=page.locator('#choices button[data-key="tab:8"]');await log.click();
   await page.waitForFunction(()=>document.getElementById('sheet').textContent==='Voyage log');
   if(!before){
    const items=await page.locator('#choices .row span').allTextContents();
    for(const line of [one,'W'.repeat(18)+' boarded Secondhand Ghost','Hull breached • losing air','Disabled • boarding possible'])
     assert.equal(items.filter(i=>i.includes(line)).length,1,`lost raw entry ${line}`);
    const last=page.locator('#choices span').filter({hasText:'W'.repeat(18)});
    await last.scrollIntoViewIfNeeded();
    await last.evaluate(e=>e.scrollIntoView({block:'center'}));
    await snap(page,`log-latest-${seat}`);
    await page.keyboard.press('End');
    const pos=await page.evaluate(()=>{
     const list=document.getElementById('choices');const r=list.getBoundingClientRect();
     const first=[...list.children].find(e=>e.textContent.includes('Rook boarded Lee')).getBoundingClientRect();
     return {atEnd:list.scrollHeight-list.clientHeight-list.scrollTop<2,seen:first.y>=r.top-.5&&first.bottom<=r.bottom+.5};
    });
    assert.ok(pos.atEnd);if(!pos.seen)await page.locator('#choices span').filter({hasText:one}).scrollIntoViewIfNeeded();
    await snap(page,`log-first-${seat}`);
   }
   await page.keyboard.press('Home');await page.locator('#tray .cap button').click();await page.locator('#tray').waitFor({state:'hidden'});
   assert.equal((await rail(page))[0],expected);
   const timing=await page.evaluate(()=>window.timing);assert.ok(timing.arrival>=0&&timing.crew>=0,'missing mutation sample');
   console.log(seat?'Visitor':'Defender','ms to DOM change:',timing);
  }
  await guest.bringToFront();await guest.locator('#sky').focus();await guest.keyboard.press('b');
  await guest.waitForFunction(()=>document.activeElement.id==='sky');
  const deadline=performance.now()+3000;
  while(events.filter(e=>e.request.key==='board').length<2){await queue;if(performance.now()>deadline)throw Error('missing return order');await guest.evaluate(()=>new Promise(requestAnimationFrame));}
  await dispatch(0,'tick');await guest.waitForFunction(()=>document.getElementById('berth').textContent.includes('Helm'));
  assert.ok(!(await rail(guest)).includes(expected));assert.equal((await rail(home))[0],expected);
  assert.deepEqual(events.filter(e=>e.request.op==='press').map(e=>e.request.key),['board','deck','tab:5','tab:8','tab:0','tab:5','tab:8','tab:0','board']);
  assert.equal(last[0].world.people.filter(h=>h.aboard===1).length,11);
  return {events,photos,readings};
 }finally{
  for(const {c} of seats)await c.close();
  child.stdin.end();const [code]=await exit;assert.equal(code,0,'managed transport failed');
 }
}
