"""Contracts are on actual sample selections, not log labels or renderer bursts."""
from collections import Counter, defaultdict
from math import isclose, dist

LAUNCH = ['cannon', 'missile', 'bullet', 'laser', 'laser']


def require(ok, *where):
    if not ok:
        raise AssertionError(where)


def cues(rows, ear='gun', stage='starts'):
    return [v['name'] for row in rows for v in row['ears'][ear][stage]]


def voices(rows, ear, name):
    return [v for r in rows for v in r['ears'][ear]['starts'] if v['name'] == name]


def coordinate(p):
    return [p[k] for k in 'xyz']


def compare_clients(traces, js):
    cases = defaultdict(list)
    counts = Counter()
    for row, flight in zip(traces, js, strict=True):
        key = row['test'], row['w']['frame']
        require(key == (flight['test'], flight['frame']), key, 'packet order')
        require(row['ears'].keys() == flight['ears'].keys(), key, 'listeners')
        cases[row['test']].append(row)
        counts['packets'] += 1
        for ear, managed in row['ears'].items():
            other = flight['ears'][ear]
            label = (*key, ear)
            counts['listenerPackets'] += 1
            require(managed['calls'] == other['calls'], label, 'requested clips', managed['calls'], other['calls'])
            counts['requests'] += len(managed['calls'])
            counts['starts'] += len(managed['starts'])
            counts['retained'] += len(managed['retained'])
            for stage in ('starts', 'retained'):
                a, b = managed[stage], other[stage]
                require([x['name'] for x in a] == [x['name'] for x in b], label, stage, a, b)
                for x, y in zip(a, b, strict=True):
                    for k, eps in [('start', 1e-8), ('pitch', 1e-6), ('pan', .00015), ('gain', .00002), ('hz', .12)]:
                        require(isclose(x[k], y[k], abs_tol=eps), label, stage, k, x, y)
                    require(x['gain'] > 0 and y['gain'] > 0, label, 'zero gain', x, y)
    return dict(cases), dict(counts)


