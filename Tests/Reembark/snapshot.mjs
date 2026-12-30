// Only private copies. Never run the staging script or restore from a package feed.
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {copyFileSync,mkdirSync,readFileSync,readdirSync,writeFileSync,realpathSync} from 'node:fs';
import {createRequire} from 'node:module';
import {basename,dirname,join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {gzipSync,gunzipSync} from 'node:zlib';
const here=fileURLToPath(new URL('.',import.meta.url)),root=resolve(here,'../..');
const q=join(root,'Evidence/Builds/Stage-Q'),play=join(root,'Playtest');
const dep=createRequire(join(play,'package.json'));
export const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
export const pinned={manifest:'240845e1e179c1ef294e7538e7b8bd7561a2925670dec684b00c7502eb1c3dc9',
  dll:'517f1a9b0b87c5687cf352f8f2f92c0e634960a7446b292d8b057ff9fc3b4431',
  bundle:'52f762c773433b3fdfd2415bf102eff321f494e371ddd6c9c58595d12ef6fe62'};
const hash=path=>sha(readFileSync(path));
function put(file,bytes){mkdirSync(dirname(file),{recursive:true});writeFileSync(file,bytes,{flag:'wx'});}
const portraits=['02','05','10','24'].map(id=>`Unity/Assets/Resources/HullPortraits/${id}.png`);
export function inputs(){
  const files=['Art/Anchors/fleet.json','Tools/Heraldry/catalog.mjs','Art/Insignia/SolarCutthroats.ico','Playtest/Host/Cutthroats.csproj','Playtest/build.mjs',...portraits];
  for(const dir of ['Playtest/src','Playtest/Host',...['Simulation','Session','Network'].map(n=>'Unity/Assets/Scripts/'+n)]){
    const match=dir==='Playtest/src'?/\.(?:js|html|css)$/:/\.cs$/;
    for(const f of readdirSync(join(root,dir)).sort())if(match.test(f)&&f!=='ProximityVoice.cs')files.push(dir+'/'+f);
  }
  return Object.fromEntries(files.map(f=>[f,hash(join(root,f))]));
}
function frozen(label){
  assert(/^[a-zA-Z0-9_-]+$/.test(label));
  const dir=join(root,'Evidence/Reembark',label),r=JSON.parse(readFileSync(join(dir,'result.json')));
  assert(r.variant==='source'&&!r.target.candidate&&r.closed);assert.equal(r.inputHash,r.target.bundleHash);
  const bytes=readFileSync(join(dir,'source.json.gz'));assert.equal(sha(bytes),r.target.archive);
  const archive=JSON.parse(gunzipSync(bytes));
  assert.deepEqual(Object.keys(archive),Object.keys(r.target.inputs));
  const known=inputs();for(const k of Object.keys(archive))assert(Object.hasOwn(known,k),'Unexpected archive path '+k);
  const tape=readFileSync(join(dir,'views.tsv.gz'));
  assert.equal(sha(tape),r.tapeHash);assert.equal(r.target.tapeSource,hash(join(here,'Tape.cs')));
  return {archive,target:r.target,tape};
}
function freeze(out,tmp,stage,manifest,meta,candidate,from){
  const tree=join(tmp,'tree'),source=join(tree,'Playtest'),host=join(source,'Host');
  const prior=from&&frozen(from),files=meta.inputs=prior?.target.inputs??inputs(),archive={};
  for(const [key,digest] of Object.entries(files)){
    const b=prior?Buffer.from(prior.archive[key],'base64'):readFileSync(join(root,key));assert.equal(sha(b),digest,key+' changed during capture');
    put(join(tree,key),b);archive[key]=b.toString('base64');
  }
  if(prior)meta.from=from;else assert.deepEqual(inputs(),files,'Source moved while freezing');
  const packed=gzipSync(JSON.stringify(archive));meta.archive=sha(packed);put(join(out,'source.json.gz'),packed);
  const {buildSync,version}=dep('esbuild');meta.esbuild=version;
  const definitions=base=>Object.fromEntries(portraits.map(f=>[basename(f,'.png'),'data:image/png;base64,'+readFileSync(join(base,f)).toString('base64')]));
  const bundle=wd=>buildSync({absWorkingDir:wd,define:{__HULL_PORTRAITS__:JSON.stringify(definitions(dirname(wd)))},nodePaths:[join(play,'node_modules')],entryPoints:['src/flight.js','src/pcm.js'],
    write:false,outdir:join(stage,'Flight'),bundle:true,format:'esm',platform:'browser',target:'chrome110',minify:true,legalComments:'eof'}).outputFiles;
  const built=bundle(source),actual=prior?.target.manifest??Object.fromEntries(bundle(play).map(f=>[basename(f.path),sha(f.contents)]));
  for(const f of built){
    const k=basename(f.path);assert.equal(sha(f.contents),actual[k],'Source graph mismatch');
  }
  if(candidate){
    const diff=join(here,'single-preparation.diff');
    meta.name+=' + private single-preparation candidate';
    meta.candidate={diff:hash(diff),base:sha(built.find(f=>basename(f.path)==='flight.js').contents)};
    execFileSync('git',['apply','--whitespace=error','--include=Playtest/src/stage.js',diff],{cwd:tree,stdio:'inherit'});
    meta.candidate.stage=hash(join(source,'src/stage.js'));
    assert.notEqual(meta.candidate.stage,files['Playtest/src/stage.js']);
  }
  for(const f of candidate?bundle(source):built){
    manifest[basename(f.path)]=sha(f.contents);put(f.path,f.contents);
  }
  if(candidate)assert.notEqual(meta.candidate.base,manifest['flight.js']);
  for(const key of ['style.css','index.html']){const b=readFileSync(join(source,'src',key));manifest[key]=sha(b);put(join(stage,'Flight',key),b);}
  if(prior){
    // Reuse exact packet bytes. Recompiling the same C# in a new evidence
    // directory changes the DLL's embedded absolute PDB path.
    meta.tapeDllHash=prior.target.dllHash;meta.tapeSource=prior.target.tapeSource;
    meta.replayedTape=sha(prior.tape);put(join(out,'views.tsv.gz'),prior.tape);return;
  }
  copyFileSync(join(here,'global.json'),join(tree,'global.json'));
  const args=['build','Cutthroats.csproj','-c','Release','--disable-build-servers','--artifacts-path',join(tmp,'host-artifacts'),
    '-o',stage,'-m:1','-v:q','-p:UseAppHost=false','-p:UseSharedCompilation=false','-p:NuGetAudit=false','-p:RestoreSources='+host,'-p:PathMap='+tree+'=/_/'];
  const env={...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'true',DOTNET_NOLOGO:'1'};
  execFileSync('dotnet',args,{cwd:host,env,stdio:'inherit',timeout:90000});
  meta.sdk=execFileSync('dotnet',['--version'],{cwd:host,env,encoding:'utf8'}).trim();
}
export function prepare(variant,out,tmp,candidate=false,from){
  assert(['stage-q','source'].includes(variant));assert.equal(realpathSync(tmp),resolve(out,'tmp'));
  assert.equal(dirname(realpathSync(out)),join(root,'Evidence/Reembark'));
  const stage=join(tmp,'private'),tape=join(tmp,'tape'),meta={name:variant==='source'?'Release-source snapshot':'Evidence/Builds/Stage-Q',captured:new Date().toISOString()};
  const bytes=readFileSync(join(q,'flight-build.json'));assert.equal(sha(bytes),pinned.manifest);
  const manifest=JSON.parse(bytes);assert.equal(manifest['flight.js'],pinned.bundle);
  assert.equal(hash(join(q,'SolarCutthroats.dll')),pinned.dll);
  mkdirSync(stage);mkdirSync(tape);
  if(variant==='source')freeze(out,tmp,stage,manifest,meta,candidate,from);
  else for(const ext of ['dll','deps.json','runtimeconfig.json']){
    const k='SolarCutthroats.'+ext;copyFileSync(join(q,k),join(stage,k));
  }
  for(const [key,digest] of Object.entries(manifest)){
    const dest=join(stage,'Flight',key);
    if(variant!=='source'||!['style.css','index.html','flight.js','pcm.js'].includes(key)){
      mkdirSync(dirname(dest),{recursive:true});copyFileSync(join(q,'Flight',key),dest);
    }
    assert.equal(hash(dest),digest,'Not the expected '+key);
  }
  put(join(stage,'flight-build.json'),JSON.stringify(manifest,null,2)+'\n');
  meta.manifest=manifest;meta.bundleHash=manifest['flight.js'];
  meta.flags=['--use-angle=swiftshader','--enable-unsafe-swiftshader','--disable-gpu-compositing','--disable-accelerated-2d-canvas'];
  if(meta.replayedTape){
    console.log(meta.name,meta.bundleHash,'replaying',from,meta.replayedTape);
    return {stage,meta,flags:meta.flags};
  }
  meta.dllHash=hash(join(stage,'SolarCutthroats.dll'));
  if(variant==='stage-q')assert.equal(meta.dllHash,pinned.dll);
  // Only the private copy of the existing tape project changes its reference.
  const original=readFileSync(join(here,'Tape.csproj'),'utf8'),pin='../../Evidence/Builds/Stage-L/SolarCutthroats.dll';
  assert.equal(original.split(pin).length,2);put(join(tape,'Tape.csproj'),original.replace(pin,'../private/SolarCutthroats.dll'));
  for(const f of ['Tape.cs','global.json'])copyFileSync(join(here,f),join(tape,f));
  meta.tapeSource=hash(join(tape,'Tape.cs'));console.log(meta.name,meta.bundleHash,meta.dllHash);
  return {stage,tape,meta,flags:meta.flags};
}
