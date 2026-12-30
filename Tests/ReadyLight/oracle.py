"""Evaluate rendered labels, fresh frames, actionable readouts and real launch/strike results.

No production files, cooldown fields or calculated ballistic trajectories are inputs to the
readiness oracle. Remaining time comes from matched single-operator trials in Replay.Control.
"""
from collections import Counter
import re

WEAPONS = ['Cannon', 'Missile', 'Repeater', 'Solar laser', 'Storm lance']
RECOVERY = re.compile(r'reload|recover|cooling|cooldown|charg(?:ing|e)|not ready|ready in|wait|pending', re.I)
PAIR_NAMES = ('twin/1', 'twin/2', 'late/1', 'deckhand/1')


def require(value, why):
    if not value:
        raise ValueError(why)


def titles(f):
    web = f['web']['text']['readiness']
    duel = ' HP' in web
    pattern = r'\bHP\s*/' if duel else r'\b(?:RDS|rounds)\b'
    lines = [s for s in f['native']['lines'] if re.search(pattern, s, re.I)]
    require(len(lines) == 1, f"{f['id']}: ambiguous native status {lines}")
    return {'Unity': lines[0], 'Flight': web}


def clock(s):
    if ' HP' in s:  # A duellist sees the foe, HP, range and then the timer, not the magazine.
        title = re.split('[/·]', s)[-1].strip()
    else:
        title = s.split('/')[0].strip()
    if re.search(r'pending|confirm|sync|wait.*host|sending|await|asking', title, re.I):
        return 'pending', None
    if re.search(r'dock|safe|disabled|offline|harbou?r|in port|stand down|anchorage|serviced', title, re.I):
        return 'blocked', None
    if re.search(r'\bready\b', title, re.I) and not RECOVERY.search(title):
        return 'ready', 0
    number = re.search(r'\d+(?:\.\d+)?', title)
    if not number:
        return ('reload' if RECOVERY.search(title) else 'unknown'), None
    n = float(number.group())
    # Keep zero distinct. Native RELOAD 0.0 is also used on a truly ready gun.
    return ('reload' if n > 0 else 'zero'), n


