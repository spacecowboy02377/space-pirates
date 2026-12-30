"""Orbital privateer Foley. Python 3 + NumPy; all clocks below are in seconds.

  python -B build_foley.py              # regenerate the whole bank
  python -B build_foley.py cannon dock  # only rebuild named clips
  python -B check_foley.py              # audit the actual WAVs, no playback

All samples originate here: pressure waves, noisy jets, flexing metal and
cloth, with a shared set of hull resonances. No sample library, MIDI, OS
sound device, network, or game runtime is used. Each clip has its own RNG.

Playback notes (linear starting gains; leave bus headroom):
* Unity: Resources.Load<AudioClip>("Foley/cannon"); PlayOneShot for every cue
  except wind/engine. Keep those two PCM, loop the full clip on separate
  sources, and fade in/out over 80-150 ms, not on every wrap.
* Web Audio: decodeAudioData once, then use a fresh AudioBufferSourceNode for
  each start. Enable loop only for wind and engine. Resume after user input.
* Start wind near .34, engine .26; adjust with sail exposure and throttle.
  Weapons .4-.55, UI .55-.7. Limit coincident volleys and use a master limiter.
  Alarm is one self-contained warning; retrigger sparingly, not every frame.
  The cutlass contact lands about 94 ms into the swing; dock locks at 330 ms.
"""
from pathlib import Path
import sys
import wave

import numpy as np

BANK = Path(__file__).resolve().parents[2] / 'Unity/Assets/Resources/Foley'
RATE = 48000
SR = RATE * 2  # oversample nonlinear and fast transients; low-pass before decimation
TAU = 2 * np.pi
sin, exp = np.sin, np.exp

# Inharmonic free modes, relative weights. High modes lose energy first.
RIB = ((141, 1), (229, .76), (398, .54), (561, .33), (933, .28), (1627, .19), (2711, .11))
BOLT = ((493, .64), (792, .87), (1319, 1), (1794, .58), (2631, .62), (3744, .32), (5210, .21))
BRASS = ((684, .54), (1177, 1), (1742, .82), (2983, .43), (4320, .31), (5716, .18))


def norm(x):
    return x / np.sqrt(np.mean(x*x))


def ease(x):
    x = np.clip(x, 0., 1.)
    return x*x*(3 - 2*x)


def attack_decay(t, attack, decay):
    return ease(t / attack) * exp(-t / decay)


def outline(t, *points):
    """Rounded automation through (time,value) controls, no overshoot."""
    times, values = np.array(points).T
    i = np.searchsorted(times, t, side='right').clip(1, len(times)-1)
    a = ease((t-times[i-1]) / (times[i]-times[i-1]))
    return values[i-1] + a*(values[i]-values[i-1])


def sweep(t, start, end, tau):
    """Phase of a pressure wave whose instantaneous frequency relaxes to end."""
    return TAU * (end*t + (start-end)*tau*(-np.expm1(-t/tau)))


def band(x, low, high, tint=0.):
    f = np.fft.rfftfreq(len(x), 1/SR)
    f[0] = 1e-6
    transfer = (f/high)**tint / np.sqrt((1+(low/f)**10)*(1+(f/high)**12))
    transfer[0] = 0
    return np.fft.irfft(np.fft.rfft(x)*transfer, len(x))


