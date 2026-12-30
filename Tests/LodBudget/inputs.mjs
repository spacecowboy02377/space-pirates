// Local CPU-only inputs. No browser, WebGL context, network, bundle or simulation build.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFileSync,readdirSync} from 'node:fs';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import * as T from '../../Playtest/node_modules/three/build/three.module.js';
import {GLTFLoader} from '../../Playtest/node_modules/three/examples/jsm/loaders/GLTFLoader.js';
import {readTape} from '../FleetPerf/tape.mjs';
import {assertMatch} from '../FleetPerf/metrics.mjs';
const {PNG}=createRequire(import.meta.url)('../../Playtest/node_modules/playwright-core/lib/utilsBundle.js');
export {T};
export const root=fileURLToPath(new URL('../../',import.meta.url));
export const out=join(root,'Evidence/LodBudget');
export const sha=b=>createHash('sha256').update(b).digest('hex');
export const read=(...path)=>readFileSync(join(root,...path));
export const source=(kind,name)=>read('Playtest/QA-LOD-'+kind,name).toString();
export const capture=(kind,name)=>read('Evidence/FleetPerf/I-match-'+kind,name);
export const reports=Object.fromEntries(['detail','fleet'].map(k=>[k,JSON.parse(capture(k,'result.json'))]));
assertMatch(reports.detail,reports.fleet);
assert.equal(T.REVISION,'174');
const dir=kind=>join(root,'Playtest/QA-LOD-'+kind);
assert.deepEqual(readdirSync(dir('Detail')).sort(),readdirSync(dir('Fleet')).sort());
for(const name of readdirSync(dir('Detail')))assert.equal(source('Detail',name).replace('load(progress,{lod:false})','load(progress,{lod:true})'),source('Fleet',name),name);
for(const [k,r] of Object.entries(reports)){
 assert.equal(sha(capture(k,'replay.tsv.gz')),r.tapeSHA);assert.deepEqual([...r.errors,...r.warnings],[]);
 const code=capture(k,'flight.original.js');assert.equal(sha(code),r.bundleSHA);
 const crests=JSON.parse(source('Fleet','crests.js').replace(/^export default /,'').replace(/;\s*$/,''));
 for(const crest of Object.values(crests))assert(code.includes(crest),'Wrong frozen crest kit');
}
export const tape=Object.fromEntries(Object.entries(readTape(join(root,'Evidence/FleetPerf/I-match-fleet/replay.tsv.gz'))).map(([k,v])=>[k,v.map(s=>JSON.parse(s))]));
export function asset(path){
 const b=read('Evidence/Builds/Stage-I/Flight',path),digest=sha(b);
 assert.equal(digest,reports.fleet.hashes[path],path);
 if(!path.startsWith('hull/lod/'))assert.equal(digest,reports.detail.hashes[path],path);
 return b;
}
export const codes=['02','05','10','24'];
export const keys=codes.concat(codes.map(c=>'lod/'+c));
export const maps=['map','normalMap','roughnessMap','metalnessMap','aoMap','emissiveMap'];
export const allMaps=m=>maps.map(k=>m[k]).filter(Boolean);
export function meshes(root){const a=[];root.traverse(o=>{if(o.isMesh)a.push(o)});return a;}
export function rgbaBytes(t){
 assert(t.image.width>0&&t.image.height>0&&t.format===T.RGBAFormat&&t.type===T.UnsignedByteType);
 let {width:w,height:h}=t.image,base=w*h*4,total=base;
 if(t.generateMipmaps)while(w>1||h>1){w=Math.max(1,w>>1);h=Math.max(1,h>>1);total+=4*w*h;}
 return {base,total};
}
// Use Three's installed key function, not a sampler-only approximation. The other half is Source identity.
const texturesJS=read('Playtest/node_modules/three/src/renderers/webgl/WebGLTextures.js').toString();
const fn=texturesJS.match(/function getTextureCacheKey\( texture \) \{[\s\S]*?\n\t\}/);
assert(fn);export const cacheKey=Function('return ('+fn[0]+')')();
export const allocation=t=>t.source.uuid+'|'+cacheKey(t);
const decoded=new Map();
function image(name){
 if(!decoded.has(name)){
  const img=PNG.sync.read(asset('surface/'+name+'.png'));
  if(name.endsWith('_M')){ // packed(): browser Canvas readback is not under test.
   const p=img.data;for(let j=0;j<p.length;j+=4){const metal=p[j];p[j]=p[j+1];p[j+1]=255-p[j+3];p[j+2]=metal;p[j+3]=255;}
  }
  decoded.set(name,img);
 }
 const t=name.endsWith('_M')?new T.CanvasTexture(decoded.get(name)):new T.Texture(decoded.get(name));
 if(!name.includes('_'))t.colorSpace=T.SRGBColorSpace;
 t.wrapS=t.wrapT=T.RepeatWrapping;t.anisotropy=4;t.needsUpdate=true;return t;
}
// Use the frozen Shipyard (also for the private source). Substitute local I/O for the browser load block only.
const privatePath=join(out,'private/assets.js');
export function candidate(){return readFileSync(privatePath,'utf8');}
const dataURL=s=>'data:text/javascript;base64,'+Buffer.from(s).toString('base64');
const resolve=(s,base)=>s.replace(/from '([^']+)'/g,(_,p)=>{
 const url=p==='three'?new URL('../../Playtest/node_modules/three/build/three.module.js',import.meta.url):p.startsWith('three/')?new URL('../../Playtest/node_modules/'+p,import.meta.url):new URL(p,base);
 return `from '${url.href}'`;
});
const frozen=new URL('../../Playtest/QA-LOD-Fleet/',import.meta.url);
// Tools/Heraldry/catalog.mjs normally forwards to the mutable game; pin the exact four bundled literals.
const heraldry=dataURL(resolve(source('Fleet','heraldry.js').replace('../../Tools/Heraldry/catalog.mjs','./crests.js'),frozen));
const ships=resolve(source('Fleet','ships.js'),frozen).replace(new URL('heraldry.js',frozen).href,heraldry);
export const {Vessel,Debris}=await import(dataURL(ships));
const stage=resolve(source('Fleet','stage.js'),frozen).replace(new URL('ships.js',frozen).href,dataURL(ships));
export const {Ocean}=await import(dataURL(stage));
const glb=new GLTFLoader();
glb.register(parser=>{
 parser.loadImageSource=async i=>{
  const def=parser.json.images[i];assert.equal(def.mimeType,'image/png');
  const bytes=await parser.getDependency('bufferView',def.bufferView);
  const t=new T.Texture(PNG.sync.read(Buffer.from(bytes)));t.needsUpdate=true;return t;
 };
 return {name:'CPU_local_png'};
});
export async function load(kind){
 const text=kind==='private'?candidate():source(kind==='fleet'?'Fleet':'Detail','assets.js');
 const a=text.indexOf('  await Promise.all(['),b=text.indexOf('  for(const m of [...Object.values(this.models),...lods.values()])');assert(a>0&&b>a);
 const body=text.slice(0,a)+'  await notify(this,lods);\n'+text.slice(b);
 const {Shipyard}=await import(dataURL(resolve(body,frozen)));
 const yard=new Shipyard(null);
 await yard.load(async (y,lods)=>{
  for(const f of ['cloth','metal','gold','wood','glass'])y.parts[f]={base:image(f),normal:image(f+'_N'),orm:image(f+'_M')};
  for(const name of ['robot','cabin','deck'])y[name]=JSON.parse(asset(`hull/${name}.json`));
  for(const id of [...(kind==='detail'?codes:keys),'Captain','Officer','Crew']){
   const bytes=asset('hull/'+id+'.glb');
   const {scene,parser}=await glb.parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'');
   assert.equal(new Set(meshes(scene).map(m=>m.material.map).filter(Boolean)).size,parser.json.images?.length??0,id);
   if(id.startsWith('lod/'))lods.set(id,scene);else y.models[id]=scene;
  }
 },{lod:kind!=='detail'});
 return yard;
}
export const model=(yard,k)=>yard.models[k]??yard.lods.get(k);
export function geometryDigest(g){
 const h=createHash('sha256');for(const [k,a] of Object.entries({...g.attributes,index:g.index})){
  h.update(k+':'+a.array.constructor.name+':'+a.itemSize+':'+a.normalized+':'+a.count);h.update(a.array);
 }return h.digest('hex');
}
