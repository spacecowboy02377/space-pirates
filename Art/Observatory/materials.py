"""Six original, periodic height / reflectance studies. No image inputs or external libraries beyond PIL and NumPy."""
import numpy as np
from PIL import Image
from common import N, KEYS, F, TAU, save_png, blur, ease, sat


def z(a):
    return ((a-a.mean()) / max(1.e-6, a.std())).astype(F)


def scale(a, mean, dev):
    return mean + dev * (2.9 * np.tanh(z(a) / 2.9))


def warped(img, dx, dy):
    """Bilinear sampling on a torus; offsets are in texels."""
    j, i = np.ogrid[:N, :N]
    u, v = i.astype(F)+dx, j.astype(F)+dy
    ix, iy = np.floor(u).astype(np.int32), np.floor(v).astype(np.int32)
    fx, fy = (u-ix).astype(F), (v-iy).astype(F)
    ix, iy = ix % N, iy % N
    a = img[iy, ix] * (1-fx) + img[iy, (ix+1)%N] * fx
    b = img[(iy+1)%N, ix] * (1-fx) + img[(iy+1)%N, (ix+1)%N] * fx
    return a + fy*(b-a)


class Field:
    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        self.x = (np.arange(N, dtype=F)[None, :] + .5) / N
        self.y = self.x.T

    def noise(self, nx=N, ny=None):
        ny = nx if ny is None else ny
        samples = self.rng.standard_normal((ny, nx), dtype=F)
        if nx == N and ny == N:
            return samples
        pad = np.pad(samples, 3, mode='wrap')
        image = Image.fromarray(pad).resize((N, N), Image.Resampling.BICUBIC, box=(3,3,nx+3,ny+3))
        return z(np.asarray(image))

    def fractal(self, rate, octaves=5, falloff=.61):
        return z(sum(self.noise(rate * (2**i)) * falloff**i for i in range(octaves)))

    def cells(self, count, dx, dy, irregularity=.91):
        """Jittered wrapped cells: distance to centre, joint proximity and one attribute per cell."""
        rx, ry = (self.x+dx/N)*count, (self.y+dy/N)*count
        ix, iy = np.floor(rx).astype('i'), np.floor(ry).astype('i')
        rx, ry = (rx-ix).astype(F), (ry-iy).astype(F)
        offsets = (self.rng.random((2, count, count), dtype=F)-.5)*irregularity+.5
        tone = self.rng.standard_normal((count, count), dtype=F)
        first = np.full((N,N), 100., F)
        second, palette = first.copy(), np.zeros_like(first)
        for dj in range(-2, 3):
            for di in range(-2, 3):
                u, v = (ix+di)%count, (iy+dj)%count
                d = (rx-di-offsets[0,v,u])**2 + (ry-dj-offsets[1,v,u])**2
                palette = np.where(d < first, tone[v,u], palette)
                second = np.minimum(second, np.maximum(first,d))
                first = np.minimum(first,d)
        return np.sqrt(first), np.sqrt(second)-np.sqrt(first), palette

    def scuffs(self, count, length, width, direction=None, curve=.0):
        """Sub-texel taper and curved ends; draw across the periodic boundaries, not at the seam."""
        a = np.zeros((N,N), F)
        for _ in range(count):
            x,y = self.rng.random(2)*N
            angle = self.rng.random()*np.pi if direction is None else self.rng.normal(*direction)
            ca, sa = np.cos(angle), np.sin(angle)
            radius = self.rng.uniform(*width)
            half = .5*self.rng.uniform(*length)
            sag = self.rng.uniform(-curve,curve)*half
            margin = 4*radius + 2 + abs(sag)
            ex, ey = abs(ca)*half+margin, abs(sa)*half+margin
            xx = np.arange(int(np.floor(x-ex)), int(np.ceil(x+ex)))
            yy = np.arange(int(np.floor(y-ey)), int(np.ceil(y+ey)))[:,None]
            t = ((xx-x)*ca+(yy-y)*sa)/half
            d = ((yy-y)*ca-(xx-x)*sa) - sag*(1-t*t)
            end = np.maximum(0, 1-t*t)
            stroke = np.sqrt(end)*np.exp(-.5*(d/radius)**2)*self.rng.uniform(.33,1.0)
            a[yy%N, xx%N] += stroke.astype(F)
        return sat(a)


