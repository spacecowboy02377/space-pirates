// Only two module bodies change. Keep all resolution (especially Three) at the real URLs.
import {readFileSync} from 'node:fs';
const root=new URL('../../',import.meta.url),run=process.env.RIVEN_RUN,branch=process.env.RIVEN_BRANCH;
if(!/^[a-z0-9-]+$/.test(run)||!['base','trial'].includes(branch))throw Error('Missing private snapshot');
const source=new URL(`Evidence/RivenHull/${run}/${branch}/Playtest/src/`,root);
const names=['ships.js','riven.js'];
export async function resolve(specifier,context,next){
 if(specifier==='./riven.js'&&context.parentURL===new URL('Playtest/src/ships.js',root).href)return {url:new URL('Playtest/src/riven.js',root).href,shortCircuit:true};
 return next(specifier,context);
}
export async function load(url,context,next){
 for(const name of names)if(url===new URL('Playtest/src/'+name,root).href)return {shortCircuit:true,format:'module',source:readFileSync(new URL(name,source))};
 return next(url,context);
}
