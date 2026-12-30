// Redirect one ESM URL only, keeping all dependency URLs and the exact Three instance intact.
import {register} from 'node:module';
import {readFileSync} from 'node:fs';
const file=new URL('../../Playtest/src/assets.js',import.meta.url).href;
const hook=`let data; export function initialize(args){data=args;}
  export async function load(url,ctx,next){
    return url===data.file ? {format:'module',source:data.source,shortCircuit:true} : next(url,ctx);
  }`;
register('data:text/javascript,'+encodeURIComponent(hook),{data:{file,source:readFileSync('candidate.js','utf8')}});
