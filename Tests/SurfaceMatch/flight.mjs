// CPU loading only: real Shipyard.load, GLTFLoader, PoseBank and uniform refresh. No network or GL.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';

import {WebGLMaterials} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLMaterials.js';
import {WebGLProperties} from '../../Playtest/node_modules/three/src/renderers/webgl/WebGLProperties.js';
import {Shipyard,box,tube} from '../../Playtest/src/assets.js';
import {PoseBank} from '../../Playtest/src/PoseRig.js';

const {PNG}=createRequire(import.meta.url)('../../Playtest/node_modules/playwright-core/lib/utilsBundle.js');
const root=fileURLToPath(new URL('../../',import.meta.url));
assert(process.cwd().startsWith(join(root,'Evidence','SurfaceMatch')+'\\'),'Run check.py instead');
const native=JSON.parse(readFileSync('native.json'));
const codes=['02','05','10','24'], ranks=['Crew','Officer','Captain'], fittings=['cabin','deck','robot'];
const read=p=>readFileSync(join(root,p)), sha=b=>createHash('sha256').update(b).digest('hex');
const surface=p=>'Unity/Assets/Resources/Surface/'+p.split('/').at(-1);
const original=new WeakMap(), files=new WeakMap(), pngs={}, loaded={};
const yard=new Shipyard({compile(){}});
const image=(b,name)=>{const o=PNG.sync.read(b);files.set(o,name);const t=new T.Texture(o);t.needsUpdate=true;return t;};
// Straight RGBA contract. Do not model a browser's optional 8-bit premultiplication round trip.
globalThis.document={createElement(type){
  assert.equal(type,'canvas');const c={};
  c.getContext=()=>({drawImage(img){c.data=Uint8ClampedArray.from(img.data);files.set(c,files.get(img));},
    getImageData(){return {data:c.data};},putImageData(a){c.data=a.data;}});return c;
}};
globalThis.fetch=async path=>{
  if(path==='surface/Sky.hdr'){const b=read(surface(path));return {ok:true,arrayBuffer:async()=>b.buffer.slice(b.byteOffset,b.byteOffset+b.byteLength)};}
  assert(/^hull\/(cabin|deck|robot)\.json$/.test(path));const bytes=read('Art/Fitout/'+path.slice(5));
  return {ok:true,json:async()=>JSON.parse(bytes)};
};
yard.images.loadAsync=async path=>{
  const key='Surface/'+path.split('/').at(-1),tex=image(read(surface(path)),key);
  if(key.endsWith('_M.png'))pngs[key]=tex.image.data;return tex;
};
// PMREM consumes the sky, not any input to the surface sampling path.
T.PMREMGenerator.prototype.fromEquirectangular=()=>undefined;
yard.glb.register(parser=>{
  parser.loadImageSource=async i=>{
    const def=parser.json.images[i];assert.equal(def.mimeType,'image/png');
    const b=Buffer.from(await parser.getDependency('bufferView',def.bufferView));return image(b,sha(b)+'.png');
  };return {name:'local_full_png'};
});
const meshes=root=>{const a=[];root.traverse(m=>{if(m.isMesh)a.push(m);});return a;};
yard.glb.loadAsync=async path=>{
  const id=path.slice(5,-4),dir=id.includes('/')?'ShipLOD':codes.includes(id)?'Shipyard':'Harbor';
  const b=read(`Art/${dir}/Web/${id.split('/').at(-1)}.glb`);
  const glb=await yard.glb.parseAsync(b.buffer.slice(b.byteOffset,b.byteOffset+b.byteLength),'');
  loaded[id]=meshes(glb.scene);
  for(const o of loaded[id]){
    const m=o.material;
    original.set(m,{tint:m.color.toArray(),rough:m.roughness,metal:m.metalness,normal:m.normalScale.toArray(),
      painted:m.map?files.get(m.map.image):null,hasNormals:!!m.normalMap});
  }
  return glb;
};
await yard.load(()=>{},{lod:true});
assert.equal(yard.sky.flipY,true);assert.equal(yard.sky.colorSpace,T.LinearSRGBColorSpace);
assert.equal(yard.sky.type,T.HalfFloatType);assert.equal(yard.sky.minFilter,T.LinearFilter);
assert.equal(yard.sky.mapping,T.EquirectangularReflectionMapping);assert(!yard.sky.generateMipmaps);
const packing={};
for(const [family,p] of Object.entries(yard.parts)){
  const a=pngs[files.get(p.orm.image)],b=p.orm.image.data;assert.equal(a.length,b.length);
  let mismatch=0;
  for(let k=0;k<b.length;k+=4)if(b[k]!==a[k+1]||b[k+1]!==255-a[k+3]||b[k+2]!==a[k]||b[k+3]!==255)mismatch++;
  packing[family]={pixels:b.length/4,mismatch,straightMaskRGBA:sha(a),packedORM:sha(b)};
  assert.equal(mismatch,0, family+' ORM routing');
}
const bank=new PoseBank(), pose={};
for(const [rank,id] of ranks.entries()){
  const rig=bank.fit(yard.clone(id),rank);assert(rig,'missing high detail pose '+id);
  const g=rig.mesh.geometry;assert(!g.attributes.tangent);assert.equal(g.groups.length,loaded[id].length);
  let offset=0;
  for(const [i,o] of loaded[id].entries()){
    assert.equal(o.material,rig.mesh.material[g.groups[i].materialIndex]);
    const uv=o.geometry.attributes.uv;
    for(let j=0;j<uv.count;j++){
      assert.equal(uv.getX(j),g.attributes.uv.getX(offset+j));assert.equal(uv.getY(j),g.attributes.uv.getY(offset+j));
      for(const attr of ['position','normal'])for(const axis of ['getX','getY','getZ']){
        assert.equal(o.geometry.attributes[attr][axis](j),g.attributes[attr][axis](offset+j));
      }
    }
    assert.equal(g.groups[i].count,o.geometry.index.count);
    for(let j=0;j<o.geometry.index.count;j++){
      assert.equal(g.index.getX(g.groups[i].start+j),offset+o.geometry.index.getX(j));
    }offset+=uv.count;
  }
  pose[id]={vertices:offset,groups:g.groups.length};rig.release();
}
bank.dispose();
const refresh=WebGLMaterials(null,WebGLProperties()).refreshMaterialUniforms;
const wrap=x=>{assert([T.ClampToEdgeWrapping,T.RepeatWrapping].includes(x));return x===T.RepeatWrapping?'Repeat':'Clamp';};
function tex(t){return {file:files.get(t.image),color:t.colorSpace,flip:t.flipY,transform:t.matrix.toArray(),uv:t.channel,
    wrap:[wrap(t.wrapS),wrap(t.wrapT)],size:[t.image.width,t.image.height]};}
