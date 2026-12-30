// Drive the unpacked Stage-O menu with a clean, throwaway Edge profile. No source injection.
import {chromium} from '../../Playtest/node_modules/playwright-core/index.mjs';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import {join,resolve,dirname} from 'node:path';
import {fileURLToPath} from 'node:url';
const out = resolve(dirname(fileURLToPath(import.meta.url)), '../../Evidence/Portability');
const [mode,dir] = process.argv.slice(2), work=resolve(dir);
assert.equal(dirname(work),out); assert.equal(process.env.TEMP,join(work,'tmp'));
assert(['errors','missing','webgl','resume'].includes(mode));
const url='http://127.0.0.1:39484/', report={mode,errors:[],http:[],unexpected:[],messages:{}};
const flags=['--disable-background-networking','--disable-sync','--disable-component-update','--no-first-run',
    '--disable-breakpad','--disable-crash-reporter','--disable-domain-reliability','--disable-default-apps',
    '--proxy-server=http://127.0.0.1:0','--proxy-bypass-list=127.0.0.1','--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1',
    '--mute-audio',...(mode==='webgl'?['--disable-webgl']:['--use-angle=swiftshader','--enable-unsafe-swiftshader','--enable-webgl'])];
const ctx=await chromium.launchPersistentContext(fs.mkdtempSync(join(work,'edge-')),{
    executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:flags,
    viewport:{width:1280,height:720},serviceWorkers:'block',permissions:[]});
report.engine=ctx.browser()?.version();
try {
    await ctx.route('**/*',route=>{
        const target=route.request().url();
        if(target.startsWith(url)||target.startsWith('blob:'+url)||target.startsWith('data:'))return route.continue();
        report.unexpected.push(target);return route.abort();
    });
    const page=ctx.pages()[0]; await page.bringToFront(); page.setDefaultTimeout(60000);
    page.on('pageerror',e=>report.errors.push(e.message));
    page.on('response',r=>{if(r.status()>=400)report.http.push([r.status(),r.url()]);});
    let last, failure, success;
    page.on('websocket',socket=>{
        assert.equal(socket.url(),'ws://127.0.0.1:39484/flight');
        socket.on('framereceived',({payload})=>{
            if(typeof payload!=='string')return;
            const frame=JSON.parse(payload);
            if(frame.world){last=frame; if(frame.status.includes('Unable to save'))failure=frame.status;
                if(frame.status==='Loadout saved at port')success=frame.status;}
        });
    });
    const text=selector=>page.locator(selector).innerText();
    const shot=async (key,selector)=>{
        const rect=await page.locator(selector).boundingBox();assert(rect);
        const clip={x:Math.max(0,rect.x-12),y:Math.max(0,rect.y-12),width:rect.width+24,height:rect.height+(selector.includes('manifest')?72:24)};
        await page.screenshot({path:join(out,key+'.png'),clip});
    };
    const choose=async n=>{await page.click(`[data-design="${n}"]`);await page.click('#launch');};
    const error=async (n,kind,regex)=>{
        await choose(n); await page.waitForFunction(re=>{
            const el=document.getElementById('note');return el.classList.contains('bad')&&new RegExp(re,'i').test(el.innerText)&&!document.getElementById('menu').hidden&&document.getElementById('loading').hidden;
        },regex.source);
        const note=await text('#note');assert.match(note,regex);
        const geom=await page.evaluate(()=>{const n=document.querySelector('#note'),r=n.getBoundingClientRect();const range=document.createRange();range.selectNodeContents(n);const actual=range.getBoundingClientRect();return {width:r.width,height:r.height,textHeight:actual.height,bottomGap:document.querySelector('#selection').getBoundingClientRect().top-actual.bottom,overflows:n.scrollHeight>n.clientHeight+1,overflow:getComputedStyle(n).overflow};});
        report.messages[kind]={note,geom,retryEnabled:await page.isEnabled('#launch')};await shot(kind,'#commission .manifest');
    };
    await page.goto(url,{waitUntil:'load'});await page.evaluate(()=>document.fonts.ready);
    if(mode==='missing'){
        assert(await page.isDisabled('#launch'));report.messages.missing=await text('#note');
        assert(report.http.some(([code,path])=>code===404&&path===url+'flight.js'));await shot('missing-script','#commission .manifest');
    }else{
        await page.waitForSelector('#launch:enabled');report.messages.menu=await text('#note');
        await page.click('[data-raid="0"]');
        await page.click('#menu .quality'); await page.click('#menu .quality');
        if(mode==='webgl')await error(2,'no-webgl',/webgl/i);
        else if(mode==='errors'){
            await error(5,'busy',/already in use/i);
            await error(10,'corrupt',/cannot recover/i);
            await error(24,'blocked',/permissions/i);
            await choose(2);await page.waitForSelector('#game:visible');await page.waitForFunction(()=>document.querySelector('#wallet').textContent.includes('cr'));
            report.messages.otherHull=await text('#ownCode');assert.match(report.messages.otherHull,/02/);
            const obstacle=join(work,'Capitaine 漁 帳簿','Captain-02.json');
            const cdp=await ctx.newCDPSession(page);
            const box=await page.locator('#compass').boundingBox();
            const clip={x:box.x-12,y:0,width:box.width+24,height:220,scale:1};
            fs.mkdirSync(obstacle);
            try{
                await page.keyboard.press('KeyO');
                await page.locator('#toast:visible').filter({hasText:/unable to save loadout/i}).waitFor({timeout:15000});
                const [frame,toast,visible]=await Promise.all([
                    cdp.send('Page.captureScreenshot',{format:'png',clip}),text('#toast'),text('#compass')]);
                fs.writeFileSync(join(out,'dock-failure.png'),Buffer.from(frame.data,'base64'));
                assert(failure,'Dock fault did not produce a wire status');
                assert.match(toast,/unable to save loadout/i);
                report.messages.dockFailure={wire:failure,toast,notice:last.notice,visible};
            }finally{fs.rmdirSync(obstacle);await cdp.detach();}
            await page.keyboard.press('KeyG');
            await page.waitForFunction(()=>document.querySelector('#berth').innerText.toLowerCase().includes('anchorage'));
            assert(success); assert(fs.existsSync(obstacle));
            report.messages.retry={wire:success,toast:await text('#toast'),saved:JSON.parse(fs.readFileSync(obstacle,'utf8').replace(/^\uFEFF/,'' )).credits};
        }else{
            await choose(5);await page.waitForSelector('#game:visible');
            await page.waitForFunction(()=>document.querySelector('#wallet').textContent.includes('165 cr'));
            report.messages.returning={wallet:await text('#wallet'),toast:await text('#toast'),hull:await text('#ownCode'),kit:last.world.people[0].kit};
            assert.equal(report.messages.returning.kit,1);await shot('reload','#vessel');
        }
    }
    assert.deepEqual(report.errors,[]);assert.deepEqual(report.unexpected,[]);
    await page.close();
}catch(error){
    const page=ctx.pages()[0];
    if(page)report.visible=await page.locator('body').innerText({timeout:3000});
    throw error;
}finally{
    await ctx.close();fs.writeFileSync(join(work,mode+'.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
}
