// Own precisely the Check-D child we start; never discover or kill a process by port/name.
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {existsSync, mkdirSync} from 'node:fs';
import {createServer} from 'node:net';
import {resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

const root = fileURLToPath(new URL('../../', import.meta.url));
const exe = resolve(root, 'Evidence/Builds/Check-D/Builds/Playtest/SolarCutthroats.exe');
export const evidence = resolve(root, 'Evidence/DamageControl');
const ip = '127.0.0.1';

export async function freePort(port = 0) {
  const probe = createServer();
  probe.listen(port, ip);
  await once(probe, 'listening');
  const available = probe.address().port;
  await new Promise(done => probe.close(done));
  return available;
}

export async function player() {
  mkdirSync(evidence, {recursive:true});
  const override=process.argv[3];
  if(override){
    const url=new URL(override);
    if(url.protocol!=='http:'||url.hostname!==ip||!url.port||url.username||url.password||url.pathname!=='/')throw Error('Use a disposable loopback QA server.');
    return {url:url.origin,source:'Isolated QA '+url.origin,stop:async()=>{}};
  }
  let child;
  async function stop() {
    if (!child?.pid || child.exitCode !== null || child.signalCode !== null) return;
    const exited = once(child, 'exit');
    child.kill();
    await exited;
    console.log('Stopped Check-D child', child.pid);
  }
  try {
    if (!existsSync(exe)) throw Error('Missing ' + exe);
    const port = await freePort(39186);
    const url = `http://${ip}:${port}`;
    const args = ['--no-browser', '--port', String(port), '--saves', resolve(evidence, 'Saves').replaceAll('\\','/')];
    child = spawn(exe, args, {cwd:root, windowsHide:true, stdio:['ignore','pipe','inherit']});
    await new Promise((ready, fail) => {
      const timeout = setTimeout(() => fail(Error('No Check-D startup banner after 20 s')), 20000);
      let output = '';
      child.stdout.on('data', data => {
        output += data;
        if (output.includes(url)) { clearTimeout(timeout); ready(); }
      });
      child.once('error', err => { clearTimeout(timeout); fail(err); });
      child.once('exit', code => { clearTimeout(timeout); fail(Error(`Check-D exited ${code}: ${output}`)); });
    });
    console.log('Check-D', child.pid, url);
    return {url, source:exe, stop};
  } catch (error) {
    await stop();
    throw error;
  }
}
