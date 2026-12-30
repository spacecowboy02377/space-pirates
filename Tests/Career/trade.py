"""Play the market, chart, helm and boarding HUD. All prices checked against real debits."""
import re

from bridge import check

GOODS = (
    ('crawl', 'Keel crawlway', 155), ('plates', 'Hull plating', 110), ('rig', 'Foil weave', 135),
    ('level', 'Coil upgrade', 165), ('kit', 'Pressure suit', 85), ('blade', 'Arc cutlass', 100),
    ('gun', 'Officer sidearm', 120),
)
JOBS = ('No contract', 'Iron run', 'Gold run', 'Take a prize')
PLAN = ((4, 2), (2, 2), (6, 6, 6), (0, 1), (5, 5, 5), (4, 4, 1), (3, 3), (1, 3))


def stock(design):
    return dict(design=design, credits=250, contract=0, crawl=False, plates=0, rig=0, level=0, kit=0, blade=0, gun=0)


def vendor(item):
    return 'Shipwright' if item < 4 else 'Armourer'


def market(d):
    d.press('market', lambda: d.u['room'] == 5 and d.u['tab'] == 6)
    check(not any(k.startswith(('buy:', 'quest:')) for k in d.rows), 'Remote stall at entrance')


def inspect(d):
    # A priced but non-actionable row is a blocker, even for an item not bought this stop.
    levels = d.ledger()
    seen = {}
    for i, (field, name, cost) in enumerate(GOODS):
        key = f'buy:{i}'
        if d.u['useLabel'] != vendor(i):
            check(key not in d.rows, ('Wrong vendor', key))
            continue
        level = int(levels[field])
        row = next((r for r in d.u['items'] if r['text'].split() == [*name.split(), str(level)]), None)
        capped = level == (1 if i == 0 else 3)
        blocked = 'Fitted' if capped else f'Need {cost} cr' if levels['credits'] < cost else ''
        check(row and (row['key'], row['sub']) == (('' if blocked else key), blocked or f'{cost} cr'),
              ('Unexpected upgrade gate', name, levels, row, blocked))
        seen[name] = row['sub']
    check(d.u['tankMax'] == 30+5*levels['kit'], 'Pressure suit not reflected in HUD')
    return seen


def refit(d, step):
    market(d)
    for i in PLAN[step]:
        if d.u['useLabel'] != vendor(i):
            d.walk(vendor(i))
        before = d.bank()
        field, name, price = GOODS[i]
        offers = inspect(d)
        check(f'buy:{i}' in d.rows, ('Blocked', name, offers, before))
        expected = dict(before, credits=before['credits']-price)
        expected[field] = True if field == 'crawl' else before[field]+1
        d.press(f'buy:{i}', lambda: d.h['credits'] != before['credits'])
        check(d.bank() == expected, (expected, d.ledger()))
        d.mark('purchase', item=name, tier=int(expected[field]), cost=price, before=before['credits'],
               offered=offers[name], after=inspect(d))
    print('Port', step, 'balance', d.h['credits'], 'fitted', [GOODS[i][1] for i in PLAN[step]], flush=True)


def sign(d, job):
    d.walk('Factor')
    check(not d.h['contract'] and not d.hold and not d.h['progress'], 'Outstanding job')
    key = f'quest:{job}'
    check(d.rows[key]['text'] == JOBS[job] and d.rows[key]['sub'] == '+175 cr', d.rows)
    before = d.bank()
    d.press(key, lambda: d.h['contract'] == job)
    check(d.bank() == dict(before, contract=job), 'Unexpected signing cost')
    check(not d.h['progress'] and 'pending' in d.u['items'][1]['text'], 'No pending HUD')
    d.mark('signed', job=JOBS[job], choices=list(d.rows), ships=len(d.w['ships']))


def dock(d):
    d.press('dock', lambda: d.s['docked'] and d.u['tab'] == 6)
    d.bank()


