"""Validate the frozen A/B evidence; no connection or save I/O."""
import json
import re
from run import OUT, PATCH, SUITES, diff, digest, harness, measure, snapshot
from contact import check


def log(v, suite):
    return (OUT / f'{v}-{suite}.log').read_text('utf8')


def audit(v):
    text = log(v, 'Footing')
    assert 'ERROR' not in text
    rows = re.findall(r'^(.+?) +frame= *\d+ n= *(\d+) coincident= *(\d+) under90cm= *(\d+) gap=([\d.]+)m$', text, re.M)
    points = {name: (int(n), int(c), int(u), float(g)) for name, n, c, u, g in rows}
    assert len(rows) == len(points) == 136
    for size in range(2, 13):
        for event in ('board', 'lower', 'reboard'):
            assert points[f'{size:02} {event} + 12'][0] == 12+size
    for design in ('02', '05', '10', '24'):
        for way in ('up', 'down'):
            for trip in range(1, 4):
                assert points[f'{design} E {way} {trip}'][0] == 12
        assert points[f'{design} medbay'][0] == 11
    assert points['market shared hall 24'][0] == points['after forced E down'][0] == 24
    assert points['12 decoded / host'][0] == points['crew at deploying worker'][0] == 12
    crowded = sum(u > 0 for _, _, u, _ in points.values())
    same = sum(c for _, c, _, _ in points.values())
    close = sum(u for _, _, u, _ in points.values())
    gap = min(g for _, _, _, g in points.values())
    assert f'CHECKPOINTS {len(rows)} stationary; {crowded} crowded; coincident={same} under90cm={close} pair-samples; minimum={gap:.4f}m; rule failures=0' in text
    travel = {key: list(map(int, (t,c,u))) for key,t,c,u in re.findall(r'TRAVEL (.*?): (\d+) ticks; coincident=(\d+), under90cm=(\d+)',text)}
    ticks, exact, near = map(sum,zip(*travel.values()))
    assert f'MOVEMENT {ticks} ticks sampled; coincident={exact}, under90cm={near} pair-ticks' in text
    blades = {k: [int(r),int(n)] for k,r,n in re.findall(r'BLADES (\d+): (\d+)/(\d+) pairings',text)}
    assert list(blades)==[f'{i:02}' for i in range(2,13)]
    forced = re.search(r'LIMIT forced hatch 24: coincident=(\d+) under90cm=(\d+) gap=([\d.]+)m; E down available to all',text)
    over = [int(forced[1]),int(forced[2]),float(forced[3])]
    release = float(re.search(r'RELEASE guarded walk: largest offset ([\d.]+)m',text)[1])
    if v == 'baseline':
        assert crowded and gap==0 and points['grating/Pip-Vale'][3]==0 and over[0]==276
    else:
        assert not crowded and gap>=.9 and over[0]==0 and over[2]>=.5
        assert travel['shared walk']==[8,0,0] and release<=2
    repair = re.search(r'PASS drive dispatch .*',text)[0]
    return {'regular': {'count':len(rows), 'crowded':crowded, 'coincidentPairs':same, 'under90cmPairs':close, 'minimumMetres':gap},
            'PipValeMetres':points['grating/Pip-Vale'][3], 'forcedHatch24':over, 'guardReleaseMetres':release,
            'travel':[ticks,exact,near], 'travelBreakdown':travel, 'bladePairings':blades, 'repair':repair}, list(points)


def main():
    sources = snapshot()
    harness()
    assert diff() == PATCH.read_text('utf8')
    private = {p.relative_to(OUT/'candidate').as_posix():digest(p) for p in (OUT/'candidate').glob('*/*.cs')}
    assert set(private)==set(sources)
    changed = sorted(n for n in private if private[n]!=sources[n])
    assert changed == ['Simulation/Fleet.cs','Simulation/Navigation.cs']
    models = measure()
    assert json.loads((OUT/'models.json').read_text('utf8'))==models
    radius = max(model['bindCoreRadius'] for model in models.values())
    assert 2*radius < .90
    a, labels = audit('baseline')
    b, labels2 = audit('candidate')
    assert labels==labels2 and a['repair']==b['repair']
    for suite in SUITES[1:]:
        left, right = (log(v, suite) for v in ('baseline','candidate'))
        if suite=='Trials':
            left, right = (re.sub(r'wall [\d.]+s','wall --',s) for s in (left,right))
        assert left==right and left and 'FAIL' not in left, suite
    race=log('candidate','StationRace')
    assert 'PASS full-watch' in race and 'PASS overlap' in race and 'PASS occupied-E' in race
    assert '12/12 passed' in race
    assert '31 scenarios complete' in log('candidate','Simulation')
    assert '31/31 passed' in log('candidate','BoardBalance')
    assert '108000 ticks' in log('candidate','Trials')
    reach = log('candidate','Reach')
    sites = sum(int(n) for n in re.findall(r'PASS \d+ (\d+) sites',reach))
    assert sites==459 and '48 opposite-corner routes' in reach and '152 live impacts' in reach
    assert 'PASS max service gap 1.099100 m' in reach
    check()
    summary = {'baseline':a, 'candidate':b, 'travelFields':['sampledTicks','coincidentPairTicks','under90cmPairTicks'],
               'hatchFields':['coincidentPairs','under90cmPairs','minimumMetres'], 'bindCoreRadiusMax':radius,
               'unchangedExceptWallTime':SUITES[1:], 'repairSites':sites, 'sourceDelta':changed,
               'stationRace':race.splitlines()[-1], 'contactReportSha256':digest(OUT/'contacts.json'),
               'patchSha256':digest(PATCH), 'inputManifestSha256':digest(OUT/'sources.json'), 'suiteManifestSha256':digest(OUT/'harness.json'),
               'logs':{p.name:digest(p) for p in sorted(OUT.glob('*.log'))}}
    (OUT/'summary.json').write_text(json.dumps(summary,indent=2)+'\n', encoding='utf8')
    print('PASS 136 matched checkpoints, forced hatch, travel, blade reach, 5 green suites,',sites,'sites, two-file patch and both mesh encodings')
    for k, result in [('baseline',a),('candidate',b)]:
        print(k,result['regular'], 'forced hatch:',result['forcedHatch24'], 'travel:',result['travel'])


if __name__=='__main__':
    main()
