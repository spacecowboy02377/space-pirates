import assert from 'node:assert/strict';
import {execFileSync,spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {existsSync} from 'node:fs';
import {join} from 'node:path';
import {geometry} from './geometry.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const source=new URL('../../Playtest/src/stations.js',import.meta.url);
const unity=join(root,'Unity/Assets/Scripts/Client/Stations.cs');
assert.ok(existsSync(unity),'missing Unity station selection');
assert.ok(existsSync(source),'missing Flight station selection');
const {stationState,Stations}=await import(source);
const cwd=join(root,'Tests/StationArt');
execFileSync('dotnet',['build','Check.csproj','-c','Release','--nologo','-v:q','--disable-build-servers'],{cwd,stdio:'inherit'});
const run=spawnSync('dotnet',['bin/Release/net8.0/Check.dll'],{cwd,encoding:'utf8',maxBuffer:8*1024*1024});
assert.equal(run.status,0,run.stderr);
console.log(run.stderr.trim());
const [capture,...fixtures]=run.stdout.trim().split(/\r?\n/).map(line=>JSON.parse(line));
assert.ok(fixtures.length>=14);
for(const f of fixtures){
  const before=JSON.stringify(f);
  assert.deepEqual(stationState(f,f.ship,f.h,{useLabel:f.useLabel}),{show:f.show,focus:f.focus},f.name);
  assert.equal(JSON.stringify(f),before,`Flight mutated ${f.name}`);
}
console.log(`${fixtures.length} identical station masks / controls; 14 actual E transitions.`);
geometry(Stations,fixtures,capture);
export {capture,fixtures};
