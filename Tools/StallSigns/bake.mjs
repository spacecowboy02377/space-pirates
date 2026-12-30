// Bake the exact flat-shaded Flight die for HDRP without a new Resources asset.
// node Tools/StallSigns/bake.mjs [--check]
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync} from 'node:fs';
import {deflateRawSync} from 'node:zlib';
import {Group} from '../../Playtest/node_modules/three/build/three.module.js';
import {attachStallSigns} from '../../Playtest/src/stall-signs.js';

const group=new Group(),kit=attachStallSigns(group);
const {geometry:geo,material}=group.children[0],{position,color}=geo.attributes;
const areas=geo.groups.slice(0,2).map(({materialIndex:i,count})=>{
  const m=material[i];
  return {count,pbr:[...m.color,...m.emissive.clone().multiplyScalar(m.emissiveIntensity),m.metalness,1-m.roughness]};
});
// HDRP/Lit has no vertex emission. Make one submesh per distinct lamp colour.
for(let i=geo.groups[2].start;i<position.count;){
  const lamp=Array.from(color.array.subarray(i*3,i*3+3));
  let end=i+1;
  while(end<position.count&&lamp.every((x,j)=>x===color.array[end*3+j]))end++;
  areas.push({count:end-i,pbr:[0,0,0,...lamp,1,.18]});i=end;
}
assert.equal(areas.length,5);assert.ok(position.count<65535);
const bytes=Buffer.alloc(3+areas.length*34+position.count*6);
let offset=bytes.writeUInt16LE(position.count,0);offset=bytes.writeUInt8(areas.length,offset);
for(const {count,pbr} of areas){
  assert.equal(count%3,0);offset=bytes.writeUInt16LE(count,offset);
  for(const value of pbr)offset=bytes.writeFloatLE(value,offset);
}
for(const p of position.array)offset=bytes.writeInt16LE(Math.round(p*1000),offset);
assert.equal(offset,bytes.length);kit.dispose();
const packed=deflateRawSync(bytes,{level:9}).toString('base64').match(/.{1,116}/g).join('\n');
const path=new URL('../../Unity/Assets/Scripts/Art/StallSigns.cs',import.meta.url);
const current=readFileSync(path,'utf8');
const token=/const string Die = @"[^"]*";/;
assert.ok(token.test(current));
const next=current.replace(token,`const string Die = @"\n${packed}\n";`);
if(process.argv.includes('--check'))assert.ok(next===current,'Rebake the trade seals with node Tools/StallSigns/bake.mjs');
else if(next!==current)writeFileSync(path,next);
console.log(`${position.count/3} faces, ${areas.length} finishes, ${packed.length} encoded bytes`);
