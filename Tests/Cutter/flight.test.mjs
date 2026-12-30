// Headless Three.js: inspect the actual world transforms submitted for drawing.
import assert from 'node:assert/strict';
import test from 'node:test';
import {readFileSync,existsSync,writeFileSync} from 'node:fs';
import { Group, Vector3, Raycaster, MeshBasicMaterial, DoubleSide } from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import { Cutter } from '../../Playtest/src/cutter.js';
import { makeLode } from '../../Playtest/src/lodes.js';

const p=(x=0,y=0,z=0)=>({x,y,z});
const web=a=>new Vector3(-a.x,a.y,a.z);
function rig(){
  const scene=new Group(), cutter=new Cutter(scene);
  const s={id:17,design:2,p:p(0,1250,0),v:p(),f:p(0,0,1),mode:0,docked:false};
  const n={id:621,owner:17,p:p(43,1245,8),progress:4,duration:20,cool:0,gold:false};
  const h={id:31,ship:s.id,hp:120,room:1,mine:n.id};
  const w={frame:120,ships:[s],nodes:[n],people:[h]};
  const draw=(dt=1/60)=>{cutter.draw(w,s,h,dt);scene.updateMatrixWorld(true);};
  const parts=name=>{const list=[];scene.traverseVisible(o=>{if(o.isMesh&&(!name||name===o.name))list.push(o);});return list;};
  return {scene,cutter,s,h,n,w,draw,parts};
}
const ends=beam=>[-.5,.5].map(z=>new Vector3(0,0,z).applyMatrix4(beam.matrixWorld));

test('origin follows the displayed ship; terminus is on the near side of the world deposit',()=>{
  const {cutter,s,n,draw,parts}=rig();
  const root=new Group();root.position.set(-1.6,1251,2);root.rotation.y=.28;
  cutter.resolve=id=>id===s.id?root:null;
  draw();const [beam]=parts('Cutter');assert.ok(beam,'no active beam');
  const [a,b]=ends(beam),local=root.worldToLocal(a.clone());
  assert.ok(local.x < -5.2 && local.x > -9 && Math.abs(local.z)<12,'not on the outer starboard rail');
  const radius=b.distanceTo(web(n.p));assert.ok(radius>6 && radius<8.1,'missed the world-space surface');
  assert.ok(b.distanceTo(a)<web(n.p).distanceTo(a));
  const delta=new Vector3(0,.7,0);root.position.add(delta);draw();
  const [next]=ends(beam);assert.ok(Math.abs(next.y-a.y-.7)<1e-5,'source is tied to the unsmoothed snapshot');
});

test('Exchange.Extract gates, rooms, visibility, missing IDs and cancellation clear the entire effect immediately',()=>{
  for(const [why,change] of Object.entries({
    owner:({n})=>n.owner=0,orphan:({n})=>n.owner=51,unclaimed:({n})=>n.progress=0,
    complete:({n})=>n.progress=n.duration,spent:({n})=>n.cool=1,noTime:({n})=>n.duration=0,
    dead:({h})=>h.hp=0,stop:({h})=>h.mine=0,wrongShip:({h})=>h.ship=49,
    noWorker:({w})=>w.people=[],noOwner:({w})=>w.ships=[],noRock:({w})=>w.nodes=[],
    drifting:({s})=>s.mode=1,split:({s})=>s.mode=3,docked:({s})=>s.docked=true,
    overSpeed:({s})=>s.v=p(-9),overRange:({n})=>n.p=p(54.001,1250),
    cabin:({h})=>h.room=0,market:({h})=>h.room=5,gun:({h})=>h.room=3,lookout:({h})=>h.room=4,
    hidden:({cutter})=>cutter.resolve=()=>null,culled:({cutter})=>cutter.resolve=()=>({visible:false}),
    missing:({n})=>n.p.x=NaN,
  })){
    const r=rig();r.draw();assert.ok(r.parts().length);change(r);r.draw();assert.equal(r.parts().length,0,why);
  }
  const {s,n,draw,parts,cutter}=rig();s.v.x=8.99;n.p=p(54,1250);draw();assert.equal(parts('Cutter').length,1);
  cutter.reset();assert.equal(parts().length,0);draw();assert.equal(parts('Cutter').length,1);
});

