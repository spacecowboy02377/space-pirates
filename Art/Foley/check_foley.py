"""Read-only checks: python -B check_foley.py [cannon ...]. Never opens an audio device.

TP is reconstructed at 4x; K50 is the loudest 50 ms K-weighted RMS (dBFS),
not gated integrated LUFS. Bass and air are shares of total signal power.
"""
from pathlib import Path
import sys
import wave

import numpy as np

BANK = Path(__file__).resolve().parents[2] / 'Unity/Assets/Resources/Foley'
RATE = 48000
LIMITS = {
    'cannon': (.35, 1.1), 'missile': (.35, 1.2), 'laser': (.12, .55),
    'bullet': (.06, .33), 'impact': (.1, .65), 'tear': (.18, .9),
    'explosion': (.7, 1.95), 'breach': (.39, 1.4), 'alarm': (.3, .95),
    'patch': (.18, .8), 'seal': (.2, .8), 'dock': (.3, 1.1),
    'cutlass': (.16, .75), 'hurt': (.1, .55), 'flare': (.3, 1.05),
    'ore': (.12, .56), 'buy': (.12, .48), 'click': (.03, .125),
    'wind': (7, 18), 'engine': (6, 16),
}
LOOPS = {'wind', 'engine'}


def db(x):
    return 20 * np.log10(max(float(x), 1e-12))


def rms(x):
    return np.sqrt(np.mean(x * x))


def k50(spectrum, freq, n):
    # BS.1770 pre-filter and RLB section at 48 kHz; no gating for short hits.
    z = np.exp(-2j * np.pi * freq / RATE)
    pre = (1.5351248596 - 2.6916961894*z + 1.1983928109*z*z) / (1 - 1.6906592932*z + .7324807742*z*z)
    rlb = (1 - 2*z + z*z) / (1 - 1.9900474548*z + .9900722504*z*z)
    y = np.fft.irfft(spectrum * pre * rlb, n)
    size = min(n, RATE // 20)
    integral = np.cumsum(np.r_[0., y*y])
    return db(np.sqrt(np.max(integral[size:] - integral[:-size]) / size))


def inspect(name, path, errors):
    def check(ok, detail):
        if not ok:
            errors.append(f'{name}: {detail}')

    with wave.open(str(path), 'rb') as wav:
        n = wav.getnframes()
        fmt = wav.getnchannels(), wav.getsampwidth(), wav.getframerate(), wav.getcomptype()
        check(fmt == (1, 2, RATE, 'NONE'), f'wrong PCM format: {fmt}')
        data = wav.readframes(n)
    check(len(data) == 2*n and n > 0, 'truncated or empty WAV')
    if not n or len(data) != 2*n:
        return None
    x = np.frombuffer(data, '<i2').astype(float) / 32768
    seconds = n / RATE
    lo, hi = LIMITS[name]
    check(lo <= seconds <= hi, f'duration outside {lo}..{hi} s')
    spectrum = np.fft.rfft(x)
    freq = np.fft.rfftfreq(n, 1/RATE)
    power = abs(spectrum)**2
    power /= max(np.sum(power), 1e-15)
    bass = 100 * np.sum(power[(freq >= 30) & (freq < 180)])
    air = 100 * np.sum(power[freq >= 4000])
    peak = db(np.max(abs(x)))
    level = db(rms(x))
    loud = k50(spectrum, freq, n)
    if n % 2 == 0:
        spectrum[-1] *= .5
    tp = db(np.max(abs(np.fft.irfft(spectrum, n*4))) * 4)
    check(-21 <= peak <= -2.9 and tp <= -2.5, f'level/headroom: peak {peak:.2f}, TP {tp:.2f}')
    check(-36 <= level <= -12 and -34 <= loud <= -7, f'RMS {level:.2f}, K50 {loud:.2f}')
    check(db(abs(np.mean(x))) < -70, 'DC offset')
    check(np.sum(power[freq < 20]) < .006, 'infrasonic buildup')
    check(np.sum(power[freq > 16000]) < .0001, 'ultrasonic edge')
    if name in ('cannon', 'explosion', 'dock', 'hurt', 'engine'):
        check(bass > 15, 'missing physical low-end')
    if name in LOOPS:
        check((n * 44100) % RATE == 0, 'fractional loop frame on 44.1 kHz devices')
        # Compare the actual wrap to regular motion, not to a false zero-fill.
        d1 = np.diff(x, append=x[0])
        d2 = np.diff(d1, append=d1[0])
        step = abs(d1[-1]) / max(rms(d1), 1e-12)
        bend = max(abs(d2[-2:])) / max(rms(d2), 1e-12)
        side = RATE // 20
        drift = abs(db(rms(x[:side])) - db(rms(x[-side:])))
        join = db(rms(np.r_[x[-side:], x[:side]])) - level
        check(step < 2 and bend < 3 and drift < 4 and abs(join) < 5,
              f'splice step {step:.3f}x, bend {bend:.3f}x, sides {drift:.2f} dB, join {join:.2f} dB')
        edge = f'wrap {step:.3f}x / {bend:.3f}x; sides {drift:.2f}dB'
    else:
        check(x[0] == x[-1] == 0, 'nonzero boundary')
        tail = db(rms(x[-RATE//500:]))
        active = np.flatnonzero(abs(x) > .02 * np.max(abs(x)))
        onset = active[0] * 1000 / RATE if active.size else 1e6
        check(onset <= 10 and tail < -54, f'onset {onset:.2f} ms, end {tail:.2f} dB')
        edge = f'onset {onset:4.1f}ms; end {tail:5.1f}dB'
    print(f'{name:10} {seconds:6.3f} {peak:6.2f} {tp:6.2f} {level:6.2f} {loud:6.2f} {bass:6.2f} {air:6.2f}  {edge}')
    return data


def main(names):
    errors, seen = [], {}
    files = {p.name: p for p in BANK.glob('*.wav')}
    if not names:
        names = list(LIMITS)
        for extra in sorted(files.keys() - {f'{name}.wav' for name in names}):
            errors.append(f'unexpected WAV: {extra}')
    print('clip            s   peak     TP    RMS    K50  bass%   air%  edges (wrap: step / curvature in RMS units)')
    for name in names:
        path = files.get(name + '.wav')
        if name not in LIMITS or path is None:
            errors.append(f'missing or unknown: {name}.wav')
            continue
        try:
            data = inspect(name, path, errors)
        except (wave.Error, OSError, EOFError) as exc:
            errors.append(f'{name}: {exc}')
            continue
        if data is not None:
            if data in seen:
                errors.append(f'{name} duplicates {seen[data]}')
            seen[data] = name
    if errors:
        raise SystemExit('FAIL\n' + '\n'.join(errors))
    print(f'PASS: {len(seen)} unique clips, {sum(map(len, seen))/(2*RATE):.3f} s, '
          f'{sum(files[n+".wav"].stat().st_size for n in names):,} bytes; 48 kHz mono PCM16.')


if __name__ == '__main__':
    main(sys.argv[1:])
