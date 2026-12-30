"""python -B Tests/Career/replay.py <unused-run-name>  (fixed Stage-K, loopback 39465)."""
from collections import Counter
import json
import sys

from bridge import Run, check, fingerprint
from trade import dock, inspect, market, mine, prize, refit, sign, stock

HULL, CONTROL = 5, 24


def control_files(run):
    primary = run.slot(CONTROL)
    return {p.name: [p.stat().st_mtime_ns, p.read_bytes().hex()] for p in (primary, primary.with_suffix('.json.bak'))}


def run_career(run):
    with run.host() as d:
        d.start(CONTROL)
        dock(d)
        check(d.bank() == stock(CONTROL), 'Non-stock control')
        d.leave()
        control = control_files(run)
        run.record('control baseline', files=control)
        d.start(HULL)
        check(d.ledger()==stock(HULL) and not run.slot(HULL).exists(), 'Expected an unplayed hull')
        dock(d)
        refit(d, 0)
        for step, job in enumerate((1, 2, 1, 2, 1, 2), 1):
            sign(d, job)
            mine(d, job)
            refit(d, step)
        sign(d, 3)
        pending = d.bank()
        d.leave()

    # Free sail has no opponents. Does the factor offer a way back to ore after a cold launch?
    with run.host() as d:
        d.start(HULL)
        check(d.ledger()==pending, 'Pending job or upgrades lost')
        dock(d)
        market(d)
        d.walk('Factor')
        swaps = sorted(k for k in d.rows if k.startswith('quest:'))
        d.mark('free sail prize check', choices=swaps, ships=len(d.w['ships']))
        d.leave()
        d.start(HULL, raid=True)
        check(d.ledger()==pending and d.h['progress']==0, 'Could not carry unfulfilled prize into raid')
        prize(d)
        refit(d, 7)
        final = d.bank()
        d.leave()

    with run.host() as d:
        d.start(HULL)
        check(d.ledger()==final and not d.hold and not d.h['progress'], 'Reload mismatch')
        check(d.h['tank']==d.u['tankMax']==45, 'Tank not restored')
        dock(d)
        check(d.bank()==final, 'Redock duplicated payment')
        market(d)
        for vendor in ('Armourer', 'Shipwright'):
            d.walk(vendor)
            offers = inspect(d)
            check(set(offers.values())=={'Fitted'}, offers)
            d.mark('cap verified', offers=offers)
        d.walk('Factor')
        check(all(f'quest:{i}' in d.rows for i in (1, 2, 3)), 'Factor still locked')
        d.leave()
        d.start(CONTROL)
        check(d.ledger()==stock(CONTROL) and d.h['tank']==d.u['tankMax']==30, 'Cross-design transfer')
        d.leave()

    check(control_files(run)==control, 'Control primary or backup changed')
    check(run.disk(HULL)==final and fingerprint()==run.hashes, 'Ledger or build changed')
    check(not list(run.saves.glob('*.lock')) and not list(run.saves.glob('*.tmp')), 'Unreleased save')
    run.record('control verified', files=control_files(run), other=run.disk(CONTROL))
    return summarize(run, final, swaps)


def summarize(run, final, swaps):
    buys, jobs = ([r for r in run.records if r['mark']==key] for key in ('purchase','paid'))
    costs = Counter()
    for r in buys:
        costs[r['item']] += r['cost']
    income = sum(r['cargo']+r['bonus'] for r in jobs)
    check(len(buys)==19 and len(costs)==7 and sum(costs.values())==2300, costs)
    check(len(jobs)==7 and final['credits']==250+income-sum(costs.values())==142, final)
    begin = next(r for r in run.records if r['mark']=='launch' and r['ledger']['design']==HULL)
    report = dict(result='PASS', hull=HULL, control=CONTROL, control_unchanged=True, boots=run.boot,
                  purchases=len(buys), costs=costs, spent=sum(costs.values()), initial=250, income=income,
                  cargo=sum(r['cargo'] for r in jobs), bonuses=sum(r['bonus'] for r in jobs),
                  paid=Counter(r['job'] for r in jobs), final=final,
                  legs=[{k:r[k] for k in ('job','cargo','bonus','voyage_s','port_wait_s')} for r in jobs],
                  elapsed_to_max_s=round(buys[-1]['seconds']-begin['seconds'], 3),
                  whole_test_s=run.records[-1]['seconds'], free_sail_prize_switches=swaps,
                  warning='' if swaps else 'Free sail offers a prize with no opponent and no swap. Reload same hull in Raid.')
    (run.folder/'summary.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
    print(json.dumps(report, indent=2), flush=True)
    return report


if __name__ == '__main__':
    if len(sys.argv)!=2:
        raise SystemExit(__doc__)
    run = Run(sys.argv[1])
    try:
        run_career(run)
    except Exception as exc:
        run.record('failure', error=str(exc))
        raise
