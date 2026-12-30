// Isolate audio-worklet support and fake-source permission in a disposable renderer.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
const browser=await chromium.launch({headless:true,executablePath:process.env.GAME_BROWSER||'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream',...(process.argv.includes('silence')?['--mute-audio']:[])]});
try{
 const bot=await browser.newContext();const origin='http://127.0.0.1:39175';
 const flags=await (await browser.newBrowserCDPSession()).send('Browser.getBrowserCommandLine');
 assert(flags.arguments.includes('--use-fake-device-for-media-stream'));
 await bot.grantPermissions(['microphone'],{origin});const page=await bot.newPage();await page.goto(origin);
 page.on('response',r=>{if(r.url().endsWith('pcm.js'))console.log('pcm request',r.status(),r.headers()['content-type']);});page.on('requestfailed',r=>console.log('request failed',r.url(),r.failure()?.errorText));page.on('pageerror',e=>console.log(e.message));page.on('console',m=>console.log(m.text().slice(0,300)));
 console.log(await page.evaluate(async mode=>{
   const available=await navigator.mediaDevices.enumerateDevices();
   if(!available.some(d=>d.kind==='audioinput'&&/fake/i.test(d.label)))throw Error('No synthetic input present');
   const dev=available.find(d=>d.kind==='audioinput'&&/fake/i.test(d.label));
   const ctx=new AudioContext();await ctx.resume();
   console.log('Context',ctx.state,ctx.currentTime,ctx.sampleRate);const timeout=name=>new Promise((_,bad)=>setTimeout(()=>bad(Error(name+' timed out')),4000));
   console.log('WebCodecs stream track',typeof MediaStreamTrackProcessor);
   const stream=await Promise.race([navigator.mediaDevices.getUserMedia({audio:{deviceId:{exact:dev.deviceId},echoCancellation:true,noiseSuppression:true,channelCount:1},video:false}),timeout('Fake mic')]);
   try{
     if(mode==='track'){
       const input=new MediaStreamTrackProcessor({track:stream.getAudioTracks()[0]});const reader=input.readable.getReader();
       const {value}=await Promise.race([reader.read(),timeout('Track')]);
       const r={format:value.format,frames:value.numberOfFrames,hz:value.sampleRate};value.close();await reader.cancel();return r;
     }
     if(mode==='processor'){
       const source=ctx.createMediaStreamSource(stream),active=ctx.createScriptProcessor(1024,1,1),silent=ctx.createGain();silent.gain.value=0;
       let frames=0,peak=0;active.onaudioprocess=e=>{frames++;peak=Math.max(peak,...e.inputBuffer.getChannelData(0).map(Math.abs))};source.connect(active).connect(silent).connect(ctx.destination);
       await new Promise(f=>setTimeout(f,850));source.disconnect();active.disconnect();silent.disconnect();return {frames,peak};
     }
     await Promise.race([ctx.audioWorklet.addModule(new URL('/pcm.js',location.href).href),timeout('Module after mic')]);
     const src=ctx.createMediaStreamSource(stream);const node=new AudioWorkletNode(ctx,'radio-sampler',{numberOfOutputs:0,processorOptions:{hz:16000,samples:320}});
     let frames=0,peak=0;node.port.onmessage=e=>{frames++;peak=Math.max(peak,...e.data.map(Math.abs))};src.connect(node);
     await new Promise(f=>setTimeout(f,850));src.disconnect();node.disconnect();return {frames,peak,sampleRate:ctx.sampleRate};
   }finally{stream.getTracks().forEach(t=>t.stop());await ctx.close();}
 },process.argv[2]||'track'));
}finally{await browser.close();}
