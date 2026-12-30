// Project the exact replacement lines of the small source patch onto the
// frozen bundle. No compile, no working-tree input, no filesystem patching.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';

export const diff=readFileSync(new URL('./startup-ui.diff',import.meta.url),'utf8').replaceAll('\r\n','\n');
const hunks=diff.split(/^--- a\/Playtest\/src\//m).slice(1);
assert.equal(hunks.length,2);
function lines(hunk,sign){
  return hunk.split('\n').slice(3).filter(s=>s.startsWith(sign)).map(s=>s.slice(1)).join('\n');
}
function replaceOne(text,before,after){
  assert(before&&after&&text.split(before).length===2,'Unrecognised Stage-J anchor');
  return text.replace(before,()=>after);
}
export function project(stageFile){
  const [js,html]=hunks;
  assert(js.startsWith('flight.js\n')&&html.startsWith('index.html\n'));
  assert.equal(lines(js,'-').trim(),"}catch(err){if(n===run){console.error(err);report('Launch failed: '+err.message);}}");
  let replacement=replaceOne(lines(js,'+'),'n===run','e===Fa');
  replacement=replaceOne(replacement,'report(','Bh(');
  const anchor='}catch(i){e===Fa&&(console.error(i),Bh("Launch failed: "+i.message))}';
  return {
    'flight.js':Buffer.from(replaceOne(stageFile('flight.js').toString(),anchor,replacement)),
    'index.html':Buffer.from(replaceOne(stageFile('index.html').toString(),lines(html,'-'),lines(html,'+')))
  };
}