def deliver(d, start, expected):
    job = d.h['contract']
    before = d.bank()  # The previous port record should still match: cargo/progress aren't saved.
    check(job and d.h['progress'] == 1 and d.hold == expected and not d.s['docked'], d.ledger())
    if d.u['tab'] != 6:
        d.press('tab:6', lambda: d.u['tab'] == 6)
    check('dock to collect' in d.u['items'][1]['text'], d.u['items'])
    d.mark('unbanked', job=JOBS[job], disk=before)
    d.press('home', lambda: d.u['target']=='Anchorage')
    if d.u['distance'] > 98:
        d.until(lambda: d.u['distance'] <= 98, 100)
    arrived = d.f
    if d.s['combat'] > 0:
        check('Lockout' in d.u['details'], 'No warning of the post-raid lock')
        d.mark('locked', combat=d.s['combat'])
        d.until(lambda: d.s['combat'] <= 0, 40)
    dock(d)
    check(d.bank() == dict(before, credits=before['credits']+expected+175, contract=0), 'Payout mismatch')
    check(d.hold == d.h['progress'] == 0 and d.u['items'][1]['text'] == JOBS[0], 'Contract not cleared')
    check(any(e['text'].startswith('Contract paid') and e['who']==d.h['id'] and d.f-e['frame']<=5
              for e in d.w['events']), 'No contract receipt')
    d.mark('paid', job=JOBS[job], cargo=expected, bonus=175, before=before['credits'],
           voyage_s=round((d.f-start)/30, 2), port_wait_s=round((d.f-arrived)/30, 2))
    print(JOBS[job], 'paid', expected+175, 'in', round((d.f-start)/30, 2), 's', flush=True)


def mine(d, job):
    start = d.f
    d.press('dock', lambda: not d.s['docked'] and d.u['room']==1)
    d.press('tab:1', lambda: d.u['tab']==1)
    ore = JOBS[job].split()[0]
    seconds, worth = (10, 84) if job == 1 else (20, 185)
    # Chart order is nearest first, omits recharging nodes. Read the actual button, never assume an ID.
    row = next(r for r in d.u['items'] if r['text'].startswith(ore+' ') and r['text'].endswith(f'/ {seconds}s'))
    ident = int(row['key'].split(':')[1])
    d.press(row['key'], lambda: d.u['locked']==ident)
    check(re.findall(r'\d+', d.u['details']) == [str(seconds), str(worth)], d.u['details'])
    d.mark('plotted', job=JOBS[job], row=row)
    d.press('course', lambda: d.s['nav']==ident)
    d.press('tab:6', lambda: d.u['tab']==6)
    d.until(lambda: 'mine' in d.rows and d.s['nav']==0 and d.u['speed'] <= 8, 100)
    check(d.u['distance'] <= 54 and d.rows['mine']['text']=='Mine deposit', d.u)
    d.mark('berthed')
    d.press('mine', lambda: d.u['activity'].lower()=='extract '+ore.lower())
    d.until(lambda: d.u['fraction']>=.5, seconds+3)
    d.mark('cutting')
    d.until(lambda: d.hold>0, seconds+3)
    check(d.u['spent'] and not d.h['mine'] and d.s['gold' if job==2 else 'cargo']==worth, 'Cut failed')
    deliver(d, start, worth)


def prize(d):
    start = d.f
    check(d.h['contract']==3 and d.u['primary']=='Storm lance', 'No prize job or raid target')
    d.press('tab:3', lambda: d.u['tab']==3)
    d.press('area:4', lambda: d.u['zoneName']=='Ion drive')
    d.mark('drive locked')
    d.press('primary', lambda: d.u['details'].startswith('Disabled'))
    d.press('course', lambda: d.s['nav']==d.u['locked'])
    d.until(lambda: d.u['distance']<62 and d.u['secondaryKey']=='board', 12)
    d.press('board', lambda: d.u['room']==6 and d.u['secondaryKey']=='sidearm')
    d.mark('boarded')
    for strike in range(6):
        if d.u['primary']=='Review terms':
            break
        # Use the upgraded sidearm on entry even if the captain already reached the deck.
        melee = re.search(r'([0-9.]+) m$', d.u['duel'])
        key = 'primary' if strike and melee and float(melee[1])<4.7 else d.u['secondaryKey']
        check(key in ('primary', 'sidearm'), d.u['duel'])
        d.press(key, lambda: d.h['delay']>0 or d.u['primary']=='Review terms')
        d.mark('strike', key=key)
        d.until(lambda: d.h['delay']==0 or d.u['primary']=='Review terms', 3)
    check(d.u['primary']=='Review terms', d.u['duel'])
    d.press('primary', lambda: 'accept' in d.rows)
    d.mark('terms')
    d.press('accept', lambda: d.u['primary']=='Assign captain' and d.h['progress']==1)
    d.mark('capture')
    d.press('appoint', lambda: d.u['friendly'] and d.u['details'].startswith('Under sail'))
    deliver(d, start, 160)
