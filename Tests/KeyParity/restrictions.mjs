// Test deny paths against the authoritative hand, not a stale guest readout. Do not
// infer browser-default activation (Resume/Relaunch) from the gameplay listeners.
const neutral=a=>!a.axes.x&&!a.axes.y&&!a.axes.z;
const idle=a=>!a.press&&!a.commands.length&&!a.tab&&!a.focus&&!a.shots&&!a.voice&&!a.track&&!a.hidden&&neutral(a)&&!a.trim[0]&&!a.trim[1];
export async function restrictions(test,keys){
  for(const mode of ['solo','host','officer'])await test('pause.'+mode,{mode},async t=>{
    await t.step(['W','ArrowUp'],40);
    const closed=await t.step(['Escape']);await t.step();
    t.expect('Escape neutralizes helm and opens Options',closed,a=>a.menu&&a.paused===(mode==='solo')&&neutral(a)&&!a.trim[1]);
    const base=closed.n.frame;
    for(const k of keys.filter(k=>!['Escape','Wheel','Right-drag'].includes(k))){
      const held=await t.step([k],10);
      t.expect('Options blocks gameplay '+k,held,a=>idle(a)&&a.menu);await t.step();
    }
    for(const mouse of ['wheel','down','drag','up'])t.expect('no camera '+mouse+' in Options',await t.step([],0,{mouse}),a=>a.pose.zoom===72&&Math.abs(a.pose.az)===88);
    t.expect('only solo pauses the authoritative clock',t.last,a=>mode==='solo'?a.frame===base:a.frame>base);
    const resumed=await t.tap('Escape');t.expect('Escape resumes',resumed,a=>!a.menu&&!a.paused&&neutral(a));
    t.expect('post-resume panel command works',await t.tap('K'),a=>a.tab===3);
  });
  for(const mode of ['solo','host','officer'])await test('radio.binding-'+mode,{mode},async t=>{
    t.expect('V push edge enabled only online (synthetic boundary)',await t.step(['V']),a=>a.voice===(mode!=='solo'));
    t.expect('V release edge clears push',await t.step(),a=>!a.voice);
  });
  for(const mode of ['officer','deckhand']){
    await test('crew.advertising-'+mode,{mode},async t=>{
      await t.tap('Tab');const chart=t.last;await t.tap('U');const u=t.last;
      const enter=await t.tap('Enter');const home=await t.tap('P');
      t.check('Chart and Trade must not advertise unusable pilot commands to crew',['n','w'].every(k=>!chart[k].items.some(id=>id==='course'||id.startsWith('course:'))&&!u[k].items.some(id=>id==='course'||id.startsWith('course:'))&&!u[k].items.includes('home')||enter[k].order==='course'&&home[k].order==='course'),
        {chart:chart.n.items.some(id=>id==='course'||id.startsWith('course:')),trade:u.n.items,enter:enter.n.order,home:home.n.order,lockBefore:u.n.lock,lockAfter:home.n.lock,notice:home.n.notice});
    });
    await test('crew.helm-'+mode,{mode},async t=>{
      t.expect('1 refused away from captain berth',await t.tap('1'),a=>a.order==='!room'&&a.room==='Cabin'&&a.notice.includes('captain'));
      const start=t.last.n;
      t.expect('W walks forward from the assigned berth, not the origin',await t.step(['W'],125),a=>a.room==='Cabin'&&a.axes.z===1&&a.x===start.x&&Math.abs(a.z-start.z-.6)<1e-5&&!a.throttle&&!a.yaw);
      t.expect('release clears the walking lease',await t.step(),neutral);
      for(const [key,op] of [['C','brake'],['Enter','course'],['P','course'],['O','dock'],['G','room'],['L','flare']]){
        const prev=t.last;
        const action=await t.tap(key);
        // Home cannot change the lock on a guest while waiting for a denial.
        if(key==='P'){
          for(const k of ['n','w']){
            const v=action[k];
            t.check(k+' P refused locally with exact explanation and no retarget',v.order===''&&v.lock===prev[k].lock&&v.signal>prev[k].signal&&/captain/i.test(v.notice)&&!v.docked&&!v.nav&&v.room==='Cabin'&&v.flares===6,{order:v.order,notice:v.notice,lock:v.lock});
          }
        }else t.expect(key+' denied while not authorized',action,a=>a.order==='!'+op&&!a.docked&&!a.nav&&a.room==='Cabin'&&a.flares===6);
        if(key==='G')t.expect('a rejected G should not open Trade at sea',action,a=>a.tab!==6);
      }
    });
    await test('crew.mine-'+mode,{mode,fixture:'ore'},async t=>{
      await t.tap('N');
      t.expect('crew cutter works without a helm role',await t.tap('M'),a=>a.order==='mine'&&a.mine===a.firstOre&&a.rockOwner===a.ship);
      await t.hold([],2,125);t.expect('crew can stop cutting',await t.tap('M'),a=>a.order==='mine'&&!a.mine);
    });
    await test('crew.watch-'+mode,{mode},async t=>{
      await t.tap('5');await t.hold([],2,125);
      t.expect('crew lookout can spot',await t.tap('F'),a=>a.order==='spot'&&a.spot===14);
      t.expect('crew lookout can intercept',await t.tap('L'),a=>a.order==='flare'&&a.flares===5);
      t.expect('crew lookout can fire',await t.tap('Space'),a=>a.order==='fire'&&a.ammo===69);
    });
    await test('crew.gun-'+mode,{mode},async t=>{
      await t.tap('4');await t.hold([],2,125);
      t.expect('crew gunner changes round',await t.tap('F'),a=>a.kind===1&&a.press==='round');
      t.expect('crew gunner fires independently',await t.tap('Space'),a=>a.shot?.kind===1&&a.order==='fire');
    });
    await test('crew.ashore-'+mode,{mode,fixture:'docked'},async t=>{
      t.expect('G works ashore',await t.tap('G'),a=>a.room==='Market'&&a.tab===6);
      await t.hold([],2,125);t.expect('F shows crew, not cast off',await t.tap('F'),a=>a.tab===5&&a.docked);
      t.expect('O cannot cast off for captain',await t.tap('O'),a=>a.order==='!dock'&&a.docked);
    });
  }
  await test('crew.blade',{fixture:'duel',mode:'deckhand'},async t=>{
    t.expect('no sidearm for boarding deckhand',await t.tap('F'),a=>a.press==='terms'&&a.tab===5&&!a.order&&a.enemyHp===240);
    t.expect('deckhand can still strike',await t.tap('Space'),a=>a.order==='strike'&&a.enemyHp<240);
  });
  await test('crew.defend',{fixture:'invader',mode:'deckhand'},async t=>{
    t.expect('lookout exception permits repelling invaders',await t.tap('Space'),a=>a.order==='strike'&&a.commands[0].k===1&&a.enemyHp<240);
  });
  await test('crew.under-orders',{fixture:'escort'},async t=>{
    const original=t.last.n.fleetOrder;
    t.expect('flagship owns steering',await t.step(['W']),a=>a.order==='!move'&&neutral(a)&&a.nav===original);await t.step();
    for(const k of ['C','Enter'])t.expect('flagship blocks '+k,await t.tap(k),a=>a.order.startsWith('!')&&a.nav===original);
    const prior=t.last,home=await t.tap('P');
    for(const k of ['n','w']){
      const v=home[k];
      t.check(k+' flagship blocks P before dispatch, explains why and preserves both locks',v.order===''&&v.nav===original&&v.lock===prior[k].lock&&v.signal>prior[k].signal&&/Flagship course/.test(v.notice),{order:v.order,notice:v.notice,nav:v.nav});
    }
    await t.tap('J');t.expect('desert restores helm with penalty',await t.click('break'),a=>a.deserter&&!a.leader&&!a.fleetOrder);
    t.expect('fresh steering after desertion',await t.step(['W'],50),a=>a.throttle>0);
  });
  for(const fixture of ['gun-busy','gun-cycle-busy','watch-busy','watch-cycle-busy'])await test('occupied.'+fixture,{fixture,mode:'host'},async t=>{
    const gun=fixture.startsWith('gun'),key=gun?'4':'5',alt=gun?'gun:5':'look:2',room=gun?'Gun':'Lookout';
    const old=t.last.n.stationOwners.join();
    const first=await t.tap(key);const next=await t.tap(key);
    t.expect('human occupant is not displaced',next,a=>a.stationOwners.join()===old);
    t.check(key+' can reach a free station rather than retrying the same human-occupied slot',first.n.order==='room'||next.n.order==='room',{owner:old,first:first.n.commands,second:next.n.commands,notice:next.n.notice});
    await t.tap('I');t.expect('I can still select an available station',await t.click(alt),a=>a.room===room&&a.order==='room');
  });
  for(const [fixture,key,op] of [['combat','L','flare'],['combat','B','board'],['combat','G','room'],['combat-lock','O','dock'],['drifting','Enter','course'],['drifting','Space','special'],['empty','Space','fire'],['dry','L','flare'],['far','Space','special'],['boarded','4','room'],['boarded','1','room'],['boarded','6','room'],['boarded','M','mine']]){
    await test('denied.'+fixture+'-'+key,{fixture},async t=>{
      t.expect(key+' denied and explained',await t.tap(key),a=>a.order==='!'+op&&a.signal>0&&a.notice.length>0&&!a.shots&&!a.mine&&!a.docked);
    });
  }
  for(const fixture of ['exiled','medbay','surrender'])await test('restricted.'+fixture,{fixture},async t=>{
    const start=t.last;
    for(const key of ['Space','F','L','B','M','P','O','C','Enter','E','G']){
      t.expect('no combat/navigation/economy from '+fixture+' '+key,await t.tap(key),a=>a.commands.every(c=>!c.ok||c.op==='move')&&!a.nav&&!a.shots&&!a.focus&&!a.mine&&!a.docked);
    }
    if(fixture!=='surrender'){
      t.expect('cannot take a gun',await t.tap('4'),a=>a.room===start.n.room&&a.commands.every(c=>!c.ok));
      const result=await t.tap('K');
      t.check('same panel availability while '+fixture,result.n.tab===result.w.tab,{unity:result.n.tab,web:result.w.tab,gunLabels:result.w.items});
      t.expect('no stale attack orders or hidden panel during '+fixture,result,a=>!a.tab&&!a.items.length&&!a.secondaryKey&&!a.primary&&/skiff|medbay/i.test(a.warning)&&!/steer|throttle|fire/i.test(a.tip));
    }else t.expect('inert helm receives no thrust under surrender',await t.step(['E'],125),a=>!a.pitch&&!a.throttle&&!a.nav);
  });
  for(const fixture of ['loss','air'])await test('loss.'+fixture,{fixture},async t=>{
    const ship=t.last.n.ship;
    const keys=['Tab','I','J','F2','Y','Z','X','N'];
    for(const key of keys)await t.tap(key);
    t.expect('loss card suspends underlying helm and panel shortcuts',t.last,a=>!a.tab&&!a.track&&!a.hidden&&a.zone===1&&a.kind===0&&a.lock===a.rival);
    const early=await t.tap('Space');t.expect('early Space cannot relaunch',early,a=>a.ship===ship&&a.wreck>25&&!a.commands.length&&!a.tab&&!a.items.length);
    t.check('same handling of early Space during rescue countdown',early.n.order===early.w.order,{unity:early.n.order,web:early.w.order,shipChanged:early.n.ship!==ship||early.w.ship!==ship});
  });
  await test('loss.relaunch',{fixture:'ready'},async t=>{
    const old=t.last.n.ship;
    t.expect('enabled rescue button returns crew',await t.click('relaunch'),a=>a.ship!==old&&a.mode==='Sailing'&&a.order==='relaunch');
  });
  await test('guest.captain-dock',{mode:'captain',fixture:'free'},async t=>{
    await t.tap('P');for(let i=0;i<360&&t.last.n.nav;i++)await t.step([],125);
    await t.hold([],2,125);
    t.expect('pilot reaches guest docking range',t.last,a=>!a.nav&&a.portRange<=99);
    t.expect('a guest captain can dock',await t.tap('O'),a=>a.order==='dock'&&a.docked);
    await t.hold([],2,125);
    t.expect('Trade opens after acknowledged docking like local captain',t.last,a=>a.tab===6);
    await t.tap('G');await t.hold([],2,125);await t.tap('O');await t.hold([],2,125);
    t.expect('Trade closes on acknowledged cast-off',t.last,a=>!a.docked&&a.tab===0);
  });
  // Gate the same gesture on the *host* snapshot, independent of the JS feed.
  for(const [mode,k,second,label,goal] of [
    ['captain','4','F','gun',a=>a.room==='Gun'&&!a.focus&&a.kind===1],
    ['officer','4','F','gun',a=>a.room==='Gun'&&!a.focus&&a.kind===1],
    ['deckhand','5','F','mark',a=>a.room==='Lookout'&&a.order==='spot'&&a.spot===14],
    ['captain','4','Space','primary',a=>a.room==='Gun'&&a.order==='fire'&&a.shot?.kind===0],
    ['captain','4','4','cycle',a=>a.room==='Gun'&&a.slot===3],
    ['captain','2','E','hatch',a=>a.room==='Deck'&&a.order==='use']
  ])for(const delayed of [false,true])await test('guest.'+mode+'-'+label+'-'+(delayed?'before-ack':'after-ack'),{mode},async t=>{
    await t.step([k],8);await t.step([],8);if(!delayed)await t.hold([],2,125);
    t.expect('host room changed; guest readout '+(delayed?'still old':'caught up'),t.last,a=>a.hostDeck!==a.viewDeck?delayed:!delayed);
    t.expect('guest '+k+' then '+second+' reaches '+label,await t.tap(second),goal);
  });
  // Closely spaced edges: suppress only the response snapshot between the two keys,
  // as happens inside a single Bridge dispatch batch. Neither packet nor input is edited.
  for(const [k,second,expected,check] of [
    ['4','Space','fire the battery from a new seat',a=>a.room==='Gun'&&a.order==='fire'&&a.shot?.kind===0],
    ['4','4','cycle to the next starboard gun',a=>a.room==='Gun'&&a.slot===3],
    ['N','Enter','plot the selected ore course',a=>a.nav===a.firstOre],
    ['4','F','change round, not order volley',a=>a.room==='Gun'&&a.kind===1&&!a.focus],
    ['5','F','mark, not order volley',a=>a.room==='Lookout'&&a.spot===14&&!a.focus],
    ['N','F','plot ore course',a=>a.nav===a.firstOre],
    ['2','E','use the hatch, not send lift',a=>a.room==='Deck'],
    ['2','F','refill, not order volley',a=>a.room==='Cabin'&&!a.focus&&a.press==='cabin'],
    ['O','F','cast off after docking',a=>!a.docked&&a.order==='dock'],
  ])for(const feed of [true,false])await test((feed?'fresh.':'burst.')+k+'-'+second,{fixture:k==='4'&&second==='F'?'broadside':'combat'},async t=>{
    await t.step([k],8,{feed});await t.step([],8,{feed});const action=await t.tap(second);
    t.expect(k+' then '+second+': '+expected,action,check);
    if(k==='4'&&second==='F')t.expect('ammunition change must not launch an AI broadside',await t.hold([],2,125),a=>!a.shots&&a.ammo===70);
  });
}
