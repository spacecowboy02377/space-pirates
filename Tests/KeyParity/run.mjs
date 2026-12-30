// node Tests/KeyParity/run.mjs -- no builds in either game tree, no package manager/restore.
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync,readdirSync,mkdirSync,mkdtempSync,rmSync} from 'node:fs';
import {join,resolve,basename} from 'node:path';
import {execFileSync,spawn} from 'node:child_process';
import {once} from 'node:events';
import {createInterface} from 'node:readline';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {contracts,advertised} from './contracts.mjs';

process.chdir(fileURLToPath(new URL('.',import.meta.url)));
const root=resolve('../..'),out=join(root,'Evidence/KeyParity');
const scripts='Unity/Assets/Scripts/', native=scripts+'Client/', web='Playtest/src/';
const files=dir=>readdirSync(join(root,dir)).filter(s=>s.endsWith('.cs')).sort().map(s=>dir+s);
const sourceFiles=()=>[...files(scripts+'Session/'),...files(scripts+'Simulation/'),...files(scripts+'Network/').filter(p=>p.endsWith('/ProximityVoice.cs')||basename(p).startsWith('Voice')),native+'Flight.cs','Playtest/Host/Bridge.cs'];
const extra=['Docs/Field-guide.md','README.md',native+'OrbitalStage.cs',native+'CanvasHud.cs',native+'TacticalDisplay.cs',web+'index.html',web+'flight.js',web+'hud.js',web+'stage.js','Tests/HelmPause/Program.cs','Tests/RadioWatch/Lab.cs'];
const harness=()=>readdirSync('.').filter(p=>/\.(mjs|cs)$/.test(p)).sort().map(p=>'Tests/KeyParity/'+p);
const hashes=()=>Object.fromEntries([...sourceFiles(),...extra,web+'ships.js',web+'gallery.js',web+'globe-pose.js',web+'assets.js',...harness()].map(p=>[p,createHash('sha256').update(readFileSync(join(root,p))).digest('hex')]));
const before=hashes();
const read=p=>readFileSync(join(root,p),'utf8').replaceAll('\r\n','\n');
const {webFlight}=await import('./web.mjs');
mkdirSync(out,{recursive:true});
const temp=mkdtempSync(join(out,'private-'));
const env={...process.env,TMP:temp,TEMP:temp,TMPDIR:temp,DOTNET_CLI_HOME:temp,DOTNET_NOLOGO:'1',DOTNET_CLI_TELEMETRY_OPTOUT:'1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE:'1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'true',DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',DOTNET_CLI_USE_MSBUILD_SERVER:'0',DOTNET_PROCESSOR_COUNT:'2'};
const save=(p,s)=>{const path=join(temp,p);writeFileSync(path,s);return path;};
function section(s,from,to,include=false){
  const a=s.indexOf(from),b=s.indexOf(to,a+from.length);
  assert(a>=0&&b>a,`source seam changed: ${from} → ${to}`);return s.slice(a,b+(include?to.length:0));
}
function exactly(s,at,replacement){
  assert.equal(s.split(at).length,2,'source seam changed: '+at);return s.replace(at,()=>replacement);
}
function compile(){
  // Direct SDK compiler and targeting pack only. No MSBuild, build server, feed or normal obj/bin.
  const line=execFileSync('dotnet',['--list-sdks'],{cwd:temp,env,encoding:'utf8'}).split(/\r?\n/).filter(s=>s.startsWith('8.')).at(-1);
  assert(line,'local SDK 8 required');const version=line.split(' ')[0],sdk=join(line.split('[')[1].split(']')[0],version);
  const packs=resolve(sdk,'../../packs/Microsoft.NETCore.App.Ref');
  const refs=join(packs,readdirSync(packs).filter(s=>s.startsWith('8.')).sort((a,b)=>a.localeCompare(b,'en',{numeric:true})).at(-1),'ref/net8.0');
  const sources=sourceFiles().map(p=>{
    // Passive command probes in temporary copies; no changes to key maps or game logic.
    if(p.endsWith('/Instruments.cs')){
      const method='public void Press(string key,float x=0,float y=0){';
      return save('Instruments.cs',exactly(read(p),method,method+'Journal.Current?.Press.Add(key);'));
    }
    if(p.endsWith('/Navigation.cs')){
      const method='public bool Act(int id,Order o){';
      return save('Navigation.cs',exactly(read(p),method,method+`var result=ActObserved(id,o);Journal.Current?.Record(id,o,result);return result;}
        bool ActObserved(int id,Order o){`));
    }
    return join(root,p);
  });
  // HelmPause owns the physical key edge fixture. Its lab uses an identity ClampMagnitude;
  // restore Unity's actual unit-disc semantics so diagonals can be tested, not assumed.
  const input=section(read('Tests/HelmPause/Program.cs'),'namespace Solar {','static class CheckHelm');
  const lab=exactly(read('Tests/RadioWatch/Lab.cs'),'public static Vector2 ClampMagnitude(Vector2 a,float b)=>a;',`public static Vector2 ClampMagnitude(Vector2 a,float b){float r=MathF.Sqrt(a.x*a.x+a.y*a.y);return r>b?a*(b/r):a;}
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);`);
  sources.push(save('Lab.cs',section(lab,'// Only device','    public class CanvasHud')+lab.slice(lab.indexOf('    public class Soundings'),lab.indexOf('    public class OrbitalStage'))+lab.slice(lab.indexOf('    // Direct still'))));
  sources.push(save('Input.cs','using UnityEngine;\n'+exactly(input,'static class Input','static partial class Input')));
  const camera=read(native+'OrbitalStage.cs'),hud=read(native+'CanvasHud.cs'),tactical=read(native+'TacticalDisplay.cs');
  sources.push(save('Surface.g.cs',`using UnityEngine; using static System.MathF; using Vector3=UnityEngine.Vector2;
    namespace Solar {
      partial class OrbitalStage {
        ${section(camera,'float azimuth=','        int lastRoom=')}
        float FreeOrbitZ(){
          const float Deg2Rad=PI/180f;
          V right=new(1,0,0),up=new(0,1,0),forward=new(0,0,1),at=default,position;
          ${section(camera,'float a=azimuth*','*zoom;',true)}
          return position.z;
        }
        public void Draw(World w,Hand h,Readout r,float dt,bool input,bool focus,int quality){
          ${section(camera.slice(camera.indexOf('void FrameCamera(')),'if(input){','var ship=fleet')}
          Track=focus;
        }
      }
      partial class CanvasHud {
        ${section(hud,'readonly Signal[] lastSignals','        readonly Texture2D[] cards')}
        ${section(tactical,'static readonly string[] postKeys','        void Radar(')}
        ${section(hud,'void Sail(){','        void Tag(')}
        ${section(hud,'void Tray(Readout u){','GUI.EndScrollView();',true)}
        }
      }
    }`));
  sources.push(save('Usings.cs',['','.Collections.Generic','.Linq','.Threading','.Threading.Tasks','.IO'].map(q=>`global using System${q};`).join('\n')),...files('Tests/KeyParity/').map(p=>join(root,p)));
  const dll=join(temp,'Replay.dll');
  const rsp=save('build.rsp',['-nostdlib+','-nologo','-optimize+','-warnaserror+','-define:ENABLE_LEGACY_INPUT_MANAGER;DIRECT',`-out:"${dll}"`,...readdirSync(refs).filter(s=>s.endsWith('.dll')).map(s=>`-r:"${join(refs,s)}"`),...sources.map(p=>`"${p}"`)].join('\n'));
  save('Replay.runtimeconfig.json',JSON.stringify({runtimeOptions:{tfm:'net8.0',framework:{name:'Microsoft.NETCore.App',version:'8.0.0'}}}));
  execFileSync('dotnet',[join(sdk,'Roslyn/bincore/csc.dll'),'-noconfig','@'+rsp],{cwd:temp,env,stdio:'inherit'});
  return {version,dll};
}

const code=k=>/^[0-9]$/.test(k)?'Digit'+k:/^[A-Z]$/.test(k)?'Key'+k:k;
const unity=k=>/^[0-9]$/.test(k)?'Alpha'+k:k==='Enter'?'Return':k.startsWith('Arrow')?k.slice(5)+'Arrow':k;
const compact=a=>Object.fromEntries(Object.entries(a).filter(([k])=>!['buttons','items','state'].includes(k)));
function delta(a,b){return Object.fromEntries(Object.entries(b).filter(([key,v])=>JSON.stringify(v)!==JSON.stringify(a[key])));}
let child;
try{
  const {version,dll}=compile();
  child=spawn('dotnet',[dll],{cwd:temp,env,stdio:['pipe','pipe','inherit']});
  const done=once(child,'exit'),lines=createInterface({input:child.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
  async function ask(data){
    child.stdin.write(JSON.stringify(data)+'\n');const line=await lines.next();
    assert(!line.done,'replay process exited during '+JSON.stringify(data));const {packet,data:result}=JSON.parse(line.value);return {packet,...result};
  }
  const cases=[],failures=[],controls=new Set();let steps=0,checks=0;
  async function test(id,options,fn){
    assert(!cases.some(c=>c.id===id),'duplicate test '+id);
    const cfg={fixture:'combat',mode:'solo',hull:2,...options};
    const c={id,...cfg,events:[],checks:[]};cases.push(c);
    const view=await webFlight(read,id.startsWith('camera.'),cfg);let prev=await ask({reset:true,...cfg});
    const join=!['host','solo'].includes(cfg.mode);
    c.launch=view.launch;
    assert.deepEqual(c.launch,{mode:join?'join':cfg.mode,design:cfg.hull,crew:join?4:6,raid:cfg.fixture==='raid',join:cfg.mode==='captain'?0:-1},'launch mismatch: '+id);
    assert.equal(prev.packet.online,cfg.mode!=='solo');assert.equal(prev.packet.host,!join);
    assert.equal(prev.packet.world.ships.find(s=>s.id===prev.n.ship)?.design,cfg.hull,'wrong admitted hull: '+id);
    view.feed(prev.packet);
    const entry=view.clear();
    assert.deepEqual(entry,prev.packet.ui.recovering?[]:[{op:'move',x:0,y:0,z:0}],'unexpected entry action: '+id);
    Object.assign(prev.w,view.local());
    assert(prev.equal,`unequal fixture ${id}`);
    c.initial=compact(prev.n);c.webInitialOverrides=delta(c.initial,compact(prev.w));let down=[];
    const disagreements=[];
    const check=(what,ok,detail)=>{
      checks++;c.checks.push([what,ok]);
      if(!ok)failures.push({id,what,step:c.events.length,...detail});
    };
    async function step(keys=[],ms=0,{feed=true,mouse=null,click='',repeat=false}={}){
      const old=prev;steps++;
      for(const k of keys)controls.add(k);
      for(const k of down)if(!keys.includes(k))view.key('keyup',code(k));
      for(const k of keys)if(!down.includes(k)||repeat)view.key('keydown',code(k),down.includes(k));
      down=keys;
      if(mouse){controls.add(mouse==='wheel'?'Wheel':'Right-drag');view.mouse(mouse);}
      if(click)view.click(click);
      view.advance(ms);const packets=view.clear();
      const response=await ask({keys:keys.map(unity),ms,mouse,click,packets,feed});
      if(feed)view.feed(response.packet);
      Object.assign(response.w,view.local());
      const {n,w,equal}=response;
      const diff=delta(compact(old.n),compact(n));
      const different=delta(compact(n),compact(w));
      const row={keys,ms,...(!feed?{feed}:{}),...(mouse?{mouse}:{}),...(click?{click}:{}),...(repeat?{repeat}:{}),packets,unityDelta:diff,webOverrides:different,equal};
      // Level-triggered renewal cadence is frontend-specific. Compare actual axes and
      // the whole resulting world above, but retain every raw renewal in the trace.
      const edges=a=>JSON.stringify(a.commands.filter(o=>o.op!=='move'));
      const fields=['press','menu','paused','hidden','track','voice','notice'];
      if(feed)fields.push('tab','lock','kind','zone'); // an intentionally delayed view is not itself a failure
      if(!equal||edges(n)!==edges(w)||fields.some(k=>n[k]!==w[k])||n.trim.some((v,i)=>Math.abs(v-w.trim[i])>1e-5))disagreements.push(c.events.length+1);
      c.events.push(row);response.at=c.events.length;prev=response;
      return response;
    }
    const t={step,check,get last(){return prev;},async tap(k,opt={}){const r=await step([k],0,opt);await step([],0,opt);return r;},
      expect(label,r,predicate){
        const a=!!predicate(r.n),b=!!predicate(r.w);
        check(label,a&&b,{step:r.at??0,unity:a,web:b,observed:[compact(r.n),compact(r.w)]});
      }};
    t.hold=async(keys,turns,ms=40)=>{let r;for(let i=0;i<turns;i++)r=await step(keys,ms);return r;};
    t.click=async click=>{
      if(click.startsWith('command:')){
        const matches=prev.n.items.filter(k=>k.startsWith(click+':'));
        assert.equal(matches.length,1,'Expected a unique painted escort order');click=matches[0];
      }
      return step([],0,{click});
    };
    await fn(t);
    c.worldParity=c.events.every(e=>e.equal);
    c.differingSteps=disagreements;
    if(disagreements.length&&!c.checks.some(([,ok])=>!ok))check('unexplained binding, UI or authoritative state difference',false,{steps:disagreements});
  }
  await contracts(test);
  child.stdin.end();assert.equal((await done)[0],0);child=null;
  assert(JSON.stringify(hashes())===JSON.stringify(before),'Source changed during replay; rerun with one consistent revision.');
  assert.deepEqual([...controls].sort(),[...advertised].sort(),'missing or unexpected physical input');
  const summary={sdk:version,node:process.version,controls:[...controls].sort(),cases:cases.length,steps,checks,failed:failures.length,divergentWorlds:cases.filter(c=>!c.worldParity).map(c=>c.id)};
  const header=['case','seat','fixture','hull','controls (first use)','turns','passed','failed','world parity','first differing turn','unmet expectations'];
  const table=cases.map(c=>{
    const controls=[...new Set(c.events.flatMap(e=>e.mouse?[e.mouse==='wheel'?'Wheel':'Right-drag']:e.click?['click:'+e.click]:e.keys))];
    const failed=c.checks.filter(([,ok])=>!ok).map(([label])=>label);
    return [c.id,c.mode,c.fixture,c.hull,controls.join(' '),c.events.length,c.checks.length-failed.length,failed.length,c.worldParity?'yes':'no',c.differingSteps[0]??'',failed.join(' | ')];
  });
  writeFileSync(join(out,'cases.tsv'),[header,...table].map(row=>row.join('\t')).join('\n')+'\n');
  writeFileSync(join(out,'results.json'),JSON.stringify({summary,failures,hashes:before,cases},null,2)+'\n');
  console.log(JSON.stringify(summary));for(const f of failures)console.log('FAIL',f.id,f.what);
  if(failures.length)process.exitCode=1;
}finally{
  if(child&&child.exitCode===null){child.stdin.end();await once(child,'exit');}
  rmSync(temp,{recursive:true,force:true,maxRetries:3});
}
