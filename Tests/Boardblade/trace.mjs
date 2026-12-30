import {scene,takes,V,T} from './fixture.mjs';
import {marker,centerline,grip} from './points.mjs';
const round=v=>Math.round(v*1000)/1000;
for(const key of Object.keys(takes)){
 const f=scene(key),gun=f.action==='bullet',a=f.attacker,b=f.victim;
 const forward=b.position.clone().sub(a.position).normalize(),right=V(0,1,0).cross(forward);
 const pose=p=>[p.dot(right),p.y,p.dot(forward)].map(round);
 const table=[];
 for(let i=0;i<=22;i++){
  const {trail}=f.draw(i);if(![0,2,4,5,6,7,8,9,10,12,14,16,18,20,22].includes(i))continue;
  const edge=marker(a,f.rank,gun),hand=grip(a,f.rank,gun),line=centerline(trail,gun);
  const q=edge.clone().sub(a.position),u=hand.clone().sub(a.position),s=edge.clone().sub(hand);
  table.push({ms:Math.round(i*1000/60),tip:pose(q).join(' '),wrist:pose(u).join(' '),direction:pose(s).join(' '),bend:line.length?pose(line[line.length>>1].clone().sub(a.position)).join(' '):'-'});
 }
 if(['board-captain','mutiny-officer','mutiny-officer-shot','helm-captain'].includes(key)){console.log(key,'(lateral, height, reach relative to attacker)');console.table(table);}
 f.fence.reset();
}
