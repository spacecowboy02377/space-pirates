import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
import {existsSync,readFileSync,realpathSync} from 'node:fs';
import {join,relative,resolve,isAbsolute,sep} from 'node:path';
import {fileURLToPath} from 'node:url';

export const root=fileURLToPath(new URL('../../',import.meta.url));
export const here=join(root,'Tests/FleetPerf');
export const evidence=join(root,'Evidence/FleetPerf');
const play=join(root,'Playtest');
const load=createRequire(join(play,'package.json'));
export const chromium=load('playwright-core').chromium;
export const sha=bytes=>createHash('sha256').update(bytes).digest('hex');

export function inside(dir,name) {
  const path=resolve(dir,name), rel=relative(dir,path);
  assert(!isAbsolute(rel)&&rel!=='..'&&!rel.startsWith('..'+sep),'Path outside local input: '+name);
  return path;
}
export function local(dir,name) {
  return inside(realpathSync(dir),realpathSync(inside(dir,name)));
}

export function instrument(source) {
  // Match only the Flight loop. Three also contains a renderer.requestAnimationFrame method.
  const raf=/(?<![.\w$])requestAnimationFrame\(\s*([\w$]+)\s*\)/g;
  const ocean=/new\s+[\w$]+\(\s*[\w$]+\(["']sky["']\)\s*,\s*[\w$]+\(["']scope["']\)\s*,\s*[\w$]+\s*\)/g;
  const socket=/new\s+WebSocket\(/g;
  const frames=[...source.matchAll(raf)];
  assert(frames.length===2&&frames[0][1]===frames[1][1],'Unrecognised Flight animation loop; do not time an idle page');
  assert.equal(source.match(ocean)?.length,1,'No unique Ocean constructor');
  assert.equal(source.match(socket)?.length,1,'No unique local UI transport');
  return source.replace(raf,'globalThis.__fleetFrame($1)')
    .replace(ocean,s=>`(globalThis.__fleetOcean=${s})`)
    .replace(socket,'new globalThis.__fleetSocket(');
}

function triangleCount(bytes) {
  assert.equal(bytes.subarray(0,4).toString(),'glTF');
  const doc=JSON.parse(bytes.subarray(20,20+bytes.readUInt32LE(12)).toString());
  return doc.meshes.flatMap(m=>m.primitives).reduce((n,p)=>{
    assert.equal(p.mode??4,4,'Expected GLB triangles');
    return n+doc.accessors[p.indices??p.attributes.POSITION].count/3;
  },0);
}

export async function prepare(stage,source) {
  const base=local(root,stage);
  const site=existsSync(join(base,'Flight','index.html'))?local(base,'Flight'):base;
  const src=source?local(root,source):null;
  let original;
  if(src) {
    // A frozen JS-only copy may be outside Playtest/src; root-relative art imports
    // still resolve against this game, not against the evidence directory.
    const bundle=await load('esbuild').build({absWorkingDir:play,entryPoints:[local(src,'flight.js')],
      nodePaths:[join(play,'node_modules')],bundle:true,write:false,format:'esm',platform:'browser',
      target:'chrome110',minify:true,legalComments:'eof',plugins:[{name:'local-art',setup(build) {
        build.onResolve({filter:/^\.\.\/\.\.\/(Art|Tools)\//},args=>({path:local(root,args.path.slice(6))}));
      }}]});
    original=bundle.outputFiles[0].text;
  } else original=readFileSync(local(site,'flight.js'),'utf8');
  const full={};
  for(const id of ['02','05','10','24']) full[Number(id)]=triangleCount(readFileSync(local(site,'hull/'+id+'.glb')));
  return {root:site,src,original,probe:instrument(original),full};
}

export async function routeLocal(context,site,tape,alias,errors) {
  const hashes={};
  const routes=new Map();
  if(alias) {
    assert(site.src&&alias.includes('{id}')&&alias.endsWith('.glb'),'--lod-path requires --source and a {id}.glb path');
    for(const id of ['02','05','10','24']) {
      const name=alias.replace('{id}',id);
      assert(name!==`hull/${id}.glb`,'Never replace a full mesh');
      routes.set(name,local(root,`Art/ShipLOD/Web/${id}.glb`));
    }
  }
  await context.route('**/*',async route=>{
    try {
      const url=new URL(route.request().url());
      assert.equal(url.origin,'https://fleet.invalid','external request blocked');
      const name=decodeURIComponent(url.pathname.slice(1))||'index.html';
      assert(/^[a-zA-Z0-9_./-]+$/.test(name));
      if(name==='flight.js') return await route.fulfill({contentType:'application/javascript',body:site.probe});
      if(name==='replay.tsv.gz') return await route.fulfill({contentType:'application/octet-stream',path:tape});
      const dir=site.src && ['index.html','style.css','mark.svg'].includes(name) && existsSync(join(site.src,name))?site.src:site.root;
      const file=routes.get(name)??local(dir,name);
      hashes[name]=sha(readFileSync(file));
      await route.fulfill({path:file});
    } catch(e) {
      errors.push(`${route.request().url()}: ${e.message}`);
      await route.abort().catch(()=>{});
    }
  });
  return hashes;
}
