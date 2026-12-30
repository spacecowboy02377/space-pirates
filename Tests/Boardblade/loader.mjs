// Only swap the two staging modules. Resolve Three from the live Playtest tree, read-only.
import {readFileSync} from 'node:fs';
const root=new URL('../../',import.meta.url);
const tag=process.env.BLADE||'live';
if(!['stock','trial','live'].includes(tag))throw Error(tag);
export async function load(url,context,next){
 for(const name of ['Playtest/src/fencing.js','Playtest/src/PoseRig.js']){
  if(tag!=='live'&&url===new URL(name,root).href)return {format:'module',source:readFileSync(new URL('Evidence/Boardblade/'+tag+'/'+name,root)),shortCircuit:true};
 }
 return next(url,context);
}