class Take:
    def __init__(self, seconds, seed):
        self.rng = np.random.default_rng(seed)
        self.x = np.zeros(2*round(seconds*RATE))
        self.t = np.arange(len(self.x)) / SR

    def part(self, at, length=None):
        a = round(at*SR)
        b = len(self.x) if length is None else min(len(self.x), a+round(length*SR))
        return self.x[a:b], self.t[:b-a]

    def noise(self, t, low, high, tint=0.):
        return norm(band(self.rng.standard_normal(len(t)), low, high, tint))

    def air(self, at, amp, low, high, attack, decay, tint=0.):
        x, t = self.part(at, 8*decay)
        x += amp*attack_decay(t, attack, decay)*self.noise(t, low, high, tint)

    def jet(self, t, hz, width):
        # Quadrature noise on a moving carrier: a broad travelling resonance,
        # without the discrete pitch and hard edge of a naked oscillator.
        phase = TAU*np.cumsum(hz)/SR
        return (self.noise(t, 7, width)*sin(phase) +
                self.noise(t, 7, width)*np.cos(phase))

    def kick(self, at, amp, start, end, fall, decay, attack=.001, grit=.18):
        x, t = self.part(at, 8*decay)
        phase = sweep(t, start, end, fall)
        # Loading the tube makes the first cycles rasp; leave the tail round.
        body = sin(phase) + grit*exp(-2*t/decay)*sin(phase*2 + .35)
        x += amp*attack_decay(t, attack, decay)*body

    def metal(self, at, amp, material, scale, decay, attack=.00045):
        x, t = self.part(at, 8*decay)
        response = np.zeros_like(x)
        for hz, weight in material:
            f = scale*hz*self.rng.uniform(.994, 1.006)
            phase = sweep(t, f*1.018, f, .009) + self.rng.uniform(-.8, .8)
            response += weight*sin(phase)*exp(-t*(1 + f/2850)/decay)
        x += amp*ease(t/attack)*response

    def latch(self, at, amp, scale=1., tail=.034):
        self.air(at, amp*.58, 940*scale, 7260*scale, .00028, .0026, -.27)
        self.kick(at, amp, 770*scale, 207*scale, .002, .011, .0004)
        self.metal(at+.0007, amp*.36, BOLT, scale, tail)

    def scatter(self, taps):
        """A few returns via metal structure, no outdoor reverb wash."""
        source = band(self.x, 115, 3600)
        for delay, level in taps:
            n = round(delay*SR)
            self.x[n:] += level*source[:-n]

    def finish(self, peak_db, drive, loop=False):
        x = self.x
        if not loop:
            x *= ease(self.t/.00028) * ease(self.t[::-1]/min(.055, self.t[-1]*.18))
            x = np.pad(x, (0, round(.15*SR)))  # keep the attack out of the tail
        x = np.tanh(x * (drive / np.max(abs(x))))
        f = np.fft.rfftfreq(len(x), 1/SR)
        contour = ease((f-19)/19) * (1 - ease((f-9800)/6200))
        contour *= 1 - .16*exp(-.5*((f-3350)/1380)**2)
        y = np.fft.irfft(np.fft.rfft(x)*contour, len(x))[:len(self.t):2].copy()
        if not loop:
            # Cancel residual DC under the attack, not in the quiet tail.
            mask = ease(self.t[::2]/.00033) * ease(self.t[::-2]/min(.045, self.t[-1]*.22))
            correction = exp(-self.t[::2]/.03)
            y = (y - correction*np.sum(y*mask)/np.sum(correction*mask))*mask
        y *= 32768 * 10**(peak_db/20) / np.max(abs(y))
        dither = self.rng.random(len(y)) - self.rng.random(len(y))
        pcm = np.rint(y + dither).astype('<i2')
        if loop:
            return rotate_to_quiet_crossing(pcm)
        pcm[0] = pcm[-1] = 0
        return pcm


def cannon(s):
    # Lock pin, two pressure fronts, then the breech sliding home on its rails.
    s.latch(0, .58, .8)
    s.air(.002, .68, 830, 9400, .00035, .009, -.45)
    s.air(.003, .73, 135, 1330, .001, .045, -.7)
    s.kick(.0027, 1.92, 211, 56, .017, .113, .0016, .29)
    s.kick(.010, .89, 92, 41, .042, .164, .008)
    s.air(.018, .42, 51, 429, .011, .16, -.55)
    s.metal(.009, .29, RIB, .87, .152, .003)
    s.air(.086, .108, 335, 3930, .025, .059, -.52)
    for at, amp in ((.119, .28), (.151, .17), (.177, .12)):
        s.latch(at, amp, .66, .049)
    s.metal(.195, .115, BRASS, .82, .102)
    s.scatter(((.0155, .17), (.036, -.12), (.078, .093), (.137, .065)))


def missile(s):
    # Ejector piston gives way to a hot, moving exhaust throat.
    s.latch(0, .77, .78)
    s.kick(.0035, 1.29, 241, 79, .014, .063)
    s.metal(.012, .26, RIB, 1.16, .11)
    s.air(.012, .38, 1090, 8610, .005, .076, -.4)
    t = s.t
    gas = outline(t, (0, 0), (.018, .71), (.08, 1), (.216, .64), (.41, .26), (.817, 0))
    pressure = 1 + .12*s.noise(t, 12, 52)
    throat = outline(t, (0, 380), (.084, 1060), (.16, 1420), (.29, 583), (.81, 288))
    s.x += gas*pressure*(.34*s.noise(t, 68, 1460, -.62) + .15*s.jet(t, throat, 206))
    s.x += gas**1.45*(.13*s.noise(t, 1940, 8320, -.55) + .084*s.jet(t, 2.13*throat, 81))
    s.kick(.045, .42, 117, 51, .16, .21, .042)
    s.scatter(((.021, -.12), (.054, .13)))


