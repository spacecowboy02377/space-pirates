// Build from a checksum-verified, private subset of the developer kit.
// Only the two changed client modules are rolled back between builds.
import {build,version} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {readFileSync} from 'node:fs';
import {join,resolve,basename} from 'node:path';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';

const root=resolve(process.argv[2]),working=join(root,'Playtest');
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const json=file=>JSON.parse(readFileSync(file,'utf8'));
const lock=json(join(working,'package-lock.json')).packages;
assert.equal(version,lock['node_modules/esbuild'].version);
assert.equal(json(join(working,'node_modules/three/package.json')).version,lock['node_modules/three'].version);
const portraits={};
for(const code of ['02','05','10','24']){
  const p=join(root,'Unity/Assets/Resources/HullPortraits',code+'.png');
  portraits[code]='data:image/png;base64,'+readFileSync(p).toString('base64');
}
const defs=JSON.stringify(portraits);
async function inventory(minify){
  const result=await build({define:{__HULL_PORTRAITS__:defs},absWorkingDir:working,
    entryPoints:['src/flight.js','src/pcm.js'],bundle:true,format:'esm',platform:'browser',
    target:'chrome110',minify,outdir:join(root,'out'),metafile:true,legalComments:'eof',write:false});
  const output=Object.fromEntries(result.outputFiles.map(o=>[basename(o.path),sha(o.contents)]));
  assert.deepEqual(Object.keys(output).sort(),['flight.js','pcm.js']);
  const graph={};
  for(const [file,record] of Object.entries(result.metafile.inputs)){
    const virtual=file==='<define:__HULL_PORTRAITS__>';
    assert(virtual||file.startsWith('src/')||file.startsWith('node_modules/three/')||
      ['../Art/Anchors/fleet.json','../Tools/Heraldry/catalog.mjs'].includes(file),file);
    const bytes=virtual?Buffer.from(defs):readFileSync(join(working,file));
    if(!virtual)assert.equal(bytes.length,record.bytes,file);
    graph[file]={sha256:sha(bytes),imports:record.imports};
  }
  return {graph,output};
}
const a=await inventory(true),b=await inventory(false);
assert.deepEqual(a.graph,b.graph);
console.log(JSON.stringify({graph:a.graph,retail:a.output,readable:b.output,esbuild:version}));
