// Reconstruct Stage-L byte-for-byte before testing the source diff, never patch in place.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
import {mkdirSync,readFileSync,writeFileSync,rmSync,mkdtempSync,readdirSync,existsSync} from 'node:fs';
import {gzipSync,gunzipSync} from 'node:zlib';
import {createHash} from 'node:crypto';
const here=fileURLToPath(new URL('.',import.meta.url)),root=resolve(here,'../..');
const deps=join(root,'Playtest/node_modules'),area=join(root,'Evidence/Reembark');
const load=createRequire(join(root,'Playtest/package.json')), pack=join(area,'stage-src.json.gz');
const patch=join(here,'release-on-leave.diff');
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const originalSHA='d79d6c4c5d42334aead7dfdc858964bd4f518b1df8daf41fde5acff01ee329aa';
function freeze(){
  const files=[...readdirSync(join(root,'Playtest/src')).filter(f=>f.endsWith('.js')).map(f=>'Playtest/src/'+f),
    'Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs'];
  return Object.fromEntries(files.map(k=>[k,readFileSync(join(root,k),'utf8')]));
}
export function apply(original,onlyFreeze=false,listsOnly=false){
  assert.equal(sha(original),originalSHA,'Different stage');
  mkdirSync(area,{recursive:true});const temp=mkdtempSync(join(area,'compile-'));
  try{
    const files=existsSync(pack)?JSON.parse(gunzipSync(readFileSync(pack))):freeze();
    for(const [key,text] of Object.entries(files)){
      assert(/^(Playtest\/src\/[A-Za-z0-9_-]+\.js|Art\/Anchors\/fleet\.json|Tools\/Heraldry\/catalog\.mjs)$/.test(key));
      const path=join(temp,key);mkdirSync(resolve(path,'..'),{recursive:true});writeFileSync(path,text,{flag:'wx'});
    }
    const build=()=>load('esbuild').buildSync({absWorkingDir:join(temp,'Playtest'),entryPoints:['src/flight.js'],
      nodePaths:[deps],bundle:true,write:false,format:'esm',platform:'browser',target:'chrome110',minify:true,legalComments:'eof'}).outputFiles[0].text;
    assert.equal(sha(build()),originalSHA,'Unmodified reconstruction must equal Stage-L');
    if(!existsSync(pack))writeFileSync(pack,gzipSync(JSON.stringify(files)),{flag:'wx'});
    if(onlyFreeze)return original;
    const git=(...args)=>execFileSync('git',['apply','--whitespace=error','--include=Playtest/src/flight.js','--include=Playtest/src/stage.js',...args,patch],{cwd:temp,stdio:'inherit'});
    git('--check');git();
    if(listsOnly){
      // Reproduce the intermediate ablation that retained the last bound attributes.
      const path=join(temp,'Playtest/src/stage.js'),source=readFileSync(path,'utf8');
      const pair='this.r.renderLists.dispose();this.r.resetState();';
      assert.equal(source.split(pair).length,2);writeFileSync(path,source.replace(pair,'this.r.renderLists.dispose();'));
    }
    const code=build();assert.notEqual(sha(code),originalSHA);return code;
  }finally{rmSync(temp,{recursive:true,force:true,maxRetries:3});}
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  const js=readFileSync(join(root,'Evidence/Builds/Stage-L/Flight/flight.js'),'utf8');
  const output=apply(js,process.argv.includes('--freeze'),process.argv.includes('--lists-only'));
  console.log({sourceArchive:sha(readFileSync(pack)),base:sha(js),built:sha(output),ocean:output.match(/new [\w$]+\([\w$]+\("sky"\),[\w$]+\("scope"\),[\w$]+\)/g),foley:output.match(/[\w$]+=new [\w$]+\([\w$]+,[\w$]+=>[\w$]+\.message\([\w$]+\)\)/g)});
}
