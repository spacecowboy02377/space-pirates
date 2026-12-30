import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
// Load the browser ESM as ESM regardless of the checkout's Node version.
const source=readFileSync(new URL('../../Playtest/src/hud.js',import.meta.url));
const hud=await import('data:text/javascript;base64,'+source.toString('base64'));
const show=e=>hud.signalText(e);
test('two different hands can fit the same equipment and recognisably sign contracts',()=>{
 for(const who of [1,3]) for(const text of ['Pressure suit fitted','Contract signed','Contract paid • 175 cr'])
  assert.equal(show({kind:'buy',who,text}),`P${who} · ${text}`);
});
test('same callsign is not a stable identity through a coup',()=>{
 const hit={kind:'cutlass',who:2,victim:1,text:'Rook hit Gale'};
 assert.equal(show(hit),'P2 Rook hit Gale P1');
 assert.equal(show({...hit,kind:'bullet',who:-3}),'B3 Rook hit Gale P1');
 assert.equal(show({...hit,who:321,victim:-185,text:'WWWWWWWWWWWW hit WWWWWWWWW'}),'P321 hit B185');
 assert.equal(show({kind:'cutlass',text:'Bounty claimed • Gale'}),'Bounty claimed • Gale');
});
test('do not promise a personal payout for a base share; keep the source signal intact',()=>{
 const dock=Object.freeze({kind:'dock',text:'Anchorage • repairs and supplies • +92 cr'});
 assert.equal(show(dock),'Base 92 cr · see Voyage log');
 for(const text of ['Clear of Anchorage','Anchorage • check hold and payout • service only'])assert.equal(show({kind:'dock',text}),text);
});