def laser(s):
    # Fast plasma discharge; nested non-integer sidebands collapse to a pulse.
    t = s.t
    s.air(0, .31, 1700, 10200, .0004, .009, -.4)
    s.kick(.0006, .71, 411, 99, .006, .039, .0007)
    beam = sweep(t, 2120, 181, .038)
    arc = sweep(t, 2906, 316, .028)
    phase = beam + .92*exp(-t/.058)*sin(arc) + .13*sin(TAU*63*t)
    s.x += attack_decay(t, .001, .066)*(.76*sin(phase) + .23*sin(beam*1.031+.5))
    s.x += .18*attack_decay(t, .005, .083)*s.jet(t, 370+4350*exp(-t/.054), 361)
    s.air(.017, .11, 1830, 7520, .015, .051)
    s.scatter(((.009, -.17), (.027, .19), (.0555, .11), (.098, -.052)))


def bullet(s):
    # A short supersonic double crack; the cycling slide stays audible in bursts.
    s.air(0, .82, 810, 8750, .0003, .0046, -.32)
    s.air(.0015, .57, 254, 2410, .00042, .016, -.62)
    s.kick(.0005, 1.12, 586, 107, .0037, .024, .0004, .31)
    s.air(.0064, .39, 785, 5810, .00023, .005)
    s.metal(.008, .17, RIB, 1.85, .037)
    s.latch(.043, .37, 1.21, .021)
    s.latch(.0615, .19, .91, .017)
    s.scatter(((.012, -.22), (.031, .13), (.05, .08)))


def impact(s):
    # Projectile dents a steel panel and scatters rivet heads.
    s.kick(0, 1.38, 361, 86, .008, .051, .00046, .28)
    s.air(.0006, .71, 415, 7450, .00041, .012, -.44)
    s.metal(.0003, .61, RIB, 1.09, .092)
    s.metal(.003, .31, BOLT, .96, .064)
    s.air(.007, .19, 216, 1041, .0025, .059)
    for at, level, size in ((.052, .21, 1.04), (.092, .14, .91), (.118, .1, 1.27), (.171, .059, 1.19)):
        s.metal(at, level, BRASS, size, .034)
        s.air(at, level, 1705, 7100, .0003, .0023)
    s.scatter(((.018, .14), (.043, -.1)))


def tear(s):
    # A solar curtain under load. The weave unzips in irregular groups, then
    # one last cable goes and the loose edge rattles in the slipstream.
    s.air(0, .45, 280, 4930, .0007, .013, -.55)
    s.kick(.001, .66, 315, 133, .011, .032)
    t = s.t
    rip = outline(t, (0, 0), (.015, .32), (.103, .93), (.133, .37), (.204, .74), (.284, 1), (.328, 0))
    s.x += rip*(.24*s.noise(t, 486, 5930, -.53) + .2*s.jet(t, 520+2350*t, 289))
    for at in (.006, .013, .029, .038, .044, .064, .078, .087, .111, .123, .158, .167, .19,
               .211, .22, .229, .247, .264, .27, .284, .301, .31):
        level = s.rng.uniform(.23, .58)
        s.air(at, level, 1080, 8640, .00027, s.rng.uniform(.0016, .005), -.37)
        s.kick(at, level*.76, s.rng.uniform(830, 1700), 275, .0013, .005, .0003)
    s.kick(.313, .84, 621, 84, .012, .045)
    s.metal(.318, .19, RIB, 1.93, .068)
    flap = attack_decay(np.maximum(t-.315, 0), .02, .118)
    s.x += flap*(1+.58*sin(sweep(t, 32, 8, .33)))*.22*s.noise(t, 85, 1410, -.73)


