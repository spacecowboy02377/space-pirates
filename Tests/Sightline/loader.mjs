import {readFileSync} from 'node:fs';
const changes=JSON.parse(readFileSync('changes.json','utf8'));
export async function load(url,context,next){
 if(Object.hasOwn(changes,url))return {format:'module',source:changes[url],shortCircuit:true};
 return next(url,context);
}
