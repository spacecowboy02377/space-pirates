// Reuse the real gun, breach, repair and native triangle checks without the Editor or a restore.
import {execFileSync} from 'node:child_process';
import {readdirSync,readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';

export function contacts(root,tmp){
 const env={...process.env,DOTNET_CLI_HOME:tmp,DOTNET_NOLOGO:'1',DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE:'1'};
 const dotnet=(...args)=>execFileSync('dotnet',args,{cwd:root,env,encoding:'utf8',maxBuffer:8<<20});
 const [,version,home]=dotnet('--list-sdks').trim().split(/\r?\n/).at(-1).match(/^(\S+) \[(.*)\]$/);
 const packs=join(home,'../packs/Microsoft.NETCore.App.Ref');
 const ref=join(packs,readdirSync(packs).filter(s=>s.startsWith('8.')).sort().at(-1),'ref/net8.0');
 const csc=join(home,version,'Roslyn/bincore/csc.dll'),dll=join(tmp,'Target.dll');
 const sim='Unity/Assets/Scripts/Simulation',client='Unity/Assets/Scripts/Client';
 const read=key=>readFileSync(join(root,'Tests',key),'utf8');
 // Only the existing recording boundary needs engine value types. Borrow the game's
 // CPU-only test vectors. No culling or transformation is performed in this boundary.
 const vectors=read('FarTears/StaticScene.cs').match(/public struct Vector3 \{[\s\S]*?(?=public struct Quaternion)/)[0];
 const boundary=read('CanvasWind/Playback/Boundary.cs').replace(/extern alias core;[\s\S]*?using System;/,'global using UnityEngine;\nusing System;');
 const recording=join(tmp,'Recording.cs');
 writeFileSync(recording,`${boundary}\nnamespace UnityEngine { ${vectors}
 public struct Matrix4x4 { public static Matrix4x4 identity=>default; }
 public struct Bounds { public void Expand(float size){} }
 }`);
 writeFileSync(join(tmp,'Target.runtimeconfig.json'),JSON.stringify({runtimeOptions:{tfm:'net8.0',framework:{name:'Microsoft.NETCore.App',version:'8.0.0'}}}));
 const args=['-nologo','-nostdlib','-noconfig','-optimize+','-main:Target','-out:'+dll,
  ...readdirSync(ref).filter(n=>/^(System\.|netstandard\.).*dll$/.test(n)).map(n=>'-r:'+join(ref,n)),
  ...readdirSync(join(root,sim)).filter(n=>n.endsWith('.cs')).map(n=>join(sim,n)),
  client+'/SailDamage.cs',client+'/CanvasWind.cs',recording,'Tests/CanvasWind/Check.cs','Tests/CanvasWind/Survey.cs','Tests/SailTarget/Target.cs'];
 try{dotnet(csc,...args);}catch(e){console.error(e.stdout);throw e;}
 const shots=dotnet(dll).trim().split(/\r?\n/).map(s=>JSON.parse(s));
 assert.equal(shots.length,57);assert.equal(new Set(shots.map(s=>s.name)).size,20);
 const totals={};
 for(const level of ['near','far']){
  const faces=shots.map(s=>{
   const {cuts}=s[level];assert.deepEqual(Object.keys(cuts),[s.name]);
   const n=cuts[s.name].length;assert(n>=2&&n%2===0,`${s.name} ${level}: paired removals`);return n;
  });
  totals[level]={cuts:faces.length,trianglesRemoved:faces.reduce((a,b)=>a+b,0),min:Math.min(...faces),max:Math.max(...faces)};
 }
 return {totals,shots};
}