test('one beam per worked deposit, including a different crew; no detached beams beyond the view range',()=>{
  const {s,w,n,h,draw,parts,cutter}=rig();
  const other={...s,id:79,p:p(-130,1250)},ore={...n,id:73,owner:79,p:p(-159,1251,15),gold:true};
  w.nodes.unshift({...n,owner:0,id:99},ore);w.ships.push(other);
  w.people.push({...h,ship:79,mine:73,id:101},{...h,ship:79,mine:73,id:102});
  draw();assert.equal(parts('Cutter').length,2);
  h.mine=0;draw();assert.equal(parts('Cutter').length,1);
  const [a,b]=ends(parts('Cutter')[0]);assert.ok(a.distanceTo(web(other.p))<12&&b.distanceTo(web(ore.p))<8);
  other.p.x-=600;ore.p.x-=600;draw();assert.equal(parts().length,0);
  const root=new Group();root.position.copy(web(other.p));cutter.resolve=id=>id===other.id?root:null;
  draw();assert.equal(parts('Cutter').length,1,'visible fleet member in high detail');
  other.p.x-=600;ore.p.x-=600;root.position.copy(web(other.p));draw();assert.equal(parts().length,0);
});

test('cooling front encodes progress, ore spirals inbound, contact pulses and palettes are shared',()=>{
  const {n,draw,parts,cutter}=rig();let iron;
  for(const progress of [.01,.2,.55,.99]){
    n.progress=progress*n.duration;draw(0);
    const [beam]=parts('Cutter'),[cool]=parts('Quench'),[spot]=parts('Contact');
    assert.ok(cool&&spot,'no cooling front or impact');
    const [a,b]=ends(beam),[edge,front]=ends(cool);
    assert.ok(a.distanceTo(edge)<1e-6&&Math.abs(a.distanceTo(front)/a.distanceTo(b)-progress)<1e-6);
    assert.ok(spot.getWorldPosition(new Vector3()).distanceTo(b)<.001);
    assert.ok(cool.scale.x>beam.scale.x&&cool.material!==beam.material);
    iron=parts('Ore')[0].material;
  }
  const [spot]=parts('Contact'),motes=parts('Ore');assert.ok(motes.length>=3&&motes.length<=5);
  const before=motes.map(m=>m.position.z),heat=spot.scale.x;draw(.06);
  assert.ok(Math.abs(spot.scale.x-heat)>.0001,'frozen impact');
  assert.ok(motes.filter((m,i)=>m.position.z<before[i]).length>=motes.length-1,'debris is not returning to the ship');
  for(const m of motes)assert.ok(m.position.z>0&&m.position.z<parts('Cutter')[0].scale.z);
  n.gold=true;draw(0);assert.notEqual(parts('Ore')[0].material,iron,'wrong mineral');
  cutter.reset();assert.equal(parts().length,0);
});

test('a passing hull interrupts the beam; close large lodes still have a working gap',()=>{
  const {s,w,n,draw,parts}=rig();n.p=p(50,1250,0);
  const blockade={...s,id:9,p:p(26,1250,0)};w.ships.push(blockade);
  draw();assert.equal(parts().length,0,'beam tunnels through another ship');
  blockade.p.y+=20;draw();assert.equal(parts('Cutter').length,1);
  w.ships.pop();n.duration=60;n.progress=.1;
  for(const z of [-26,18]){n.p=p(0,1250,z);draw();assert.ok(parts('Cutter')[0]?.scale.z>1,'collector buried in a large lode');}
});

test('steady draws, cancellation and changed IDs reuse a bounded scene pool',()=>{
  const {s,n,h,w,scene,draw,parts,cutter}=rig();
  for(let i=1;i<48;i++){
    w.nodes.push({...n,id:n.id+i,owner:s.id,gold:i%2===0});w.people.push({...h,id:h.id+i,mine:n.id+i});
  }
  draw();assert.equal(parts('Cutter').length,32);assert.ok(parts().length<=32*11);
  const meshes=parts(),materials=new Set(meshes.map(m=>m.material));
  assert.ok(materials.size<=8&&meshes.every(m=>m.material.depthTest&&!m.castShadow));
  const last=new Group().id;
  for(let i=0;i<1000;i++){
    w.people[0].mine=n.id=6000+i;n.progress=i%11===0?0:12;
    if(i%7===0)cutter.reset();draw();
  }
  assert.equal(new Group().id,last+1,'new Three scene objects during pool reuse');
  assert.ok(parts().every(m=>meshes.includes(m)&&materials.has(m.material)));
  w.nodes.length=0;draw();assert.equal(parts().length,0);
  let kept=0;scene.traverse(o=>{if(o.isMesh)kept++;});assert.equal(kept,meshes.length);
  console.log(`${kept} reusable meshes, ${materials.size} shared finishes; no additional Object3D in 1000 saturated frames`);
});

