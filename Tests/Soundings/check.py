"""python -B Tests/Soundings/check.py. Offline, no audio device or Unity player."""
import json
import math
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import wave

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BANK = ROOT/'Unity/Assets/Resources/Foley'


def v(x=0, y=0, z=0):
    return dict(x=x, y=y, z=z)


def signal(n, frame, kind='cannon', x=6, z=0, ship=1):
    return dict(id=n, frame=frame, kind=kind, ship=ship, at=v(x, 1250, z))


def tick(t, frame, *events, start=False, room=0, tank=30, leaks=0, **change):
    boat = dict(id=1, p=v(y=1250), f=v(z=1), v=v(), throttle=0, mode=0,
                docked=False, pressure=100, air=100)
    boat.update(change)
    hand = dict(id=8, ship=1, hp=100, room=room, tank=tank, x=0, z=0, aboard=0)
    holes = [dict(ship=1, open=True) for _ in range(leaks)]
    world = dict(frame=frame, events=events, ships=[boat], people=[hand], holes=holes)
    return dict(time=t, world=world, **({'start': True} if start else {}))


cases = {}
old = [signal(n, 48) for n in range(4, 15)]
live = [*old, signal(15, 50)]
cases['lifecycle'] = [tick(0, 50, *old, start=True), tick(.03, 50, *live), tick(.04, 50, *live),
                      tick(.06, 1, signal(3, 1)), tick(.09, 2, signal(4, 2)),
                      tick(.10, 3, signal(2, 3)), tick(.13, 4, signal(3, 4)),
                      tick(.2, 100, signal(33, 98)), tick(.22, 101, signal(34, 45)),
                      tick(.25, 102, signal(35, 102)), tick(.27, 102, *live, start=True),
                      tick(.3, 103, signal(25, 103)), dict(time=.31, stop=True)]


def scene(name, cue, **params):
    cases[name] = [tick(0, 0, start=True, **params), tick(.8, 24, **params),
                   tick(.9, 27, cue, **params)]


for kind in ('cannon', 'impact'):
    for side, x in [('port', -6), ('starboard', 6), ('far', 250), ('horizon', 600)]:
        # Ballistics tags impact with the shooter, not necessarily the struck hull.
        scene(kind+side, signal(9, 27, kind, x), room=3)
    scene(kind+'reversed', signal(9, 27, kind, 6), room=3, f=v(z=-1))
    scene(kind+'fore', signal(9, 27, kind, 0, 10), room=3)
    scene(kind+'board', signal(9, 27, kind, 74, ship=2), room=6)
    for row in cases[kind+'board']:
        w = row['world']
        w['people'][0]['aboard'] = 2
        w['ships'].append(dict(w['ships'][0], p=v(80, 1250), id=2))

for room in range(8):
    scene('room'+str(room), signal(9, 27, 'impact'), room=room)
for name, p in [('vacuum', dict(pressure=3)), ('full', dict(throttle=1, v=v(z=54))),
                ('drift', dict(mode=1)), ('lost', dict(mode=3)), ('dock', dict(docked=True))]:
    scene(name, signal(9, 27, 'impact'), **p)

for name, p in [('leak', dict(leaks=1)), ('low', dict(air=16)), ('dry', dict(pressure=6)),
                ('suit', dict(room=2, tank=6)), ('keel', dict(room=7, tank=1)),
                ('refill', dict(room=0, tank=1)), ('battery', dict(room=3, tank=1)),
                ('moored', dict(leaks=2, air=2, docked=True)), ('wreck', dict(leaks=1, air=1, mode=4))]:
    cases[name] = [tick(i/10, i*3, start=i==0, **p) for i in range(121)]
cases['escalate'] = [tick(0, 0, start=True), tick(.1, 3, signal(7, 3, 'alarm'), leaks=1),
                     tick(.2, 6, signal(8, 6, 'alarm'), leaks=1),
                     tick(.8, 24, signal(8, 6, 'alarm'), leaks=1),
                     tick(1.6, 48, signal(8, 6, 'alarm'), leaks=1, pressure=3),
                     *[tick(i, 30*i, signal(8, 6, 'alarm')) for i in range(2, 10)]]

full = dict(room=3, throttle=1, v=v(z=54))
weapons = ['cannon', 'missile', 'laser', 'bullet', 'impact', 'tear', 'explosion', 'breach', 'flare', 'cutlass']
for name in ['broadside', 'salvo', 'pileup']:
    cases[name] = [tick(0, 0, start=True, **full), tick(.8, 24, **full)]
