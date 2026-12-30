"""A deterministic timing envelope; never turn phase counts into probabilities."""
from collections import defaultdict
from functools import lru_cache
from itertools import product, groupby
from math import ceil

HULLS = {2:'Keelwing', 5:'Silk Knife', 10:'Shearwater', 24:'Secondhand Ghost'}
KIND = {'cannon':0,'missile':1,'bullet':2,'lance':4,'laser':3}
RTTS = (0,100,200)
REACTIONS = (200,250,350,500)
PRESENT = (30,60)
SAMPLES = (1,2)
PHASES = (1,2,3)


@lru_cache(None)
def timings(rtt, reaction, hz, packet):
    """Time relative to creation of packet 1 on the host. Exact 10 ms poll lattice.

    The host sends a step's queued bytes on its *next* poll. Guest polling delay d
    is shared by receipt and key dispatch. Ceil on the guest lattice first; host
    polling then adds either 0 (exactly aligned ties) or 10 ms including d.
    The guest presents at the next RAF, NOT the next HUD refresh.
    """
    assert reaction % 10 == 0 and rtt % 20 == 0 and hz in PRESENT
    # r in [0, 1000/hz) ms. ceil((reaction+r)/10) attains every integer here.
    waits = range(reaction//10, reaction//10 + ceil(100/hz) + 1)
    return sorted({100*(packet-1)+10+rtt+10*wait+offset for wait in waits for offset in (0,10)})


@lru_cache(None)
def queue(rtt, reaction, hz, packet):
    # Input is read before Step. At the previous pump (t-10 ms), include any
    # residual host debt [0,10) at creation. Its three exact bins are 0, 1/3,
    # 2/3 of a 10 ms pump: all boundaries lie on this lattice at 30 Hz.
    return frozenset(((t-10)*3+residual)//100
                     for t in timings(rtt,reaction,hz,packet) for residual in (0,10,20))


def intervals(values,step=1):
    bands=[]
    for _, span in groupby(enumerate(values), lambda pair:pair[1]-step*pair[0]):
        items=[d for i,d in span]
        bands.append(str(items[0]) if items[0]==items[-1] else f'{items[0]}–{items[-1]}')
    return '; '.join(bands)


def limits(trio,packet):
    # Intersect in packet-relative time, not time since seeing a secret launch tick.
    outcome={r['result'] for r in trio}
    if len(outcome)>1:
        return 'mixed',None,None
    if outcome!={'hit'}:
        return outcome.pop(),None,None
    if any(not r['cue1'] for r in trio):
        return 'offscreen',None,None
    if packet==2 and any(not r['head1'] or not r['head2'] for r in trio):
        return 'no_pair',None,None
    return 'hit', [r['first']-r['phase'] for r in trio], [r['last']-r['phase'] for r in trio]


def classify(bounds,early,late):
    result,first,last=bounds
    if result!='hit':return result
    if early>=max(first) and late<=min(last):return 'all'
    if early>max(last):return 'late'
    if late<min(first):return 'early'
    if not any(early<=l and late>=f for f,l in zip(first,last)):
        raise AssertionError(('disjoint intervals',bounds,early,late))
    if late>min(last):return 'tight'
    return 'short'


def evaluate(rows,distances):
    windows={}
    for hull,kind,packet in product(HULLS,KIND,SAMPLES):
        spans={d:limits([rows[hull,kind,d,a] for a in PHASES],packet) for d in distances}
        for rtt,ms,hz in product(RTTS,REACTIONS,PRESENT):
            q=queue(rtt,ms,hz,packet)
            assert len(q)==max(q)-min(q)+1, 'non-contiguous queue delays'
            by=defaultdict(list)
            for d,bounds in spans.items():
                by[classify(bounds,min(q),max(q))].append(d)
            windows[hull,kind,rtt,ms,hz,packet]=dict(by)
    return windows


def budget(trio,rtt,hz=60,packet=1):
    """Guaranteed delay from cue through key edge, 10 ms grid. None = no common delay."""
    result,first,last=limits(trio,packet)
    if result!='hit':return result,'',''
    def bound(test):
        lo,hi=-1,600
        while hi-lo>1:
            mid=(lo+hi)//2
            if test(queue(rtt,mid*10,hz,packet)):hi=mid
            else:lo=mid
        return hi*10
    minimum=bound(lambda q:min(q)>=max(first))
    maximum=bound(lambda q:max(q)>min(last))-10
    if maximum<minimum:return 'no common time','',''
    assert maximum<5990
    return 'window',minimum,maximum


def replays(rows,windows):
    """Stress the exact lower/upper edges through Press → packed Run → host.Receive."""
    requests={}
    def add(hull,kind,d,rtt,ms,packet,edge,key='flare'):
        q=queue(rtt,ms,60,packet)
        trio=[rows[hull,kind,d,a] for a in PHASES]
        if edge=='late':
            r=min(trio,key=lambda t:t['last']-t['phase']);after=r['phase']+max(q)
        else:
            r=max(trio,key=lambda t:t['first']-t['phase']);after=r['phase']+min(q)
        assert r['result']=='hit'
        expected=key=='flare' and r['first']<=after<=r['last']
        cmd=f"{hull} {KIND[kind]} {d} {r['phase']} {after} {key} {packet}"
        requests[cmd]=dict(rtt=rtt,reaction=ms,edge=edge,expected=expected,impact=r['end'])
    for hull,kind,rtt in product(HULLS,KIND,RTTS):
        for sample in SAMPLES:
            bands=windows[hull,kind,rtt,250,60,sample]
            add(hull,kind,min(bands['all']),rtt,250,sample,'late')
            if bands.get('tight'):add(hull,kind,max(bands['tight']),rtt,250,sample,'late')
        if kind=='missile':
            add(hull,kind,510,rtt,250,1,'early')
            add(hull,kind,510,rtt,650,1,'early')
        if rtt==0 and kind=='laser':
            add(hull,kind,40,0,250,1,'late')
        if rtt==0 and kind=='cannon':
            add(hull,kind,100,0,250,1,'late','primary')
            add(hull,kind,100,0,250,1,'late')
    return requests
