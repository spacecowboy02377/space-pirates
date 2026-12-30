// Reuse the existing CPU-only gunnery, station and Parallax checks without running
// their build scripts or touching their folders. All test links go in the private probe.
import {writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';

const native='Tests/Parallax/NativeHud.cs',packets='Tests/Parallax/Packets.cs',verify='Tests/Parallax/verify.mjs';
const gun='Tests/GunDirector/Program.cs',seats='Tests/Session/DeckChecks.cs';
export const inputs=[native,packets,verify,gun,seats,'Tests/Horizon/compat.mjs'];
export function link(payload,client,put){
 const method=(file,name)=>payload[client+file].match(new RegExp(`^        void ${name}\\([\\s\\S]*?^        }`,'m'))[0];
 put('GunsTest.cs',payload[gun].replace('static void Main()', 'public static void Main()'));
 put('Stations.cs',payload[seats].replace('static void Sights()', 'public static void Sights()'));
 put('Frames.cs',payload[packets].replace('static void Main()', 'public static void Main()'));
 put('NativeHud.cs',payload[native]);
 put('Companion.cs',`using Solar;using Vector3=Solar.V;using static System.MathF;
 partial class NativeHud {
${method('TacticalDisplay.cs','Radar')}
${method('CanvasHud.cs','Tag')}
 }
 static class Companion {
  static void Main(string[] args){if(args.Length==0){GunneryTests.Main();DeckChecks.Sights();}else Packets.Main();}
 }`);
 return ['-main:Companion','GunsTest.cs','Stations.cs','Frames.cs','NativeHud.cs','Companion.cs'];
}
export async function evaluate(payload,tmp,trial,dotnet){
 const messages=dotnet('Probe.dll').trim().split(/\r?\n/).filter(s=>s.startsWith('PASS '));
 assert.ok(messages.some(s=>s.includes('eligibility, visibility'))&&messages.some(s=>s.includes('batteries')));
 const frames=dotnet('Probe.dll','frames').trim().split(/\r?\n/).map(line=>JSON.parse(line));
 const module=payload[verify].replace(/from '([^']+)'/g,(_,id)=>{
  if(id==='node:assert/strict')return `from '${id}'`;
  const file=trial&&id.endsWith('/stage.js')?pathToFileURL(join(tmp,'stage.mjs')):new URL(id,new URL('../Parallax/verify.mjs',import.meta.url));
  return `from '${file.href}'`;
 });
 const path=join(tmp,'parallax.mjs');writeFileSync(path,module);
 const result=(await import(pathToFileURL(path))).verify(frames);
 return {messages,frames:frames.length,checks:result.checks,failures:result.failures};
}
