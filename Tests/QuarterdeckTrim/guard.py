"""Geometric gates on the real exported fittings, not on the generator text."""
import json, math, sys
from lab import OUT

def read(arm):return json.loads((arm/'export/deck.json').read_bytes())
def key(p):return p['surface'],p['hex'],p['glow']
def cost(parts):return sum(64 if p['pipe'] else 12 for p in parts)
def named(parts,tag):return [p for p in parts if p['tag']==tag]
def inside(p,x,z):
    a=math.radians(p['yaw']);x-=p['x'];z-=p['z']
    return abs(x*math.cos(a)-z*math.sin(a))<p['w']/2 and abs(x*math.sin(a)+z*math.cos(a))<p['d']/2

def overlap(a,b):
    for p,q in ((a,b),(b,a)):
        yaw=math.radians(p['yaw']);diff=math.radians(p['yaw']-q['yaw']);c,s=abs(math.cos(diff)),abs(math.sin(diff))
        x=p['x']-q['x'];z=p['z']-q['z']
        if 2*abs(x*math.cos(yaw)-z*math.sin(yaw))+.0001>=p['w']+c*q['w']+s*q['d']:return False
        if 2*abs(x*math.sin(yaw)+z*math.cos(yaw))+.0001>=p['d']+s*q['w']+c*q['d']:return False
    return True

def gates(d):
    before,after=[read(d/arm) for arm in ['before','after']]
    assert cost(after)<=10500
    assert set(map(key,after))==set(map(key,before))
    # Original 2 m straight runs overlap coplanar faces, then skip pieces in the taper.
    # Sample off the end caps and across every existing seam, including the 7 m turn.
    for s in [-1,1]:
        for tag in ['waterway','steam line','welt','inlay']:
            a=named(after,tag)
            for i in range(-899,1500):
                z=(i+.3)*.01
                if tag in ('welt','inlay'):
                    if z>10.45:continue
                    x=1.4
                else:x=3.62-max(0,z-7)*.161
                layers=[p for p in a if inside(p,s*x,z)]
                assert len(layers)==1,(tag,round(s*x,3),round(z,3),'expected one continuous skin, got',len(layers))
    print(f'Continuous trim PASS: {len(before)} -> {len(after)} parts; {cost(before)} -> {cost(after)} triangles; {len(set(map(key,after)))} finishes')
    # At each service position require a real paired rope run into gilded rail hardware,
    # not extra text, emissive pips, or a coloured patch over the active socket.
    for socket in named(before,'socket'):
        x,z=socket['x'],socket['z'];s=math.copysign(1,x); f=math.copysign(1,z)
        local=[p for p in after if p not in before and 1.84<s*p['x']<3.52 and .28<(p['z']-z)*f<2]
        lines=[p for p in local if p['surface']=='cloth' and max(p['d'],p['w'])>.9]
        assert len(lines)>=2,('missing paired runs at socket',x,z)
        brass=[p for p in local if p['surface']=='gold']
        assert any(s*p['x']>3.05 for p in brass) and any(s*p['x']<2.55 for p in brass)
        for p in local:
            assert p['glow']<=.163 and not p['bank'] and p['y']+p['h']/2<=2.10,p
            if p['surface']!='cloth':continue
            for t in [-1,1]:
                yaw=math.radians(p['yaw']);a=p['x']+t*math.sin(yaw)*p['d']*.5;b=p['z']+t*math.cos(yaw)*p['d']*.5
                assert any(inside(q,a,b) for q in brass),('unsupported end',p,a,b)
    print('PASS: four low fairlead pairs, no signal finishes, both ends seated')
    # Original signals, service kit, supports, cargo and stations must be bit-for-bit retained.
    mutable={'waterway','steam line','welt','inlay'}
    for tag in set(p['tag'] for p in before)-mutable:
        assert named(before,tag)==named(after,tag),tag
    assert all(p['surface']!='glass' for p in after if p not in before)
    for mark in named(before,'course'):
        side=math.copysign(1,mark['x']);z=mark['z']
        leaves=[p for p in after if .6<side*p['x']<1.35 and abs(p['z']-z)<1.3 and abs(p['yaw'])>10 and not p['pipe']]
        metal=[p for p in leaves if p['surface']=='gold' and p['d']>.6]
        assert any(p['d']>1.2 for p in metal) and any(p['yaw']*side<0 for p in metal),('missing raked brass return',side,z)
        assert all(any(q['surface']=='metal' and inside(q,p['x'],p['z']) and q['w']>p['w'] for q in leaves) for p in metal)
        assert max(p['y']+p['h']/2 for p in leaves)<2.065
    print('PASS: swept, dark-backed brass over the timber in eight bays; all signal and station parts retained')
    faults=[];margins=[]
    for p in named(after,'quill')+named(after,'barb'):
        t=math.copysign(p['d']*.5,p['yaw']*p['x']);yaw=math.radians(p['yaw'])
        tx=p['x']+t*math.sin(yaw);tz=p['z']+t*math.cos(yaw)
        if not any(inside(b,tx,tz) for b in named(after,'welt')):faults.append(('unseated rail tip',tx,tz))
    for pod in named(before,'socket'):
        x,z=pod['x'],pod['z'];s=math.copysign(1,x);f=math.copysign(1,z)
        if not any(inside(p,s*3.46,z+f*.488) and inside(p,s*3.21,z+f*.675) for p in named(after,'chainplate')):
            faults.append(('fairlead not strapped to rail',x,z))
        for p in after:
            if p in before or p['tag'] in mutable:continue
            a=math.radians(p['yaw']);dx=x-p['x'];dz=z-p['z']
            margin=math.hypot(max(0,abs(dx*math.cos(a)-dz*math.sin(a))-p['w']/2),max(0,abs(dx*math.sin(a)+dz*math.cos(a))-p['d']/2))-pod['w']/2
            margins.append(margin)
    assert not faults,faults
    assert min(margins)>.10,min(margins)
    print('PASS: rail straps, tips seated, closest new hardware to socket rim:',round(1000*min(margins),2),'mm')
    top=lambda p:p['y']+p['h']/2
    edits=[p for p in after if p not in before];issues=set()
    for i,p in enumerate(edits):
        for q in edits[:i]:
            if abs(top(p)-top(q))<.0001 and overlap(p,q):issues.add(('coplanar',p['tag'],q['tag']))
        if p['tag']=='chainplate' and top(p)>=min(map(top,named(after,'sheet fairlead'))):issues.add(('proud strap masks ferrule',))
        if p['tag'] not in ('scarf key','vane'):continue
        if not any(q!=p and top(q)>=p['y']-p['h']/2 and q['y']<p['y'] and inside(q,p['x'],p['z']) for q in edits) and p['y']-p['h']/2>2.00001:
            issues.add(('floating',p['tag']))
    assert not issues,issues
    print('PASS: straps under fairleads, scarf and vane backed, no overlapping coplanar tops in new work')

if __name__=='__main__':gates(OUT/sys.argv[1])
