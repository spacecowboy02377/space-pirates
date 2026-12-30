// Cross-check every captured joint and every triangle's binding against the
// independent Three renderer, including weapon anchor and idle transitions.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Fencing} from '../../Playtest/src/fencing.js';

const names=['Crew','Officer','Captain'];
const actors=await Promise.all(names.map(async name=>{
  const b=readFileSync(`Art/Harbor/Web/${name}.glb`);
  return (await new GLTFLoader().parseAsync(b.buffer.slice(b.byteOffset,b.byteOffset+b.length),'')).scene;
}));
export const matrix = a=>new T.Matrix4().compose(new T.Vector3().fromArray(a),new T.Quaternion().fromArray(a,3),new T.Vector3().fromArray(a,7));
for(const [rank,name] of names.entries()) {
  const data=JSON.parse(readFileSync(join(process.argv[2],name+'.pose')));
  const actor=actors[rank].clone(), victim=actors[0].clone();
  const parent=new T.Group();parent.add(actor,victim); victim.position.set(3,0,0);
  const ship={id:3,mode:0}, self={id:-7,rank,room:0,ship:3,hp:120}, foe={id:2,rank:0,room:0,ship:2,hp:120};
  const world={frame:10,people:[self,foe],ships:[ship],events:[]}, people=new Map([[-7,actor],[2,victim]]);
  const f=new Fencing();let worst=0, poses=0, strikes=0;
  function diff(a,b,i){
    const d=Math.max(...a.map((x,j)=>Math.abs(x-b[j])));
    assert.ok(d<.00015,`${name} frame ${i}: ${d}`); worst=Math.max(worst,d);
  }
  for(const [i,frame] of data.frames.entries()) {
    if(i>=10 && i<60)actor.position.x+=.075;
    victim.position.set(6.25,0,.15);
    if(i===90 || i===120)world.events.push({id:-i,frame:10,ship:3,who:-7,victim:2,kind:i===90?'cutlass':'bullet'});
    f.draw(world,ship,self,people,1/60);parent.updateMatrixWorld(true);
    diff(actor.matrix.elements,matrix(frame.body).elements,i); diff(victim.matrix.elements,matrix(frame.victim).elements,i);
    const mesh=actor.getObjectByName('PoseRig');
    assert.equal(!!mesh?.visible,!!frame.bones,`pose visibility ${i}`);
    if(frame.bones){
      if(!poses){
        const attr=mesh.geometry.attributes.skinIndex;
        assert.deepEqual(data.joints,Array.from({length:attr.count},(_,n)=>attr.getX(n)));
      }
      frame.bones.forEach((b,j)=>diff(mesh.skeleton.bones[j].matrixWorld.elements,matrix(b).elements,i));poses++;
    }
    const fx=parent.children.find(o=>o.isMesh && o.visible);
    assert.equal(!!fx,!!frame.origin,`fx ${i}`);
    if(fx){diff(new T.Vector3().fromBufferAttribute(fx.geometry.attributes.position,0).toArray(),frame.origin,i); strikes++;}
  }
  console.log(`PASS ${name}: ${data.joints.length} matched vertices, ${poses} active poses, ${strikes} trail origins; max component error ${worst.toExponential(3)}`);f.reset();
}