def explosion(s):
    # Several expanding pressure fronts, split hull frames and tumbling debris.
    s.air(0, .86, 1180, 9060, .00047, .02, -.46)
    s.kick(.001, 1.68, 241, 57, .019, .114, .0016, .33)
    s.air(.002, .83, 107, 1794, .002, .097, -.62)
    s.kick(.014, 1.38, 114, 38, .059, .257, .012, .24)
    s.metal(.009, .32, RIB, .68, .21)
    for at, amp, pitch in ((.044, 1.1, 88), (.093, .83, 113), (.184, .93, 79), (.296, .57, 64), (.44, .34, 85)):
        s.kick(at, amp, pitch*1.79, pitch*.59, .026, .108, .005)
        s.air(at, amp*.41, 86, 2600, .0021, .072, -.71)
        s.air(at, amp*.23, 875, 7260, .001, .019, -.38)
    t = s.t
    churn = 1 + .24*s.noise(t, 8, 26)
    s.x += .73*attack_decay(t, .03, .35)*churn*s.noise(t, 38, 248, -.7)
    s.x += .18*attack_decay(t, .07, .32)*churn*s.noise(t, 437, 4120, -.64)
    for at in sorted(s.rng.uniform(.11, .92, 19)):
        level = s.rng.uniform(.08, .47)*exp(-at/.55)
        s.air(at, level, 935, 8205, .00034, .0056)
        s.metal(at, level*.67, BOLT, s.rng.uniform(.55, 1.23), .061)
    s.scatter(((.025, -.13), (.057, .117), (.116, .133), (.219, -.075)))


def breach(s):
    # Stress fracture, cable snap and a widening leak that drops in pressure.
    s.metal(0, .52, RIB, .79, .126)
    s.air(0, .61, 280, 5760, .0008, .018, -.32)
    s.kick(.001, 1.1, 219, 65, .018, .088)
    for at, size in ((.017, .65), (.041, .84), (.047, .7), (.073, 1.02)):
        s.latch(at, .51, size)
    s.metal(.071, .31, BRASS, .67, .163)
    s.kick(.076, .89, 684, 106, .022, .042)
    t = s.t
    leak = outline(t, (0, 0), (.046, .12), (.113, 1), (.269, .78), (.621, .33), (1.109, 0))
    s.x += leak*(1+.065*s.noise(t, 7, 71))*(.25*s.noise(t, 715, 9640, -.41) + .19*s.noise(t, 142, 778))
    whistle = outline(t, (0, 2760), (.104, 2140), (.36, 1120), (1.1, 584))
    s.x += .135*leak*s.jet(t, whistle, 126)
    s.scatter(((.0128, .14), (.034, -.11)))


def alarm(s):
    # Short pressure-klaxon warning, a single diaphragm gated by two shutters.
    # An unstable reed and a chattering grille rather than a pitched UI chime.
    for at, length in ((0, .177), (.253, .229)):
        s.latch(at, .34, .89, .026)
        x, t = s.part(at, length)
        opening = ease(t/.012)*ease((length-t)/.041)
        p = sweep(t, 316, 427, .017) + .26*sin(TAU*28.1*t) + .047*s.noise(t, 38, 184)
        reed = sin(p) + .48*sin(2*p+.23) + .3*sin(3*p+1.8) + .14*sin(5*p)
        x += opening*(1+.18*sin(TAU*33*t))*(.73*reed + .12*s.jet(t, 1380+115*sin(p*.07), 474))
        s.air(at+length-.02, .15, 330, 1720, .004, .022)
    s.scatter(((.0145, -.145), (.042, .16), (.069, .08)))


def patch(s):
    # Ratchet across a seam, tack welds with small sputters, stamp the patch flat.
    s.latch(0, .74, .94)
    s.air(.005, .22, 231, 2440, .007, .072, -.39)
    t = s.t
    bead = outline(t, (0, 0), (.025, .6), (.12, 1), (.19, .77), (.263, 0))
    s.x += bead*(.15*s.noise(t, 1960, 9140, -.3) + .1*s.jet(t, 650+5860*t, 217))
    for at in (.026, .058, .084, .108, .129, .15, .168, .184, .199, .213):
        s.air(at, .23, 2030, 7250, .00036, .0038)
        s.metal(at, .108, BOLT, .82, .013)
    s.latch(.265, .63, .77, .041)
    s.kick(.266, .83, 345, 118, .0071, .041)
    s.metal(.268, .2, RIB, 1.42, .057)
    s.scatter(((.0135, -.14), (.025, .085)))


