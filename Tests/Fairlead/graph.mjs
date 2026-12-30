// Rebuild twice from the installed dependency tree, once with just the old art.
// esbuild chooses short symbols by input character frequency. Compare readable
// output after restoring the art literals as well as verifying both retail files.
import {build} from '../../Playtest/node_modules/esbuild/lib/main.js';
import {readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join,resolve,basename,relative} from 'node:path';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';

const root=process.argv[3]?resolve(process.argv[3]):fileURLToPath(new URL('../../',import.meta.url));
const working=join(root,'Playtest');
const out=resolve(process.argv[2]);
const sha=data=>createHash('sha256').update(data).digest('hex');
async function inventory(key,minify){
  const prior=key==='prior';
  const portraits={};
  for(const id of ['02','05','10','24']){
    const file=join(prior?out:root,'Unity/Assets/Resources/HullPortraits',id+'.png');
    portraits[id]='data:image/png;base64,'+readFileSync(file).toString('base64');
  }
  const asset=join(prior?out:root,'Playtest/src/crests.js');
  const plugin={name:'review-old-art',setup(b){
    b.onLoad({filter:/[\\/]crests\.js$/},({path})=>{
      assert.equal(relative(working,path).replaceAll('\\','/'),'src/crests.js');
      return {contents:readFileSync(asset),loader:'js'};
    });
  }};
  const defs=JSON.stringify(portraits);
  const result=await build({define:{__HULL_PORTRAITS__:defs},
    absWorkingDir:working,entryPoints:['src/flight.js','src/pcm.js'],bundle:true,
    format:'esm',platform:'browser',target:'chrome110',minify,outdir:out,
    metafile:true,legalComments:'eof',write:false,plugins:prior?[plugin]:[]});
  assert.equal(result.outputFiles.length,2);
  for(const item of result.outputFiles){
    const name=basename(item.path);
    if(minify){
      assert.equal(sha(item.contents),sha(readFileSync(join(out,key+'-'+name))),key+' '+name+' ZIP differs from rebuild');
    } else {
      writeFileSync(join(out,key+'-full-'+name),item.contents,{flag:'wx'});
    }
  }
  const graph={};
  for(const [name,item] of Object.entries(result.metafile.inputs)){
    const virtual=name==='<define:__HULL_PORTRAITS__>';
    assert.ok(virtual || name.startsWith('src/') || name.startsWith('node_modules/three/') || ['../Tools/Heraldry/catalog.mjs','../Art/Anchors/fleet.json'].includes(name),name);
    const bytes=virtual?Buffer.from(defs):readFileSync(name==='src/crests.js'?asset:join(working,name));
    if(!virtual)assert.equal(bytes.length,item.bytes);
    graph[name]={sha256:sha(bytes),imports:item.imports};
  }
  return graph;
}
const prior=await inventory('prior',true);
const current=await inventory('current',true);
assert.deepEqual(prior,await inventory('prior',false));
assert.deepEqual(current,await inventory('current',false));
const paths=Object.keys(current).sort();
assert.deepEqual(paths,Object.keys(prior).sort());
const art=paths.filter(p=>prior[p].sha256!==current[p].sha256);
assert.deepEqual(art,['<define:__HULL_PORTRAITS__>','src/crests.js']);
for(const p of paths)assert.deepEqual(prior[p].imports,current[p].imports,p);
const third=paths.filter(p=>p.startsWith('node_modules/'));
console.log(JSON.stringify({modules:paths.length,dependencies:third,art,current}));