def check_live(cases, shots):
    for k, clip in enumerate(LAUNCH):
        name = f'round{k}'
        rows = cases[name]
        require(cues(rows) == [clip, 'breach', 'impact'], name, cues(rows))
        require(cues(rows, 'defender') == [clip, 'alarm', 'breach', 'impact'], name, cues(rows, 'defender'))
        require(any(r['w']['shots'] for r in rows), name, 'missing live bolt')
        shot, = shots[name]
        for event in (shot['fire'],shot['receipt']):
            packet = next(r for r in rows if event in r['w']['events'])
            for ear in ('gun','defender'):
                require(matched_voice(packet['ears'][ear], event), name, ear, 'missing event-specific voice')
    for test, rows in cases.items():
        require(not any(x['calls'] or x['starts'] for x in rows[0]['ears'].values()), test, 'history')
        for shot in shots[test]:
            fire = shot['fire']
            require(fire['kind'] == LAUNCH[shot['kind']] and fire['who'] == shot['gunner'], test, 'launch', shot)
            require(shot['end'] > fire['frame'] and shot['next'] != shot['kind'], test, 'selector unchanged')
            result = shot['receipt']
            if result is None:
                require(shot['life'] <= 0 and (shot['lost'] or test in {'miss-ring','broadside','broadside-fast'}),
                        test, 'unexplained disappearance')
                continue
            require(result['kind'] in ('impact', 'flare', 'miss') and result['who'] == shot['gunner']
                    and result['ship'] == shot['owner'] and result['frame'] == shot['end']
                    and dist(coordinate(result['at']), coordinate(shot['at'])) < .002, test, shot)
            require((result['kind'] == 'miss') == (shot['life'] <= 0), test, 'expiry')
        for row in rows:
            for b in row['w']['shots']:
                origin, = [s for s in shots[test] if s['id']==b['id']]
                require(all(b[k]==origin[k] for k in ('kind','area','owner','target')) and
                        origin['fire']['frame'] <= row['w']['frame'] < origin['end'] and 'gunner' not in b,
                        test, 'wire shot drift', b['id'])
            for data in row['ears'].values():
                require('miss' not in data['calls'], test, 'text-only miss played')
    require(cues(cases['lookout'])[0] == 'bullet', 'lookout override')
    require(cues(cases['sail']) == ['laser', 'tear', 'impact'], 'sail layers')
    drive = cases['drive']
    require([name for r in drive for name in r['ears']['gun']['calls']] == ['laser', 'impact', 'impact']
            and cues(drive) == ['laser', 'impact'], 'drive: same-side pair should merge')
    for name in ['near', 'limit', 'edge', 'stale']:
        require(not any(r['w']['shots'] for r in cases[name]), name, 'not signal-only')
    require(cues(cases['near']) == cues(cases['limit']) == ['laser', 'breach', 'impact'], 'fresh signal window')
    require(cues(cases['edge']) == ['breach', 'impact'] and
            cases['edge'][1]['w']['frame'] - shots['edge'][0]['end'] == 12, '12-tick contact boundary')
    require(cues(cases['stale']) == [], 'stale history', cues(cases['stale']))
    require(cues(cases['screen']) == ['flare', 'laser'] and not cases['screen'][-1]['w']['holes'], 'shield')
    require(cues(cases['receipt-only']) == ['impact'], 'receipt at log head')
    require(cases['receipt-only'][1]['w']['events'][0] == shots['receipt-only'][0]['receipt'], 'ring boundary')
    recent = cases['bolt-only']
    require(recent[1]['w']['shots'] and len(recent[1]['w']['events']) == 24 and
            shots['bolt-only'][0]['fire'] not in recent[1]['w']['events'] and cues(recent) == ['breach', 'impact'],
            'live shot must not synthesize a launch')
    swap = shots['switch']
    require(swap[0]['gunner'] == swap[1]['gunner'] and swap[0]['end'] > swap[1]['end'] and
            any(len(r['w']['shots']) == 2 for r in cases['switch']) and
            cues(cases['switch']) == ['bullet', 'laser', 'breach', 'impact'], 'overlapping shots')
    exchange = cases['crossfire']
    require(len({s['owner'] for s in shots['crossfire']}) == 2 and
            any(len(r['w']['shots']) >= 2 for r in exchange), 'opposing emitters')
    require({v['pan'] > 0 for v in voices(exchange, 'observer', 'impact')} == {True, False}, 'contact panning')
    wreck = shots['wreck'][0]
    require(wreck['lost'] and wreck['receipt']['kind'] == 'impact' and
            any(r['w']['frame'] < wreck['end'] and next(s for s in r['w']['ships'] if s['id'] == wreck['owner'])['mode'] == 3
                and wreck['id'] in [b['id'] for b in r['w']['shots']] for r in cases['wreck']), 'missile after split')
    for ear in ['gun', 'defender']:
        require('explosion' in cues(cases['wreck'], ear) and cues(cases['wreck'], ear)[-1] == 'impact', ear, 'wreck')
        arrival = next(r for r in cases['wreck'] if wreck['receipt'] in r['w']['events'])
        require(matched_voice(arrival['ears'][ear], wreck['receipt']), 'wrong post-split voice', ear)
    view = cases['range']
    event = shots['range'][0]['receipt']
    at_hit = next(r for r in view if event in r['w']['events'])['ears']
    distances = {ear:dist(coordinate(data['ear']), coordinate(event['at'])) for ear,data in at_hit.items()}
    require(distances['cabin'] < distances['defender'] < 12 and 410 < distances['far'] < 550 <= distances['outside']
            and not cues(view, 'outside'), 'spatial cutoff', distances)
    require(all(matched_voice(at_hit[ear],event) for ear in ('gun','defender','cabin','far')), 'wrong spatial event')
    near, cabin, far = (voices(view, ear, 'impact')[0] for ear in ('defender', 'cabin', 'far'))
    for key in ['gain', 'hz']:
        require(near[key] > cabin[key] > far[key], 'cabin/range', key, near, cabin, far)
    first, depleted = voices(cases['low-air'], 'cabin', 'impact')
    cabin_ship = shots['low-air'][-1]['target']
    pressure = next(s['pressure'] for r in cases['low-air'] if r['w']['frame'] == round(depleted['start']*30)
                    for s in r['w']['ships'] if s['id'] == cabin_ship)
    require(pressure < 16 and depleted['hz'] < first['hz'] and depleted['gain'] < first['gain'], 'cabin air', pressure)
    fast = shots['broadside-fast'][1]['receipt']
    require(fast == shots['broadside'][1]['receipt'] and
            any(r['w']['frame'] >= fast['frame'] and fast in r['w']['events'] and
                any(x['pan'] < 0 for x in voices([r], 'gun', 'impact')) for r in cases['broadside-fast']),
            'missing fast-delivery control')
    return dict(distanceM=distances, near=near, cabin=cabin, far=far, depletedCabin=depleted, depletedKPa=pressure)


