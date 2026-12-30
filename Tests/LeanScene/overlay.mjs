// Only for the pre-integration comparison. Default tests use native live imports.
import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
const url=new URL('../../Playtest/src/ships.js',import.meta.url).href;
const dir=new URL('../../Evidence/LeanScene/integrated/',import.meta.url);
export async function load(specifier,context,next){
 if(specifier!==url)return next(specifier,context);
 const path={before:'before.js',trial:'trial/Playtest/src/ships.js'}[process.env.LEAN_VARIANT];
 if(!path)throw Error('Expected LEAN_VARIANT=before or trial');
 const source=readFileSync(new URL(path,dir));
 if(process.env.LEAN_SHA&&createHash('sha256').update(source).digest('hex')!==process.env.LEAN_SHA)throw Error('Changed probe source');
 return {shortCircuit:true,format:'module',source};
}
