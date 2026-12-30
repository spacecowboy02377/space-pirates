import * as T from 'three';
import {inflateSync} from 'three/examples/jsm/libs/fflate.module.js';
import crests from '../../Tools/Heraldry/catalog.mjs';

const sides=['Bow','Stern'], cache=new Map();

// The kits have no UVs. Keep the shipyard's PBR light probe and Earth bounce,
// but don't copy the hull's textures, emissive colour or material identity.
function finish(hull,r,g,b,metalness,roughness){
  const mat=new T.MeshStandardMaterial({color:new T.Color(r,g,b),metalness,roughness});
  if(hull){
    mat.onBeforeCompile=hull.onBeforeCompile;
    mat.customProgramCacheKey=hull.customProgramCacheKey;
    mat.envMapIntensity=hull.envMapIntensity;
  }
  return mat;
}

function decode(encoded,design,hull){
  const text=atob(encoded), compressed=new Uint8Array(text.length);
  for(let i=0;i<text.length;i++)compressed[i]=text.charCodeAt(i);
  const bytes=inflateSync(compressed);
  const data=new DataView(bytes.buffer,bytes.byteOffset,bytes.byteLength);
  let offset=0;
  const u32=()=>{offset+=4;return data.getUint32(offset-4,true);};
  const f32=()=>{offset+=4;return data.getFloat32(offset-4,true);};
  function attribute(Type,count,size,normalized=false){
    const array=new Type(bytes.buffer,bytes.byteOffset+offset,count*size);
    offset+=array.byteLength;
    offset+=(-offset)&3;
    return new T.BufferAttribute(array,size,normalized);
  }
  if(u32()!==0x31524348 || u32()!==design)throw Error('Wrong HCR1 crest: '+design);
  const kit=sides.map(()=>{
    const n=u32(),groups=u32();
    if(!n&&!groups)return null;
    if(!n||!groups||groups>data.byteLength/24)throw Error('Invalid crest group count');
    const geometry=new T.BufferGeometry(),materials=[];
    let count=0;
    for(let i=0;i<groups;i++){
      materials.push(finish(hull,f32(),f32(),f32(),f32(),f32()));
      const length=u32();
      if(!length||length%3)throw Error('Invalid crest triangles');
      geometry.addGroup(count,length,i);
      count+=length;
    }
    geometry.setAttribute('position',attribute(Float32Array,n,3));
    geometry.setAttribute('normal',attribute(Int16Array,n,3,true));
    geometry.setIndex(attribute(n<65536?Uint16Array:Uint32Array,count,1));
    return {geometry,materials};
  });
  if(offset!==bytes.length)throw Error('Trailing HCR1 data');
  return kit;
}

const section=(vessel,name)=>(vessel.model??vessel).getObjectByName(name);
const mounted=root=>root?.children.find(o=>o.name==='Heraldry');

// One local, independently moving renderer per damage root. The cache never owns a ship.
export function attachCrest(vessel,design){
  const id=Number(design), nodes=[];
  if(crests[id]){
    const roots=sides.map(name=>section(vessel,name));
    if(!cache.has(id)){
      const hull=roots.flatMap(root=>root?.children??[]).find(o=>o.material?.userData?.finished)?.material;
      cache.set(id,decode(crests[id],id,hull));
    }
    const kit=cache.get(id);
    roots.forEach((root,i)=>{
      if(!root)return;
      const part=kit[i];
      let mesh=mounted(root);
      if(mesh&&mesh.geometry!==part?.geometry){mesh.removeFromParent();mesh=null;}
      if(!part)return;
      if(!mesh){
        mesh=new T.Mesh(part.geometry,part.materials);
        mesh.name='Heraldry';
        mesh.castShadow=mesh.receiveShadow=true;
        root.add(mesh);
      }
      nodes.push(mesh);
    });
  }
  return {dispose(){for(const mesh of nodes)mesh.removeFromParent();}};
}

export function detachCrest(vessel){
  for(const side of sides)mounted(section(vessel,side))?.removeFromParent();
}

// Renderer teardown only: ordinary vessel disposal must leave other instances intact.
export function clearCrestCache(){
  for(const kit of cache.values())for(const part of kit)if(part){
    part.geometry.dispose();
    for(const material of part.materials)material.dispose();
  }
  cache.clear();
}
