// Apply the review diff to the loaded module in memory only. No worktree writes.
import {readFileSync} from 'node:fs';
const target=new URL('../../Playtest/src/ships.js',import.meta.url).href;
export async function load(url,context,next){
 const mod=await next(url,context);
 if(url!==target)return mod;
 let source=mod.source.toString().replaceAll('\r\n','\n');
 const patch=readFileSync(new URL('../../Evidence/SailTarget/ships.patch',import.meta.url),'utf8');
 for(const hunk of patch.replaceAll('\r\n','\n').split(/^@@ .*@@.*\n/m).slice(1)){
  const lines=hunk.split('\n');
  const group=sign=>lines.filter(s=>s.startsWith(' ')||s.startsWith(sign)).map(s=>s.slice(1)).join('\n');
  const before=group('-'),after=group('+');
  if(source.split(before).length!==2)throw Error('ships.patch: context changed: '+before.slice(0,90));
  source=source.replace(before,()=>after);
 }
 return {...mod,source};
}