def seal(s):
    # Bleed valve closes; the small pressure cavity gets pinched out, then locks.
    s.latch(0, .59, 1.14)
    s.air(.002, .19, 1680, 8280, .007, .066, -.38)
    t = s.t
    bleed = outline(t, (0, 0), (.017, .64), (.131, .94), (.202, .51), (.222, 0))
    throat = outline(t, (0, 723), (.15, 1340), (.223, 3550))
    s.x += bleed*(.16*s.jet(t, throat, 342) + .16*s.noise(t, 252, 3800, -.49))
    s.kick(.194, .46, 116, 64, .026, .048, .014)
    s.latch(.218, .73, .66)
    s.kick(.219, .84, 231, 76, .008, .047)
    s.metal(.221, .21, RIB, .85, .065)
    s.latch(.259, .24, .83, .024)
    s.air(.263, .084, 1010, 4060, .0018, .035)


def dock(s):
    # Heavy mooring jaws. First buffer compresses, then a captive chain runs out
    # between two distinctly separated pawl strikes and a damped second lock.
    s.kick(0, 1.17, 152, 53, .027, .153, .002)
    s.metal(.001, .48, RIB, .67, .146)
    s.air(.002, .37, 101, 1880, .003, .061, -.45)
    s.latch(.014, .47, .64)
    s.air(.069, .15, 522, 4732, .032, .156, -.62)
    for i, at in enumerate((.082, .111, .143, .18, .224, .278)):
        s.latch(at, .21+.024*i, .77 if i%2 else .91, .039)
    s.kick(.329, 1.25, 189, 59, .017, .108, .0017)
    s.air(.331, .42, 390, 5740, .0007, .013, -.67)
    s.metal(.33, .33, RIB, .83, .148)
    s.metal(.349, .16, BRASS, .58, .084)
    s.latch(.392, .4, .58, .046)
    s.scatter(((.017, .21), (.038, -.14), (.081, .085)))


def cutlass(s):
    # Leading edge rush, sliding contact, flex of a thin blade at the bind.
    steel = ((559, .38), (927, .71), (1537, 1), (2241, .53), (3134, .49), (4847, .28), (6407, .13))
    t = s.t
    arc = outline(t, (0, 0), (.018, .3), (.087, 1), (.127, .61), (.214, 0))
    centre = outline(t, (0, 628), (.085, 2210), (.142, 940), (.213, 457))
    s.x += arc*(.24*s.noise(t, 170, 3410, -.58) + .17*s.jet(t, centre, 482))
    s.air(0, .15, 440, 3480, .002, .036)
    s.air(.093, .55, 760, 9380, .00055, .015, -.19)
    s.kick(.094, .77, 524, 142, .005, .034)
    s.metal(.094, .51, steel, 1., .175)
    s.metal(.096, .18, steel, 1.027, .131)
    s.air(.109, .16, 1820, 7320, .004, .051)
    s.scatter(((.012, -.145), (.028, .11)))


def hurt(s):
    # Through a suit, not a voice: blunt hit, harness strain and visor crackle.
    s.kick(0, 1.22, 206, 55, .011, .061, .00081, .38)
    s.air(.001, .51, 112, 1607, .0009, .024, -.66)
    s.air(.005, .25, 920, 5130, .0013, .014)
    s.metal(.003, .23, RIB, .94, .042)
    s.kick(.038, .57, 136, 64, .022, .053, .004)
    s.air(.039, .21, 76, 573, .003, .058, -.48)
    for at in (.009, .025, .046, .058, .088):
        s.air(at, .12, 780, 4190, .00036, .0031)
    s.air(.072, .067, 396, 2870, .036, .067, -.57)


def flare(s):
    # Spring launcher and rising, spitting magnesium exhaust, not a tonal cue.
    s.latch(0, .61, 1.1, .024)
    s.kick(.006, .97, 442, 116, .009, .039)
    s.air(.006, .52, 280, 5680, .0006, .019, -.46)
    s.metal(.011, .19, BOLT, .82, .058)
    t = s.t
    burn = outline(t, (0, 0), (.024, .36), (.119, 1), (.274, .57), (.576, .21), (.838, 0))
    plume = outline(t, (0, 474), (.083, 1250), (.319, 2740), (.71, 3450))
    s.x += burn*(.16*s.jet(t, plume, 161) + .16*s.noise(t, 812, 7320, -.43) + .086*s.noise(t, 139, 768))
    for at in sorted(s.rng.uniform(.061, .683, 39)):
        level = s.rng.uniform(.13, .34)*exp(-at/.41)
        s.air(at, level, 2210, 9710, .00024, s.rng.uniform(.0008, .0045))
    s.scatter(((.019, -.126), (.046, .088)))


