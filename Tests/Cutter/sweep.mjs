// Supplemental close-range clearance sweep over rotating production ore meshes.
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vector3,Group,Raycaster,MeshBasicMaterial,DoubleSide} from '../../Playtest/node_modules/three/build/three.module.js';
import {makeLode} from '../../Playtest/src/lodes.js';
import {Cutter} from '../../Playtest/src/cutter.js';
const loader=new GLTFLoader().register(()=>({name:'GeometryOnly',loadMaterial:()=>Promise.resolve(new MeshBasicMaterial({side:DoubleSide}))}));
const rocks=Array.from({length:16},(_,i)=>makeLode(i>=8,i));
const s={id:5,p:new Vector3(0,1250,0),f:new Vector3(0,0,1),v:new Vector3(),mode:0};
const n={id:1,p:new Vector3(),owner:s.id,duration:10,progress:.01,cool:0};
const h={ship:s.id,mine:n.id,room:1,hp:120},w={ships:[s],people:[h],nodes:[n]};
const cut=new Cutter(new Group());cut.lode=id=>rocks[id&15];
const clearance=[];let count=0,miss=0;
for(const code of ['02','05','10','24']){
  s.design=+code;
  const bytes=readFileSync(new URL(`../../Art/Shipyard/Web/${code}.glb`,import.meta.url));
  const {scene}=await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'');
  scene.position.copy(s.p);scene.updateMatrixWorld(true);
  const hull=['Bow','Stern','Keel','Drive','Hull'].map(k=>scene.getObjectByName(k));
  for(const slope of [0,.25,-.25,.85,-.85])for(const d of [18,22,26,35,46,53])
  for(const duration of [10,60])for(const frac of [.02,.96])for(let i=0;i<24;i++){
    h.mine=n.id=48+(i+d+duration)%16;n.gold=(n.id&15)>=8;
    const angle=i*Math.PI/12;n.duration=duration;n.progress=frac*duration;
    n.p.set(Math.sin(angle),slope,Math.cos(angle)).setLength(d).add(s.p);
    if(Math.abs(n.p.x)<.00001)n.p.x=0;
    const rock=cut.lode(n.id);rock.position.set(-n.p.x,n.p.y,n.p.z);
    rock.rotation.set(n.id*.73,frac*duration*.035+n.id,.15);rock.scale.setScalar((5+.15*duration)*(1-.24*frac));
    cut.draw(w,s,h,1/60);cut.root.updateMatrixWorld(true);
    if(!cut.used){miss++;continue;}
    const beam=cut.root.getObjectByName('Cutter');
    const a=new Vector3(0,0,-.5).applyMatrix4(beam.matrixWorld),b=new Vector3(0,0,.5).applyMatrix4(beam.matrixWorld);
    const ray=new Raycaster(a,b.clone().sub(a).normalize(),0,a.distanceTo(b));
    const hit=ray.intersectObjects(hull)[0];if(hit)clearance.push({code,d,duration,slope,frac,i,hit:hit.object.parent.name,end:b.sub(s.p).toArray().map(x=>+x.toFixed(2))});
    count++;
  }
}
console.log(`${count} extra drawn segments, ${miss} suppressed, ${clearance.length} hull contacts`);
assert.equal(clearance.length,0,JSON.stringify(clearance.slice(0,20)));
assert.ok(miss/(count+miss)<.02,'too many cuts suppressed');
