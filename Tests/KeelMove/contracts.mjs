// Signed pixel deltas relative to a stationary point on the occupied surface.
// The player usually stays centred in a following shot; absolute sprite x is not travel.
export const advertised=['1','2','3','6','A','D','W','S','B','E','H','R','Q','ArrowRight','ArrowUp','Space','Backspace','Escape','Y'];
const dirs={A:[-1,0],D:[1,0],W:[0,-1],S:[0,1]};
const still=a=>!a.axes.x&&!a.axes.y&&!a.axes.z;
const near=(a,b)=>Math.abs(a-b)<.00001;
const samePlace=(a,b)=>a.room===b.room&&a.aboard===b.aboard&&a.x===b.x&&a.z===b.z;
const lateral=(a,sign)=>a.axes.x===sign&&!a.axes.y&&!a.axes.z;
function direction(t,start,end,key,why=''){
 const [sx,sy]=dirs[key];
 for(const [side,name] of [['n','Unity'],['w','Flight']]){
  const a=start[side],b=end[side],dx=b.screen.x-a.screen.x,dy=b.screen.y-a.screen.y;
  t.check(`${name} ${why} ${key}: ${sx?'horizontal':'vertical'} direction`,
   a.room===b.room&&a.snapshotDeck===a.room&&b.snapshotDeck===b.room&&dx*sx+dy*sy>1,
   {room:b.room,shipDelta:[b.x-a.x,b.z-a.z],screenDelta:[dx,dy],axes:b.axes});
 }
}
async function walk(t,key,room){
 // A move can first reserve a landing. Sample that real position before advancing time.
 const start=await t.step([key]),end=await t.step([key],200);
 const [sx,sy]=dirs[key],x=room==='Underbelly'?-sx:sx,z=-sy;
 direction(t,start,end,key,room);
 t.expect('six walking ticks, no steering',end,a=>a.room===room&&a.frame===start.n.frame+6&&
  a.axes.x===x&&a.axes.z===z&&!a.axes.y&&near(a.x-start.n.x,1.2*x)&&near(a.z-start.n.z,1.2*z)&&!a.yaw&&!a.throttle);
 const release=await t.step();
 t.expect('release clears the manual lease',release,a=>still(a)&&a.order==='move'&&samePlace(a,end.n));
 // StandClear can move an overlapping hand onto a free cabin pad on the first idle tick.
 // Never accept drift at an unoccupied stop or a different interaction after placement.
 const rest=await t.step([],40),blocked=release.n.cabin;
 t.expect('first idle tick keeps position or clears occupied footing',rest,a=>{
  if(!still(a)||a.frame!==end.n.frame+1)return false;
  if(blocked?.gap==null||blocked.gap>=.9)return samePlace(a,end.n);
  if(a.room!==room||a.aboard!==end.n.aboard||a.cabin?.touch!==blocked.touch||
     a.cabin.slot!==blocked.slot||!(a.cabin.gap>=.9))return false;
  // Hatch pads keep E in reach. Aboard the prize there's no hatch here, just a side step.
  return blocked.touch==='Up'?Math.hypot(a.x,a.z)<1.7:
   blocked.touch==='None'&&near(Math.abs(a.x-end.n.x),.92)&&a.z===end.n.z;
 });
 t.expect('neutral stays planted for the rest of the release',await t.step([],60),
  a=>still(a)&&a.frame===end.n.frame+3&&samePlace(a,rest.n));
}
async function guestChange(t,action,from,to,sign){
 // Keep room and move on the same input edge. The ship-local landing is already assigned
 // by the host at zero elapsed time, while both guests are still looking at the old room.
 const old=t.last,start=await t.step([action,'D']);
 const delayed=a=>a.room===to&&a.snapshotDeck===from&&a.viewDeck===from&&lateral(a,sign);
 t.expect(`host accepts ${to} then D before the next snapshot`,start,a=>delayed(a)&&a.order==='room move'&&
  a.commands.every(o=>o.ok)&&a.commands[1].x===sign&&a.frame===old.n.frame);
 const first=await t.step(['D'],40);
 const moved=(a,ticks)=>a.frame===start.n.frame+ticks&&near(a.x-start.n.x,.2*ticks*sign)&&a.z===start.n.z;
 t.expect(`host in ${to} while guest still sees ${from}`,first,a=>delayed(a)&&moved(a,1));
 for(const [side,name] of [['n','Unity'],['w','Flight']])t.check(`${name} keeps the old camera until acknowledgement`,
  near(first[side].screen.x,old[side].screen.x)&&near(first[side].screen.y,old[side].screen.y));
 const ack=await t.step(['D'],65),held=await t.step(['D'],100);
 const current=a=>a.room===to&&a.snapshotDeck===to&&a.viewDeck===to&&lateral(a,sign);
 t.expect(`D reaches ${to} after acknowledgement`,ack,a=>current(a)&&moved(a,3));
 t.expect(`D renewal stays in ${to}`,held,a=>current(a)&&moved(a,6)&&
  a.commands.some(o=>o.op==='move'&&o.ok&&o.x===sign));
 // Compare two acknowledged frames in the same camera, never across a room cut.
 direction(t,ack,held,'D','guest '+to);
}
export async function contracts(test){
 for(const hull of [2,5,10,24])for(const key of Object.keys(dirs))await test(`camera.keel.${hull}.${key}`,{hull},async t=>{
  await t.tap('6');t.expect('6 takes the keel camera',t.last,a=>a.room==='Underbelly');
  await walk(t,key,'Underbelly');
 });
 for(const [room,action,fixture] of [['Deck','3','combat'],['Cabin','2','combat'],['Market','','market'],['Boarding','','duel']]){
  await test('camera.normal.'+room,{fixture},async t=>{
   if(action)await t.tap(action);
   for(const k of ['A','D','W','S'])await walk(t,k,room);
  });
 }
 await test('camera.diagonal',{},async t=>{
  await t.tap('Y');await t.tap('6');const start=t.last;
  const r=await t.step(['A','W'],200);for(const k of ['A','W'])direction(t,start,r,k,'diagonal');
  t.expect('W+A remains speed capped; Y does not override walking',r,a=>a.track&&a.axes.x>0&&a.axes.z>0&&
   near(Math.hypot(a.x-start.n.x,a.z-start.n.z),1.2)&&near(a.z-start.n.z,1.2/Math.sqrt(2)));
  t.expect('opposite keys cancel without losing held keys',await t.step(['A','D','W','S'],100),a=>still(a)&&a.x===r.n.x&&a.z===r.n.z);
  const back=await t.step(['D','S'],200);for(const k of ['D','S'])direction(t,r,back,k,'diagonal return');
  t.expect('opposite diagonal returns to origin',back,a=>near(a.x,start.n.x)&&near(a.z,start.n.z));
 });
 for(const key of ['A','D'])await test('camera.held.'+key,{},async t=>{
  const sign=dirs[key][0];await t.tap('2');const start=await t.step([key]);await t.step([key],40);
  direction(t,start,t.last,key,'held in cabin');
  t.expect('cabin uses ship X',t.last,a=>lateral(a,sign)&&near(a.x-start.n.x,sign*.2)&&a.z===start.n.z);
  const entry=await t.step([key,'6']);t.expect('6 clears old lease',entry,a=>a.room==='Underbelly'&&still(a)&&a.x===0);
  const renewed=await t.step([key],45);direction(t,entry,renewed,key,'held into keel');
  t.expect('renewal applies in new room without a new keydown',renewed,a=>a.axes.x===-sign);
  const exit=await t.step([key,'3']);t.expect('3 leaves keel neutral',exit,a=>a.room==='Deck'&&still(a)&&a.x===0);
  const topside=await t.step([key],90);direction(t,exit,topside,key,'held out of keel');
  t.expect('unmirrored renewal on deck',topside,a=>a.axes.x===sign);
  t.expect('release remains neutral',await t.step([],100),a=>still(a)&&a.x===topside.n.x);
 });
 for(const mode of ['officer','deckhand'])await test('camera.guest.'+mode,{mode},async t=>{
  await guestChange(t,'6','Cabin','Underbelly',-1);
  t.expect('guest releases on keel',await t.step(),still);
  await guestChange(t,'2','Underbelly','Cabin',1);
  t.expect('guest releases',await t.step([],100),still);
 });
 await test('camera.board',{fixture:'disabled'},async t=>{
  await t.tap('6');await t.step(['A']);await t.step(['A'],40);
  const board=await t.step(['A','B']);t.expect('B directly from keel clears lease on foreign deck',board,a=>a.room==='Boarding'&&a.aboard===a.rival&&still(a));
  direction(t,board,await t.step(['A'],45),'A','held boarding');await t.step();
  t.expect('6 denied on prize, not a camera change',await t.tap('6'),a=>a.room==='Boarding'&&a.order==='!room');
  await walk(t,'D','Boarding');await t.tap('2');await walk(t,'A','Cabin');
  t.expect('3 returns to boarding',await t.tap('3'),a=>a.room==='Boarding');
  t.expect('B returns home',await t.tap('B'),a=>!a.aboard&&a.room==='Helm'&&still(a));
  t.expect('D steers starboard again',await t.step(['D'],100),a=>a.yaw>0&&a.axes.x===1);
 });
 await test('camera.trim',{},async t=>{
  await t.tap('6');const start=t.last;
  const r=await t.step(['Q','A','ArrowRight','ArrowUp'],125);
  direction(t,start,r,'A','Q held');
  t.expect('aim trim is not reflected and Q is not lift here',r,a=>near(a.trim[0],.125)&&near(a.trim[1],.125)&&!a.axes.y);
  await t.step();await t.tap('1');
  t.expect('positive trim survives to the actual lance launch',await t.tap('Space'),a=>a.shot?.kind===4&&near(a.commands[0].x,.125)&&near(a.commands[0].y,.125));
  t.expect('Backspace still clears trim',await t.tap('Backspace'),a=>!a.trim[0]&&!a.trim[1]);
 });
 await test('camera.pause',{},async t=>{
  await t.tap('6');const at=await t.step(['D','ArrowRight'],125);
  t.expect('pause sends neutral and clears trim',await t.step(['D','ArrowRight','Escape']),a=>still(a)&&!a.trim[0]&&a.paused);
  await t.step(['D','ArrowRight']);await t.step(['D','ArrowRight','Escape']);
  t.expect('no held-input replay on resume',await t.step(['D','ArrowRight'],160),a=>still(a)&&!a.trim[0]&&a.x===at.n.x);
  await t.step();await walk(t,'D','Underbelly');
 });
 for(const [fixture,key,sign] of [['left','A',1],['right','D',-1]]){
  await test('camera.manual.'+fixture,{hull:5,fixture},async t=>{
   await t.tap('6');const start=t.last,id=start.n.site.id;
   const halfway=await t.step([key],200);direction(t,start,halfway,key,'toward '+fixture+' leak');
   const close=await t.step([key],200);await t.step([],100);
   t.expect('manual reaches E range',t.last,a=>near(a.x-start.n.x,sign*2.4)&&samePlace(a,close.n)&&
    near(a.site.at.x-a.x,sign*.8)&&/Keel/i.test(a.useLabel)&&still(a));
   t.expect('E claims the same contact',await t.tap('E'),a=>a.job===id&&a.site?.worker===a.handId&&
    a.order==='patch use'&&a.commands[0].n===id&&a.commands[1].m===id&&samePlace(a,close.n));
  });
  await test('camera.click.'+fixture,{fixture},async t=>{
   const id=t.last.n.site.id,row='repair:'+id;
   await t.tap('H');
   t.expect('damage panel offers both stations and this leak',t.last,
    a=>['belly','cabin',row].every(k=>a.items.includes(k))&&a.hullHp===90&&a.leaks===1);
   t.expect('keel click enters EVA',await t.click('belly'),a=>a.order==='room'&&a.room==='Underbelly'&&still(a));
   t.expect('cabin click returns below',await t.click('cabin'),a=>a.order==='room'&&a.room==='Cabin'&&still(a));
   const route=await t.click(row);
   t.expect('click routes to the selected keel wound',route,a=>a.press===row&&a.order==='patch'&&
    a.commands[0].n===id&&a.room==='Underbelly'&&a.walk===id&&still(a));
   const arrived=await t.hold([],3,125);direction(t,route,arrived,key,'clicked repair');
   t.expect('the hand claims this socket',arrived,a=>a.job===id&&a.site?.worker===a.handId&&
    !a.walk&&!a.site.inside&&a.x*sign>2.1&&still(a)&&a.site.install===a.frame+90);
   const deployed=await t.hold([],24,125);
   t.expect('tool takes over after deployment',deployed,a=>a.frame===arrived.n.site.install&&!a.job&&!a.site?.worker&&
    a.site?.id===id&&a.site.done===arrived.n.site.install+450&&a.leaks===1&&a.hullHp===90);
   t.expect('exterior repair seals and restores the hull',await t.hold([],120,125),
    a=>a.frame===deployed.n.site?.done&&!a.site&&!a.holes&&!a.leaks&&a.hullHp===100&&!a.walk&&!a.job&&a.tank>0);
  });
  await test('camera.route.'+fixture,{fixture},async t=>{
   const route=await t.tap('R');
   t.expect('R auto-walk follows the ship-space socket',route,a=>a.order==='patch'&&a.walk>0&&a.room==='Underbelly'&&a.x*sign>0&&still(a));
   const arrived=await t.hold([],4,125);direction(t,route,arrived,key,'R automatic');
   t.expect('R reaches and deploys at the exact leak',arrived,a=>!a.walk&&a.job===route.n.walk&&a.x*sign>2.1&&still(a));
   const opposite=key==='A'?'D':'A';const manual=await t.step([opposite],100);
   direction(t,arrived,manual,opposite,'cancel deploy');
   t.expect('opposite manual interrupts install normally',manual,a=>!a.job&&!a.walk&&a.x*sign<arrived.n.x*sign);
   await t.step();await t.tap('2');await t.tap('R');
   const retry=t.last;t.expect('second route starts',retry,a=>a.walk===route.n.walk);
   t.expect('manual also interrupts approach',await t.step([opposite],100),
    a=>!a.job&&!a.walk&&lateral(a,-sign)&&near(a.x-retry.n.x,-sign*.6));
  });
 }
}
