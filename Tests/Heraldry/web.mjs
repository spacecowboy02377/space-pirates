// CPU only. Keep the real hull hierarchy, substitute only image loading (no DOM).
import assert from 'node:assert/strict';
import {readFileSync, writeFileSync} from 'node:fs';
import {dirname, join, resolve} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {Shipyard} from '../../Playtest/src/assets.js';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const fixture = process.argv[2];
const yard = new Shipyard(null);
yard.tex.Earth = new T.Texture();yard.tex.Clouds = new T.Texture();
yard.glb.register(() => ({name:'NoDOM', loadTexture:() => Promise.resolve(new T.Texture())}));
async function model(file){
  const bytes = readFileSync(file);
  return (await yard.glb.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length),'')).scene;
}
async function importer(folder){
  // Same browser target as Flight; no writes, entrypoint edits or application build.
  const result = await build({
    stdin:{contents:readFileSync(join(root,'Playtest/src/heraldry.js'),'utf8'),resolveDir:join(folder,'Playtest/src')},
    bundle:true, write:false, format:'esm', target:'chrome110', platform:'browser', metafile:true,
    nodePaths:[join(root,'Playtest/node_modules')],
    plugins:[{name:'use-installed-three', setup(b){
      b.onResolve({filter:/^three$/},()=>({external:true,path:pathToFileURL(join(root,'Playtest/node_modules/three/build/three.module.js')).href}));
    }}]
  });
  assert.equal(result.outputFiles.length,1);
  assert.equal(Object.values(result.metafile.outputs)[0].imports.length,1,'only the test Three singleton is external');
  return import('data:text/javascript;base64,'+Buffer.from(result.outputFiles[0].contents).toString('base64'));
}
await importer(root); // Also verify a checkout before the first compile.
const {attachCrest,detachCrest,clearCrestCache} = await importer(fixture);
const names = ['Bow','Stern'];
const item = (ship,side) => ship.getObjectByName(side).children.find(o=>o.name==='Heraldry');
const near = (a,b,eps=1e-6) => assert.ok(a.distanceTo(b)<eps,`${a.toArray()} != ${b.toArray()}`);

// Independently transform every GLB triangle with Three, not the compiler's math.
function compare(crest,source,side){
  const {index,attributes,groups} = crest.geometry;
  const position = attributes.position, normal = attributes.normal;
  assert.equal(groups.length,crest.material.length);
  let cursor=0;
  source.traverse(node=>{
    if(!node.isMesh || !node.name.startsWith(side+'_'))return;
    const group=groups.find(g=>g.start<=cursor && cursor<g.start+g.count);
    const mat=crest.material[group.materialIndex];
    assert.ok(mat.isMeshStandardMaterial && !mat.map && !mat.transparent);
    assert.equal(mat.customProgramCacheKey(),'earthshine-v2');
    const shader={uniforms:{},fragmentShader:T.ShaderLib.standard.fragmentShader};
    mat.onBeforeCompile(shader,null);
    const {terraDay,terraWeather,terraAxis,weatherAxis,reflectionPower}=shader.uniforms;
    assert.equal(terraDay.value,yard.tex.Earth);
    assert.equal(terraWeather.value,yard.tex.Clouds);
    assert.ok(terraAxis.value.isMatrix3 && weatherAxis.value.isMatrix3 && terraAxis.value!==weatherAxis.value);
    assert.equal(reflectionPower.value,1);
    assert.ok(shader.fragmentShader.length>T.ShaderLib.standard.fragmentShader.length);
    const geo=node.geometry, basis=new T.Matrix3().getNormalMatrix(node.matrixWorld);
    near(new T.Vector3(...mat.color),new T.Vector3(...node.material.color));
    assert.ok(Math.abs(mat.metalness-node.material.metalness)<1e-6);
    assert.ok(Math.abs(mat.roughness-node.material.roughness)<1e-6);
    const order=node.matrixWorld.determinant()<0?[0,2,1]:[0,1,2];
    for(let i=0;i<geo.index.count;i+=3)for(const j of order){
      const from=geo.index.getX(i+j),to=index.getX(cursor++);
      near(new T.Vector3().fromBufferAttribute(position,to),new T.Vector3().fromBufferAttribute(geo.attributes.position,from).applyMatrix4(node.matrixWorld));
      near(new T.Vector3().fromBufferAttribute(normal,to),new T.Vector3().fromBufferAttribute(geo.attributes.normal,from).applyNormalMatrix(basis),3e-5);
    }
  });
  assert.equal(index.count,cursor);
  assert.equal(groups.reduce((n,g)=>n+g.count,0),cursor);
}

let releases=0;
const parity={};
for(const code of ['02','05','10','24']){
  parity[code]={};
  const source=await model(join(fixture,`Art/Heraldry/${code}/${code}.glb`));
  source.updateMatrixWorld(true);
  const ship=await model(join(root,`Art/Shipyard/Web/${code}.glb`));
  const hull=ship.getObjectByName('Bow').children[0].material;
  yard.parts.metal={base:new T.Texture(),normal:new T.Texture(),orm:new T.Texture()};
  yard.finish(hull,'metal',true);hull.userData.finished='metal';
  const other=ship.clone(true), lengths=ship.children.map(o=>o.children.length);
  const first=attachCrest(ship,+code);
  assert.equal(typeof first.dispose,'function');
  const initial=item(ship,'Bow');
  attachCrest(ship,+code);
  assert.equal(item(ship,'Bow'),initial);
  attachCrest(other,+code);
  for(const side of names){
    const parent=ship.getObjectByName(side),a=item(ship,side),b=item(other,side);
    assert.equal(parent.parent,ship);
    assert.equal(a.parent,parent);
    assert.ok(a.isMesh && a.castShadow && a.receiveShadow);
    assert.notEqual(a,b);
    assert.equal(a.geometry,b.geometry);
    assert.equal(a.material[0],b.material[0]);
    compare(a,source,side);
    assert.equal(a.geometry.groups.length,code==='05' && side==='Bow'?2:1);
    const geo=a.geometry;
    parity[code][side]={
      xyz:[...geo.attributes.position.array],normals:[...geo.attributes.normal.array].map(n=>n/32767),
      indices:[...geo.index.array],groups:geo.groups.map(({count})=>count),
      pbr:a.material.map(m=>[...m.color,m.metalness,m.roughness]),
    };
    parent.position.set(3,7,13);parent.rotation.y=.17;ship.updateMatrixWorld(true);
    assert.ok(a.matrixWorld.equals(parent.matrixWorld));
    assert.ok(!b.matrixWorld.equals(a.matrixWorld));
    a.geometry.addEventListener('dispose',()=>releases++);
  }
  first.dispose();first.dispose();
  assert.deepEqual(ship.children.map(o=>o.children.length),lengths);
  assert.ok(item(other,'Bow'));
  attachCrest(ship,+code);first.dispose();
  assert.equal(item(ship,'Bow').geometry,initial.geometry);
  const replacement=attachCrest(ship,+code===2?5:2);
  assert.notEqual(item(ship,'Bow').geometry,item(other,'Bow').geometry);
  replacement.dispose();
  assert.deepEqual(ship.children.map(o=>o.children.length),lengths);
  detachCrest(ship);detachCrest(other);
  assert.equal(releases,0);
  console.log(code,'matched GLTFLoader vertices, normals, PBR, roots, breakup, reuse');
}
clearCrestCache();clearCrestCache();
assert.equal(releases,8);
writeFileSync(join(fixture,'web.json'),JSON.stringify(parity));
