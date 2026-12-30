// node Tests/Insurrection/check.mjs [run-…] — unit contracts and negative replay checks.
import assert from 'node:assert/strict';
import {test} from 'node:test';
import {join} from 'node:path';
import {readFileSync} from 'node:fs';
import * as audit from './verify.mjs';
import {candidate} from './private.mjs';

test('candidate selection is local and cannot redirect either port or saves',()=>{
  for (const args of [['--stage=../escape'],['--port','1'],['--saves','old'],['--stage=Q','--exe','x'],
    ['--release','//remote/release'],['--exe','wrong.exe'],['http://127.0.0.1:39519/']]) assert.throws(()=>candidate(args));
});

test('own vitals distinguish P2 from P20, AI, relief and namesakes',()=>{
  assert.equal(audit.humanId('160 HP P20 Vale','Vale'),20);
  assert.equal(audit.humanId('120 HP P4 PIP','Pip'),4);
  for (const value of ['160 HP B4 Vale','160 HP P4 Vale • Relief','160 HP Vale','160 HP P4 Valer'])
    assert.throws(()=>audit.humanId(value,'Vale'));
});
test('duel readiness belongs to the selected identity and the latest HP',()=>{
  const ready=audit.duel(2,'Gale',208);
  assert.match('P2 Gale  /  208 HP  /  10.0 m  ·  Ready',ready);
  for (const text of ['P20 Gale / 208 HP / 10.0 m · Ready','P2 Gale / 208 HP / Helm · Ready',
    'P2 Gale / 208 HP / 10.0 m · Pending','P2 Gale / 240 HP / 10.0 m · Ready','P2 Gale / 208 HP / 10.0 m · 0.6 s'])
    assert.doesNotMatch(text,ready);
});

const id=process.argv[2];
if (id) {
  assert.match(id,/^run-[\w-]+$/);
  const folder=join(audit.root,id,'proof');
  const source=JSON.parse(readFileSync(join(folder,'match.json'),'utf8'));
  test('unmodified live evidence passes',()=>audit.verify(source,folder));
  const reject=(name,change)=>test('rejects '+name,()=>{
    const bad=structuredClone(source);
    change(bad);
    assert.throws(()=>audit.verify(bad,folder),assert.AssertionError);
  });
  reject('a bot in a player berth',r=>r.players.Vale.admitted.bot=true);
  reject('a guest joining an unrelated ship',r=>r.players.Pip.start.join++);
  reject('same name with a different player ID',r=>r.frames['03-duel'].hud.Gale.health='240 HP P99 Gale');
  reject('unselected enemy in a duel',r=>r.frames['03-duel'].hud.Pip.rows.forEach(row=>row.selected=false));
  reject('a missing sidearm hit',r=>r.hits.splice(3,1));
  reject('a fabricated takeover without the shooter’s wire order',r=>r.orders.splice(r.orders.findIndex(o=>o.op==='strike'),1));
  reject('an attack credited to another TCP peer',r=>r.orders.find(o=>o.op==='strike').peer=999);
  reject('a reversed server timeline',r=>r.orders[1].frame=0);
  reject('promotion recorded before the killing order',r=>r.frames['05-takeover'].server.orderCount--);
  reject('a strike after the displayed death',r=>r.orders.filter(o=>o.op==='strike')[9].frame=r.frames['05-takeover'].server.frame+1);
  reject('a hit receipt after the victim recovered',r=>r.hits.at(-1).ms=r.frames['11-watch'].ms);
  reject('a client without its visible target click',r=>r.inputs=r.inputs.filter(e=>!(e.who==='Vale' && e.input==='click pick Gale')));
  reject('a fabricated authority report with invalid crew allocation',r=>r.players.Pip.allocation.guests.find(h=>h.name==='Rook').name='Other');
  reject('a mismatched range on the selected row',r=>r.frames['08-intercept'].hud.Vale.rows.find(x=>x.selected).text='P'+r.players.Gale.id+' Gale • 0.1 m');
  reject('a takeover caused by a disconnect',r=>r.frames['05-takeover'].server.drops++);
  reject('a hidden medbay action',r=>r.players.Gale.presses.push({key:'primary',ms:r.frames['05-takeover'].ms+5}));
  reject('a course actually accepted for the former captain',r=>r.orders.find(o=>o.op==='course').navAfter=42);
  reject('medbay commands',r=>r.frames['05-medbay'].hud.Gale.primary='Space Cutlass');
  reject('a missing denial',r=>r.frames['06-refused'].hud.Gale.toast='');
  reject('a voyage without real progress',r=>r.frames['07-underway'].hud.Gale.dist=r.frames['06-refused'].hud.Gale.dist);
  reject('a mutiny without danger to the new captain',r=>r.frames['09-defence'].hud.Rook.health=r.frames['08-challenge'].hud.Rook.health);
  reject('a lost peer',r=>r.frames['11-watch'].server.connections--);
  reject('an unverified screenshot',r=>r.frames['03-duel'].photos.Pip='0'.repeat(64));
  reject('an unclosed game',r=>r.closed=false);
}
