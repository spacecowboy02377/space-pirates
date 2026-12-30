// Run the source Damage class on GLTFLoader's live buffers, with no DOM/GL context.
import {readFileSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';

const [out, near, far] = process.argv.slice(2);
const modules = fileURLToPath(new URL('../../Playtest/node_modules/', import.meta.url));
const require = createRequire(import.meta.url);
const esbuild = require(join(modules,'esbuild'));
const source = join(out,'source/Playtest/src');
const {outputFiles} = await esbuild.build({
  stdin: { contents: readFileSync(join(source,'ships.js'),'utf8') + `
    export {Damage as DamageProbe, names as rootNames};
    export {Shipyard} from './assets.js';
    export * as THREE from 'three';
    export {GLTFLoader} from 'three/examples/jsm/loaders/GLTFLoader.js';`,
    resolveDir: source, sourcefile:'ships.js' },
  nodePaths:[modules], bundle:true, write:false, platform:'node', format:'cjs'
});
const lib = {exports:{}};
new Function('module','exports','require', outputFiles[0].text)(lib,lib.exports,require);
const {DamageProbe,rootNames,THREE:T,GLTFLoader,Vessel,Shipyard} = lib.exports;
const tape = JSON.parse(readFileSync(join(out,'hits.json'))).tape;

// Fail closed if the actual discard function no longer matches the CPU evaluator.
function puncture(mesh) {
  const shader={uniforms:{}, vertexShader:'#include <project_vertex>', fragmentShader:'#include <color_fragment>'};
  assert.equal(mesh.material.side, T.FrontSide);
  mesh.material.onBeforeCompile(shader);
  const flat=s=>s.replace(/\s+/g,'');
  // The installed varying is now in the sheet's own coordinates: neither a
  // bank pose nor an inverse ship uniform may move it off the pinned rim.
  assert(flat(shader.vertexShader).includes('varyingvec3hullLocal;'));
  assert.deepEqual(flat(shader.vertexShader).match(/hullLocal=[^;]+;/g), ['hullLocal=position;']);
  assert(!('invShip' in shader.uniforms));
  assert(flat(shader.fragmentShader).includes(flat(`vec4 h=puncture[j];if(h.w<.01)break;
    float ragged=.12*sin(hullLocal.x*8.5)*cos(hullLocal.y*13.)+.072*sin(hullLocal.z*15.2);
    float d=length(hullLocal-h.xyz)+ragged-h.w;if(d<0.)discard;`)), 'Update CPU shader evaluator');
  assert.equal(shader.uniforms.puncture.value.length,8);
  return shader.uniforms.puncture.value;
}

function vectors(attr) {
  const a=attr.array, n=attr.itemSize;
  return Array.from({length:attr.count},(_,i)=>Array.from(a.subarray(n*i,n*(i+1))));
}

async function sample(path,trials,templates,level) {
  const data=readFileSync(path);
  const loader=new GLTFLoader();
  // Ignore png decoding only. No edits to the supplied GLB, scene, UVs or indices.
  loader.register(()=>({name:'offlineTexture',loadTexture:async()=>new T.Texture()}));
  const {scene}=await loader.parseAsync(data.buffer.slice(data.byteOffset,data.byteOffset+data.byteLength),'');
  templates[level]=scene.clone(true);
  const root=new T.Group(); root.add(scene);root.updateMatrixWorld(true);
  const names=scene.children.map(m=>m.name);
  assert.deepEqual(names,rootNames);
  const sections=names.map(name=>scene.getObjectByName(name));
  const damage=new DamageProbe(root,sections);
  const panels=[], uniforms=[];
  scene.traverse(m=>{
    if(!m.isMesh || !m.name.startsWith('Curtain_'))return;
    assert(m.matrixWorld.equals(new T.Matrix4()));
    assert([5,6].includes(sections.indexOf(m.parent)));
    const {position,uv}=m.geometry.attributes;
    panels.push({name:m.name,root:m.parent.name,p:vectors(position),uv:vectors(uv),f:Array.from(m.geometry.index.array)});
    uniforms.push({zone:sections.indexOf(m.parent),slots:puncture(m)});
  });
  const cuts={};
  for(const trial of trials){
    const h=trial.hole;
    damage.update({frame:trial.impact,holes:[h]},h.ship);
    const slot=uniforms.find(m=>m.zone===h.zone).slots[0];
    for(const m of uniforms){
      assert.equal(m.slots.filter(u=>u.w>=.01).length,+(m.zone===h.zone));
      if(m.zone===h.zone)assert(m.slots[0].equals(slot));
    }
    assert.equal(slot.w,.86+.044*h.loss);
    assert(damage.anchor.get(h.id).equals(new T.Vector3(slot.x,slot.y,slot.z)));
    cuts[trial.key]={anchor:[-slot.x,slot.y,slot.z],radius:slot.w};
    // Independent launches reuse simulation IDs: force an empty revision between hits.
    damage.update({frame:trial.impact+1,holes:[]},h.ship);
    assert(uniforms.every(m=>m.slots.every(u=>u.w===0)));
  }
  damage.dispose();
  return {names,panels,cuts};
}

// Exercise real handoff on a stationary remote hull, including both hysteresis
// boundaries and the near return. A new tier must bind this hit on its first frame.
function handoff(id,trials,templates,levels){
  const yard=new Shipyard();
  yard.models[id]=templates.near;
  yard.lods.set('lod/'+id,templates.far);
  const first=trials[0];
  const s={id:first.hole.ship,design:+id,p:first.target,f:first.bow,v:{x:0,y:0,z:0},mode:0,pitch:0,throttle:0};
  const boat=new Vessel(new T.Group(),yard,s,false), root=boat.root;
  for(const trial of trials){
    const h=trial.hole, w={frame:trial.impact,holes:[h]};
    for(const [range,level] of [[290,'near'],[291,'far'],[226,'far'],[225,'near']]){
      const eye=root.position.clone();eye.z-=range;
      boat.frame(w,0,false,false,false,range,eye);
      assert(boat.root===root && boat.distant===(level==='far'),`${trial.key} at ${range}m`);
      const expected=levels[level].cuts[trial.key];
      for(const [index,bank] of boat.damage.mesh.entries())for(const mesh of bank){
        assert.equal(mesh.geometry,templates[level].getObjectByName(mesh.name).geometry);
        const slots=puncture(mesh);
        assert.equal(slots.filter(u=>u.w>=.01).length,+(index===h.zone-5));
        if(index!==h.zone-5)continue;
        const slot=slots[0], actual=new T.Vector3(-slot.x,slot.y,slot.z);
        assert(actual.distanceTo(new T.Vector3(...expected.anchor))<1e-5 && Math.abs(slot.w-expected.radius)<1e-6,
               `${trial.key} ${level}: live uniform disagrees with independent static cut`);
      }
    }
    boat.frame({frame:w.frame+1,holes:[]},0,false,false,false,289);
    assert.equal(boat.damage.anchor.size,0);
    assert(boat.damage.holes.every(bank=>bank.every(slot=>slot.w===0)));
  }
  boat.dispose();
  return trials.length;
}

const swaps={};
for(const id of ['02','05','10','24']){
  const trials=tape.filter(t=>t.design===Number(id));
  const templates={},levels={};
  for(const [level,folder] of [['near',near],['far',far]]){
    const result=levels[level]=await sample(resolve(folder,id+'.glb'),trials,templates,level);
    writeFileSync(join(out,`${id}-${level}-glb.json`),JSON.stringify(result));
  }
  swaps[id]=handoff(id,trials,templates,levels);
}
writeFileSync(join(out,'handoff.json'),JSON.stringify({ranges:[290,291,226,225],tested:swaps},null,2));
