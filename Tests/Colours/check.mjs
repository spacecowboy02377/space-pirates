// Exercise the actual stage snapshot / livery on both sides of one fight, including live refits.
// These checks do not infer allegiance from the colours under test.
export function check(stage, packets, fitStock, T) {
 const require=(ok,msg)=>{if(!ok)throw Error(msg);};
 const name='24-deck',crew=packets[name],a=crew.id,b=packets['24-board'].id;
 const observe=(packet)=>{
  const {people,ships}=packet.world, h=people.find(p=>p.id===packet.id);
  const ship=ships.find(s=>s.id===h.ship);
  const before=JSON.stringify(packet);
  stage.snapshot(packet,ship,h);
  require(JSON.stringify(packet)===before,'snapshot mutated a packet');
  const rows=[];
  for(const [id,o] of stage.people){
   const hand=people.find(p=>p.id===id),home=ships.find(s=>s.id===hand.ship);
   const blank=new T.Group();fitStock(blank,hand,home);
   const badge=o.getObjectByName('Livery'),ref=blank.getObjectByName('Livery');
   require(o.children.filter(c=>c.name==='Livery').length===1&&badge.scale.equals(ref.scale),'changed wearer');
   const same=(x,y)=>x.length===y.length&&x.every((v,i)=>v===y[i]);
   for(const k of ['index','position','normal','uv']){
    const buffer=m=>(k==='index'?m.geometry.index:m.geometry.attributes[k]).array;
    require(same(buffer(badge),buffer(ref)),'altered geometry '+k);
   }
   require(!badge.material.transparent&&badge.material.depthWrite&&badge.material.depthTest&&!badge.castShadow,'invalid depth state');
   let changed=false;
   for(const key of ['map','emissiveMap']){
    const bytes=m=>m.material[key].image.data;
    const actual=bytes(badge),original=bytes(ref);
    require(same(actual.slice(4,64),original.slice(4,64)),'changed braid, mutiny chevron or metallic trim');
    changed ||= !same(actual,original);
   }
   const data=badge.material.map.image.data, rgb=swatch=>Array.from(data.slice(swatch*4,swatch*4+3));
   const cols=[0,16+(id&7),24+(id&7)].map(rgb);
   const signal=cols.every(([r,g,b])=>b-r>55)?'blue':cols.every(([r,g,b])=>r-b>55)?'red':'mixed';
   rows.push({id,signal,changed,ship:hand.ship});
  }
  return rows;
 };
 const raw=structuredClone(crew),scan=observe(raw);
 const expected=(p,me)=>p.id===me.id?!p.changed:p.changed&&p.signal===(p.ship===me.ship?'blue':'red');
 const tally=scan.filter(p=>expected(p,scan.find(r=>r.id===a))).length;
 require(scan.length===24&&tally===24,`24-deck: ${tally}/24 match own unchanged + 11 blue crew + 12 red rivals; ${scan.filter(p=>p.signal==='mixed').length} mixed jacks`);
 const cases=[];
 function trial(title,change,side){
  const p=structuredClone(crew);change(p,p.world.people,p.world.ships);
  const rows=observe(p),me=rows.find(t=>t.id===p.id);
  require(rows.length>0,title+' empty');
  for(const entry of rows){
   const goal=typeof side==='function'?side(entry,me):side;
   require(goal==='plain'?!entry.changed:goal==='teams'?expected(entry,me):entry.changed&&entry.signal===goal,`${title}: P${entry.id} ${entry.signal} changed=${entry.changed}, expected ${goal}`);
  }
  cases.push([title,rows.length]);
 }
 trial('reverse viewer, same bodies',p=>{p.id=b;},'teams');
 trial('allied prize',(_,__,ships)=>{ships[1].leader=ships[0].id;},'plain');
 trial('rejoin rival',()=>{},'teams');
 trial('opponents below',(_,hands)=>{for(const h of hands)if(h.aboard)h.room=0;},'plain');
 trial('opponents on guns below',(_,hands)=>{for(const h of hands)if(h.aboard)h.room=3;},'plain');
 trial('opponents under keel',(_,hands)=>{for(const h of hands)if(h.aboard)h.room=7;},'plain');
 trial('opponents have withdrawn',(_,hands)=>{for(const h of hands)if(h.aboard)h.aboard=0;},'plain');
 trial('only mutiny, no second crew',(_,hands)=>{hands[1].rebel=true;for(const h of hands)if(h.aboard)h.aboard=0;},'plain');
 trial('market',(_,hands)=>{for(const h of hands)h.room=5;},'plain');
 trial('all opponents down',(_,hands)=>{for(const h of hands)if(h.aboard)h.hp=0;},'plain');
 trial('observer down',(_,hands)=>{hands[0].hp=0;},'plain');
 trial('missing enemy home',(_,__,ships)=>{ships.pop();},'plain');
 trial('same house index, different captains',(_,hands,ships)=>{ships[1].id=13;for(const h of hands)if(h.aboard)h.ship=13;},'teams');
 trial('helm and watch defend',(_,hands)=>{hands[1].room=1;hands[2].room=4;},'teams');
 trial('mixed mutiny',(_,hands)=>{hands[1].rebel=true;},(p,me)=>p.id===2?'red':'teams');
 trial('promoted bot and dead target',(_,hands)=>{hands[1].id=-200;hands[1].rank=2;hands.at(-1).hp=0;},'teams');
 trial('three ships, allied visitor',(_,hands,ships)=>{ships.push({...ships[1],id:19,leader:1});hands.at(-1).ship=19;},p=>p.ship===19?'blue':'teams');
 trial('shuffled hand order, no selected target', (p,hands)=>{p.ui.foe=0;hands.reverse();},'teams');
 const all=[];
 for(const [key,p] of Object.entries(packets)){
  const rows=observe(structuredClone(p)),me=rows.find(t=>t.id===p.id),fight=/-(cross|board|deck|helm|defend|below|cabin)$/.test(key);
  require(fight?rows.length===24&&rows.every(e=>expected(e,me)):rows.every(e=>!e.changed),'recorded case: '+key);
  all.push([key,rows.length,rows.filter(r=>r.changed).length]);
 }
 stage.reset();
 return {cases,all};
}