function contact(rock,point){
  const local=rock.worldToLocal(point.clone()),v=new Vector3();
  const vertices=rock.children[0].geometry.attributes.position;
  let best=Infinity;
  for(let i=0;i<vertices.count;i++)best=Math.min(best,v.fromBufferAttribute(vertices,i).distanceToSquared(local));
  assert.ok(best<1e-7,`contact floats ${Math.sqrt(best)*rock.scale.x} m off actual geometry`);
}
test('strike follows a visible, rotating crystal; no lode leakage on disappearance',()=>{
  const {parts,n,cutter,draw}=rig();const rock=makeLode(n.gold,n.id);
  rock.position.copy(web(n.p));rock.scale.setScalar(7.616);cutter.lode=id=>id===n.id?rock:null;
  for(let i=0;i<32;i++){
    rock.rotation.set(.12,i*.061,.19);draw();
    const [beam]=parts('Cutter');assert.ok(beam);contact(rock,ends(beam)[1]);
  }
  rock.visible=false;draw();assert.equal(parts().length,0);
});

if(existsSync('endpoints.ndjson'))test('C# and Three endpoints agree; cast every beam against both faces of the four real hulls',async()=>{
  const rows=readFileSync('endpoints.ndjson','utf8').trim().split(/\r?\n/).map(JSON.parse);
  const loader=new GLTFLoader().register(()=>({name:'GeometryOnly',loadMaterial:()=>Promise.resolve(new MeshBasicMaterial({side:DoubleSide}))}));
  let count=0,maxError=0;const hits=[],samples=[];
  for(const code of ['02','05','10','24']){
    const bytes=readFileSync(new URL(`../../Art/Shipyard/Web/${code}.glb`,import.meta.url));
    const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'');
    const hull=['Bow','Stern','Keel','Drive','Hull'].map(k=>scene.getObjectByName(k));
    const r=rig();
    for(const {s,h,n,a,b,angle,radius,bind,cooled,glow,mote} of rows.filter(row=>row.s.design===+code)){
      const rock=makeLode(n.gold,n.id);rock.position.copy(web(n.p));rock.scale.setScalar(radius);rock.rotation.y=-angle;
      r.cutter.lode=bind?()=>rock:null;
      Object.assign(r.s,s);Object.assign(r.h,h);Object.assign(r.n,n);r.draw(1/30);
      const [beam]=r.parts('Cutter');assert.ok(beam,'active cut missing: '+code);
      const [from,to]=ends(beam);maxError=Math.max(maxError,from.distanceTo(web(a)),to.distanceTo(web(b)));
      const quench=r.parts('Quench')[0].scale.z,diameter=r.parts('Contact')[0].scale.x,inbound=r.parts('Ore')[0].position.z;
      assert.ok(Math.abs(quench-cooled)<.001&&Math.abs(diameter-glow)<.001&&Math.abs(inbound-mote)<.001,'clients disagree on cooling or extraction');
      if(bind){
        contact(rock,to);contact(rock,web(b));
        if(!samples.some(t=>t.design===s.design&&t.gold===n.gold))samples.push({
          design:s.design,gold:n.gold,deposit:n.id,position:n.p,progress:n.progress,duration:n.duration,
          unity:{a,b,cooled,glow,mote},webReflectedToUnity:{a:web(from),b:web(to),cooled:quench,glow:diameter,mote:inbound}
        });
      }
      scene.position.copy(web(s.p));scene.up.copy(scene.position).normalize();scene.lookAt(scene.position.clone().add(web(s.f)));scene.updateMatrixWorld(true);
      const ray=new Raycaster(from,to.clone().sub(from).normalize(),0,from.distanceTo(to));
      const hit=ray.intersectObjects(hull)[0];if(hit)hits.push([code,n.progress,web(n.p).sub(web(s.p)).toArray().map(Math.round),hit.object.parent.name]);
      count++;
    }
  }
  console.log(`${count} generated segments; worst client mismatch ${maxError.toFixed(6)} m; hull intersections ${hits.length}`);
  assert.ok(count>200&&maxError<.001);assert.equal(hits.length,0,JSON.stringify(hits.slice(0,12)));
  assert.equal(samples.length,8);
  if(process.env.CUTTER_SAMPLES)writeFileSync(process.env.CUTTER_SAMPLES,JSON.stringify(samples,null,2)+'\n');
});