def metal(f):
    # Broken linear grinding tracks under a few deeper, off-axis service scratches.
    hatch = .86*f.noise(24, N) + .55*f.noise(60, 525) + .35*f.noise(5, 297)
    mill = warped(hatch, f.noise(9)*.32, f.noise(5)*.67 + f.noise(16,24)*.13)
    scar = f.scuffs(460, (12,148), (.32,.79), (0,.082), .017)
    scar += f.scuffs(138, (9,85), (.34,.73), None, .03)
    pits = sat((f.noise(485)-2.1)*.83) * ease(-.7,.9,f.fractal(11,4))
    burnish = f.fractal(5,5)
    drag = f.noise(8,39)
    grit = f.noise()
    h = .92*mill + .24*grit + .64*drag + .62*burnish - 4.7*scar - 2.15*pits
    color = .69*mill + .33*burnish + .33*drag - 3.8*scar - 2.2*pits + .12*grit
    gloss = .49*mill + .54*burnish + .4*drag - 4.2*scar - 3.8*pits + .28*grit
    return h, color, gloss, .86*burnish+.55*mill, 195, 9.5, .639, .072, .149, .124, .90


def gold(f):
    # Planished metal: shallow overlapping hammer cups, uneven bright lips and curved polishing marks.
    dx, dy = f.fractal(7)*4.9, f.fractal(7)*4.9
    dis, edge, cell = f.cells(32, dx, dy, .88)
    cup = 1.14*dis**1.56 + .075*cell
    lips = np.exp(-(edge/.077)**2)
    facets = blur(cup+.045*lips,1.95)
    ripple = f.fractal(16,5)
    patina = f.fractal(4,6)
    beaten = z(facets) + .23*ripple + .23*patina
    polish = f.scuffs(530, (8,83), (.35,.72), None, .145)
    grain = f.noise()
    h = beaten + .041*grain - .61*polish + .074*f.noise(260)
    color = .62*beaten + .66*patina + .21*ripple - 1.65*polish + .19*grain
    gloss = .48*beaten-.54*patina + .32*ripple - 3.1*polish + .21*grain
    return h, color, gloss, ripple+.47*patina, 212, 8.8, .81, .060, .112, .094, .86


def wood(f):
    # Longitudinal cut through a timber billet. Distort the entire grain (including pores) around each eye.
    x, y = f.x, f.y
    broad = f.noise(4, 7)
    flow = 9.8*broad + 3.2*f.noise(7,15) + 1.22*f.noise(19,26) + .54*f.noise(38,53)
    eye = np.zeros_like(flow)
    for cx, cy, sx, sy in [(.236,.346,.13,.054),(.789,.735,.082,.035),(.455,.885,.038,.017)]:
        u = ((x-cx+.5)%1-.5)/sx
        v = ((y-cy+.5)%1-.5)/sy
        d = u*u + v*v
        flow -= N * sy * v * np.exp(-.67*d) * 1.49
        eye += np.exp(-d*3.55) * (1.22+.49*np.cos(24*np.sqrt(d)+broad))
    drift = .54*f.noise(12, 74) + .16*f.noise(56, 115)
    annual = (y+flow/N)*24 + .18*f.noise(3,16) + .053*drift
    ring = np.cos(TAU*annual)
    late = ((1+ring)*.5)**6
    waves = .42*np.sin(annual*TAU*2+.55) - .67*late
    fine = warped(f.noise(16,478), 0, flow+drift)
    mid = warped(f.noise(7,142), 0, flow)
    vessels = sat((warped(f.noise(82, 491), 0, flow+drift)-1.08)*1.36)
    pores = vessels * (.44+.56*late)
    grit = f.noise()
    body = .53*f.noise(5,12) + .60*mid + waves - .35*ring - 2.89*eye
    color = body + .27*fine - 2.65*pores + .105*grit
    h = .68*body + .38*fine - 1.51*late - 2.81*pores + .095*grit
    gloss = .44*body + .23*fine + .35*f.fractal(8) - .84*late - 2.*pores - .9*eye
    return h, color, gloss, mid-2*pores+.26*broad, 186, 17.3, .415, .082, .192, .215, .854


def cloth(f):
    # Two-over-two twill, with organic drift, self-shadowed grooves and spun plies following each yarn.
    x,y = f.x, f.y
    u = 88*x + .049*f.noise(8,7) + .016*f.noise(48,28)
    v = 88*y + .051*f.noise(6,8) + .014*f.noise(21,44)
    du, dv = u-np.floor(u)-.5, v-np.floor(v)-.5
    fx = .5+.5*np.cos(TAU*du)
    fy = .5+.5*np.cos(TAU*dv)
    # Continuous lift functions switch from the overpass to the underpass as each thread bends.
    liftx = .5+.5*np.tanh(2.6*np.cos((np.floor(u)+.5-v-.5)*TAU/4))
    lifty = .5-.5*np.tanh(2.6*np.cos((u-np.floor(v)-.5-.5)*TAU/4))
    px = (fx+.005)**.36*(.42+.63*liftx)
    py = (fy+.005)**.36*(.42+.63*lifty)
    a, b = f.noise(82,11), f.noise(11,82)
    twist_x = np.cos(TAU*(2*du+1.25*v)+.57*a)
    twist_y = np.cos(TAU*(2*dv-1.25*u)+.57*b)
    plies = twist_x*px+twist_y*py
    fuzz = f.noise()
    roll = f.fractal(6,4)
    surface = np.maximum(px,py)
    yarn = .89*(px*a + py*b) + .29*f.noise(54,145)
    h = surface + .044*plies + .038*yarn + .027*fuzz + .083*roll
    color = 2.83*surface + .48*yarn + .19*plies + .217*roll + .249*fuzz
    gloss = 2.84*surface + .35*plies - .21*roll + .32*yarn + .33*fuzz
    return h, color, gloss, 4*surface+.38*plies+.2*roll, 193, 15.6, .243, .071, .315, .244, .83


