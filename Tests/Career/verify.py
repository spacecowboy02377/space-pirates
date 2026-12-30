"""Offline cross-check of the bank statements and exact UI traffic. Does not launch the game."""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

from bridge import check, EVIDENCE
from trade import GOODS, JOBS, stock


def verify(folder):
    records = [json.loads(line) for line in (folder/'trace.jsonl').read_text(encoding='utf-8').splitlines()]
    rows = defaultdict(list)
    for event in records:
        rows[event['mark']].append(event)
    check(len(rows['host'])==len(rows['host closed'])==3 and not rows['failure'], 'No complete career')
    check(not rows['walk failed'] and not rows['timeout'], 'Unexpected navigation failure in trace')
    data = json.loads((folder/'summary.json').read_text(encoding='utf-8'))
    packets = [r['packet'] for r in rows['input']]
    check(all(p['op'] in ('move','start','stop','press') for p in packets), 'Not UI packets')
    check(all(p['mode']=='solo' and not p.get('fresh') for p in packets if p['op']=='start'), 'Not solo')
    check([(r['boot'],r['ledger']['design'],r['raid']) for r in rows['launch']]==
          [(1,24,False),(1,5,False),(2,5,False),(2,5,True),(3,5,False),(3,24,False)], 'Wrong reloads')
    check(all(r['ledger']==stock(24) for r in rows['launch'] if r['ledger']['design']==24), 'Control changed')
    check(rows['control baseline'][0]['files']==rows['control verified'][0]['files'], 'Control overwritten')
    check([r['job'] for r in rows['paid']]==[JOBS[1],JOBS[2]]*3+[JOBS[3]], 'Contract receipts')
    check(len(rows['cutting'])==6 and len(rows['capture'])==1, 'Missing extraction or capture')
    check({r['key'] for r in rows['strike']}=={'primary','sidearm'}, 'Both weapons not used')
    check(len(rows['cap verified'])==2 and len(rows['purchase'])==19, 'Missing upgrade coverage')
    check(Counter(p['key'] for p in packets if p.get('key','').startswith('buy:'))==
          Counter({f'buy:{i}':1 if i==0 else 3 for i in range(7)}), 'Unexpected purchase clicks')
    # Reconstruct every ledger transition independently of the reported summary.
    wallet = stock(5)
    charges = Counter()
    statements = []
    pending = None
    for event in records:
        if 'ledger' not in event or event['ledger']['design']!=5:
            continue
        mark = event['mark']
        if mark=='signed':
            check(wallet['contract']==0 and event['docked'], event['job'])
            wallet['contract'] = JOBS.index(event['job'])
        elif mark=='unbanked':
            pending = event
            check(wallet==event['disk'] and event['progress']==1 and not event['docked'], 'Unbanked save')
        elif mark=='paid':
            check(pending and event['job']==pending['job']==JOBS[wallet['contract']], 'Wrong paid contract')
            check(event['docked'] and event['hold']==event['progress']==0 and event['bonus']==175, 'Bad settlement')
            check(event['cargo']==pending['hold'] and event['before']==wallet['credits'], 'Cargo discrepancy')
            wallet['credits'] += pending['hold'] + 175
            wallet['contract'] = 0
            pending = None
            statements.append([event['frame'],event['job'],event['cargo']+175,wallet['credits']])
        elif mark=='purchase':
            field, name, cost = next(g for g in GOODS if g[1]==event['item'])
            check(event['docked'] and event['offered']==f'{cost} cr' and wallet['credits']>=cost, name)
            check(event['cost']==cost and event['before']==wallet['credits'], name)
            wallet[field] = True if field=='crawl' else wallet[field]+1
            wallet['credits'] -= cost
            charges[name] += cost
            statements.append([event['frame'],name,-cost,wallet['credits']])
        check(wallet==event['ledger'], (mark,wallet,event['ledger']))
    check(wallet==data['final'] and charges==data['costs'], 'Summary mismatch')
    check(wallet==json.loads((folder/'saves/Captain-05.json').read_text(encoding='utf-8-sig')), 'Wrong saved hull')
    check(stock(24)==json.loads((folder/'saves/Captain-24.json').read_text(encoding='utf-8-sig')), 'Wrong saved control')
    check(all(any(r['sub']=='Fitted' and not r['key'] and r['text'].startswith(name+' ')
                  for event in rows['cap verified'] for r in event['ui']['items']) for name in charges), 'Wrong cap UI')
    gate = rows['free sail prize check'][0]
    check(gate['choices']==data['free_sail_prize_switches'] and gate['ships']==1, 'Prize probe mismatch')
    seconds = round(sum(r['voyage_s'] for r in rows['paid']),2)
    print('PASS: %d UI packets, %d transactions, %.2fs on delivery legs, %d cr final' %
          (len(packets), len(statements), seconds, wallet['credits']))
    print('Inputs:',dict(Counter(p['op'] for p in packets)))
    for p in rows['plotted']:
        print('Chart:', p['row']['text'], p['row']['sub'])
    for p in rows['strike']:
        print('Raid:', p['key'], p['ui']['duel'])
    print('Cash flow [frame, action, amount, balance]:', statements)
    print('Gate:',data['warning'] or 'Switches offered')


if __name__=='__main__':
    if len(sys.argv)!=2 or Path(sys.argv[1]).name!=sys.argv[1] or sys.argv[1] in ('.','..'):
        raise SystemExit('python -B Tests/Career/verify.py <run-name>')
    verify(EVIDENCE/sys.argv[1])
