import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';

// Consume the actual deliverable, not a second implementation. Restrict edits to
// in-memory copies and require every context line exactly once, even after a rebase.
export function apply(snapshot,patch='occlusion'){
 const diff=readFileSync(new URL(`../../Evidence/Horizon/${patch}.patch`,import.meta.url),'utf8').replaceAll('\r\n','\n');
 const lines=diff.trimEnd().split('\n');let count=0;
 while(lines.length){
  const name=lines.shift().match(/^--- a\/(.+)$/)[1];
  assert.equal(lines.shift(),'+++ b/'+name);assert.ok(Object.hasOwn(snapshot,name));
  let delta=0;
  while(lines[0]?.startsWith('@@')){
   const [,start,n,dest,m]=lines.shift().match(/^@@ -(\d+),(\d+) \+(\d+),(\d+) @@$/).map(Number);
   const before=[],after=[];
   while(lines.length&&!lines[0].startsWith('@@')&&!lines[0].startsWith('--- ')){
    const row=lines.shift();assert.ok(/^[-+ ]/.test(row));
    if(row[0]!=='+')before.push(row.slice(1));if(row[0]!=='-')after.push(row.slice(1));
   }
   assert.equal(n,before.length,`${name}:${start} old count`);assert.equal(m,after.length,`${name}:${start} new count`);
   assert.equal(dest,start+delta);delta+=m-n;
   const original=before.join('\n');assert.equal(snapshot[name].split(original).length,2,`${name}:${start} context changed`);
   snapshot[name]=snapshot[name].replace(original,()=>after.join('\n'));count++;
  }
 }
 assert.ok(count>0);
}
