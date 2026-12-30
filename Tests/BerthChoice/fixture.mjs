import assert from 'node:assert/strict';
import { createHash, randomBytes } from 'node:crypto';
import { spawn, spawnSync } from 'node:child_process';
import { createInterface } from 'node:readline';
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import net from 'node:net';

const root = fileURLToPath(new URL('../../', import.meta.url));
const project = join(root, 'Tests/BerthChoice');
const stage = join(root, 'Evidence/Builds/Stage-M');
const evidence = join(root, 'Evidence/BerthChoice');
export const origin = 'http://127.0.0.1:39479';
export const hash = data => createHash('sha256').update(data).digest('hex');
export const pin = {
  'SolarCutthroats.exe':'c717b84df5be8d245b96c8cad14affe1019aa057b707de31a3870b93aebceee4',
  'SolarCutthroats.dll':'fe64853e037956213618bc07c6583d236e9dd8b47ca3632cc555efab19804346',
  'SolarCutthroats.runtimeconfig.json':'2927e7d9a65748a82c4f265a0c9c1876a5ee233d9f5283881e0966e81ca94e14',
  'SolarCutthroats.deps.json':'ee0f4d80f26cb5da71b65c453a19404dfe9c1829ed7eac0722aec5e350e3ccf3',
  'Flight/index.html':'4ac64bdc11b2fd20f8cb6f7e057d311f769482eeb13da6afc0c00568f4011671',
  'Flight/flight.js':'d79d6c4c5d42334aead7dfdc858964bd4f518b1df8daf41fde5acff01ee329aa',
  'Flight/style.css':'b847f8e8e50bf6919418d49d9eb820b4a36da3904f35937f774d2f731f743b09'
};
function frozen() {
  const hashes = Object.fromEntries(Object.keys(pin).map(file => [file, hash(readFileSync(join(stage, file)))]));
  assert.deepEqual(hashes, pin, 'Refusing a different build');
  return hashes;
}
function canBind(port) {
  return new Promise((yes, no) => {
    const s = net.createServer();
    s.on('error', no);
    s.listen({ host:'127.0.0.1', port, exclusive:true }, () => s.close(() => yes(port)));
  });
}
function bound(promise, ms, failure) {
  let timeout;
  return Promise.race([promise, new Promise((_, fail) => {timeout = setTimeout(() => fail(Error(failure)), ms);})])
    .finally(() => clearTimeout(timeout));
}
function build(tmp, bin, run) {
  const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT:'1', DOTNET_NOLOGO:'1',
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE:'1', DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE:'1', MSBuildEnableWorkloadResolver:'false', MSBUILDDISABLENODEREUSE:'1' };
  for (const key of ['DOTNET_CLI_HOME','TEMP','TMP','TMPDIR','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH',
    'NUGET_PLUGINS_CACHE_PATH','NUGET_SCRATCH','APPDATA','LOCALAPPDATA']) {
    env[key] = join(tmp, key); mkdirSync(env[key]);
  }
  const args = ['build','BerthChoice.csproj','-c','Release','-o',bin,'--disable-build-servers','-nr:false','-m:1',
    `-p:BaseIntermediateOutputPath=${join(tmp,'obj')}/`, `-p:BaseOutputPath=${join(tmp,'out')}/`];
  const b = spawnSync('dotnet', args, {cwd:project, windowsHide:true, env, encoding:'utf8', timeout:60000});
  writeFileSync(join(run.dir,'build.txt'), b.stdout + b.stderr);
  assert.equal(b.status, 0, b.error?.message || b.stdout + b.stderr);
  run.dll = hash(readFileSync(join(bin, 'SolarCutthroats.dll')));
  assert.equal(run.dll, pin['SolarCutthroats.dll']);
}

export function fixture() {
  assert.equal(realpathSync(stage), resolve('D:/space pirates/Evidence/Builds/Stage-M'));
  const hashes = frozen();
  mkdirSync(evidence, {recursive:true});
  assert.equal(realpathSync(evidence), resolve('D:/space pirates/Evidence/BerthChoice'));
  const dir = mkdtempSync(join(evidence, 'run-'));
  const tmp = join(dir,'private'), bin = join(tmp,'bin'), saves = join(dir,'disposable');
  mkdirSync(tmp); mkdirSync(saves);
  const run = {dir, hashes, started:new Date().toISOString(), origin, players:[], states:{}, shots:{}, children:[], closed:[]};
  const code = randomBytes(16).toString('hex');
  const redact = s => s.replaceAll(code,'[redacted]');
  const flush = () => writeFileSync(join(dir,'report.json'),redact(JSON.stringify(run,null,2))+'\n');
  const children = [];
  let lines, captain;
  function start(exe,args) {
    const process = spawn(exe,args,{cwd:tmp,windowsHide:true,stdio:['pipe','pipe','pipe']});
    const meta = {pid:process.pid, exe,args,errors:''}; run.children.push(meta);
    const end = new Promise(done => {
      process.once('close',(exit,signal) => {Object.assign(meta,{exit,signal}); done();});
      process.on('error', e => {meta.errors += e.message;});
    });
    process.stderr.on('data', data => {meta.errors += data;});
    process.stdin.on('error', e => {meta.errors += e.message;});
    const out = createInterface({input:process.stdout})[Symbol.asyncIterator]();
    const handle = {process, end, out}; children.push(handle); return handle;
  }
  const live = p => p.pid && p.exitCode===null && p.signalCode===null;
  function abort() { for (const {process:p} of children) if (live(p)) p.kill(); }
  process.on('exit',abort);
  async function state(label, command = 'state') {
    if (command) captain.process.stdin.write(command+'\n');
    const {done,value} = await bound(lines.next(),12000,`Captain timed out: ${label}`);
    assert(!done, 'Captain exited: '+run.children[0].errors);
    const snapshot = JSON.parse(value);
    assert.equal(snapshot.command,command || 'state');
    if (label) run.states[label] = snapshot;
    return snapshot;
  }
  async function boot() {
    await canBind(39479);
    build(tmp,bin,run);
    captain = start('dotnet',[join(bin,'BerthChoice.dll')]);
    lines = captain.out;
    captain.process.stdin.write(code+'\n');
    const startState = await state('ready',null);
    run.tcp = startState.port;
    assert(run.tcp >= 1024 && run.tcp !== 39479);
    assert.deepEqual(readdirSync(saves),[]);
    const player = start(join(stage,'SolarCutthroats.exe'),['--no-browser','--port','39479','--saves',saves,'--site',join(stage,'Flight')]);
    const banner = await bound(player.out.next(),20000,'No Stage-M banner');
    assert.equal(banner.value, 'SOLAR CUTTHROATS   /   '+origin, 'Not our server; refusing to navigate');
    run.banner = banner.value;
    // No SDK, browser profile or output is put beside the frozen player.
    process.env.TMPDIR = process.env.TMP = process.env.TEMP = tmp;
    return startState;
  }
  async function close() {
    try {
      if (captain && live(captain.process)) {
        captain.process.stdin.end('quit\n');
        await bound(captain.end,3000,'Captain did not shut down');
      }
    } finally {
      abort(); await Promise.all(children.map(child => child.end)); process.off('exit',abort);
      if (run.banner) run.closed.push(await canBind(39479));
      if (run.tcp) run.closed.push(await canBind(run.tcp));
      run.saveFiles = readdirSync(saves);
      run.frozenAfter = !!frozen();
      rmSync(tmp,{recursive:true,force:true,maxRetries:4});
      flush();
    }
  }
  return {run,code,boot,state,flush,redact,close};
}
