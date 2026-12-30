"""Validate paired sources, signs, inputs, real HUD pins and worker claims. Rebuild 1:1 crops."""
import json
from PIL import Image, ImageDraw, ImageFont
from run import OUT, HERE, SESSION, digest


def load(name):
    return json.loads((OUT/(name+'.json')).read_text('utf-8'))


def verify():
    base,fix,stock,suite,watch,render=map(load,['before','after','parity-base','parity','boundary','visual'])
    patch=digest(HERE/'candidate.patch')
    assert render['passed'] and not render['errors'] and patch==render['patch']==fix['patch']==suite['patch']
    assert render['files']['flight.js']==render['bundle']
    for a,b in [(base,fix),(stock,suite)]:
        assert [p for p,h in a['hashes'].items() if b['hashes'].get(p)!=h]==[SESSION.as_posix()]
        assert a['hashes'][SESSION.as_posix()]==watch['before']['session']==b['baseSession']
        assert b['hashes'][SESSION.as_posix()]==watch['after']['session']
        assert not b['failures'] and not b['summary']['failed'] and not b['summary']['divergentWorlds']
        assert all(c['worldParity'] and not c['differingSteps'] for c in b['cases'])
        for r in (a,b):
            assert len(r['cases'])==r['summary']['cases']
            assert sum(len(c['checks']) for c in r['cases'])==r['summary']['checks']
            assert sum(len(c['events']) for c in r['cases'])==r['summary']['steps']
        print(a['summary']['cases'],'cases;',a['summary']['checks'],'checks;',a['summary']['failed'],'->',b['summary']['failed'],'failed')
    assert not stock['failures'] and base['failures']
    assert [x['id'] for x,y in zip(stock['cases'],suite['cases'],strict=True) if x!=y]==['repair.breach']
    assert watch['before']['passes'][-2:]==watch['after']['passes'][-2:]
    assert all(v.startswith('PASS ') for r in watch.values() for v in r['passes'])
    print('Boundary checks per side:',len(watch['after']['passes']))
    assert len(render['frames'])==12
    frames={}
    for r in render['frames']:
        pic=OUT/'screens'/r['file']
        assert digest(pic)==r['digest']
        with Image.open(pic) as im:
            assert im.size==(1366,768) and im.format=='JPEG'
            im.load()
        ident=(r['id'],r['side'],r['phase']);assert ident not in frames
        frames[ident]=r
    for side,sign in [('left',-1),('right',1)]:
        gaps=[]
        for variant,data in [('before',base),('after',fix)]:
            case=next(c for c in data['cases'] if c['id']=='camera.manual.'+side)
            entry,walk,use=[frames[variant,side,step] for step in ['entry','walk','use']]
            assert all(x['op']=='move' and x['x']==sign for x in walk['controls'][:-1]) and walk['controls'][-1]['x']==0
            assert sum(e['ms'] for e in case['events'] if e['keys']==(['A'] if sign<0 else ['D']))==400
            assert entry['x']==0 and abs(abs(walk['x'])-2.4)<1e-5
            packet=case['tape'][5]
            assert next(h for h in packet['world']['people'] if h['id']==packet['id'])['x']==walk['x']
            assert ('Patch Keel' in walk['guide'])==(variant=='after')
            assert ('DEPLOYING TOOL' in use['meter'].upper())==(variant=='after')
            assert use['worker']==(case['tape'][7]['id'] if variant=='after' else 0)
            gaps.append([sign*(r['pins'][0][0]-r['width']//2) for r in [entry,walk]])
        assert gaps[0][1]>gaps[0][0]==gaps[1][0]>gaps[1][1]>0
        print(side,'gap in px:',gaps,'E deploys only after patch')
    return frames


def sheet(frames):
    pad=20;gutter=14;width=684;height=262;head=110;strip=38
    canvas=Image.new('RGB',(pad*2+width*2+gutter,head+(height+strip+gutter)*3+38),'#08131e')
    pen=ImageDraw.Draw(canvas)
    def text(x,y,string,size,color='#eaf1f7',bold=False):
        font=ImageFont.truetype('C:/Windows/Fonts/'+('segoeuib' if bold else 'segoeui')+'.ttf',size)
        pen.text((x,y),string,font=font,fill=color,anchor='lt')
    text(pad,15,'Keel EVA   /   Same input, same leak, opposite result',29,bold=True)
    text(pad,57,'Silk Knife 05    ·    400 ms hold, then release    ·    Gap from the orange pin to the screen centre    ·    Stage-Q High, offline replay, 1:1 crops',17,'#acbfd2')
    for col,(side,caption) in enumerate([('left','A   /   Left leak'),('right','D   /   Right leak')]):
        x=pad+col*(width+gutter);text(x,86,caption,18,'#92dcdf',True)
        for row,(variant,phase,label,tint) in enumerate([('before','entry','On arrival','#adc8dc'),('before','walk','Before   /   Out of reach','#ffb18e'),('after','walk','Patched   /   E Patch Keel','#7ae4ce')]):
            r=frames[variant,side,phase];gap=abs(r['pins'][0][0]-r['width']//2)
            y=head+row*(height+strip+gutter)
            left=(r['width']-width)//2;top=632-height
            with Image.open(OUT/'screens'/r['file']) as img:canvas.paste(img.crop((left,top,left+width,top+height)),(x,y))
            text(x+8,y+height+9,label,17,tint,True);text(x+width-226,y+height+9,f'{gap} px    /    {abs(r["site"]-r["x"]):.1f} m remaining',16,tint)
    text(pad,canvas.height-31,'The camera follows the hand. Watch the leak slide away or draw closer. After the fix, E starts deployment on both sides.',17)
    canvas.save(OUT/'KeelMove.png')


if __name__=='__main__':
    sheet(verify())