def ore(s):
    # Rough, dense ore hits the hopper. Small chips rebound more quickly.
    rock = ((276, 1), (414, .52), (751, .85), (1242, .5), (2137, .26), (3184, .14))
    for at, level, size in ((0, 1, 1), (.064, .59, 1.11), (.107, .4, .94), (.171, .29, 1.56), (.198, .21, 1.61)):
        s.kick(at, level*.76, 397*size, 141*size, .003, .021)
        s.metal(at, level*.45, rock, size, .035)
        s.air(at, level*.46, 462, 6210, .00051, .0084, -.47)
    s.metal(.004, .21, BRASS, 1.15, .094)
    for at in s.rng.uniform(.025, .22, 16):
        s.air(at, .109, 1160, 7830, .00032, .0033, -.44)


def buy(s):
    # One brass trade token rattling through a slot, then a register pawl.
    token = ((1222, .56), (1837, 1), (2776, .66), (3961, .42), (5130, .27))
    s.latch(0, .45, 1.17, .02)
    for at, amp in ((.023, .37), (.072, .21), (.098, .14)):
        s.metal(at, amp, token, 1., .107)
        s.air(at, amp*.71, 1613, 7510, .0004, .005)
    s.latch(.138, .61, .85, .034)
    s.kick(.139, .38, 679, 201, .004, .021)
    s.metal(.159, .14, BRASS, 1.37, .071)


def click(s):
    # Short tactile detent; the return spring is much quieter than the contact.
    s.kick(0, .61, 1174, 396, .0018, .009, .00034)
    s.air(.0003, .32, 1370, 6910, .00028, .0033, -.23)
    s.metal(.0006, .23, BOLT, 1.24, .014)
    s.kick(.013, .23, 726, 273, .0023, .006, .0004)
    s.air(.013, .079, 1104, 4310, .00037, .0024)


def rotate_to_quiet_crossing(pcm):
    # Already a complete period. Rotate, never crossfade or splice: this only
    # chooses a low-slope zero crossing so that starting mid-mix is gentle too.
    y = pcm.astype(float)
    step = np.diff(y, prepend=y[-1])
    bend = np.diff(step, prepend=step[-1])
    points = np.flatnonzero(np.signbit(y) != np.signbit(np.roll(y, 1)))
    side = RATE//20
    energy = np.cumsum(np.r_[0., y[-side:]**2, y*y, y[:side]**2])
    left = (energy[points+side] - energy[points])/side
    right = (energy[points+2*side] - energy[points+side])/side
    level = np.mean(y*y)
    cost = (abs(step[points]) / np.std(step)
            + (abs(bend[points])+abs(bend[(points+1)%len(y)])) / np.std(bend)
            + abs(left-right)/level + abs(.5*(left+right)/level-1))
    return np.roll(pcm, -points[np.argmin(cost)])


def rotor(s, hz, wobble):
    # Integral cycles over the take, even after frequency modulation: both
    # the carrier phase and angular velocity continue through the wrap.
    cycles = round(hz*len(s.t)/SR)
    return TAU*cycles*(s.t*SR+np.cumsum(wobble-wobble.mean()))/len(s.t)


def wind(s):
    # All filtered noise is circular. Air through the sail, low rigging strain,
    # a little flutter and a shifting high edge as the solar curtain fills.
    t = s.t
    load = np.tanh(.92*s.noise(t, .09, .39))
    gust = np.tanh(.85*s.noise(t, .28, 1.15))
    buffeting = np.tanh(.64*s.noise(t, 1.7, 9.4))
    cloth = rotor(s, 13.6, .17*gust+.061*buffeting)
    pressure = 1 + .21*load + .11*gust + .04*buffeting
    s.x += .32*pressure*s.noise(t, 52, 237, -.34)
    s.x += .37*pressure*s.noise(t, 174, 993, -.59)
    s.x += .21*(1+.4*gust+.29*load)*s.noise(t, 861, 4820, -.62)
    s.x += .085*(1+.47*load+.23*buffeting)*s.noise(t, 2940, 8030, -.47)
    flutter = (1+sin(cloth+.49*sin(2*cloth))) * (.57+.41*gust)
    s.x += .114*flutter*s.noise(t, 97, 507, -.6)
    s.x += .08*(1-.44*gust)*s.noise(t, 337, 424)
    # A diffuse moving whistle. Each sideband has a period of exactly one take.
    whistle = rotor(s, 862, .16*load+.08*gust+.009*buffeting)
    s.x += .058*(1+.68*load)*(sin(whistle)*s.noise(t, 8, 83) + np.cos(whistle)*s.noise(t, 8, 83))


