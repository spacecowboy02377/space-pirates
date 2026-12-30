"""Check saved receipts independently of the .NET runner; pass an evidence directory name."""
from collections import Counter
import hashlib
import json
import math
import re
import sys

from run import DEST, ROOT


def need(value, why):
    if not value:
        raise SystemExit('FAIL ' + why)


def verify(folder, expect_open):
    need((folder / 'index.json').is_file(), 'no completed run index: ' + str(folder))
    index = json.loads((folder / 'index.json').read_text())
    need(index['unchangedDuringBuild'] and index['results'], 'unidentified build or no runs')
    if expect_open:
        need(index['results'].get('handoff') == 2, 'expected the isolated walk-to-helm regression to be open')
    for name, code in index['results'].items():
        if name == 'handoff' and code in (0, 2):
            handoff(json.loads((folder / 'handoff.json').read_text()), code)
            need(code == 0 or expect_open, 'handoff remains open; --expect-open verifies the recorded counterexample')
            continue
        need(code == 0, name + ' did not pass')
        data = json.loads((folder / (name + '.json')).read_text())
        need(data['status'] == 'PASS' and data['bind'].startswith('127.0.0.1:'), 'status / transport')
        need(data['peakRemoteSeats'] == 31 and data['peakWirePeers'] == 32, 'actual admission boundary not reached')
        need(data['wireJoins'] == 35 and data['wireLeaves'] == 4 and not data['unexpectedLeaves'], 'connection accounting')
        for stage in data['rosters']:
            need(stage['humans'] == [12, 12, 8] and stage['remotes'] == 31, 'wrong human roster')
        need(len(data['rosters']) >= 3 and [r['reserved'] for r in data['rosters'][:3]] == [0, 1, 1], 'missing turnover')
        need(len(data['rejections']) == 2 and all(r['notice'] == 'Too many connections' and r['id'] == 0
             and not r['frames'] and not r['heard'] for r in data['rejections']), '33rd not explicitly excluded')
        swap = data['handover']
        need(len({swap['old'], swap['successor'], swap['fresh']}) == 3 and swap['resumed'] == swap['old']
             and len({swap['oldWire'], swap['resumedWire'], swap['freshWire']}) == 3 and swap['officer']
             and swap['helmRefusal'] == 'Only the captain steers' and swap['rotated']
             and swap['finalCaptain'] == swap['successor'], 'identity or authority failure')
        if name != 'cap':
            battle(data, json.loads((folder / (name + '.trace.json')).read_text()))
        print('PASS', name, data['summary'])
    changed = [name for name, digest in index['sha256'].items() if hashlib.sha256((ROOT / name).read_bytes()).hexdigest() != digest]
    if changed:
        print('NOTE: evidence predates current sources:', ', '.join(changed))


def handoff(data, code):
    rows = data['rows']
    need(Counter(r['timing'] for r in rows) == dict.fromkeys(('Before','After','InFlight','NotNotified'), 3), 'missing controls')
    stale = 0
    for r in rows:
        need(r['bind'].startswith('127.0.0.1:'), 'not loopback')
        if r['timing'] == 'Before':
            need(not r['lease'] and not r['travelMetres'] and not r['afterNeutralThrottle'], 'negative control')
        elif r['timing'] == 'After':
            need(r['rank'] == 2 and r['senderRoom'] == 'Helm' and r['turnDegrees'] > 4, 'positive control')
        else:
            need(r['senderRoom'] == 'Cabin' and r['rank'] == 1, 'not a walk')
            if r['afterNeutralThrottle'] > .01:
                need(r['turnDegrees'] > 4 and r['changes'][0]['armed'] and r['travelMetres'] > 1, 'missing physical witness')
                stale += 1
    need(stale == data['summary']['staleWalkAccelerations'] and bool(stale) == (code == 2), 'incorrect handoff outcome')
    need(data['status'] == ('OPEN' if stale else 'PASS'), 'incorrect handoff label')
    print(data['status'], 'handoff:', data['summary'])


