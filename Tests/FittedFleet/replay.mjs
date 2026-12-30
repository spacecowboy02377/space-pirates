// Real game rig against the portable clip. Only skip image decode here; browsers exercise that separately.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {Vessel} from '../../Playtest/src/ships.js';

const loader = new GLTFLoader().register(() => ({name:'NoDOM',loadTexture:async()=>new T.Texture()}));
const xyz = (x=0,y=0,z=0)=>({x,y,z});
async function load(path) {
  const {buffer,byteOffset,byteLength}=readFileSync(new URL('../../Art/'+path,import.meta.url));
  return await loader.parseAsync(buffer.slice(byteOffset,byteOffset+byteLength),'');
}
let poses=0, meshes=0, maxShift=0, maxRotation=0;
for(const design of ['02','05','10','24']) {
  const [near,far]=await Promise.all(['Shipyard','ShipLOD'].map(source=>load(`${source}/Web/${design}.glb`)));
  const yard={hasLOD:d=>d===+design,clone:key=>(key===design?near:far).scene.clone(true)};
  const s={id:103,design:+design,mode:3,docked:false,throttle:0,pitch:0,yaw:0,p:xyz(0,1250,0),v:xyz(),f:xyz(0,0,1)};
  const w={frame:0,holes:[],events:[]};
  for(const tier of ['Near','Far']) {
    const distant=tier==='Far';
    const ship=new Vessel(new T.Group(),yard,s,distant);
    const {scene,animations}=await load(`FittedFleet/${tier}/${design}.glb`);
    assert.equal(animations.length,1);
    const clip=animations[0], mixer=new T.AnimationMixer(scene), action=mixer.clipAction(clip);
    assert.equal(clip.duration,11);assert.equal(clip.tracks.length,14);
    action.setLoop(T.LoopOnce,1);action.clampWhenFinished=true;action.play();
    const roots=ship.sections.map(o=>scene.getObjectByName(o.name));
    assert.equal(roots.length,7);let crests=0;
    scene.traverse(o=>{
      if(!o.isMesh)return;
      assert.ok(roots.includes(o.parent));
      const m=o.material;
      assert.ok(m.isMeshStandardMaterial&&m.map&&m.metalnessMap&&m.roughnessMap&&m.normalMap&&m.aoMap,o.name);
      if(o.name.startsWith('Crest_')){
        assert.equal(o.name.split('_')[1],o.parent.name);crests++;
      }else{
        const base=ship.model.getObjectByName(o.name);
        assert.equal(base.parent.name,o.parent.name);
        assert.equal(o.geometry.index.count,base.geometry.index.count);
      }
      meshes++;
    });
    assert.equal(crests,design==='10'?10:5);
    for(const frame of [...Array(331).keys(),0,330,202,1,0]) {
      w.frame=frame;s.wreck=30-frame/30;ship.snap(s);
      ship.frame(w,1/30,false,false,!distant,distant?325:0);
      assert.equal(ship.distant,distant);
      action.paused=false; mixer.setTime(frame/30);
      roots.forEach((o,i)=>{
        const actual=ship.sections[i];
        maxShift=Math.max(maxShift,o.position.distanceTo(actual.position));
        maxRotation=Math.max(maxRotation,o.quaternion.clone().normalize().angleTo(actual.quaternion.clone().normalize()));
        poses++;
      });
      assert.ok(maxShift<.00001,`position ${design} frame ${frame}: ${maxShift}`);
      assert.ok(maxRotation<.00002,`rotation ${design} frame ${frame}: ${maxRotation}`);
    }
    console.log(design,tier,crests,'chased meshes; 331 frames and 5 seeks');
    mixer.stopAllAction();mixer.uncacheRoot(scene);ship.dispose();
  }
}
console.log({poses,meshes,maxMetres:maxShift,maxRadians:maxRotation});
