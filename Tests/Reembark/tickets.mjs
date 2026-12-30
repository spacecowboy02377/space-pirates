// In-memory variant of the existing Tape. No network, Direct, browser or save.
// Use only on source revisions with GameSession.ReturnTickets.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {mkdirSync,readFileSync,writeFileSync,rmSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {join,resolve} from 'node:path';
import {gunzipSync} from 'node:zlib';
import {prepare,sha} from './snapshot.mjs';
const label=process.argv[2];assert(/^[a-zA-Z0-9_-]+$/.test(label??''));
const here=fileURLToPath(new URL('.',import.meta.url)),out=resolve(here,'../../Evidence/Reembark',label),tmp=join(out,'tmp');
mkdirSync(out);mkdirSync(tmp);for(const k of ['TMPDIR','TEMP','TMP'])process.env[k]=tmp;
try{
  const {tape,meta}=prepare('source',out,tmp),path=join(tape,'Tape.cs');
  let code=readFileSync(path,'utf8');
  const change=(a,b)=>{assert.equal(code.split(a).length,2);code=code.replace(a,()=>b);};
  change('GameSession host, client, player;','GameSession host, client, player; GameSession.ReturnTickets tickets;');
  change('host = new GameSession();','tickets=new(); host = new GameSession();');
  change('client.Request(new Passage {name=Mate,design=24,crew=4,join=-1,resume=resume});',`var choice=new Passage {name=Mate,design=resume==null?24:2,crew=4,join=resume==null?-1:int.MaxValue};
        if(resume!=null){
            // A local attempt that times out before an acceptance must not spend the hold.
            var waiting=new Passage {name=Mate,design=10,crew=4,join=-1};
            tickets.Offer(new GameSession(),waiting,"127.0.0.1",39513);
            Check(waiting.resume==resume,"Missing offer before timeout");
        }
        tickets.Offer(client,choice,"127.0.0.1",39513);
        Check(resume==null?string.IsNullOrEmpty(choice.resume):choice.resume==resume,"Ticket clobbered");
        client.Request(choice);
        Check(client.Vessel?.design==host.Vessel.design,"Wrong occupied design");
        if(resume!=null){
            Check(client.EntryNotice==$"90 s hold: resumed #{client.Self.ship} (Officer), not #{choice.join}.","Missing mismatch notice: "+client.EntryNotice);
            Console.WriteLine($"Hand {client.Id}, requested {choice.design:00}, held {client.Vessel.design:00}: {client.EntryNotice}");
        }`);
  writeFileSync(path,code);
  const env={...process.env,DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'true',DOTNET_NOLOGO:'1'};
  const run=(...args)=>execFileSync('dotnet',args,{cwd:tape,env,encoding:'utf8',timeout:90000});
  console.log(run('build','Tape.csproj','--disable-build-servers','--artifacts-path',join(tmp,'artifacts'),'-o',join(tmp,'out'),'-c','Release','-m:1','-v:q'));
  assert.equal(sha(readFileSync(join(tmp,'out/SolarCutthroats.dll'))),meta.dllHash);
  const file=join(out,'views.tsv.gz'),log=run(join(tmp,'out/Tape.dll'),file,'1','--fx');console.log(log);
  assert.deepEqual([...log.matchAll(/requested 02, held (\d+)/g)].map(m=>m[1]),['05','24']);
  const bytes=readFileSync(file),packets=gunzipSync(bytes).toString().trimEnd().split('\n');
  writeFileSync(join(out,'tickets.json'),JSON.stringify({meta,adapted:sha(code),log,tape:sha(bytes),packets:packets.length},null,2)+'\n',{flag:'wx'});
}finally{rmSync(tmp,{recursive:true,force:true,maxRetries:4});}