// Bilinear mip 0: decode sRGB *before* filtering. Use the live Three texture transform for each lookup.
const linear=Array.from({length:256},(_,i)=>new T.Color().setRGB(i/255,0,0,T.SRGBColorSpace).r);
function samplePixel(t,st){
  const uv=t.transformUv(st.clone()),{width:w,height:h,data}=t.image;
  const x=uv.x*w-.5,y=uv.y*h-.5,i=Math.floor(x),j=Math.floor(y),s=x-i,r=y-j;
  const index=(n,len,wr)=>wr===T.RepeatWrapping?(n%len+len)%len:Math.max(0,Math.min(n,len-1));
  const val=[0,0,0,0];
  for(let b=0;b<2;b++)for(let a=0;a<2;a++){
    const weight=(a?s:1-s)*(b?r:1-r),off=4*(index(i+a,w,t.wrapS)+w*index(j+b,h,t.wrapT));
    for(let c=0;c<4;c++)val[c]+=weight*(c<3&&t.colorSpace===T.SRGBColorSpace?linear[data[off+c]]:data[off+c]/255);
  }
  return {uv:uv.toArray(),val};
}
function vertex(g,k){
  const {position:p,normal:n,uv,tangent:t}=g.attributes,j=g.index.getX(k);
  return [p.getX(j),p.getY(j),p.getZ(j),n.getX(j),n.getY(j),n.getZ(j),
    ...(t?[t.getX(j),t.getY(j),t.getZ(j),t.getW(j)]:[0,0,0,0]),uv.getX(j),uv.getY(j)];
}
function primitive(items,i,corners){
  for(const item of items){
    const g=item.pipe?tube:box,count=g.index.count/3;
    if(i>=count){i-=count;continue;}
    const local=[0,1,2].map(k=>vertex(g,3*i+k));
    for(const [j,v] of local.entries()){
      assert.deepEqual(v.slice(10),corners[j].slice(10));
      const p=new T.Vector3(...v.slice(0,3)).multiply(new T.Vector3(item.w,item.h,item.d));
      p.applyEuler(new T.Euler(0,-item.yaw*Math.PI/180,-item.bank*Math.PI/180,'YXZ'));
      p.add(new T.Vector3(-item.x,item.y,item.z));
      assert(p.distanceTo(new T.Vector3(...corners[j].slice(0,3)))<5e-6,item.tag);
    }
    return {kind:item.pipe?'Cylinder':'Cube',tag:item.tag,i,local};
  }
  assert.fail('Triangle outside merged fittings');
}
const models={};
for(const [id,rows] of Object.entries(native)){
  const interior=fittings.includes(id),ship=codes.includes(id.split('/').at(-1));
  const list=interior?meshes(yard.interior(id)):loaded[id];assert.equal(list.length,rows.length,id);
  models[id]=rows.map((row,slot)=>{
    const o=ship?list.find(o=>o.name===row.name):list[slot];assert(o,id+'/'+row.name);
    const m=o.material,g=o.geometry,old=original.get(m);
    let items;
    if(interior){
      const a=yard[id].filter(t=>t.surface===row.surface&&t.hex===row.hex&&Math.abs(t.glow-row.glow)<1e-6);
      items=a;
      assert.equal(a.length,row.count);assert.equal(a.filter(t=>t.pipe).length,row.pipes);
      for(const [j,item] of row.items.entries())for(const [key,val] of Object.entries(item)){
        if(typeof val==='number')assert(Math.abs(a[j][key]-val)<1e-5,`${id}/${item.tag} ${key}: ${val} vs ${a[j][key]}`);
        else assert.equal(a[j][key],val);
      }
      assert.equal(m,yard.surface(a[0].surface,a[0].hex,a[0].glow));
    }else{
      assert.equal(g.index.count,3*row.triangles);assert.equal(!!g.attributes.tangent,row.explicitTangents);
      assert.equal(row.calc,!ship);assert.equal(old.hasNormals,false);
    }
    const u=T.UniformsUtils.clone(T.ShaderLib.standard.uniforms);refresh(u,m,1,720,null);
    const family=interior?row.surface:m.userData.finished;
    const base=u.map.value,normal=u.normalMap.value,orm=u.roughnessMap.value;
    assert.equal(u.aoMap.value,orm);if(m.metalnessMap)assert.equal(u.metalnessMap.value,orm);
    for(const attr of ['map','normalMap','roughnessMap','aoMap','metalnessMap','emissiveMap']){
      if(m[attr])assert(u[attr+'Transform'].value.equals(m[attr].matrix),id+' '+attr+' UV transform');
    }
    assert.equal(m.normalMapType,T.TangentSpaceNormalMap);assert(!m.flatShading);
    for(const t of [base,normal,orm])assert.equal(t.channel,0);
    const maps={base:tex(base),normal:tex(normal),orm:tex(orm)};
    const material={family,name:m.name,old,metal:u.metalness.value,mappedMetal:!!u.metalnessMap.value,
      ao:u.aoMapIntensity.value,rough:u.roughness.value,tint:u.diffuse.value.toArray(),emission:u.emissive.value.toArray(),
      emissiveMap:u.emissiveMap.value?tex(u.emissiveMap.value):null,
      normal:u.normalScale.value.toArray(),maps,side:m.side};
    const sample=interior?Array.from({length:12},(_,k)=>({i:Math.floor((k+.371)*g.index.count/36)})):row.sample;
    const points=sample.map(({i})=>{
      // Keep the same barycentric point through the fleet's reversed winding.
      const corners=[0,1,2].map(j=>vertex(g,i*3+j));
      const weights=ship?[.25,.3125,.4375]:[.25,.4375,.3125];
      const st=new T.Vector2();corners.forEach((p,j)=>st.addScaledVector(new T.Vector2(p[10],p[11]),weights[j]));
      return {i,corners,st:st.toArray(),primitive:interior?primitive(items,i,corners):undefined,
        base:samplePixel(base,st),normal:samplePixel(normal,st),orm:samplePixel(orm,st)};
    });
    return {mesh:o.name,material,points};
  });
}
const chunks=Object.fromEntries(['map_fragment','emissivemap_fragment','normal_vertex','normal_fragment_begin','normalmap_pars_fragment',
  'normal_fragment_maps','aomap_fragment','roughnessmap_fragment','metalnessmap_fragment','lights_physical_fragment'].map(k=>[k,T.ShaderChunk[k]]));
writeFileSync('flight.json',JSON.stringify({revision:T.REVISION,pose,packing,models,chunks}));
console.log('Three r'+T.REVISION+': read '+Object.keys(loaded).length+' local GLBs, '+Object.keys(pose).length+' PoseBank skins, '+fittings.length+' fitting layers.');
