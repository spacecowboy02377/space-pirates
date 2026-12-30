"""Cross-check 04.3 release receipts offline. No listening sockets or writes."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import json
import runpy

ROOT = Path(__file__).resolve().parents[2]
M = ROOT/'Builds/Milestones'
E = ROOT/'Evidence'
R = E/'Release043'
KIT = R/'Source/Build 04.3/Evidence'
ARMADA = E/'Armada/Release043'
REGRESSION = ['deep-20261229T201033Z-qjrd4tsz', 'pvp-20261229T201431Z-v49t2gnc']
NAMES = ['Flight-04-3.zip', 'Unity-04-3-source.zip', 'Solar-Cutthroats-04-3-developer.zip']


def load(path):
    return json.loads(path.read_bytes())


def sha(path):
    with path.open('rb') as stream:
        digest = sha256()
        for block in iter(lambda: stream.read(1048576), b''):
            digest.update(block)
        return digest.hexdigest()


def player_hashes(filename):
    with ZipFile(M/filename) as z:
        prefix = 'Builds/Playtest/'
        served = {key: sha256(z.read(prefix+'Flight/'+(key[1:] or 'index.html'))).hexdigest()
                  for key in ['/', '/flight.js', '/style.css']}
        return served, sha256(z.read(prefix+'SolarCutthroats.exe')).hexdigest()


def serving(report, served):
    assert report['hosts']
    for host in report['hosts']:
        assert host['stoppedByHarness'] and host['portReleased'] and host['servedSha256'] == served


def trigger_checks(current):
    old, _ = player_hashes('Flight-04-2.zip')
    assert old['/flight.js'] != current['/flight.js']
    check = runpy.run_path(str(ROOT/'Tests/TriggerGuard/trace.py'))['check']
    for variant, root, click, row in [
        ('04.2', E, '6yeefdb8', 'hq57clf3'), ('04.3 publish', E, 'amzu59c8', '_tw7l7t1'),
        ('04.3 ZIP', E, 'unk_t96l', 'fbvvxxrv'), ('04.3 rebuilt', KIT, 'up1e_nbd', 'exnpktfa'),
    ]:
        baseline = variant == '04.2'
        for kind, token in [('click', click), ('row', row)]:
            path = root/'TriggerGuard'/(kind+'-'+token)
            serving(load(path/'report.json'), old if baseline else current)
            print(variant, kind, check(path, baseline))


def flight(root, ids, served, exe):
    start, signal, duel = [root/name for name in ids]
    menu, crew, battle = [load(p/'report.json') for p in [start, signal, duel]]
    for rep in [menu, crew, battle]:
        assert rep['ok']
        serving(rep, served)
    assert menu['exeSha256'] == exe and menu['cleaned'] and not menu['player']['errors']
    assert sorted(h['design'] for h in menu['player']['hulls']) == [2,5,10,24]
    assert menu['restored'] == menu['reacquired']
    state = menu['restored']
    assert (state['hull'], state['credits'], state['kit'], state['leaseReleased']) == (5,165,1,True)
    assert crew['traceSHA256'] == sha(signal/'shots/watch.json')
    watch = load(signal/'shots/watch.json')
    views = [s['views'] for s in watch['stages']]
    assert not watch['errors'] and [v['Bishop']['ammo'] for v in views] == [70,70,70,70,69,69]
    assert not views[3]['Rime']['wounds'] and views[4]['Rime']['wounds'][0][1:] == [5,24]
    assert not battle['errors'] and battle['traceSHA256'] == sha(duel/'frames.json')
    counts = battle['checks']
    assert counts['duel line'] == counts['duel cooldown'] == counts['marker vs HUD']
    assert counts['self HP'] == sum(s['draws'] for s in battle['ships'].values())
    print('Player:', len(menu['player']['hulls']), 'hulls, restored design 05 / 165 cr, signal 70 -> 69,',
          counts['self HP'], 'HP draws,', counts['duel line'], 'duel draws,', counts['terms action'], 'terms draws')


def recovery(served, exe):
    interrupted = load(E/'PortProof/run-d9nag7re/report.json')
    assert interrupted['ok'] and interrupted['cleaned'] and interrupted['exeSha256'] == exe
    assert interrupted['served'] == [served['/flight.js']]*2 and not interrupted['early']['navigation']
    assert interrupted['card']['focus'] == 'note'
    for name, symptom in [('86nyottu', '404 /surface/Earth.png'), ('ntisirgy', '404 /flight.js'),
                          ('rgkxf68b', 'Cannot find Flight/index.html'), ('uts7_7a2', 'occupied or unavailable')]:
        fail = load(E/('PortProof/run-'+name)/'report.json')
        assert not fail['ok'] and fail['cleaned'] and symptom in fail['error'], name
    voyages = load(E/'PortProof/voyages-uujh_bus/summary.json')
    assert voyages['ok'] and voyages['cleaned'] and voyages['exeSha256'] == exe and not voyages['warnings']
    serving(voyages, served)
    assert [v['design'] for v in voyages['prizes']] == [2,5,10,24]
    assert all(v['command'].startswith('Recall #') for v in voyages['prizes'])
    assert {v['choice'] for v in voyages['prizes']} == {'accept','execute'}
    print('Recovery: restart, 4 expected failures,', len(voyages['prizes']), 'prizes and',
          len(voyages['private']), 'private match checks')


def unity_sources():
    hud = load(E/'TriggerGuard/Native043/actual.json')
    src = load(R/'NativeLayout/actual.json')
    prefix = 'Evidence/Release043/Staging/Unity/'
    hud['sources'] = {path.removeprefix(prefix): value for path, value in hud['sources'].items()}
    assert hud == src and not hud['failedFrames'] and not hud['problems']
    armada = load(ARMADA/'index.json')
    assert armada['unchangedDuringBuild'] and armada['unchangedAtEnd'] and not any(armada['results'].values())
    with ZipFile(M/NAMES[1]) as z:
        for inputs in [hud['sources'], armada['sha256']]:
            matches = [k for k in inputs if k.startswith('Unity/Assets/Scripts/')]
            assert matches
            for name in matches:
                assert sha256(z.read(name)).hexdigest() == inputs[name], name
            print('Matched', len(matches), 'managed inputs to the Unity ZIP')
    print('Managed GUI:', hud['frames'], 'repaints,', hud['centres'], 'visible +', hud['hiddenCentres'], 'hidden probes')


def rules():
    for run in REGRESSION:
        doc = load(E/'Regression'/run/'summary.json')
        assert doc['results'] and not doc['failed'] and len(doc['results']) == doc['passed']
        assert all(t['exit_code'] == 0 and t['status'] == 'PASS' for t in doc['results'])
        print(run, doc['passed'], 'passed')
    keys = load(E/'TriggerGuard/KeyParity/results.json')['summary']
    assert not keys['failed'] and not keys['divergentWorlds'] and len(keys['controls']) == 45
    print('Control parity:', keys['cases'], 'cases,', keys['checks'], 'checks')
    cap = load(ARMADA/'cap.json')['summary']
    shift = load(ARMADA/'handoff.json')['summary']
    assert cap['humans'] == 32 and cap['denials'] and shift['staleWalkAccelerations'] == 0
    for name in ['battle','mirror']:
        match = load(ARMADA/(name+'.json'))
        stats = match['summary']
        assert not match['unexpectedLeaves'] and match['peakRemoteSeats'] == 31
        assert match['commands']['submitted'] == match['commands']['received']
        assert match['voice']['heard'] == match['voice']['expected'] and match['voice']['heard'] > 0
        assert match['walkToHelm']['throttleAt306'] == 0 and stats['startsOverOneTickLate'] == 0
        print(name, stats['snapshots'], 'snapshots,', stats['transportCommands'], 'remote commands,',
              match['shots']['fired'], 'shots,', match['voice']['heard'], 'synthetic deliveries,', stats['hostHz'], 'Hz')


def main():
    if not __debug__:
        raise SystemExit('Use Python without -O; checks require assertions.')
    release = load(R/'Release.json')
    assert [sha(M/name) for name in NAMES] == release['archives']
    served, exe = player_hashes(NAMES[0])
    assert served['/flight.js'] == release['current']['retail']['flight.js']
    print('Three milestone archives match; Windows host', exe)
    trigger_checks(served)
    flight(E, ['PortProof/run-kse03_xz','GunSignal/run-nu97lw07','BattleRead/run-nypkgsh9'], served, exe)
    flight(KIT, ['PortProof/run-mc7jii4p','GunSignal/run-po3etars','BattleRead/run-9bmokcfl'], served, exe)
    recovery(served, exe)
    unity_sources()
    rules()
    print('PASS recorded checks only; not a native Unity or remote network test')


if __name__ == '__main__':
    main()
