import {execFileSync} from 'node:child_process';
import {mkdirSync, readFileSync, rmSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {gunzipSync} from 'node:zlib';

export function gunTape(out, ticks, cycles) {
  const here=fileURLToPath(new URL('.',import.meta.url));
  const work=join(out,'dotnet');
  const tape=join(out,'replay.tsv.gz');
  mkdirSync(work);
  const env={...process.env,TEMP:work,TMP:work,TMPDIR:work,DOTNET_CLI_TELEMETRY_OPTOUT:'1',
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1',DOTNET_NOLOGO:'1'};
  const dotnet=(...args)=>execFileSync('dotnet',args,{cwd:here,env,stdio:'inherit',timeout:90000});
  try {
    // No feeds or persistent compiler process; all outputs and restore intermediates stay local.
    dotnet('build','Replay.csproj','--disable-build-servers','--artifacts-path',work,
      '-c','Release','-o',join(work,'out'),'-m:1','--nologo');
    dotnet(join(work,'out','Replay.dll'),tape,String(ticks),String(cycles));
  } finally { rmSync(work,{recursive:true,force:true}); }
  return tape;
}

export function readTape(path) {
  const table=Object.create(null);
  for (const row of gunzipSync(readFileSync(path)).toString().trimEnd().split('\n')) {
    const split=row.indexOf('\t');
    if (split<=0) throw new Error('Invalid replay record');
    (table[row.slice(0,split)]??=[]).push(row.slice(split+1));
  }
  return table;
}
