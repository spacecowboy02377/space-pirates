// The Flight row runs production Fencing. For the native row, transform real
// HBR1 vertices on the CPU with the independently recorded C# joints. Neither
// projection substitutes for a native HDRP player check.
import * as T from 'three';
import {Shipyard} from '/src/assets.js';
import {Fencing} from '/src/fencing.js';
import {fitLivery} from '/src/livery.js';

const names=['Crew','Officer','Captain'], V=(...a)=>new T.Vector3(...a);
const r=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true});
r.toneMapping=T.ACESFilmicToneMapping;r.toneMappingExposure=1.12;
const scene=new T.Scene(), camera=new T.PerspectiveCamera(56,16/9,.14,12000);
const yard=new Shipyard(r), gl=r.getContext(), records={}, buffers={};
const ship={id:3,mode:0};
let stage;
export async function init(){
  r.setSize(896,504,false);
  scene.background=new T.Color('#0b1525');
  yard.cabin=await (await fetch('/fit/cabin.json')).json();
  const floor=yard.interior();scene.add(floor);
  scene.add(new T.HemisphereLight(0xfff4e6,0x849ee0,1.68));
  for(const [x,y,z,c,w] of [[-5,7,5,0xffdaa8,2],[3,5,-6,0x9bdeff,2.55]]){
    const l=new T.DirectionalLight(c,w);l.position.set(x,y,z);scene.add(l);
  }
  for(const name of names){
    yard.models[name]=(await yard.glb.loadAsync(`/glb/${name}.glb`)).scene;
    yard.models[name].traverse(o=>{if(o.isMesh && o.material.userData.finish==='cloth')o.material.side=T.FrontSide;});
    records[name]=await (await fetch(`/proof/${name}.pose`)).json();
    buffers[name]=await (await fetch(`/hbr/${name}.bytes`)).arrayBuffer();
  }
  return gl.getParameter(gl.VERSION)+' / '+gl.drawingBufferWidth+'x'+gl.drawingBufferHeight;
}
const matrix=a=>new T.Matrix4().compose(V().fromArray(a),new T.Quaternion().fromArray(a,3),V().fromArray(a,7));
function managed(name,actor){
  const data=records[name],bytes=buffers[name],reader=new DataView(bytes),shell=actor.children[0];
  let offset=8,base=0;
  if(reader.getUint32(0,true)!==0x31524248)throw Error('not HBR1');
  const buffersByFinish=shell.children.map(mesh=>{
    const n=reader.getUint32(offset+36,true),count=reader.getUint32(offset+40,true);offset+=44;
    const rest=new Float32Array(bytes.slice(offset,offset+32*n));offset+=32*n;
    const ix=new Uint16Array(bytes.slice(offset,offset+count*2));offset+=count*2;
    const g=mesh.geometry=new T.BufferGeometry(), stream=new T.InterleavedBuffer(rest.slice(),8);
    g.setIndex(new T.BufferAttribute(ix,1));
    for(const [key,size,start] of [['position',3,0],['normal',3,3],['uv',2,6]])g.setAttribute(key,new T.InterleavedBufferAttribute(stream,size,start));
    g.boundingSphere=new T.Sphere(V(0,1,0),1.85);
    const joints=data.joints.slice(base,base+n);base+=n;
    return {rest,stream,joints,g};
  });
  if(offset!==bytes.byteLength || base!==data.joints.length)throw Error('HBR1 length');
  // Real C# Livery.Cut geometry; the lighting pass uses the corresponding Flight finish.
  const badge=actor.getObjectByName('Livery'),kit=data.badge,g=badge.geometry=new T.BufferGeometry();
  g.setAttribute('position',new T.Float32BufferAttribute(kit.positions,3));
  g.setAttribute('uv',new T.Float32BufferAttribute(kit.uv,2));g.setIndex(kit.index);g.computeVertexNormals();badge.scale.x=kit.side;
  return {
    pose(frame){
      const maps=frame?.bones?.map(matrix),p=V();
      for(const {rest,stream,joints} of buffersByFinish){
        stream.array.set(rest);
        if(maps)for(let i=0;i<joints.length;i++){
          const m=maps[joints[i]],j=8*i;
          p.fromArray(rest,j).applyMatrix4(m).toArray(stream.array,j);
          p.fromArray(rest,j+3).transformDirection(m).toArray(stream.array,j+3);
        }
        stream.needsUpdate=true;
      }
    },
    dispose(){for(const b of buffersByFinish)b.g.dispose();g.dispose();}
  };
}
function setTRS(obj,a){obj.position.fromArray(a);obj.quaternion.fromArray(a,3);obj.scale.fromArray(a,7);}
function measuredFx(frame,i){
  if(!frame.fx)return null;
  const g=new T.BufferGeometry(),index=[];
  for(let j=0;j<frame.fx.length/3;j+=4)index.push(j,j+1,j+2,j,j+2,j+3);
  g.setAttribute('position',new T.Float32BufferAttribute(frame.fx,3));g.setIndex(index);
  return new T.Mesh(g,new T.MeshBasicMaterial({color:i===95?0x70e9ff:0xffad47,side:T.DoubleSide}));
}
export function prepare(variant,name){
  const native=variant==='Managed',rank=names.indexOf(name),actor=yard.clone(name),enemy=yard.clone('Crew');
  const self={id:-7,ship:3,room:0,hp:120,rank},foe={id:2,ship:2,room:0,hp:120,rank:0};
  const world={frame:10,people:[self,foe],ships:[ship],events:[]};
  const people=new Map([[-7,actor],[2,enemy]]),fence=new Fencing();
  const pivot=new T.Group();pivot.scale.x=native?-1:1;pivot.position.x=native?3.25:-3.25;
  // Stay clear of the central hatch, where the software depth pass shows
  // the long caulking triangle through the planks even in an empty room.
  pivot.position.z=4;
  scene.add(pivot);pivot.add(actor,enemy);enemy.position.set(6.25,0,.15);
  fitLivery(actor,self,ship);fitLivery(enemy,foe,{id:2});
  const recorder=native?managed(name,actor):null;
  stage={native,actor,enemy,name,pivot,fence,world,people,self,recorder,i:-1};
  aim(false);render();stage.memory={...r.info.memory};
}
function advance(i){
  const s=stage,{actor,enemy,native,world,people,self,fence,pivot,recorder}=s;
  if(native){
    const data=records[s.name].frames[i];
    setTRS(actor,data.body);setTRS(enemy,data.victim);recorder.pose(data);s.data=data;
    if(s.fx){s.fx.removeFromParent();s.fx.geometry.dispose();s.fx.material.dispose();}
    s.fx=measuredFx(data,i); if(s.fx)pivot.add(s.fx);
  }else{
    while(s.i<i){
      s.i++;
      if(s.i>=10 && s.i<60)actor.position.x+=.075;
      if(s.i===90 || s.i===120)world.events.push({id:-s.i,frame:10,ship:3,who:-7,victim:2,kind:s.i===90?'cutlass':'bullet'});
      fence.draw(world,ship,self,people,1/60);
    }
    s.fx=pivot.children.find(o=>o.isMesh && o.visible);
  }
}
function aim(close){
  const {native,actor}=stage;
  const me=actor.getWorldPosition(V());
  if(close){camera.fov=31;camera.position.copy(me).add(V(native?-1.65:1.65,2.65,-4.0));camera.lookAt(me.add(V(native?-.31:.31,1,0)));}
  else {
    // Ocean.observe / OrbitalStage.FrameCamera, settled cabin follow.
    const at=me.add(V(0,native?1.1:1,native?1.1:1.15));
    camera.position.copy(at).add(V(0,native?8.8:8.5,native?-7:-7.25));
    camera.fov=native?58:56; camera.lookAt(at);
  }
  camera.updateProjectionMatrix();
}
function render(){r.render(scene,camera);return {calls:r.info.render.calls,triangles:r.info.render.triangles};}
function pixels(){const w=gl.drawingBufferWidth,h=gl.drawingBufferHeight,a=new Uint8Array(4*w*h);gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,a);return a;}
function png(){return r.domElement.toDataURL();}
export function pose(i){
  advance(i);aim(false);
  const {fx,actor,native,recorder,data}=stage;
  const rig=actor.getObjectByName('PoseRig'),group=actor.children[0],active=native?!!data.bones:!!rig?.visible;
  render();const image=png();
  // Hold the exact same camera, root bob, heading, lighting and Livery. Remove
  // trails from BOTH measurements, so FX cannot count as limb motion.
  if(fx)fx.visible=false;
  const posed=render(),a=pixels();
  if(native)recorder.pose(null);else {rig.visible=false;group.visible=true;}
  const bind=render(),b=pixels(),plain=png();
  if(native)recorder.pose(data);else {rig.visible=active;group.visible=!active;}
  let changed=0;for(let j=0;j<a.length;j+=4)if(Math.abs(a[j]-b[j])+Math.abs(a[j+1]-b[j+1])+Math.abs(a[j+2]-b[j+2])>64)changed++;
  aim(true);render();const close=png();if(fx)fx.visible=true;
  return {active,changed,deltaCalls:posed.calls-bind.calls,deltaTriangles:posed.triangles-bind.triangles,error:gl.getError(),png:image,plain,close};
}
export function play(i){
  if(i===0)r.setSize(640,360,false);
  advance(i);aim(false);render();return png();
}
export function cleanup(){
  const {pivot,recorder,fence,memory,fx,native}=stage;
  if(native && fx){fx.geometry.dispose();fx.material.dispose();}
  fence.reset();pivot.removeFromParent();render();
  // Managed projection geometry was already present at the baseline. Compare
  // like for like before disposing those inspection-only buffers as well.
  const delta={geometries:r.info.memory.geometries-memory.geometries,textures:r.info.memory.textures-memory.textures};
  recorder?.dispose();return delta;
}