def evaluate(f, pairs):
    checks = {}
    def test(name, passed):
        require(name not in checks, 'duplicate assertion '+name)
        checks[name] = bool(passed)

    ident, expected, left, result = f['id'], f['expect'], f['remaining'], f['actual']
    u, g, a = f['presenter'], f['snapshot'], f['authority']
    web, native = f['web']['text'], f['native']
    lines = native['lines']
    duel = bool(u['duel'])
    msg = g['Notice']
    displays = titles(f)
    for platform, text in displays.items():
        state, seconds = clock(text)
        if expected == 'reload':
            test(platform+'.reload', state=='reload')
            if state=='reload' and seconds is not None:
                # Allow one display quantum, including the native lance's whole-second ceiling.
                quantum=1 if re.match(r'^LANCE\s+\d+s\b',text,re.I) else .1
                test(platform+'.duration', -.101 <= seconds-left/30 <= quantum+.001)
        elif expected == 'ready':
            test(platform+'.ready', state=='ready' or (platform=='Unity' and state=='zero'))
        elif expected == 'blocked':
            test(platform+'.port', state=='blocked')
        elif expected == 'pending':
            test(platform+'.pending', state=='pending' or (RECOVERY.search(msg) and state=='reload'))
        elif expected != 'observe':
            raise ValueError('unknown oracle '+expected)
        if not duel:
            stock = re.search(r'(\d+)\s+(?:RDS|rounds)\b', text, re.I)
            test(platform+'.stock', stock and int(stock[1])==g['ammo'])
        else:
            test(platform+'.foe', u['duel'] in text)

    # Read display surfaces, not just two clients agreeing on an internal value.
    for key, button in [('primary','Space'),('secondary','F')]:
        test('Flight.'+key, web[key].split('·',1)[-1].strip()==u[key])
        test('Unity.'+key, any(s.split(maxsplit=1)==[button,u[key]] for s in native['buttons']))
    if u['tab']==3:
        test('presenter.K', any(key=='primary' and title==u['primary'] for key,title,_ in u['rows']))
    if duel:
        test('presenter.fight', u['primary']=='Cutlass' and u['secondary']=='Sidearm')
    elif expected=='blocked':
        test('presenter.inPort', g['docked'] and u['primary']=='Market' and 'Anchor' in u['warning'])
    elif expected not in ('observe','pending') and f['kind']>=0:
        label='Point defence' if g['room']=='Lookout' else WEAPONS[f['kind']]
        test('presenter.active', label.casefold() in u['primary'].casefold())
    if g['room']=='Lookout' and u['tab']==3:
        armed = [k for k,_,sub in u['rows'] if k.startswith('kind:') and sub.upper()=='ARMED']
        test('presenter.lookoutRound', not armed or armed==['kind:2'])
    if ident=='passive/choice':
        test('presenter.seats', all(any(k==s for k,_,_ in u['rows']) for s in ('gun:0','gun:2')))
    if ident in pairs:
        test('presenter.distinguishesMount', bool(pairs[ident]))

    if expected=='pending':
        test('snapshot.noOptimism', g['ammo']==a['ammo']+1 and g['frame']<=f['tick'])
    elif g['frame']==f['tick'] and g['room']==a['room']:
        test('snapshot.confirmedStock', g['ammo']==a['ammo'])
    if ident.endswith('/ack') or ident in ('quick/first-frame','quick/second-frame'):
        test('snapshot.launch', f['confirmed'] and a['ammo']==g['ammo']==69)
    if '/echo-' in ident:
        if a['ammo']==68:
            test('snapshot.echo', f['confirmed']==(f['age']>=3) and g['ammo']==(69 if f['age']<3 else 68))
        else:
            test('notice.echo', a['ammo']==g['ammo']==69 and RECOVERY.search(msg) and msg in lines and msg==web.get('toast'))
    if expected=='ready':
        # Separate stale backing state from expired vs actually visible messages.
        test('notice.cleared', not RECOVERY.search(msg))
        for name, texts in [('Unity', lines),('Flight',[web.get('toast','')])]:
            test(name+'.stale', not any(re.search(r'^Reloading\b|^Close to blade range|^Storm lance charging',s,re.I) for s in texts))
    if ident in ('port/lock','harbour/captain'):
        test('notice.combat', 'combat' in msg.lower() and msg in lines and msg==web.get('toast') and not a['docked'])
    if ident=='notice/guest-2-replace/first-open':
        test('notice.preserve', 'captain' in msg.lower() and msg in lines and msg==web.get('toast'))
    if ident.startswith('notice/') and ident.endswith('/same-frame') and 'single' not in ident:
        test('notice.immediate', RECOVERY.search(msg) and msg in lines and msg==web.get('toast'))
    if ident.startswith('duel/') and ident.endswith('/same-frame'):
        test('notice.duel', RECOVERY.search(msg) and msg in lines and msg==web.get('toast'))

    outcome=f['outcome']
    require(bool(result)==bool(outcome), 'missing or unexpected attempt '+ident)
    if outcome in ('deny','safe'):
        rejected=result['kind']==-1 and result['ammo']==result['hp']==0
        test('authority.early' if outcome=='deny' else 'authority.safe', rejected)
        if rejected and outcome=='deny':
            test('notice.reason', RECOVERY.search(result['message']))
        if ident=='port/service':
            test('authority.market', result['room']=='Market')
    elif outcome=='shot':
        test('authority.shot', result['kind']==f['kind'] and result['ammo']==int(f['kind']!=4) and result['denied']==0)
        if g['room']=='Lookout':
            test('notice.lookoutLog', not result['signal'].lower().startswith('battery'))
    elif outcome=='hit':
        test('authority.hit', result['hp']>0 and result['victim']==f['victim'] and result['kind']==-1 and result['ammo']==0 and
             result['eventKind']==('cutlass' if f['action']=='primary' else 'bullet'))
    elif outcome:
        raise ValueError('unknown outcome '+outcome)
    return checks


def audit(result):
    frames={f['id']:f for f in result['frames']}
    require(len(frames)==len(result['frames']), 'duplicate case id')
    require(all(f'{role}/{pair}/{t}' in frames for role in ('captain','guest') for pair in ('1-2','2-1') for t in (1,3,6)), 'missing clock probe')
    require(all(s in frames for s in ('captain/1-2/0','watch/bot-captain','watch/bot-guest','cut/handback','quick/trigger','quick/open',
        'switch/fresh-other','switch/personal-other','port/lock','port/depart','duel/shooter-pistol/landing','duel/reliever-blade/landing')), 'missing route')
    pairs={}
    for prefix in PAIR_NAMES:
        hot,cold=frames[prefix+'/hot'],frames[prefix+'/cold']
        require(hot['snapshot']==cold['snapshot'] and hot['age']==cold['age'] and hot['kind']==cold['kind'], 'unmatched controls '+prefix)
        pairs[hot['id']]=sorted(k for k in set(hot['presenter'])|set(cold['presenter']) if hot['presenter'].get(k)!=cold['presenter'].get(k))
    tally=Counter();total=rows=actions=0
    for f in frames.values():
        tests=evaluate(f,pairs)
        f['assertions']=len(tests)
        f['failed']=[k for k,v in tests.items() if not v]
        total+=len(tests); rows+=bool(f['failed']);actions+=bool(f['actual']);tally.update(f['failed'])
    result['readoutDifferences']=pairs
    result['summary']=dict(samples=len(frames),actions=actions,checks=total,failedChecks=sum(tally.values()),failedSamples=rows,
                           failedByContract=dict(sorted(tally.items())))
    return result
