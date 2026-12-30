// Independent user-facing contracts, not extracted from either binding table.
import {contexts} from './contexts.mjs';
import {restrictions} from './restrictions.mjs';

const stations=['Helm','Cabin','Deck','Gun','Lookout','Underbelly'];
const keys=['1','2','3','4','5','6'];
const stationCommands=['helm','cabin','deck','gun','look','belly'];
const panels=['Tab','I','K','H','J','U','F1'];
const motion={W:['z',1,'throttle'],S:['z',-1,'throttle'],A:['x',-1,'yaw'],D:['x',1,'yaw'],Q:['y',-1,'pitch'],E:['y',1,'pitch']};
const arrows={ArrowRight:[0,1],ArrowLeft:[0,-1],ArrowUp:[1,1],ArrowDown:[1,-1]};
export const advertised=[...keys,...panels,...Object.keys(motion),...Object.keys(arrows),'T','Z','X','C','F','Space','B','R','L','N','M','P','O','G','Enter','Y','V','F2','Backspace','Escape','Wheel','Right-drag'];
const near=(a,b)=>Math.abs(a-b)<.00001;
const empty=a=>!a.axes.x&&!a.axes.y&&!a.axes.z;
export async function contracts(test) {
  await test('helm.labels',{},async t=>{
    const idx=['1','2','3','4','5','6',...panels];
    t.expect('station and panel keycaps exist on the active command strip',t.last,a=>idx.every(k=>a.buttons.some(label=>label.startsWith(k+' ')||label.startsWith(k+'·'))));
    t.expect('F is labelled for a volley when locked to a rival',t.last,a=>a.strip==='Order volley'&&a.secondaryKey==='volley');
  });
  for(const [key,[axis,sign,field]] of Object.entries(motion))await test('helm.'+key,{},async t=>{
    const a=await t.step([key],50);
    t.expect(`${key} changes ${field} in the advertised direction`,a,x=>x.order==='move'&&x.axes[axis]===sign&&Math.sign(x[field])===sign);
    const end=await t.step([],50);
    t.expect('release is neutral, throttle persists',end,x=>x.order==='move'&&empty(x)&&x.throttle===a.n.throttle);
  });
  await test('helm.brake',{},async t=>{
    await t.step(['W'],50);await t.step();await t.tap('Enter');
    t.expect('C brakes and cancels pilot',await t.tap('C'),a=>a.press==='brake'&&a.order==='brake'&&a.throttle===0&&!a.nav);
  });
  await test('helm.climb-release',{},async t=>{
    await t.step(['E'],40);await t.step(['E','2']);await t.step(['E']);
    t.expect('holding E off the helm must not rearm climb on return',await t.step(['E','1']),a=>a.room==='Helm'&&a.axes.y===0);
  });
  await test('helm.nav',{},async t=>{
    t.expect('Enter plots the locked rival',await t.tap('Enter'),a=>a.press==='course'&&a.order==='course'&&a.nav===a.rival);
    t.expect('Enter cancels the same route',await t.tap('Enter'),a=>a.order==='course'&&!a.nav);
    await t.tap('Enter');t.expect('manual steering interrupts',await t.step(['A'],50),a=>!a.nav&&a.yaw<0);
    await t.step();t.expect('P selects Anchorage and sends the pilot home',await t.tap('P'),a=>a.press==='home'&&a.order==='course'&&a.nav===-1&&a.lock===-1);
    t.expect('F cancels the course on a port lock',await t.tap('F'),a=>a.press==='course'&&a.nav===0);
    t.expect('Space at port docks',await t.tap('Space'),a=>a.order==='dock'&&a.docked);
  });
  for(const [key,[axis,sign]] of Object.entries(arrows))await test('aim.'+key,{},async t=>{
    const p=await t.step([key],125);
    t.expect('arrow integrates only its signed axis',p,a=>near(a.trim[axis],.125*sign)&&a.trim[1-axis]===0);
    await t.step();const fired=await t.tap('Space');
    t.expect('signed trim reaches the launched shot',fired,a=>a.shot?.kind===4&&near(a.commands[0][axis?'y':'x'],.125*sign));
    t.expect('Backspace zeros both components',await t.tap('Backspace'),a=>!a.trim[0]&&!a.trim[1]);
  });
  await test('aim.diagonal',{},async t=>{
    await t.hold(['ArrowRight','ArrowUp'],8,125);await t.step();const fired=await t.tap('Space');
    t.expect('diagonal trim respects the same unit radius',fired,a=>near(Math.hypot(...a.trim),1));
    t.check('equal aim produces the same launch velocity',fired.equal,{unity:fired.n.shot,web:fired.w.shot});
  });
  await test('aim.reset',{fixture:'two'},async t=>{
    for(const k of ['T','N']){
      await t.step(['ArrowUp'],125);await t.step();t.expect(k+' clears trim',await t.tap(k),a=>!a.trim[0]&&!a.trim[1]);
    }
  });
  await test('stations.all',{},async t=>{
    for(const i of [1,2,3,4,5,0]){
      t.expect(`${keys[i]} → ${stations[i]}`,await t.tap(keys[i]),a=>a.press===stationCommands[i]&&a.order==='room'&&a.room===stations[i]);
    }
  });
  await test('stations.cycle',{},async t=>{
    for(const k of ['4','5'])for(let j=0;j<5;j++){
      const slot=k==='4'?1+2*(j%4):j%4;
      t.expect(k+' takes slot '+slot,await t.tap(k),a=>a.order==='room'&&a.slot===slot&&a.room===(k==='4'?'Gun':'Lookout'));
    }
    await t.tap('I');
    for(const [prefix,count] of [['gun',8],['look',4]])for(let i=0;i<count;i++){
      const action=prefix+':'+i;t.expect('I exposes '+action,t.last,a=>a.items.includes(action));
      t.expect('take '+action,await t.click(action),a=>a.order==='room'&&a.slot===i&&a.room===(prefix==='gun'?'Gun':'Lookout'));
      const dismount=await t.tap('E');
      t.expect('E leaves '+action,dismount,a=>a.order==='use'&&a.room===(prefix==='gun'?'Cabin':'Deck'));
      // Web sends a neutral move on E-up; native has no lift to release on foot.
      // Neither should advance a landing before the next tick or actual walk input.
      t.expect('E release stays put before tick at '+action,t.last,a=>empty(a)&&a.frame===dismount.n.frame&&a.x===dismount.n.x&&a.z===dismount.n.z);
      await t.step([],50);
      t.expect('E remounts the same '+action,await t.tap('E'),a=>a.order==='use'&&a.slot===i&&a.room===(prefix==='gun'?'Gun':'Lookout'));
    }
  });
  for(const mode of ['solo','deckhand'])await test('walk.keel-'+mode,{mode},async t=>{
    await t.tap('6');
    for(const [key,sign] of [['D',-1],['A',1]]){
      const start=t.last.n;
      t.expect(key+' maps screen X under the keel, not yaw',await t.step([key],40),a=>a.room==='Underbelly'&&a.axes.x===sign&&near(a.x-start.x,.2*sign)&&a.z===start.z&&!a.yaw);
      t.expect('release clears the keel lease',await t.step(),empty);
    }
  });
  await test('stations.walk-off',{},async t=>{
    await t.tap('I');await t.click('gun:3');const off=await t.step(['E']);
    const crew=off.packet.world.people.filter(p=>p.ship===off.n.ship&&p.bot&&p.room===0);
    const gap=a=>Math.min(...crew.map(p=>Math.hypot(a.x-p.x,a.z-p.z)));
    t.expect('landing beside a cabin watch before the first tick',off,a=>a.room==='Cabin'&&a.frame===0&&gap(a)<.9);
    const start=await t.step(['D']);
    t.expect('real steering reserves a clear landing immediately',start,a=>a.frame===0&&a.axes.x===1&&gap(a)>=.9&&a.useLabel===off.n.useLabel);
    t.expect('walk starts at that landing',await t.step(['D'],40),a=>near(a.x-start.n.x,.2)&&near(a.z,start.n.z));
    t.expect('release stops motion',await t.step(),empty);
  });
  await test('panels.toggle',{},async t=>{
    for(const [i,k] of panels.entries()){
      t.expect(k+' opens '+(i+1),await t.step([k]),a=>a.press==='tab:'+(i+1)&&a.tab===i+1&&a.order==='');
      t.expect(k+' ignores OS repeat',await t.step([k],0,{repeat:true}),a=>!a.press&&a.tab===i+1);
      await t.step();t.expect(k+' closes panel',await t.tap(k),a=>a.tab===0);
    }
    await t.tap('F1');t.expect('guide → Voyage log',await t.click('tab:8'),a=>a.tab===8);
    t.expect('log → guide',await t.tap('F1'),a=>a.tab===7);
    t.expect('F2 hides the HUD',await t.tap('F2'),a=>a.hidden);
    t.expect('F2 restores the HUD',await t.tap('F2'),a=>!a.hidden&&a.tab===7);
  });
  await test('camera.free',{},async t=>{
    const start=t.last;await t.step([],0,{mouse:'down'});const drag=await t.step([],0,{mouse:'drag'});await t.step([],0,{mouse:'up'});
    t.expect('right-drag changes azimuth and elevation',drag,a=>a.pose.el>30&&Math.abs(a.pose.az)!==88);
    const n=drag.n.pose.az-start.n.pose.az,w=drag.w.pose.az-start.w.pose.az;
    t.check('same initial fore-aft camera offset',Math.abs(start.n.pose.freeOrbitZ-start.w.pose.orbitZ)<.001,{unity:start.n.pose,web:start.w.pose});
    t.check('right drag has the same ship-relative sense',Math.sign(drag.n.pose.freeOrbitZ-start.n.pose.freeOrbitZ)===Math.sign(drag.w.pose.orbitZ-start.w.pose.orbitZ),
      {nativeDegrees:n,webDegreesAfterXReflection:-w,unityZ:[start.n.pose.freeOrbitZ,drag.n.pose.freeOrbitZ],webZ:[start.w.pose.orbitZ,drag.w.pose.orbitZ]});
    t.expect('wheel zooms closer',await t.step([],0,{mouse:'wheel'}),a=>a.pose.zoom<72);
    const tracked=await t.tap('Y');t.expect('Y enters target tracking',tracked,a=>a.track);
    t.check('WebGL observer changes view on Y',Math.abs(tracked.w.pose.orbitZ-drag.w.pose.orbitZ)>1);
    t.expect('Y returns to orbit',await t.tap('Y'),a=>!a.track);
  });
  await test('camera.chart',{},async t=>{
    await t.tap('Tab');const x=await t.step([],0,{mouse:'wheel'});
    t.check('canvas wheel follows the same rule with chart open',(x.n.pose.zoom<72)===(x.w.pose.zoom<72),{unity:x.n.pose,web:x.w.pose});
  });
  await contexts(test);
  await restrictions(test,advertised);
}