cases['broadside'].append(tick(.9, 27, *[signal(9*n, 27, x=6*(-1)**n) for n in range(1,25)], **full))
cases['salvo'].append(tick(.9, 27, *[signal(9*n, 27, 'explosion') for n in range(1,25)], **full))
for n in range(12):
    batch = [signal(9*(1+j+24*n), 27+n, weapons[j%len(weapons)], 5*(-1)**(j//3), j%5) for j in range(24)]
    cases['pileup'].append(dict(tick(.9+n/30, 27+n, *batch, leaks=1, **full), click=True))
cases['pileup'].append(tick(3.4, 55, signal(4000, 55, 'impact'), **full))
cases['overlap'] = [tick(0, 0, start=True, **full), tick(.8, 24, **full),
                    tick(.9, 27, signal(11, 27), signal(12, 27, 'impact'), signal(13, 27, 'breach'), **full)]
cases['incoming'] = [tick(0, 0, start=True, **full), tick(.1, 3, *[signal(1+n, 3, k, 240) for n,k in enumerate(weapons)], **full),
                     tick(.23, 7, signal(20, 7, 'impact', -5), **full)]

rate = 48000
pcm = {}
for path in BANK.glob('*.wav'):
    with wave.open(str(path), 'rb') as f:
        assert (f.getnchannels(), f.getframerate(), f.getsampwidth()) == (1, rate, 2)
        pcm[path.stem] = np.frombuffer(f.readframes(f.getnframes()), '<i2').astype(float)/32768
assert len(pcm) == 20
for room in (0, 3):
    for name in sorted(pcm.keys()-{'wind', 'engine'}):
        scene(f'room{room}_{name}', signal(9, 27, name), room=room)
cases['local_only'] = [tick(0, 0, start=True), tick(.1, 3, *[
    signal(i, 3, k, 4, ship=7) for i,k in enumerate(['click','alarm','ore','patch','buy'],1)])]
cases['ambient_only'] = [tick(0, 0, start=True), tick(.1, 3, signal(1, 3, 'engine'),
                         signal(2, 3, 'wind'), signal(3, 3, 'notice'))]
cases['crew'] = [tick(0, 0, start=True, room=3), tick(.1, 3, signal(1, 3, 'impact', 1, 10), room=3)]
for row in cases['crew']:
    row['world']['people'][0].update(x=2.55, z=10)
cases['paused'] = [tick(0, 0, start=True), tick(.1, 3, air=5), tick(5, 3, air=5)]
cases['coincident'] = [tick(0, 0, start=True, **full), tick(.8, 24, **full),
                       tick(.9, 27, signal(9, 27, 'cannon', 2), signal(18, 27, 'explosion', 2), air=8, **full)]


def shots(state):
    return [a for a in state if not a['loop'] and a['gain'] > 0]


def voice(state, name):
    matching = [a for a in state if a['name'] == name]
    assert len(matching) == 1, (name, matching)
    return matching[0]


def space(data):
    measure = {}
    for kind in ('cannon', 'impact'):
        def cue(side):
            return voice(data[kind+side][-1], kind)
        left, right, far = cue('port'), cue('starboard'), cue('far')
        assert left['pan'] < -.55 and right['pan'] > .55 and abs(cue('fore')['pan']) < .01
        assert abs(left['gain']-right['gain']) < .001 and cue('reversed')['pan'] < -.55
        assert far['gain'] < right['gain']*.4 and far['hz'] < right['hz']*.45, ('distance rolloff', right, far)
        assert not shots(data[kind+'horizon'][-1]), 'shooter id bypassed range cutoff'
        assert cue('board')['pan'] < -.55, 'listening from home hull instead of boarded hull'
        measure[kind] = dict(port_pan=round(left['pan'], 3), starboard_pan=round(right['pan'], 3),
                             distance_drop_db=round(20*math.log10(right['gain']/far['gain']), 2),
                             near_hz=round(right['hz']), far_hz=round(far['hz']))
    return measure


def rooms(data):
    def bed(case, name='engine'):
        return voice(data[case][1], name)
    def hit(case):
        return voice(data[case][-1], 'impact')
    cabin, gun, dry = hit('room0'), hit('room3'), hit('vacuum')
    assert dry['hz'] < cabin['hz'] < gun['hz']*.5, ('room/pressure colour', dry, cabin, gun)
    assert .1 < dry['gain'] < cabin['gain'] < gun['gain'], 'ship-borne feedback survives depressurisation'
    for name in ['engine', 'wind']:
        assert bed('room0', name)['gain'] < bed('room1', name)['gain'] < bed('full', name)['gain']
        assert bed('vacuum', name)['gain'] < bed('room0', name)['gain']*.5
        assert bed('room0', name)['hz'] < bed('room3', name)['hz']
        assert all(bed(case, name)['gain'] == 0 for case in ['room5', 'lost', 'dock'])
    assert bed('drift')['gain'] == 0
    assert bed('full')['pitch'] > bed('room0')['pitch']
    assert len({round(hit('room'+str(i))['hz']) for i in range(8)}) >= 6
    return {room:dict(impact_gain=round(hit(room)['gain'], 3), impact_hz=round(hit(room)['hz']),
                      engine=round(bed(room)['gain'], 4), wind=round(bed(room, 'wind')['gain'], 4))
            for room in ['room0','room3','vacuum','full']}


def alarms(data):
    def bells(name):
        return {a['start']: a for row in data[name] for a in row if a['name']=='alarm'}
    for name in ['refill', 'battery', 'moored', 'wreck']:
        assert not bells(name), ('false alarm', name)
    counts = {}
    for case in ['leak', 'low', 'dry', 'suit', 'keel']:
        starts = sorted(bells(case))
        counts[case] = len(starts)
        assert 2 <= len(starts) <= 6 and .4 <= starts[0] <= 1, ('cadence', case, starts)
        assert all(b-a>=1.9 for a,b in zip(starts,starts[1:]))
        assert all(not a['loop'] and .06 <= a['gain'] <= .18 for a in bells(case).values())
    assert counts['leak'] < counts['low'] < counts['dry'] and counts['suit'] < counts['keel']
    rising = list(bells('escalate').values())
    assert len(rising)==2 and rising[1]['pitch'] > rising[0]['pitch'], ('duplicate, no escalation or no recovery', rising)
    return counts


def db(amp):
    return round(float(20*np.log10(max(1e-12, amp))), 2)


def tp(x):
    spec = np.fft.rfft(x)
    spec[-1] *= .5
    return np.max(np.abs(np.fft.irfft(spec, len(x)*4)))*4


true_peaks = {kind:tp(clip) for kind,clip in pcm.items()}


def reference(voices, origin=.9, seconds=2):
    """Device-free, pre-master reference. Settled gains and EQ, not a native DSP capture."""
    n = seconds*rate
    output = np.zeros((2,n))
    t = np.arange(n)
    z = np.exp(-2j*np.pi*np.fft.rfftfreq(n))
    for a in voices:
        x = pcm[a['name']]
        phase = ((origin-a['start'])*rate+t)*a['pitch']
        if a['loop']:
            phase %= len(x)
        y = np.interp(phase, np.arange(len(x)), x, left=0, right=0)*a['gain']
        # Lowpass reference using the traced cutoff and Q. Constant-power mono pan.
        w = 2*np.pi*a['hz']/rate
        c, alpha = np.cos(w), np.sin(w)/(2*a['q'])
        transfer = .5*(1-c)*(1+z)**2/(1+alpha-2*c*z+(1-alpha)*z*z)
        y = np.fft.irfft(np.fft.rfft(y)*transfer)
        angle = (1+a['pan'])*np.pi/4
        output += np.array([np.cos(angle),np.sin(angle)])[:,None]*y
    return output


def rms50(stereo):
    energy = np.cumsum(np.r_[0., np.sum(stereo**2, axis=0)])
    size = rate//20
    return np.sqrt(np.max(energy[size:]-energy[:-size])/size)


def wave_metrics(data):
    assert not shots(data['local_only'][-1]), 'nearby ship broadcast a private UI cue'
    assert not shots(data['ambient_only'][-1]), 'a snapshot spawned a second engine or sail bed'
    assert voice(data['crew'][-1], 'impact')['pan']<-.45, 'listener position ignored occupied station'
    assert not shots(data['paused'][-1]), 'paused clock repeated a warning'
    clarity = {}
    # The worst 50 ms in either complete loop, assuming peaks add and ignoring
    # all filtering. Use a shorter window in the PCM for slowed idle playback.
    quietest = {}
    for key in ('room0','room3','vacuum','full'):
        state = data[key][-1]
        idle = reference([a for a in state if a['loop']])
        impact = reference([voice(state, 'impact')])
        diff = db(rms50(impact)/rms50(idle))
        assert diff > (12 if key=='full' else 22), ('impact masked', key, diff)
        clarity[key] = diff
        if key in ('room0', 'room3'):
            worst = 0
            for bed in (a for a in state if a['loop']):
                size = round(rate/20*bed['pitch'])
                x = pcm[bed['name']]
                sums = np.cumsum(np.r_[0., x*x, x[:size]**2])
                worst += bed['gain']*np.sqrt(np.max(sums[size:]-sums[:-size])/size)
            floor = min((db(rms50(x[None,:])*voice(data[key+'_'+name][-1], name)['gain']/worst), name)
                        for name,x in pcm.items() if name not in ('wind','engine'))
            assert floor[0] > 10, (key, 'softest bank signal vs idle loops', floor)
            quietest[key] = dict(cue=floor[1], margin_db=floor[0])
    rendered = {}
    for key in ['broadside', 'salvo', 'overlap', 'pileup', 'coincident']:
        render = reference(data[key][2])
        peak = max(tp(channel) for channel in render)
        assert .04 < peak < .84, ('reference TP', key, db(peak))
        rendered[key] = db(peak)
    return dict(impact_over_beds_50ms_db=clarity, dry_bank_vs_full_idle_loops=quietest,
                stereo_reference_dbtp=rendered)


def overlap(data):
    # Sum the raw reconstructed clip peaks without credit for stereo, phase,
    # master attenuation, or compression. Includes both beds and any alarm.
    worst, voices = 0, 0
    for name, states in data.items():
        for state in states:
            bound = sum(a['gain']*true_peaks[a['name']] for a in state)
            if bound > worst:
                worst, loudest = bound, name
            voices = max(voices, len(shots(state)))
            assert sum(a['gain'] for a in shots(state) if a['name']!='alarm') <= 1.00001
            for a in state:
                assert 0 <= a['gain'] <= 1 and abs(a['pan']) <= 1 and 0 < a['pitch'] < 1.4
                assert 0 < a['q'] <= 1 and 0 < a['hz'] < rate/2
    assert worst < .83, ('unfiltered sum of true peaks dBFS', loudest, db(worst), voices)
    assert voices <= 9
    pair = shots(data['broadside'][-1])
    assert len(pair)==2 and pair[0]['pan']*pair[1]['pan']<0, ('lost flank or stacked salvo', pair)
    assert len(shots(data['salvo'][-1])) == 1
    assert len(shots(data['overlap'][-1])) == 3
    assert any(a['name']=='impact' and a['pan']<-.55 and a['gain']>.23 for a in shots(data['incoming'][-1])), 'remote tail displaced local hit'
    assert voice(data['pileup'][-1], 'impact')['gain']>.5, 'no recovery after burst'
    assert voice(data['pileup'][3], 'alarm')['gain']>=.07, 'warning disappeared under load'
    return dict(max_transients=voices, worst_unfiltered_sum_db=db(worst), worst_case=loudest)


def verify(data):
    states = data['lifecycle']
    counts = [len(shots(s)) for s in states]
    assert counts == [0, 1, 1, 0, 1, 0, 1, 0, 0, 1, 0, 1, 0], ('history replay or missed fresh signal', counts)
    assert shots(states[1])[0]['start'] == shots(states[2])[0]['start']
    assert not states[-1], 'sounds survived stop'
    assert all(sum(a['loop'] for a in state) == 2 for state in states[:-1]), 'only two ambient loops'
    return dict(live_counts=counts, spatial=space(data), rooms=rooms(data), alarms_in_12s=alarms(data),
                peak_budget=overlap(data), pcm=wave_metrics(data))


def run(cmd):
    result = subprocess.run(cmd, cwd=ROOT, text=True, input=json.dumps(list(cases.values())),
                            stdout=subprocess.PIPE, check=True)
    states = iter(map(json.loads, result.stdout.splitlines()))
    data = {k: [next(states) for _ in case] for k, case in cases.items()}
    assert next(states, None) is None
    return data


def main():
    with TemporaryDirectory(dir=HERE) as target:
        subprocess.run(['dotnet', 'build', HERE/'Soundings.csproj', '-c', 'Release', '--nologo',
                        '--disable-build-servers', '--artifacts-path', target], cwd=ROOT, check=True,
                       env=dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'))
        dll = Path(target)/'bin/Soundings/release_net8.0/Soundings.dll'
        reports, failures = {}, []
        for label, cmd in [('Flight', ['node', HERE/'web.mjs']), ('Unity', ['dotnet', dll])]:
            data = run(cmd)
            try:
                reports[label] = verify(data)
            except AssertionError as e:
                failures.append(f'{label}: {e}')
        if failures:
            raise SystemExit('\n'.join(failures))
        print('PASS:', len(cases), 'scenarios per client')
        print(json.dumps(dict(cases_per_client=len(cases), snapshots_per_client=sum(map(len, cases.values())),
                              bank_clips=len(pcm), rate_hz=rate, bank_max_dbtp=db(max(true_peaks.values())),
                              measurements=reports), indent=2))


if __name__ == '__main__':
    main()
