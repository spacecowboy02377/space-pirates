// Offline document only. No game, server, personal profile or hardware acceleration.
const { strict: assert } = require('node:assert');
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const root = path.resolve(__dirname, '../..');
const doc = path.join(root, 'Docs/First-voyage.html');
const route = ['choose','contract','course','mine','bank','disable','board','duel','terms','prize'];

async function checkLayout(page, id, width) {
  const problems = await page.evaluate(()=>{
    const issues = [];
    const box = element => element.getBoundingClientRect();
    const view = document.querySelector('article.current');
    const image = box(view.querySelector('.scene img'));
    const intersects = (a,b) => a.left<b.right && b.left<a.right && a.top<b.bottom && b.top<a.bottom;
    const [a,b] = [...view.querySelectorAll('.pin')].map(box);
    if(intersects(a,b)) issues.push('colliding markers');
    for(const spot of view.querySelectorAll('.spot,.pin')) {
      const r = box(spot);
      if(r.left<image.left-.5 || r.top<image.top-.5 || r.bottom>image.bottom+.5 || r.right>image.right+.5) issues.push('misplaced '+spot.className);
    }
    for(const e of document.querySelectorAll('a,button,summary')) {
      const r = box(e);
      if(!r.width) continue;
      if(r.width<43.95 || r.height<43.95) issues.push('small control: '+e.innerText);
      if(r.left<-.5 || r.right>innerWidth+.5) issues.push('clipped control: '+e.innerText);
    }
    if(document.documentElement.scrollWidth>innerWidth) issues.push('horizontal overflow');
    if(document.getAnimations().length) issues.push('motion despite reduced preference');
    if(!matchMedia('(prefers-reduced-motion:reduce)').matches) issues.push('media emulation inactive');
    return issues;
  });
  assert.deepEqual(problems,[],`${width}px ${id}: ${problems.join(', ')}`);
}

