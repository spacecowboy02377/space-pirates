"""Require specific behavior failures, not merely a nonzero negative-control exit."""
from collections import Counter
import json
from run import INTEGRATED, SESSION


def load(name):
    return json.loads((INTEGRATED/(name+'.json')).read_text('utf-8'))


def inputs(case):
    return [(e['keys'],e['ms'],e.get('click')) for e in case['events']]


def verify():
    live, boundary = load('current'), load('boundary')
    session = SESSION.as_posix()
    assert live['baseSession'] == live['hashes'][session] and not live['patch']
    guests = {'camera.guest.officer','camera.guest.deckhand'}
    for mode in (None,'keel','cabin','guest'):
        name = 'reverse-'+mode if mode else 'current'
        run = load(name)
        assert run['reverse']==mode and run['baseSession']==live['baseSession'] and not run['patch']
        assert run['hashes'].keys()==live['hashes'].keys()
        changes = {p for p,h in run['hashes'].items() if h!=live['hashes'][p]}
        assert changes==({session} if mode else set()), (name,changes)
        summary = run['summary']
        cases = {c['id']:c for c in run['cases']}
        assert len(cases)==len(run['cases'])==summary['cases']
        assert sum(len(c['events']) for c in cases.values())==summary['steps']
        assert sum(len(c['checks']) for c in cases.values())==summary['checks']
        assert not summary['divergentWorlds'] and all(c['worldParity'] and not c['differingSteps'] for c in cases.values())
        for original in live['cases']:
            case = cases[original['id']]
            assert [k for k,_ in case['checks']]==[k for k,_ in original['checks']]
            assert inputs(case)==inputs(original), case['id']
        failed = Counter((f['id'],f['what']) for f in run['failures'])
        assert failed==Counter((c['id'],k) for c in cases.values() for k,ok in c['checks'] if not ok)
        assert failed.total()==summary['failed'] and bool(failed)==bool(mode)
        ids = {case for case,_ in failed}
        if mode=='guest':
            assert ids==guests
        if mode:
            room = 'Cabin' if mode=='cabin' else 'Underbelly'
            for case in guests:
                assert (case,f'host accepts {room} then D before the next snapshot') in failed
                for camera in ('Unity','Flight'):
                    assert (case,f'{camera} guest {room} D: horizontal direction') in failed
        for hull in (2,5,10,24):
            for key in 'ADWS':
                case = f'camera.keel.{hull}.{key}'
                assert case in cases and (case in ids)==(mode=='keel' and key in 'AD')
        assert ('camera.normal.Cabin' in ids)==(mode=='cabin')
        for side in ('left','right'):
            click = 'camera.click.'+side
            assert click in cases and click not in ids
            packet = cases['camera.manual.'+side]['tape'][-1]
            leak, = packet['world']['holes']
            assert leak['worker']==(0 if mode=='keel' else packet['id'])
        if name in ('current','reverse-keel'):
            assert boundary[name]['session']==run['hashes'][session]
            lines = boundary[name]['passes']
            assert len(lines)>=12 and all(s.startswith('PASS ') for s in lines)
        print(name,summary['cases'],'cases,',summary['steps'],'steps,',summary['checks'],'checks,',summary['failed'],'failed')
    assert boundary['current']['passes'][-2:]==boundary['reverse-keel']['passes'][-2:]
    print('PASS expected direction, remote authority and worker outcomes; identical watch repairs')


if __name__=='__main__':
    verify()
