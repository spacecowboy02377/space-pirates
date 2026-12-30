"""Recheck the two-rival browser evidence offline. No game, services or external packages."""
import argparse
import hashlib
import json
from pathlib import Path


def need(ok, detail):
    if not ok:
        raise ValueError(detail)


def evaluate(t, baseline):
    host, first, second = 'Meridian', 'Reef', 'Gale'
    rows = t['stages']
    need(not t['errors'] and len(rows) == (4 if baseline else 5), 'incomplete trace')
    need(t['outcome'] == ('stale shot at replacement' if baseline else 'pass'), 'wrong verdict')
    locked, changed, released = rows[:3]
    fired = rows[-2]
    a = locked['views'][first]['ship']
    b = locked['views'][second]['ship']
    c = locked['views'][host]['ship']
    need(len({a,b,c}) == 3 and min(a,b,c) > 0, 'three distinct ships required')
    for i, row in enumerate(rows):
        h, old, new = (row['views'][name] for name in (host, first, second))
        mark = b if i else a
        need((h['ship'],old['ship'],new['ship']) == (c,a,b), 'changed vessel identity')
        need(h['lock'] == mark and h['target'] == f'#{mark} Silk Knife', 'wrong lock')
        need(h['primary'] == 'Storm lance' and not new['docked'] and old['docked'] == bool(i), 'wrong context')
        need(not old['wounds'] and h['ammo'] == locked['views'][host]['ammo'], 'wrong hit or debit')
        if i < len(rows)-2:
            need(row['orders'] == locked['orders'] and not row['launches'], 'premature command')
            need(not new['wounds'] and h['wait'] == 0, 'premature damage or cooldown')
    need('target:'+str(a) in locked['orders'], 'no deliberate chart lock')
    need(released['views'][host]['tick'] >= changed['views'][host]['tick']+18, 'observation too short')
    orders = fired['orders']
    need(orders[:-1] == locked['orders'] and t['orders'][host] == orders, 'expected one trigger')
    need(orders[-1] == 'primary' if baseline else orders[-1].startswith('primary:'), 'wrong trigger')
    need(len(fired['launches']) == 1, 'expected exactly one launch')
    shot, bolt = fired['launches'][0]
    need(shot > 0 and bolt == {'kind':4, 'area':1, 'target':b}, 'wrong projectile')
    for row in rows[-2:]:
        wounds = row['views'][second]['wounds']
        need(row['launches'] == fired['launches'] and 0 < row['views'][host]['wait'] <= 18, 'repeat shot or missing cooldown')
        need(len(wounds) == 1 and wounds[0][2] == 42, 'wrong wound')
    return f'#{a} -> #{b}; stale commands {len(released["orders"])-len(locked["orders"])}; lance {shot}, one wound -42'


def check(folder, baseline):
    report = json.loads((folder/'report.json').read_bytes())
    data = (folder/'shots/watch.json').read_bytes()
    need(hashlib.sha256(data).hexdigest() == report['traceSHA256'], 'trace digest mismatch')
    trace = json.loads(data)
    need(report['outcome'] == trace['outcome'] and report['ok'] == (not baseline), 'inconsistent report')
    server, = report['hosts']
    need(server['portReleased'] and report['clean'], 'unclean server or work area')
    need(set(server['servedSha256']) == {'/', '/flight.js', '/style.css'}, 'missing served hashes')
    need(report['checks'] == [s['step'] for s in trace['stages']], 'inconsistent observations')
    return evaluate(trace,baseline)


if __name__ == '__main__':
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument('folders', type=Path, nargs='+')
    args.add_argument('--baseline', action='store_true', help='verify the pre-fix failure, not the fixed behavior')
    opt = args.parse_args()
    for folder in opt.folders:
        print('CONFIRMED FAILURE' if opt.baseline else 'PASS', folder.name, check(folder, opt.baseline))
