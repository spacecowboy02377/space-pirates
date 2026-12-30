import {build} from 'esbuild';
import {outputPath} from './stage-paths.mjs';
import {resolve,join,dirname} from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {mkdirSync,copyFileSync,readFileSync,writeFileSync,rmSync,statSync} from 'node:fs';
process.chdir(dirname(fileURLToPath(import.meta.url)));
const root=resolve('..'), assets=join(root,'Unity/Assets/Resources'), out=outputPath(root,process.argv.slice(2));
const uiOnly=process.argv.includes('--ui-only');
const manifest=join(out,'../flight-build.json'),published=[];
rmSync(manifest,{force:true});
let copied=0,bytes=0;
function use(p,dest){const target=join(out,dest);mkdirSync(dirname(target),{recursive:true});copyFileSync(p,target);published.push(dest);bytes+=statSync(p).size;copied++}
for(const f of ['index.html','style.css'])use(join('src',f),f);
use(join(root,'Art/Insignia/framed.svg'),'mark.svg');
for(const id of ['02','05','10','24'])use(join(assets,'Cards',id+'.jpg'),'cards/'+id+'.jpg');
for(const [name,weight] of [['cinzel',600],['barlow-condensed',600],['ibm-plex-mono',400]]){
 const p=join('node_modules/@fontsource',name);
 use(join(p,`files/${name}-latin-${weight}-normal.woff2`),`fonts/${name}.woff2`);
 use(join(p,'LICENSE'),`licenses/${name}.txt`);
}
use('node_modules/three/LICENSE','licenses/three.txt');for(const f of ['cabin','deck','robot'])use(join(root,`Art/Fitout/${f}.json`),`hull/${f}.json`);
if(!uiOnly){
 for(const id of ['02','05','10','24'])use(join(root,'Art/Shipyard/Web',id+'.glb'),'hull/'+id+'.glb');
 for(const id of ['02','05','10','24'])use(join(root,'Art/ShipLOD/Web',id+'.glb'),'hull/lod/'+id+'.glb');
 for(const id of ['Captain','Officer','Crew','Port','Market'])use(join(root,'Art/Harbor/Web',id+'.glb'),'hull/'+id+'.glb');
 for(const p of ['Earth.png','Night.png','Moon.png','Clouds.png','Sky.hdr',...['metal','gold','wood','cloth','rock','glass'].flatMap(x=>[x+'.png',x+'_M.png',x+'_N.png'])])use(join(assets,'Surface',p),'surface/'+p);
 for(const n of 'cannon missile laser bullet impact tear explosion breach alarm patch seal dock cutlass hurt flare ore buy click wind engine'.split(' '))use(join(assets,'Foley',n+'.wav'),'fx/'+n+'.wav');
}
const hullPortraits=Object.fromEntries(['02','05','10','24'].map(id=>[id,'data:image/png;base64,'+readFileSync(join(assets,'HullPortraits',id+'.png')).toString('base64')]));
await build({define:{__HULL_PORTRAITS__:JSON.stringify(hullPortraits)},absWorkingDir:process.cwd(),entryPoints:[resolve('src/flight.js'),resolve('src/pcm.js')],bundle:true,format:'esm',platform:'browser',target:'chrome110',minify:!process.argv.includes('--debug'),outdir:out,metafile:true,legalComments:'eof'});
if(!uiOnly&&!process.argv.includes('--debug')){
 const records=Object.fromEntries([...published,'flight.js','pcm.js'].sort().map(name=>[name,createHash('sha256').update(readFileSync(join(out,name))).digest('hex')]));
 writeFileSync(manifest,JSON.stringify(records,null,2)+'\n');
}
console.log(`Flight client • ${copied} resources • ${(bytes/1048576).toFixed(2)} MiB + ${(statSync(join(out,'flight.js')).size/1024).toFixed(1)} KiB JS • ${uiOnly?'LOCAL UI TEST ONLY':'complete asset set'}`);
