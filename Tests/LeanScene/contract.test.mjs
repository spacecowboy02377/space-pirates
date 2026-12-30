// Run with LEAN_BASE=1 for the stock traversal (expected budget failure).
import assert from 'node:assert/strict';
import test from 'node:test';
import {createRequire} from 'node:module';
import {readFileSync} from 'node:fs';
import {join} from 'node:path';
import {gunzipSync} from 'node:zlib';
import {root,local} from '../FleetPerf/site.mjs';
import {stage} from './inputs.mjs';
import {applyProposal,sourceFile} from './candidate.mjs';

const src=local(root,'Playtest/src'),source=readFileSync(sourceFile,'utf8');
const stock=process.env.LEAN_BASE==='1';
const code=stock?source:applyProposal(source);
const load=createRequire(join(root,'Playtest/package.json'));
const {outputFiles}=await load('esbuild').build({stdin:{contents:code+`\nexport {T};export {GLTFLoader} from 'three/examples/jsm/loaders/GLTFLoader.js';`,resolveDir:src},
  bundle:true,write:false,platform:'node',format:'cjs'});
const lib={exports:{}};new Function('module','exports','require',outputFiles[0].text)(lib,lib.exports,load);
const {T,Vessel,Debris,GLTFLoader}=lib.exports;
const lines=gunzipSync(readFileSync(join(root,'Evidence/FleetPerf/I-match-fleet/replay.tsv.gz'))).toString().trim().split('\n');
const replay=lines.filter(s=>s.startsWith('packed\t')).map(s=>JSON.parse(s.split('\t')[1]).world);
const world=replay[76];
const glb=new GLTFLoader().register(()=>({name:'cpuTransformsOnly',loadTexture:async()=>new T.Texture()}));
const templates={};
for(const prefix of ['', 'lod/'])for(const id of ['02','05','10','24']){
  const key=prefix+id,raw=readFileSync(local(stage,'Flight/hull/'+key+'.glb'));
  templates[key]=(await glb.parseAsync(raw.buffer.slice(raw.byteOffset,raw.byteOffset+raw.byteLength),'')).scene;
}
const yard={clone:key=>templates[key].clone(true),hasLOD:()=>true};
const fixture=()=>{
  const scene=new T.Scene(),boats=world.ships.map((s,i)=>new Vessel(scene,yard,s,i>=4));
  return {scene,boats};
};

test('A damage refresh must not walk every draw mesh before scene render',()=>{
  const {boats}=fixture();
  let visits=0;
  for(const b of boats){
    b.model.traverse(node=>{if(node.isMesh){const orig=node.updateMatrix;node.updateMatrix=function(){visits++;return orig.call(this);};}});
    for(const w of [world,world,replay[77]])b.damage.update(w,b.id);
  }
  assert.equal(visits,0,'full mesh matrix compositions outside the renderer');
});

test('Live pivot coordinates and inverse stay current before draw, held tick, handoff, repair and clear',()=>{
  const {scene,boats}=fixture(),fx=new Debris(scene,new T.Group());
  const fleet=new Map(boats.map(b=>[b.id,b]));let checks=0,workers=0,handOffs=0;
  for(const distance of [40,360,180]){
    for(const b of boats){
      const prior=b.model;b.frame(world,1/60,false,false,false,distance);if(b.model!==prior)handOffs++;
    }
    for(const angle of [0.11,-.43,.25]){
      for(const b of boats){
        b.root.rotation.set(angle,-angle,.21);b.root.position.x+=.7;
        for(const i of [5,6])b.sections[i].rotation.set(angle*i*.2,.052,-.29);
        b.damage.update(world,b.id);
      }
      fx.sync(world,world.ships[0],{room:1},fleet,null);
      for(const h of world.holes.filter(h=>h.zone>=5)){
        const b=fleet.get(h.ship),part=b.sections[h.zone],anchor=b.damage.anchor.get(h.id);
        assert(anchor);const prior=part.matrixWorld.clone();
        const expected=b.root.worldToLocal(part.localToWorld(anchor.clone()));
        assert(prior.equals(part.matrixWorld),'stale sail pivot');
        assert(b.damage.inverse.equals(b.root.matrixWorld.clone().invert()),'stale vessel inverse');
        const item=fx.scars.get(h.id);assert(item.position.distanceTo(expected)<1e-6,'displaced tear');
        if(h.done||h.worker){assert(item.visible&&item.userData.drone.visible);workers++;}
        checks++;
      }
    }
  }
  for(const b of boats){b.damage.update(replay[0],b.id);assert.equal(b.damage.anchor.size,0);assert(b.damage.holes.flat().every(v=>v.w===0));b.dispose();}
  assert(checks>0&&workers>0&&handOffs>0);console.log({checks,workers,handOffs});
});