def check_gaps(gaps, report):
    gaps.sort()
    actual = [gaps[0], sum(gaps)/len(gaps), *[gaps[math.ceil(p * len(gaps)) - 1] for p in (.5, .95, .99, 1)]]
    need(len(report) == len(actual) and all(abs(a-b) <= .002 for a, b in zip(actual, report)), 'interval report disagrees with raw trace')


def battle(data, trace):
    need(len(trace['ticks']) == 780 and len(trace['pumps']) == 1560, 'incomplete timed battle')
    need(data['summary']['snapshots'] == sum(row['snapshots'] for row in data['clients']), 'client total mismatch')
    need(data['summary']['appliedMoves'] == sum(row['moves'] for row in data['clients']) + 260, 'host or client moves missing')
    need(len(data['clients']) == len(trace['applied']) == 33, 'not measuring every accepted TCP lifetime')
    need(sum(trace['live'][2::3]) == data['summary']['snapshots'], 'snapshot count disagrees with actual tick occupancy')
    need(len(trace['cpuCumulativeMs']) == 26 and trace['cpuCumulativeMs'][-1] == data['summary']['cpuMs'], 'CPU trace')
    need(len(trace['hostCosts']) == len(trace['live']) == 780 and set(trace['live']) == {30,31}, 'tick/seat coverage')
    need(data['commands']['submitted'] == data['commands']['received'], 'lost commands')
    need(data['commands']['remote'] == data['summary']['transportCommands'], 'remote command accounting')
    all_gaps = []
    for row in data['clients']:
        frames = trace['applied'][str(row['peer'])]
        expected = list(range((row['start'] // 3 + 1) * 3, row['end'] + 1, 3))
        need([x[0] for x in frames] == expected and len(frames) == row['snapshots'], 'per-client gap')
        gaps = [b[1] - a[1] for a, b in zip(frames, frames[1:])]
        need(min(gaps) >= 0 and all(x[2] >= 0 for x in frames), 'bad snapshot timestamp or age')
        check_gaps(gaps, row['gapMs'])
        all_gaps.extend(gaps)
        need(row['talk'] and row['heard'] and row['shots'] and row['moves'] and row['walked'], 'inactive peer')
        if row['start'] == 3 and row['end'] == 783:
            need(row['snapshots'] == row['moves'] + row.get('staleWalksIgnored', 0) == 260, 'unequal load on persistent hand')
    check_gaps(all_gaps, data['summary']['gapMs'])
    voice = data['voice']
    need(voice['submitted'] == voice['routed'] and voice['expected'] == voice['heard'] and voice['far'] and voice['crossShip'], 'voice routing')
    need(sum(s['talk'] for s in data['clients']) == voice['remote'] and sum(s['heard'] for s in data['clients']) + voice['local'] == voice['heard'], 'voice coverage')
    shots = data['shots']
    need(shots['fired'] == len(shots['firedBy']) == 21 and len(shots['damagedShips']) == 3, 'combat coverage')
    need(Counter(s['origin'] for s in shots['firedBy']) == dict.fromkeys(shots['damagedShips'], 7), 'gunfire distribution')
    need(any(s['who'] == data['handover']['fresh'] for s in shots['firedBy']), 'no replacement gunner')
    need(all(0 < s['hull'] < 100 and s['air'] > 0 and s['breaches'] for s in shots['final']), 'hull survival / damage')
    if 'walkToHelm' in data and data['walkToHelm']['packets']:
        print('handover observation:', data['walkToHelm'])


if __name__ == '__main__':
    if len(sys.argv) < 2 or not re.fullmatch('[a-zA-Z0-9_-]{1,32}', sys.argv[1]) or sys.argv[2:] not in ([], ['--expect-open']):
        raise SystemExit(__doc__)
    verify(DEST / sys.argv[1], bool(sys.argv[2:]))