def pressure_contract(cases, shots):
    require(cues(cases['miss-quiet']) == ['bullet', 'cannon', 'breach', 'impact'], 'quiet miss')
    require(cues(cases['miss-ring']) == cues(cases['miss-quiet']), 'miss displaced a live cannon',
            cues(cases['miss-ring']))
    require(len({s['owner'] for s in shots['broadside']}) == 4, 'four emitter salvo')
    contact = shots['broadside'][1]['receipt']
    delivered = next(r for r in cases['broadside'] if r['w']['frame'] >= contact['frame'])
    require(contact in delivered['w']['events'] and any(x['pan'] < 0 for x in voices([delivered], 'gun', 'impact')),
            'miss displaced a fresh port contact', contact['id'], delivered['w']['frame'])


def physical(world):
    # A miss uses the common serial; don't confuse later wound IDs with damage.
    data = {k:v for k,v in world.items() if k != 'events'}
    for k in ('holes', 'shots'):
        data[k] = [{a:b for a,b in obj.items() if a != 'id'} for obj in world[k]]
    return data


def compact(row):
    return {k:row[k] for k in ('name','gain','pan','pitch','hz')}


def matched_voice(data, event):
    # Frame-local corroboration after matching the spent bolt and ring delta.
    # Two simultaneous contacts can share a pitch even on opposite sides.
    projection = sum((event['at'][k]-data['ear'][k])*data['right'][k] for k in 'xyz')
    distance = dist(coordinate(event['at']),coordinate(data['ear']))
    pan = max(-.8, min(.8, projection/max(2.5,distance)))
    return [v for v in data['retained'] if v['name']==event['kind'] and
            isclose(v['pitch'], .96+event['id']%9/100, abs_tol=1e-6) and isclose(v['pan'],pan,abs_tol=.00015)]


def selected(data):
    return [data['calls'], *[[x['name'] for x in data[k]] for k in ('starts','retained')]]


