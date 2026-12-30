// Build full archive Flight twice entirely in memory; leave source and staging alone.
import {createRequire} from 'node:module';
import {execFileSync} from 'node:child_process';
import {dirname,join,resolve,basename} from 'node:path';
import {readFileSync,cpSync,mkdtempSync,rmSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {out,frozen,sha,save} from './lab.mjs';
const here=dirname(fileURLToPath(import.meta.url)),root=resolve(here,'../..');
const build=createRequire(join(root,'Playtest/package.json'))('esbuild').build;
const manifest=JSON.parse(readFileSync(join(out,'inputs.json'),'utf8'));
const portraits=Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+readFileSync(join(frozen,`Unity/Assets/Resources/HullPortraits/${id}.png`)).toString('base64')]));
const folder=mkdtempSync(join(out,'scratch/pack-')),report={};
try{
  const play=join(folder,'Playtest');for(const sub of ['Playtest','Art','Tools'])cpSync(join(frozen,sub),join(folder,sub),{recursive:true});
  for(const variant of ['stock','both']){
    if(variant==='both')execFileSync('git',['apply','--no-index',join(here,'both.diff')],{cwd:folder});
    const {outputFiles}=await build({absWorkingDir:play,nodePaths:[join(root,'Playtest/node_modules')],platform:'browser',target:'chrome110',minify:true,bundle:true,write:false,format:'esm',legalComments:'eof',entryPoints:['src/flight.js','src/pcm.js'],outdir:folder,define:{__HULL_PORTRAITS__:JSON.stringify(portraits)}});
    const data=report[variant]={};
    for(const file of outputFiles){const name=basename(file.path);data[name]={sha256:sha(file.contents),bytes:file.contents.length};
      assert.equal(data[name].sha256===manifest.files['Flight/'+name],variant==='stock'||name==='pcm.js');}
    data.changed=Object.keys(manifest.files).filter(k=>k.startsWith('Playtest/')&&sha(readFileSync(join(folder,k)))!==manifest.files[k]).sort();
    assert.deepEqual(data.changed,variant==='stock'?[]:['Playtest/src/motion.js','Playtest/src/optics.js']);
  }
  report.patch=sha(readFileSync(join(here,'both.diff')));report.growth=report.both['flight.js'].bytes-report.stock['flight.js'].bytes;
  save(join(out,'build.json'),report);console.log(report);
}finally{rmSync(folder,{recursive:true,force:true});}
