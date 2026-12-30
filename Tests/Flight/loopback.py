"""Local HTTP+WebSocket behavior contract. No external server or vendor account."""
import asyncio,json,sys,time,urllib.request,urllib.error
import websockets
root=sys.argv[1] if len(sys.argv)>1 else 'http://127.0.0.1:39175'
url=root.replace('http:','ws:')+'/flight'
async def check():
    for path in ('/../Saves/Captain-02.json','/../Program.cs','/../SolarCutthroats.exe','/manifest.json'):
        try:
            with urllib.request.urlopen(root+path) as r:raise AssertionError(('Outside file served',path,r.status))
        except urllib.error.HTTPError as e:assert e.code in (403,404)
    try:
        async with websockets.connect(url,origin='https://example.org'):raise AssertionError('Foreign origin accepted')
    except websockets.exceptions.InvalidHandshake:pass
    print('PASS bridge rejects foreign origins and does not serve game saves or source code')
    async with websockets.connect(url,origin=root) as ws:
        async def send(op,**kw):await ws.send(json.dumps(dict(op=op,**kw)))
        async def until(test,limit=5):
            end=time.monotonic()+limit
            while time.monotonic()<end:
                msg=json.loads(await asyncio.wait_for(ws.recv(),timeout=2));w=msg['world'];u=msg['ui']
                if 'save loadout' in msg.get('status','').lower():
                    raise AssertionError('Save failed. Check the test --saves path and its write permissions: '+msg['status'])
                if u and test(w,u,msg):return msg
            raise AssertionError((msg['notice'],msg['status'],msg['world']['frame']))
        await send('start',name='Cove',crew=4,design=5,mode='solo',raid=False,fresh=True)
        frame=await until(lambda w,u,m:u['rank']==2)
        assert len(frame['world']['nodes'])==32
        await send('press',key='dock');await until(lambda w,u,m:w['ships'][0]['docked'])
        await send('press',key='market');await until(lambda w,u,m:u['room']==5)
        await send('move',z=1);await until(lambda w,u,m:w['people'][0]['z']>=2)
        await send('press',key='buy:4');d=await until(lambda w,u,m:w['people'][0]['kit']==1);
        assert d['world']['people'][0]['credits']==165
        await send('stop');await send('start',name='Cove',crew=4,design=5,mode='solo',raid=False)
        d=await until(lambda w,u,m:u['room']==1 and w['people'][0]['kit']==1)
        assert d['world']['people'][0]['credits']==165, 'Equipment cost did not persist'
        await send('pause');p=await until(lambda w,u,m:m['paused']);await send('ping');q=await until(lambda w,u,m:m['paused']);assert p['world']['frame']==q['world']['frame'];await send('pause')
        print('PASS real loopback client walks into shop, spends credits, reloads equipment, pauses')
        await send('stop');await send('start',name='Cove',crew=4,design=24,mode='solo',raid=True,fresh=True)
        d=await until(lambda w,u,m:len(w['ships'])==4);assert len(set(s['design'] for s in d['world']['ships']))==4
        await send('press',key='primary');await until(lambda w,u,m:w['ships'][0]['special']>0)
        await send('press',key='volley');d=await until(lambda w,u,m:len(w['holes'])>0,6)
        print('PASS timed flight: shots landed, live contacts =',len(d['world']['holes']),'at tick',d['world']['frame'])
asyncio.run(check())