def report(live, labelsOff, withoutMiss, priority):
    cases, shots, counts, js = live
    spatial = check_live(cases, shots)
    require(js == labelsOff[3], 'Flight changed on attribution alone')
    pressure_contract(*withoutMiss[:2])
    pressure_contract(*priority[:2])
    require(priority[1]['miss-quiet'][0]['receipt'] == shots['miss-quiet'][0]['receipt'] is not None,
            'priority threw away an uncontested miss')
    changed, loss, pitches, samples = set(), [], [], {}
    require([{k:v for k,v in q.items() if k!='test'} for q in shots['broadside']] ==
            [{k:v for k,v in q.items() if k!='test'} for q in shots['broadside-fast']], 'cadence changed host outcomes')
    for name, rows in cases.items():
        for group in (labelsOff, withoutMiss, priority):
            require(group[0].keys()==cases.keys(), 'fixture set')
            for a,b in zip(shots[name], group[1][name], strict=True):
                require(all(a[k]==b[k] for k in a if k not in ('fire','receipt','id')), name, 'shot physics', a, b)
        samples[name] = dict(stride=rows[0]['stride'], commands=len(shots[name]),
                             starts={ear:cues(rows,ear) for ear in rows[0]['ears']})
        pairs = (group[0][name] for group in (labelsOff, withoutMiss, priority))
        for now, plain, no_miss, fixed in zip(rows, *pairs, strict=True):
            w = now['w']; f = w['frame']
            require(physical(w) == physical(plain['w']) == physical(no_miss['w']) == physical(fixed['w']),
                    name, f, 'world changed')
            require(now['ears'] == plain['ears'], name, f, 'Soundings changed on attribution alone')
            for e, other in zip(w['events'], plain['w']['events'], strict=True):
                if e != other:
                    changed.add((name, e['id']))
                    require(all(e[k]==other[k] for k in e if k not in ('text','who')), name, 'non-label delta')
            for packet in (now, plain, no_miss, fixed):
                ids = [e['id'] for e in packet['w']['events']]
                require(len(ids)<=24 and sorted(set(ids))==ids, name, f, 'signal order/cap')
            for ear, a in now['ears'].items():
                ref = no_miss['ears'][ear]; proposal = fixed['ears'][ear]
                require(selected(ref)==selected(proposal), name, f, ear, 'priority did not restore selection')
                if selected(a) == selected(ref):
                    for x,y in zip(a['starts'], ref['starts'], strict=True):
                        if x['pitch'] != y['pitch']:
                            pitches.append(dict(test=name, frame=f, ear=ear, clip=x['name'],
                                                withoutMiss=y['pitch'], live=x['pitch']))
                    continue
                before, after = no_miss['w']['events'], w['events']
                require(name in ('broadside','miss-ring') and len(before)==len(after)==24, name, f, ear, 'unexpected loss')
                require(before[1:] == after[:-1] and after[-1]['kind']=='miss' and f-before[0]['frame']<=12,
                        name, f, 'not a one-miss eviction')
                lost = before[0]
                require(lost == (shots[name][1]['fire'] if name=='miss-ring' else shots[name][1]['receipt']),
                        name, f, 'missing signal unrelated to tracked bolt')
                require(ref['calls'].count(lost['kind']) == a['calls'].count(lost['kind']) + 1,
                        name, ear, 'not lost at dispatch')
                require(matched_voice(ref,lost) and matched_voice(proposal,lost) and not matched_voice(a,lost),
                        name, ear, 'post-reservation witness missing')
                if name=='broadside' and ear=='gun':
                    require(matched_voice(ref,lost)[0]['pan'] < 0 and all(v['pan']>0 for v in a['retained']
                            if v['name']=='impact'), 'port impact not isolated')
                loss.append(dict(test=name, frame=f, ear=ear, evicted=lost, added=after[-1], age=f-lost['frame'],
                    live=[compact(x) for x in a['retained']], withoutMiss=[compact(x) for x in ref['retained']],
                    priority=[compact(x) for x in proposal['retained']]))
    require(changed, 'metadata control not exercised')
    require(any(x['test']=='miss-quiet' for x in pitches), 'id/pitch control not exercised')
    if not loss:
        pressure_contract(cases, shots)
    totals = dict(cases=len(cases), shots=sum(map(len, shots.values())), **counts,
                  attributionOnlyChangedSignals=len(changed), attributionOnlyAudioChanges=0,
                  affectedCases=sorted({x['test'] for x in loss}), affectedListenerPackets=len(loss),
                  prioritySelectionDifferences=0)
    return dict(summary=totals, spatial=spatial, lostCues=loss, pitchControls=pitches, cases=samples)
