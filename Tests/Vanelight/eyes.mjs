import assert from 'node:assert/strict';
import {readFileSync as read,writeFileSync as write} from 'node:fs';
import {join} from 'node:path';

export async function guides({page,origin,out,sha,shots,proof,fresh,press,packet,flush,show,expect}){
 await fresh(-1,'raid');
 await press('4');const gun=await packet(null,await flush(),0);
 const initial=await show('first-watch',gun,100,true);
 assert(initial.advice.includes('boarding run')&&gun.ui.room===3,'First Watch not exercising the default Raid');
 expect(/\bK\b/.test(initial.guide),'First Watch masks the sight and the battery tip does not point to K');
 await press('k');const watch=await show('first-watch-K',await packet(null,await flush(),0),100,true);
 assert(watch.rows[0].includes('Wind')&&watch.rows[0].includes('Lead'));
 await press('F1');const p=await packet(null,await flush(),0);assert.equal(p.ui.tab,7);
 const f=await show('guide',p,100,true),guide=f.rows.join(' ');
 expect(/SOL/.test(guide)&&/radar/i.test(guide)&&/A (?:to )?port/i.test(guide)&&/D (?:to )?starboard/i.test(guide),'F1 does not tie manual steering to radar flow and SOL');
 expect(/follow Lead/i.test(guide)&&/against Wind/i.test(guide)&&/Backspace/i.test(guide),'F1 missing sight direction or reset');
 expect(/sight, not (?:the )?radar/i.test(guide),'F1 does not distinguish aft views from the radar');
 await press('PageDown');await show('guide-down',p,100,true);
 await press('PageDown');await show('guide-trim',p,100,true);
 const trimVisible=await page.evaluate(()=>{
  const list=document.getElementById('choices'),rect=list.getBoundingClientRect();
  return [...list.children].some(e=>{const r=e.getBoundingClientRect();return /follow Lead/i.test(e.textContent)&&r.top>=rect.top&&r.bottom<=rect.bottom;});
 });
 expect(trimVisible,'F1 trim instructions not in the visible page');
 const guideText=read('Docs/Field-guide.md','utf8');
 expect(/SOL/.test(guideText)&&/radar/i.test(guideText)&&/Lead minus Wind/i.test(guideText)&&/Backspace/.test(guideText),'Field guide lacks SOL, radar or signed drift instructions');
 await fresh(16,'guided-helm');await press('4');await press('x');
 const missile=await packet(null,await flush(),0);assert.equal(missile.ui.kindName,'Missile');
 const mh=await show('guided',missile,100,true);
 expect(/guided/i.test(mh.guide)&&/long/i.test(mh.guide)&&/turn|curve/i.test(mh.guide),'long guided crossing offered no range caution');
 await fresh(-1,'near-raid');await press('4');await press('x');
 const near=await show('near-missile',await packet(null,await flush(),0));
 expect(!/try closer/i.test(near.guide),'already close: avoid telling player to keep closing at all missile ranges');
 const card=await page.context().newPage();await card.goto(origin+'/card');
 const audit=await card.evaluate(()=>{
  const get=id=>document.getElementById(id),table=JSON.parse(get('measurements').textContent).passes;
  const select=(n,v)=>document.querySelector(`input[name="${n}"][value="${v}"]`).checked=true;
  let count=0;
  for(const [key,lesson] of Object.entries(table)){
   const [hull,wind,round,range,cross,mark]=key.split('/');
   get('hull').value=hull;get('round').value=round;get('mark').checked=mark==='1';
   select('wind',wind);select('range',range);select('cross',cross);
   const expected=lesson.offset.map((v,i)=>v?`${Math.abs(v)} m ${i?v>0?'up':'down':v>0?'right':'left'}`:null).filter(Boolean).join(' · ')||'Hold centre';
   for(const mode of ['neutral','trimmed']){
    select('trim',mode);get('hull').dispatchEvent(new Event('change',{bubbles:true}));
    if(get('sight').textContent!==lesson.hint||get('adjust').textContent!==expected||get('windTag').textContent!==(wind==='head'?'Wind left':'Wind right'))throw Error('Wrong lesson: '+key);
    count++;
   }
  }
  return count;
 });
 assert.equal(audit,1152);console.log('Original card rendered sight and trim states:',audit);
 await card.goto(origin+'/card');await card.getByRole('radio',{name:'Try trim'}).focus();await card.keyboard.press('Space');
 assert.equal(await card.locator('#adjust').innerText(),'34 m right · 5 m up');
 if(proof){const image=await card.screenshot();write(join(out,'card.png'),image);shots.card=sha(image);}
 await card.close();await page.bringToFront();
}