async function check() {
  assert.ok(fs.existsSync(doc), 'First voyage must ship as a single file in Docs');
  const size = fs.statSync(doc).size;
  assert.ok(size < 2 * 1024 * 1024, `${size} bytes exceeds portable guide limit`);
  const scratch = process.env.HERMES_HOME ? path.join(process.env.HERMES_HOME,'cache','scratch') : require('node:os').tmpdir();
  const tmp = fs.mkdtempSync(path.join(scratch,'FirstChart-'));
  for (const name of ['TMP','TEMP','TMPDIR']) process.env[name] = tmp;
  const isolated = path.join(tmp,'Captain test.html');
  fs.copyFileSync(doc, isolated, fs.constants.COPYFILE_EXCL);
  const url = pathToFileURL(isolated).href;
  const errors = [];
  let browser;
  try {
    const { chromium } = require(require.resolve('playwright-core', { paths:[path.join(root,'Playtest')] }));
    browser = await chromium.launch({headless:true,
      executablePath:process.env.GAME_BROWSER || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
      args:['--disable-gpu','--disable-gpu-compositing','--disable-gpu-rasterization','--disable-webgl',
            '--disable-software-rasterizer','--disable-background-networking','--disable-component-update',
            '--disable-sync','--no-first-run','--host-resolver-rules=MAP * ~NOTFOUND']});
    const page = await browser.newPage({offline:true, viewport:{width:1366,height:768}});
    page.setDefaultTimeout(3500);
    page.on('pageerror',e=>errors.push(e.message));
    page.on('console',m=>{ if(m.type()==='error') errors.push(m.text().slice(0,140)); });
    page.on('request',r=>{ if(r.url().split('#')[0]!==url && !r.url().startsWith('data:')) errors.push('Unexpected request: '+r.url().slice(0,80)); });
    await page.goto(url);
    async function at(id) {
      await page.locator(`article#${id}:visible`).waitFor();
      assert.equal(await page.locator('article:visible').count(),1);
      assert.equal(await page.locator('nav a[aria-current="step"]').getAttribute('href'),'#'+id);
    }
    await at(route[0]);
    for (const step of route.slice(1)) {
      await page.keyboard.press('ArrowRight');
      await at(step);
    }
    await page.keyboard.press('ArrowRight');
    await at('prize');
    await page.keyboard.press('ArrowLeft');
    await at('terms');
    await page.locator('nav a[href="#bank"]').click();
    await at('bank');
    await page.reload();
    await at('bank');
    const images = await page.evaluate(async()=>{
      await document.fonts.ready;
      await Promise.all([...document.images].map(x=>x.decode()));
      return [...document.images].map(x=>({width:x.naturalWidth,alt:x.alt,inline:x.src.startsWith('data:')}));
    });
    assert.equal(images.length,31);
    assert.ok(images.every(img=>img.width && img.inline));
    assert.ok(images.slice(1).every(img=>img.alt.length>8));
    // Inspect the printed instructions, not just the existence of navigation stops.
    const keysets = [['Esc'],['O','G','W','D','E'],['N','Tab','Enter'],['M','C'],['P','O','F1'],
                    ['Esc','T','K','Space'],['Enter','B'],['J','2','3','F','Space'],['Space','B'],['J','Tab','P','O']];
    for (const [n,slug] of route.entries()) {
      const keys = await page.locator(`#${slug} .orders :is(li,.check) kbd`).allTextContents();
      for (const key of keysets[n]) assert.ok(keys.includes(key),`${slug}: ${key} must be in the main instructions`);
    }
    assert.deepEqual(await page.evaluate(()=>[...document.fonts].map(f=>f.status)),['loaded','loaded','loaded']);
    const guides = await page.locator('footer a').evaluateAll(links=>links.map(a=>a.getAttribute('href')));
    assert.deepEqual(guides,['Field-guide.md','Shipyard.html','Stations.html#stations','Damage-control.html','Stations.html#boarding','Private-match.html']);
    for(const link of guides){
      const [file, section] = link.split('#');
      const target = path.join(root,'Docs',file);
      assert.ok(fs.existsSync(target),`Missing companion guide: ${file}`);
      if(section) assert.ok(fs.readFileSync(target,'utf8').includes(`id="${section}"`),`Missing ${link}`);
    }
    await page.keyboard.press('Home');
    await at('choose');
    await page.keyboard.press('ArrowLeft');
    await at('choose');
    await page.getByRole('link',{name:'Jump to raid'}).click();
    await at('disable');
    await page.goBack(); await at('choose');
    await page.goForward(); await at('disable');
    await page.keyboard.press('End'); await at('prize');
    await page.getByRole('link',{name:/Start again/}).click(); await at('choose');
    await page.keyboard.press('Tab');
    assert.equal(await page.evaluate(()=>document.activeElement.getAttribute('aria-controls')),'choose-A');
    await page.keyboard.press('Tab');
    await page.keyboard.press('Enter');
    assert.equal(await page.locator('article:visible .reading:visible').getAttribute('id'),'choose-B');
    await page.keyboard.press('Shift+Tab');
    await page.keyboard.press('Space');
    assert.equal(await page.locator('article:visible .reading:visible').getAttribute('id'),'choose-A');
    for (const slug of route) {
      await at(slug);
      const step = page.locator(`article#${slug}`);
      const active = step.locator('.reading:visible');
      for (const letter of ['A','B']) {
        const pin = step.getByRole('button',{name:new RegExp('^Inspect '+letter+':')});
        await pin.click();
        assert.equal(await pin.getAttribute('aria-pressed'),'true');
        assert.equal(await active.getAttribute('id'),slug+'-'+letter);
        assert.ok((await active.innerText()).length>28);
        assert.equal(await step.locator('.pin[aria-pressed="true"]').count(),1);
      }
      const help = step.locator('summary');
      await help.click(); assert.ok(await step.locator('details p').isVisible());
      await help.press('Space'); assert.ok(await step.locator('details p').isHidden());
      await step.locator('.next').click();
    }
    await at('choose');
    await page.locator('.current .next').click(); await at('contract');
    await page.locator('.current .prev').click(); await at('choose');
    await page.emulateMedia({reducedMotion:'reduce'});
    const widths=[320,390,768,850,1024,1280,1366];
    const snapshots = new Map();
    for(const width of widths){
      await page.setViewportSize({width,height:width<768?680:768});
      for(const id of route){
        await page.locator(`nav a[href="#${id}"]`).click();
        await at(id);
        await checkLayout(page,id,width);
        if(width===320 || width===1366){
          const view=page.locator('article:visible');
          for (const mark of ['A','B']) {
            await view.locator(`[data-letter="${mark}"] .pin`).click();
            assert.equal(await view.locator('.reading:visible').getAttribute('id'),id+'-'+mark);
            if(documented(width,id,mark)) {
              await page.mouse.move(0,0);
              snapshots.set(`${width}-${id}-${mark}.png`,await page.screenshot({fullPage:true}));
            }
          }
        }
      }
    }
    const cue = page.locator('.current .orders button').first();
    assert.ok(await cue.isVisible(),'Matching letter beside instructions also inspects the close-up');
    await cue.click();
    assert.equal(await page.locator('.current .reading:visible').getAttribute('id'),'prize-A');
    await page.goto(url+'#not-a-step'); await at('choose');
    await page.goto(url+'#duel'); await at('duel');
    const phone=await browser.newPage({viewport:{width:320,height:640},offline:true,hasTouch:true,isMobile:true,reducedMotion:'reduce'});
    phone.on('pageerror',e=>errors.push(e.message));
    await phone.goto(url);
    await phone.locator('nav [href="#terms"]').tap();
    await phone.locator('#terms .spot[data-letter=B] button').tap();
    const terms = phone.locator('#terms .orders');
    assert.ok(await phone.locator('#terms-B').isVisible());
    assert.match(await terms.innerText(),/click accept their crew/i);
    await terms.locator('.cue').first().tap();
    assert.ok(await phone.locator('#terms-A').isVisible());
    await phone.locator('#terms .next').tap();
    assert.ok(await phone.locator('#prize').isVisible());
    await phone.close();
    await page.emulateMedia({media:'print'});
    assert.equal(await page.locator('article:visible').count(),route.length);
    assert.equal(await page.locator('.reading:visible').count(),route.length*2);
    const plain = await browser.newPage({offline:true,javaScriptEnabled:false,viewport:{width:320,height:640}});
    await plain.goto(url);
    assert.equal(await plain.locator('article:visible').count(),route.length);
    assert.equal(await plain.locator('.reading:visible').count(),route.length*2);
    assert.equal(await plain.locator('.pin:visible').count(),0);
    await plain.close();
    assert.deepEqual(errors,[]);
    console.log(`PASS ${size} bytes, ${route.length} offline steps, 20 readings, 10 recoveries, navigation and six local links`);
    console.log(`PASS ${widths.length*route.length} reduced-motion layouts, ${widths.join('/')} px, keyboard, touch, print and no-script fallback, no external requests or console errors`);
    if(process.argv.includes('--proof')) {
      const dir=fs.mkdtempSync(path.join(root,'Evidence/FirstChart/check-'));
      for(const [name,data] of snapshots) fs.writeFileSync(path.join(dir,name),data,{flag:'wx'});
      const report={document:'Docs/First-voyage.html',bytes:size,sha256:require('node:crypto').createHash('sha256').update(fs.readFileSync(doc)).digest('hex'),
        browser:browser.version(),offline:true,route,widths,images:images.length,links:guides,frames:[...snapshots.keys()],errors};
      fs.writeFileSync(path.join(dir,'result.json'),JSON.stringify(report,null,2)+'\n',{flag:'wx'});
      console.log('Proof:',path.relative(root,dir));
    }
  } finally {
    if(browser) await browser.close();
    fs.rmSync(tmp,{recursive:true,force:true,maxRetries:4});
  }
}
function documented(width,id,mark){
  return process.argv.includes('--proof') && (width===1366 ? ['choose-B','mine-B','bank-B','disable-A','terms-B'] : ['board-A','prize-B']).includes(id+'-'+mark);
}
check().catch(e=>{console.error(e); process.exitCode=1;});