def glass(f):
    # Mostly smooth. Fine curved handling marks and minute pinpricks interrupt very broad flow waves.
    wave = .9*f.noise(4,13) + .34*f.noise(11,9) + .115*f.noise(21)
    flow = f.fractal(9, 5)
    wipe = f.scuffs(130, (15,112), (.29,.72), None, .115)
    fog = .65*flow + .46*f.noise(16,33)
    flecks = sat((f.noise(497)-2.63)*1.8)
    h = wave + .042*fog + .0065*f.noise() + .023*f.noise(90) - .212*wipe - .061*flecks
    color = .44*wave + .61*fog + .13*f.noise() - 2.1*wipe - 1.6*flecks
    gloss = -.29*wave - .56*fog - 5.1*wipe - 2.4*flecks + .083*f.noise()
    return h, color, gloss, fog+2.*wipe+1.65*flecks, 224, 3.6, .932, .029, .025, .036, .34


def rock(f):
    # Two fracture scales. Erode joints irregularly, then expose strata, mineral lenses and fine chips.
    dx = f.fractal(5,7,.57)*26
    dy = f.fractal(6,7,.57)*19
    mass = f.fractal(6,7,.70)
    chips = f.fractal(37,5,.73)
    d, edge, slab = f.cells(7,dx,dy)
    _, fine, _ = f.cells(23,dx*.74,dy*.81)
    wide = np.exp(-edge*13.7)
    fissure = np.exp(-edge*46.) * (.58 + .42*ease(-1,1,chips))
    hairline = np.exp(-fine*25.) * ease(-.62,1,mass)
    seam = wide*.77 + fissure + hairline*.71
    wall = blur(slab,1.6)
    bedding = warped(f.noise(7,63), dx*.8, dy+f.x*N)  # one exact diagonal period
    vein = np.exp(-((mass + .56*bedding + .21*chips - .57)/.19)**2) * ease(-.3,.84,wall)
    grit = f.noise()
    holes = sat((-chips-1.18)*1.7)
    h = 1.25*mass - 2.5*seam + .73*wall - .86*d + .39*chips + .39*bedding - .56*holes + .112*grit
    color = .72*mass + .47*wall + .53*chips - 1.97*seam + .32*bedding + .84*vein + .21*grit
    gloss = -.31*mass - .64*seam + .38*chips + .45*wall + .82*vein + .30*grit - .4*holes
    return h, color, gloss, mass+chips-1.57*seam, 176, 21.2, .312, .089, .383, .36, .802


RECIPES = dict(metal=metal, gold=gold, wood=wood, cloth=cloth, glass=glass, rock=rock)


def maps(key):
    field = Field(4310 + KEYS.index(key)*127)
    h, color, gloss, detail, am, av, sm, sv, slope, cavity, detail_mean = RECIPES[key](field)
    h = z(h)
    # Image rows point down, so the outward tangent vector is (-dH/dcol,+dH/drow,+1).
    x = (np.roll(h,1,1)-np.roll(h,-1,1))*.5
    y = (np.roll(h,-1,0)-np.roll(h,1,0))*.5
    k = slope / np.sqrt((x*x+y*y).mean())
    inv = 1. / np.sqrt(1+k*k*(x*x+y*y))
    normal = np.stack([x*k*inv, y*k*inv, inv],2)
    # Local horizon occlusion is one-sided; do not darken convex ridges.
    hollows = np.maximum(0, z(.68*blur(h,1.45)+.32*blur(h,5.1)-h))
    ao = np.maximum(.22,1 - cavity*(.13 + .84*np.tanh(.88*hollows)) - .036*cavity*np.abs(z(gloss)))
    d = sat(scale(detail,detail_mean,.086) - .26*(1-ao))
    smooth = np.clip(scale(gloss,sm,sv) - .11*(1-ao), .045, .997)
    red = np.full_like(h, float(key in ('metal','gold')))
    masks = np.stack([red, ao, d, smooth],2)
    albedo = np.repeat(scale(color,am,av)[:, :, None],3,axis=2)
    return albedo, (normal+1)*127.5, masks*255


def build(keys=KEYS):
    for key in keys:
        for suffix, image in zip(('', '_N', '_M'), maps(key)):
            save_png(key+suffix, image)


if __name__ == '__main__':
    build()
