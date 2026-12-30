// The same Space, F, E and B keys have different promises in different rooms.
export async function contexts(test){
  for(const hull of [2,5,10,24])await test('combat.hull-'+hull,{hull},async t=>{
    const x=await t.tap('Space');
    t.expect('Space fires one lance at the lock',x,a=>a.press==='primary'&&a.order==='special'&&a.shots===1&&a.shot.kind===4&&a.shot.target===a.lock&&a.special===18);
    t.expect('cooldown rejects a repeat lance',await t.tap('Space'),a=>a.order==='!special'&&a.shots===1);
    await t.tap('4');await t.tap('X');await t.tap('Z');
    t.expect('X and Z reach the shot kind and section from the selected gun',await t.tap('Space'),a=>a.order==='fire'&&a.shot?.area===2&&a.shot.kind===1&&a.ammo===69);
  });
  await test('combat.raid',{fixture:'raid'},async t=>{
    await t.tap('K');await t.click('area:4');await t.tap('K');
    t.expect('advertised Ion drive opening reaches the lance',await t.tap('Space'),a=>a.shot?.area===4&&a.shot.kind===4);
    t.expect('stock Raid rival disabled by opening shot',await t.hold([],8,125),a=>a.rivalMode==='Drifting');
    t.expect('Enter closes on drifting rival',await t.tap('Enter'),a=>a.nav===a.rival&&a.order==='course');
    for(let i=0;i<125&&t.last.n.range>=64&&t.last.n.rivalMode==='Drifting';i++)await t.step([],125);
    t.expect('B can board before the rival repairs',await t.tap('B'),a=>a.order==='board'&&a.aboard===a.rival);
  });
  await test('combat.orders',{fixture:'broadside'},async t=>{
    await t.tap('Z');t.expect('F directs the gun crews to the section',await t.tap('F'),a=>a.press==='volley'&&a.order==='focus'&&a.focus===a.lock&&a.aim===a.zone);
    t.expect('AI watch actually fires',await t.hold([],2,125),a=>a.shots>0&&a.shot.area===2&&a.ammo<70);
    const fired=t.last.n;
    t.expect('F shows a lit, target-bound Hold',t.last,a=>a.strip==='Hold fire'&&a.holdLit&&a.secondaryKey==='hold:'+fired.lock);
    t.expect('second F holds that lock rather than toggling',await t.tap('F'),a=>a.press==='hold:'+fired.lock&&a.order==='focus'&&a.commands[0].n===fired.lock&&a.commands[0].k===1&&!a.focus&&!a.holdLit);
    t.expect('no more crew launches after Hold',await t.hold([],12,125),a=>!a.focus&&a.ammo===fired.ammo);
  });
  await test('combat.order-label',{},async t=>{
    await t.tap('F');await t.tap('K');
    const row=t.last.packet.ui.items.find(i=>i.sub==='F'),text=row?.text;
    const before=t.last;const result=await t.tap('F');
    t.expect('F actually stops this volley',result,a=>a.order==='focus'&&a.focus===0);
    t.check('K should name the same stop action as the command strip',text==='Hold fire'&&before.n.strip===text&&before.w.strip===text,{row:text,unity:before.n.strip,web:before.w.strip,focusAfter:result.n.focus});
    t.expect('K exposes Hold for the locked vessel',before,a=>row?.key==='hold:'+a.lock&&a.items.includes(row.key));
    t.expect('fresh F rearms the lock before the K click',await t.tap('F'),a=>a.order==='focus'&&a.focus===a.lock&&a.holdLit);
    if(row?.key)t.expect('K stops that volley',await t.click(row.key),a=>a.order==='focus'&&!a.focus&&a.commands[0].k===1&&a.commands[0].n===a.lock);
  });
  await test('combat.retarget',{fixture:'two'},async t=>{
    await t.tap('F');const x=await t.tap('T');
    t.expect('T selects the next rival, not the old volley target',x,a=>a.press==='next'&&a.lock!==a.rival&&a.focus===a.rival);
    t.expect('a new lock advertises Switch target, not Hold',x,a=>a.strip==='Switch target'&&!a.holdLit&&a.secondaryKey==='volley');
    t.expect('F transfers the volley to the chosen rival',await t.tap('F'),a=>a.order==='focus'&&a.commands[0].k===0&&a.focus===x.n.lock&&a.holdLit);
    t.expect('strip click holds only the new target',await t.click('secondary'),a=>a.press==='hold:'+x.n.lock&&a.order==='focus'&&a.commands[0].k===1&&a.commands[0].n===x.n.lock&&!a.focus);
  });
  await test('combat.opposite',{fixture:'two'},async t=>{
    await t.tap('T');
    t.expect('4 starts on port for a ship on port side',await t.tap('4'),a=>a.slot===0&&a.room==='Gun');
    await t.tap('I');await t.click('gun:1');
    t.expect('wrong-side shot refused with no ammunition loss',await t.tap('Space'),a=>a.order==='!fire'&&a.notice&&a.ammo===70);
    await t.click('gun:0');await t.tap('I');
    t.expect('port gun can fire on port target',await t.tap('Space'),a=>a.order==='fire'&&a.ammo===69&&a.shot?.target===a.lock);
  });
  await test('combat.rounds',{},async t=>{
    await t.tap('4');t.expect('F at gun cycles ammunition',await t.tap('F'),a=>a.press==='round'&&a.kind===1&&!a.focus);
    for(const i of [2,3,0])t.expect('X → '+i,await t.tap('X'),a=>a.press==='round'&&a.kind===i);
    for(const i of [2,3,4,5,6,0,1])t.expect('Z → '+i,await t.tap('Z'),a=>a.press==='sector'&&a.zone===i);
  });
  await test('lookout.combat',{},async t=>{
    await t.tap('5');t.expect('F marks a visible rival',await t.tap('F'),a=>a.press==='spot'&&a.order==='spot'&&a.spot===14);
    t.expect('L spends a charge on interception',await t.tap('L'),a=>a.press==='flare'&&a.order==='flare'&&a.flares===5&&a.shield>0);
    t.expect('L respects recharge',await t.tap('L'),a=>a.order==='!flare'&&a.flares===5);
    t.expect('Space fires point defence',await t.tap('Space'),a=>a.order==='fire'&&a.shot?.kind===2&&a.ammo===69);
  });
  for(const fixture of ['free','far','invader'])await test('lookout.tip-'+fixture,{fixture},async t=>{
    if(fixture!=='invader')await t.tap('5');
    const before=t.last;const x=await t.tap('F');
    t.expect('command strip routes F in this context',x,a=>fixture==='invader'?a.order==='strike'&&a.enemyHp<240:a.press==='tab:1'&&a.tab===1);
    t.check('the E-tip must not promise F mark when F does something else',['n','w'].every(k=>!before[k].tip.includes('F mark')||x[k].order==='spot'),{tip:before.n.tip,strip:before.n.strip,action:x.n.press,order:x.n.order});
  });
  await test('walk.hatch',{},async t=>{
    await t.tap('2');t.expect('E climbs through the lower grating',await t.tap('E'),a=>a.press==='use'&&a.order==='use'&&a.room==='Deck');
    t.expect('E goes back below',await t.tap('E'),a=>a.room==='Cabin'&&a.order==='use');
    t.expect('Q is not lift on foot',await t.step(['Q'],50),a=>!a.order&&!a.axes.y);
    await t.step();t.expect('Space opens Repairs without a wound',await t.tap('Space'),a=>a.tab===4);
  });
  for(const [key,room,exit] of [['4','Gun','Cabin'],['5','Lookout','Deck']])await test('walk.'+room,{},async t=>{
    await t.tap(key);const slot=t.last.n.slot;
    t.expect('E leaves the station on its own deck',await t.tap('E'),a=>a.order==='use'&&a.room===exit);
    t.expect('E takes the nearby exact station',await t.tap('E'),a=>a.order==='use'&&a.slot===slot&&a.room===room);
  });
  for(const key of ['W','A','S','D'])await test('walk.'+key,{},async t=>{
    await t.tap('2');const axis='WS'.includes(key)?'z':'x',sign='WD'.includes(key)?1:-1;
    t.expect('on foot: walk, never steer',await t.step([key],50),a=>a.order==='move'&&a[axis]*sign>0&&!a.throttle&&!a.yaw);
  });
  await test('walk.refill',{fixture:'suit'},async t=>{
    t.expect('F returns to cabin',await t.tap('F'),a=>a.press==='cabin'&&a.room==='Cabin');
    t.expect('suit refills below deck',await t.step([],125),a=>a.tank>3);
  });
  await test('repair.use',{fixture:'patch'},async t=>{
    t.expect('E prioritizes a nearby wound over hatch',await t.tap('E'),a=>a.order==='patch use'&&a.job>0&&a.room==='Cabin');
    t.expect('placing for 3 seconds releases worker',await t.hold([],24,125),a=>a.job===0&&a.leaks===1);
    t.expect('robot seals leak after another 15 seconds',await t.hold([],120,125),a=>a.leaks===0&&a.holes===1);
  });
  for(const [fixture,room] of [['leak','Cabin'],['breach','Underbelly'],['sail','Deck'],['drifting','Deck']])await test('repair.'+fixture,{fixture},async t=>{
    t.expect('R routes to accessible repair site',await t.tap('R'),a=>a.press==='repair'&&a.order==='patch'&&a.room===room&&(a.job||a.walk));
    t.expect('walking cancels placement',await t.step(['A'],40),a=>!a.walk&&!a.job);
    if(fixture==='drifting'){
      await t.step();await t.tap('R');
      for(let i=0;i<190&&t.last.n.mode==='Drifting';i++)await t.step([],125);
      t.expect('exterior drive patch restores sailing',t.last,a=>!a.holes&&a.mode==='Sailing'&&a.tank>0);
      await t.tap('1');t.expect('steering returns after repair',await t.step(['W'],50),a=>a.throttle>0);
    }
  });
  await test('repair.choose',{fixture:'breach'},async t=>{
    await t.tap('H');t.expect('H can stand down the automatic watch',await t.click('assist'),a=>a.order==='assist'&&a.hold);
    const row=t.last.n.items.find(x=>x.startsWith('repair:'));
    t.expect('H offers a specific wound',t.last,a=>row&&a.items.includes(row));
    if(row)t.expect('deploy against the selected wound',await t.click(row),a=>a.order==='patch'&&a.room==='Underbelly'&&(a.job||a.walk)===+row.split(':')[1]);
  });
  await test('repair.primary',{fixture:'leak'},async t=>{
    await t.tap('2');t.expect('Space deploys when a repair is ready',await t.tap('Space'),a=>a.order==='patch'&&a.walk>0);
  });
  await test('trade.vendor',{fixture:'free'},async t=>{
    t.expect('O docks and opens Trade',await t.tap('O'),a=>a.press==='dock'&&a.docked&&a.tab===6);
    t.expect('G enters market',await t.tap('G'),a=>a.press==='market'&&a.room==='Market'&&a.tab===6);
    await t.tap('U');t.expect('E cannot trade away from stalls',await t.tap('E'),a=>!a.tab&&!a.order);
    await t.hold(['W'],4,125);await t.step();await t.hold(['D'],9,125);await t.step();
    t.expect('E at the factor opens contract rows',await t.tap('E'),a=>a.vendor===2&&a.tab===6&&a.items.includes('quest:1'));
    t.expect('Trade row signs iron run',await t.click('quest:1'),a=>a.order==='quest'&&a.contract===1);
    t.expect('O casts off at helm',await t.tap('O'),a=>!a.docked&&a.room==='Helm'&&!a.tab);
  });
  await test('trade.context',{fixture:'docked'},async t=>{
    t.expect('Space enters market while docked',await t.tap('Space'),a=>a.room==='Market'&&a.tab===6);
    t.expect('F casts off in market as captain',await t.tap('F'),a=>a.press==='dock'&&!a.docked&&a.room==='Helm');
  });
  for(const [stall,dir,goods] of [[0,'A','buy:0'],[1,'','buy:4'],[2,'D','quest:1']])await test('trade.stall-'+stall,{fixture:'market'},async t=>{
    await t.hold(['W'],4,125);await t.step();if(dir){await t.hold([dir],9,125);await t.step();}
    t.expect('E opens the matching stall',await t.tap('E'),a=>a.vendor===stall&&a.tab===6&&a.items.includes(goods));
    const wallet=t.last.n.credits;
    t.expect('local market action fits or signs the selected item',await t.click(goods),a=>a.docked&&a.room==='Market'&&(stall===2?
      a.order==='quest'&&a.contract===1:a.order==='buy'&&(stall===0?a.crawl&&a.credits===wallet-155:a.kit===1&&a.credits===wallet-85)));
  });
  await test('chart.selections',{fixture:'two'},async t=>{
    await t.tap('Tab');
    for(const id of [-1,t.last.n.firstOre,t.last.n.rival]){
      t.expect('Chart chooses '+id,await t.click('target:'+id),a=>a.lock===id);
      t.expect('Enter plots '+id,await t.tap('Enter'),a=>a.nav===id&&a.order==='course');
      t.expect('Enter cancels '+id,await t.tap('Enter'),a=>a.nav===0&&a.order==='course');
    }
  });
  await test('trade.stock-haul',{fixture:'free'},async t=>{
    await t.tap('N');await t.tap('Enter');
    for(let i=0;i<360&&t.last.n.nav;i++)await t.step([],125);
    t.expect('pilot stops on stock free-sail approach',t.last,a=>!a.nav);
    if(t.last.n.speed>8)t.expect('M explains excessive speed',await t.tap('M'),a=>a.order==='!mine'&&a.notice.includes('8 m/s'));
    for(let i=0;i<24&&t.last.n.speed>8;i++)await t.step([],125);
    t.expect('settled within cutting envelope',t.last,a=>a.speed<=8&&a.oreRange<=54);
    t.expect('nearest seam is within reach',await t.tap('M'),a=>a.mine===a.firstOre);
    await t.hold([],81,125);t.expect('ore secured',t.last,a=>a.cargo>0);
    await t.tap('P');for(let i=0;i<360&&t.last.n.nav;i++)await t.step([],125);
    t.expect('home pilot brings ship within dock range',t.last,a=>!a.nav&&a.portRange<=99);
    t.expect('O sells first haul',await t.tap('O'),a=>a.docked&&!a.cargo&&a.credits>250);
  });
  await test('trade.ore',{fixture:'ore'},async t=>{
    t.expect('N locks nearest deposit',await t.tap('N'),a=>a.press==='ore'&&a.lock===a.firstOre);
    t.expect('F sets course on ore lock',await t.tap('F'),a=>a.nav===a.firstOre&&a.order==='course');await t.tap('Enter');
    t.expect('M mines nearby deposit',await t.tap('M'),a=>a.order==='mine'&&a.mine===a.firstOre&&a.rockOwner===a.ship);
    t.expect('cutter makes progress',await t.step([],125),a=>a.progress>0);
    t.expect('M again stops',await t.tap('M'),a=>a.order==='mine'&&!a.mine);
    await t.step([],125);t.expect('Space starts cut on ore lock',await t.tap('Space'),a=>a.order==='mine'&&a.mine===a.firstOre);
    t.expect('Space stops cut on ore lock',await t.tap('Space'),a=>a.order==='mine'&&!a.mine);
  });
  await test('trade.claim',{fixture:'claimed'},async t=>{
    await t.tap('Tab');await t.click('target:'+t.last.n.firstOre);
    t.expect('claim info cannot steal another cutter',await t.tap('Space'),a=>a.order==='!mine'&&!a.mine&&a.notice.includes('claimed'));
    t.expect('N skips another crew’s claim',await t.tap('N'),a=>a.lock!==a.firstOre&&a.lock>0);
  });
  await test('trade.depletion',{fixture:'ore'},async t=>{
    await t.tap('N');await t.tap('M');await t.hold([],80,125);
    t.expect('first haul actually secured',t.last,a=>a.cargo>0&&!a.mine);
    t.expect('Enter cannot navigate to a spent node',await t.tap('Enter'),a=>!a.nav&&a.notice.includes('recharging'));
    t.expect('F opens chart on a spent node',await t.tap('F'),a=>a.tab===1);
    t.expect('Space selects fresh ore',await t.tap('Space'),a=>a.lock!==a.firstOre&&a.lock>0);
  });
  await test('board.cross',{fixture:'disabled'},async t=>{
    t.expect('F at close disabled ship boards',await t.tap('F'),a=>a.press==='board'&&a.aboard===a.rival);
    t.expect('2 below on enemy ship',await t.tap('2'),a=>a.room==='Cabin'&&a.aboard);
    t.expect('3 returns above',await t.tap('3'),a=>a.room==='Boarding'&&a.aboard);
    t.expect('B withdraws',await t.tap('B'),a=>a.order==='return'&&!a.aboard&&a.room==='Helm');
    t.expect('B boards again',await t.tap('B'),a=>a.order==='board'&&a.aboard===a.rival);
  });
  for(const key of ['Space','F'])await test('board.duel-'+key,{fixture:'duel'},async t=>{
    t.expect('same-deck '+(key==='F'?'sidearm':'cutlass')+' wounds selected rival',await t.tap(key),a=>a.order==='strike'&&a.commands[0].k===(key==='F'?1:0)&&a.enemyHp<240);
  });
  await test('board.terms',{fixture:'terms'},async t=>{
    t.expect('Space reviews terms',await t.tap('Space'),a=>a.tab===5&&a.items.includes('accept'));
    t.expect('accept gives a prize',await t.click('accept'),a=>a.order==='accept'&&a.rivalMode==='Prize');
    const nominee=t.last.packet.ui.pick, hull=t.last.n.rival;
    t.expect('eligible captain appointment',await t.click(`appoint:${nominee}:${hull}`),a=>a.order==='appoint'&&a.commands[0].m===nominee&&a.commands[0].n===hull&&a.rivalLeader===a.ship&&a.rivalMode==='Sailing');
    t.expect('Space on allied hull opens fleet orders',await t.tap('Space'),a=>a.tab===5&&a.items.includes('release:'+a.rival));
    t.expect('release escort helm',await t.click('release:'+t.last.n.rival),a=>a.order==='command'&&!a.rivalOrder);
    t.expect('recall escort',await t.click('command:'+t.last.n.rival),a=>a.order==='command'&&a.rivalOrder===a.ship);
    await t.tap('N');t.expect('send escort to selected ore',await t.click('command:'+t.last.n.rival),a=>a.order==='command'&&a.rivalOrder===a.firstOre);
  });
  await test('board.bounty',{fixture:'terms'},async t=>{
    await t.tap('J');t.expect('bounty pays and sends the opposing captain to rescue',await t.click('execute'),a=>a.order==='execute'&&a.cargo>0&&a.enemyHp===0&&!a.aboard);
  });
  await test('board.pick',{fixture:'duel'},async t=>{
    await t.tap('J');await t.click('pick:301');await t.tap('2');
    t.expect('F does not strike a substitute across decks',await t.tap('F'),a=>a.notice.includes('another deck')&&!a.order&&a.enemyHp===240);
    await t.tap('3');t.expect('F hits the chosen opponent on return',await t.tap('F'),a=>a.order==='strike'&&a.commands[0].n===301&&a.enemyHp<240);
  });
  await test('board.yield',{fixture:'yield'},async t=>{
    await t.tap('J');t.expect('yield to boarders',await t.click('yield'),a=>a.mode==='Surrendered');
  });
  await test('board.mutiny',{mode:'officer'},async t=>{
    await t.tap('J');t.expect('crew panel raises mutiny',await t.click('mutiny'),a=>a.order==='mutiny'&&a.rebel);
  });
}