export async function compact({page,fresh,press,packet,flush,show}){
 // A resize clears the backing canvas. Finish that browser event before stepping Flight.
 const resize=async(width,height)=>{
  await page.setViewportSize({width,height});
  await page.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(()=>done()))));
 };
 for(const [width,height] of [[800,500],[1024,768]]){
  await resize(width,height);
  await fresh(13,`compact-${width}-helm`,width===800);
  await press('4');const gun=await packet(null,await flush(),0);
  await show(`compact-${width}-zero`,gun);
  await page.keyboard.down('ArrowLeft');await page.keyboard.down('ArrowUp');
  const live=await packet(null,await flush(),6);
  await show(`compact-${width}-aim`,live,200,width===800);
  await page.keyboard.up('ArrowLeft');await page.keyboard.up('ArrowUp');await press('Backspace');
 }
 await resize(1280,720);
}

// Changing section and stepping away must not leave a stale metres-per-trim scale.
export async function station({page,fresh,press,packet,flush,show,expect}){
 await fresh(13,'zone-helm');await press('4');await press('z');
 const entered=await packet(null,await flush(),0);assert.equal(entered.ui.zoneName,'Stern');
 await show('zone-acquired',entered);
 await page.keyboard.down('ArrowLeft');
 const next=await packet(null,await flush(),12);
 const sight=await show('zone-aim',next,400,true);await page.keyboard.up('ArrowLeft');
 const metres=sight.ready.match(/AIM L(\d+)M$/i);assert(/Wind .*Lead /.test(sight.advice));
 expect(metres&&Math.abs(+metres[1]-.4*.22*parseInt(sight.advice))<=1,'selected Stern: no single-axis metre scale');
 await press('2');const inside=await packet(null,await flush(),0);assert.equal(inside.ui.room,0);
 const crew=await show('zone-away',inside);
 expect(/AIM -40%, 0%/.test(crew.ready),'unlocked trim not explicitly labelled as a percentage');
 await press('Backspace');const clean=await show('zone-reset',inside);assert(!clean.ready.includes('AIM'));
}

// This pass sees only the live labels. No range scale, velocities, precomputed hold or trajectory.
export async function follow(seed,{page,fresh,press,packet,flush,show,expect,correction,request,trials}){
 const label=`aft-${seed}`;
 await fresh(seed,label+'-entry');await press('4');const take=await flush();
 let p=await packet(null,take,0);assert(Math.abs(p.ui.bearing)>90);
 let h=await show(label+'-zero',p,100,true),aim=[0,0],taps=[];
 assert(h.advice.includes(p.ui.windX>0?'Wind L':'Wind R'));
 for(let i=0;i<9;i++){
  const need=correction(h.advice),errors=[need.x-aim[0],need.y-aim[1]];
  const keys=errors.map((e,a)=>Math.abs(e)<=3?null:a?e>0?'ArrowUp':'ArrowDown':e>0?'ArrowRight':'ArrowLeft').filter(Boolean);
  if(!keys.length)break;
  for(const key of keys)await page.keyboard.down(key);
  p=await packet(null,await flush(),3);h=await show(`${label}-nudge-${i}`,p);
  for(const key of keys)await page.keyboard.up(key);
  taps.push(keys);
  if(!/AIM [LRDU]\d+M/i.test(h.ready)){
   expect(false,`${label}: cannot follow K by eye: AIM has no labelled metre scale`);return;
  }
  const axis=s=>{const m=h.ready.match(new RegExp(`([${s}])(\\d+)M`));return m?+m[2]*(m[1]===s[0]?-1:1):0;};
  aim=[axis('LR'),axis('DU')];
 }
 const end=correction(h.advice);assert(Math.max(Math.abs(end.x-aim[0]),Math.abs(end.y-aim[1]))<=3,'could not follow sight by eye');
 await show(label+'-aim',p,0,true);
 await press('Space');const keys=await flush();assert.equal(keys[0].key,'primary');
 const trimmed=await request({op:'resolve',keys,ticks:0});
 const control=await packet(seed,take,taps.length*3);assert.deepEqual(control.world.ships,p.world.ships);
 await press('Backspace');await press('Space');const blank=await flush();assert.equal(blank[0].x,0);assert.equal(blank[0].y,0);
 const neutral=await request({op:'resolve',keys:blank,ticks:0});
 trials.push({label,seed,taps,aim,end,order:keys[0],neutral,trimmed});
 console.log(label,'by eye:',h.advice,h.ready,taps.length,'nudges; neutral/trimmed',neutral.contact,trimmed.contact);
 assert(!neutral.contact&&trimmed.contact,'HUD-only trim did not help');
}
