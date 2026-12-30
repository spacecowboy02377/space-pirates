"""Quick red/green check: python -B Tests/Career/factor.py <unused-run-name>."""
import sys

from bridge import Run, check
from trade import dock, market, sign, stock


def check_factor(run):
    with run.host() as d:
        d.start(5)
        dock(d)
        market(d)
        sign(d, 3)
        d.leave()
    with run.host() as d:
        d.start(5)
        dock(d)
        market(d)
        d.walk('Factor')
        swaps = sorted(k for k in d.rows if k.startswith('quest:'))
        d.mark('free sail prize check', ships=len(d.w['ships']), choices=swaps)
        check(d.bank()==dict(stock(5), contract=3), 'Prize did not persist')
        if not swaps:
            d.leave()
            run.record('blocked', reason='No rival and no contract exchange at the factor')
            raise AssertionError('No rival in Free sail, and no way back to ore at the factor. Switch to Raid.')
        check(swaps==['quest:1', 'quest:2'], swaps)
        d.press('quest:1', lambda: d.h['contract']==1)
        check(d.bank()==dict(stock(5), contract=1) and not d.h['progress'], 'Swap must not pay a bonus')
        d.mark('swapped')
        d.leave()
    print('PASS: Iron run replaces stranded prize without payment')


if __name__ == '__main__':
    if len(sys.argv)!=2:
        raise SystemExit(__doc__)
    check_factor(Run(sys.argv[1]))