def engine(s):
    # Heavy ion-drive bearing felt through the hull, two slipping rotors and a
    # pressurised plume. Throttle belongs to the game, not to the baked loop.
    t = s.t
    load = np.tanh(.77*s.noise(t, .1, .71))
    shiver = np.tanh(.67*s.noise(t, 1.3, 6.2))
    power = 1 + .081*load+.043*shiver
    shaft = rotor(s, 51.4, .012*load+.004*shiver)
    rotor_b = rotor(s, 78.6, .008*shiver+.005*load)
    blade = rotor(s, 19.3, .022*shiver-.011*load)
    s.x += power*(.52*sin(shaft) + .29*sin(2*shaft+.48) + .118*sin(4*shaft+1.22))
    s.x += .18*sin(rotor_b+.23*sin(blade)) + .077*sin(3*rotor_b+.61*sin(shaft))
    s.x += power*(.28*s.noise(t, 43, 174, -.41)+.237*s.noise(t, 146, 590, -.58))
    throbs = 1 + .25*sin(blade + .41*sin(2*blade)) + .13*sin(shaft+.9)
    s.x += throbs*(.129*s.noise(t, 526, 2420, -.64) + .071*s.noise(t, 1785, 6041, -.51))
    s.x += .054*(1+.15*shiver)*sin(9*shaft+.8*sin(rotor_b))*s.noise(t, 3.5, 32)
    s.x += .032*(1+.24*load)*sin(17*shaft+.28*sin(blade))*s.noise(t, 2, 63)


# duration, independent seed, sample peak dBFS, soft-drive, sound design
RECIPES = {
    'cannon': (.795, 101, -3.8, 1.55, cannon),
    'missile': (.842, 102, -4.8, 1.45, missile),
    'laser': (.335, 103, -7.8, 1.19, laser),
    'bullet': (.191, 104, -6.6, 1.53, bullet),
    'impact': (.387, 105, -5.9, 1.38, impact),
    'tear': (.699, 106, -6.8, 1.34, tear),
    'explosion': (1.575, 107, -3.6, 1.82, explosion),
    'breach': (1.132, 108, -5.1, 1.36, breach),
    'alarm': (.581, 109, -11.2, 1.17, alarm),
    'patch': (.471, 110, -8.4, 1.21, patch),
    'seal': (.486, 111, -7.9, 1.29, seal),
    'dock': (.936, 112, -5.8, 1.4, dock),
    'cutlass': (.572, 113, -6.9, 1.32, cutlass),
    'hurt': (.346, 114, -6.3, 1.46, hurt),
    'flare': (.858, 115, -7.2, 1.42, flare),
    'ore': (.349, 116, -9.1, 1.35, ore),
    'buy': (.347, 117, -10.3, 1.21, buy),
    'click': (.067, 118, -12.1, 1.23, click),
    'wind': (11.52, 119, -12.4, 1.21, wind),
    'engine': (8.40, 120, -10.8, 1.28, engine),
}


def build(name):
    duration, seed, peak, drive, design = RECIPES[name]
    take = Take(duration, seed)
    design(take)
    return take.finish(peak, drive, name in ('wind', 'engine'))


def main(names):
    names = names or list(RECIPES)
    if any(n not in RECIPES for n in names):
        raise SystemExit('Choose from: ' + ', '.join(RECIPES))
    BANK.mkdir(exist_ok=True)
    for name in names:
        samples = build(name)
        with wave.open(str(BANK / (name+'.wav')), 'wb') as output:
            output.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
            output.writeframes(samples.tobytes())
        print(f'{name}.wav: {len(samples)} frames')


if __name__ == '__main__':
    main(sys.argv[1:])
