"""Ghost • the mourner. Chased metal on the original mask, teeth and cutwater.

Everything is on Bow in the existing three finishes. No crest, rig, light,
collider or game-side code. Coordinates are Shipyard metres, not GLB axes.
"""
from forge import V, Z, cross, norm, fan, quad


def _leaf(front, back, stations, side=1, normal=Z):
    """Closed chisel-cut rib. Stations: x,y,z,half-width,rise,buried depth.

    The ridge follows the hand-drawn line. Keep the front facets separate to
    catch an edge of light as the ship turns. A hub interpolates each warped
    facet; ShipLOD bakes these small fans rather than keeping their triangles.
    """
    mirror = V(side, 1, 1)
    sky = norm(normal * mirror)
    pts = [V(*q[:3]) * mirror for q in stations]
    rings = []
    for i, (_, _, _, w, rise, depth) in enumerate(stations):
        p = pts[i]
        t = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        across = norm(cross(t, sky)) * w
        rings.append((p - across, p + rise * sky, p + across, p - depth * sky))
    for a, b in zip(rings, rings[1:]):
        for j in (0, 1):
            face = (a[j], a[j+1], b[j+1], b[j])
            diag = cross(face[2] - face[0], face[3] - face[1])
            # Hammer a slight crown into the centre. The narrow bevel picks
            # up moving sky reflections without emissive paint or a new pass.
            cap = norm(diag) * min(.023, .092 * min(float((v-u)@(v-u))**.5 for u,v in zip(face,face[1:]+face[:1])))
            front.add([sum(face)/4 + cap, *face],
                      [(.065,.085),(0,0),(.13,0),(.13,.17),(0,.17)],
                      [(0,1,2),(0,2,3),(0,3,4),(0,4,1)])
        for j in (2, 3):
            k = (j+1) % 4
            quad(back, a[j], a[k], b[k], b[j], s=.11, t=.16)
    fan(back, rings[0], pts[0] - pts[1])
    fan(front, rings[-1], pts[-1] - pts[-2])


def chase(y):
    if y.design != 24:
        return
    gold, recess, bronze = (y('Bow', k) for k in ('brass', 'iron', 'inset'))
    # Long frontal keel: the two scoops stop short of the stock violet eyes.
    _leaf(gold, bronze, [
        (0,2.493,21.944,.069,.108,.113), (0,2.391,21.991,.124,.169,.105),
        (0,2.243,21.997,.151,.198,.140), (0,2.102,21.958,.231,.204,.167),
        (0,1.984,21.881,.278,.205,.194), (0,1.888,21.816,.108,.131,.179),
        (0,1.873,21.729,.021,.055,.137)])
    for s in (-1, 1):
        _leaf(recess, bronze, [
            (.098,2.160,22.088,.014,.018,.122), (.124,2.058,22.069,.057,.040,.125),
            (.135,1.989,22.013,.061,.042,.144), (.188,1.958,21.924,.016,.021,.105)], s)
        _leaf(gold, bronze, [
            (.097,2.388,21.959,.013,.035,.062), (.171,2.227,21.960,.035,.069,.082),
            (.243,2.091,21.906,.046,.100,.132), (.266,1.993,21.855,.050,.079,.158),
            (.219,1.931,21.815,.035,.046,.172), (.171,1.925,21.808,.009,.022,.175)], s)
        # Twin rolled upper lips, cut into the roots of the original five teeth.
        _leaf(gold, bronze, [
            (.039,1.887,21.814,.014,.039,.142), (.139,1.895,21.791,.062,.111,.190),
            (.267,1.901,21.757,.080,.113,.182), (.426,1.866,21.690,.091,.114,.218),
            (.553,1.794,21.581,.086,.095,.241), (.612,1.655,21.500,.045,.072,.225),
            (.600,1.593,21.447,.010,.023,.148)], s)
        # An ogee brackets each eye. It turns underneath into the cheek hook.
        _leaf(gold, bronze, [
            (.772,2.574,21.612,.016,.055,.148), (.809,2.413,21.666,.067,.117,.190),
            (.751,2.225,21.694,.103,.130,.175), (.622,2.103,21.713,.112,.113,.204),
            (.477,2.060,21.746,.081,.095,.205), (.357,2.080,21.829,.030,.066,.136),
            (.315,2.133,21.871,.008,.018,.094)], s)
        _leaf(gold, bronze, [
            (.733,2.161,21.580,.040,.066,.195), (.708,1.987,21.569,.107,.114,.267),
            (.721,1.825,21.530,.116,.136,.225), (.777,1.613,21.486,.080,.148,.184),
            (.760,1.402,21.439,.045,.089,.135), (.673,1.254,21.368,.012,.043,.076)], s, V(.38,0,1))
        # A compact palmette nestles into the temple and picks up the three
        # rails. Stop short of even the widest scorch at the z=20 hit plane.
        side = V(1,0,.32)
        _leaf(gold, bronze, [
            (.805,2.142,21.591,.027,.072,.191), (.892,2.278,21.468,.084,.143,.190),
            (.974,2.401,21.303,.103,.171,.206), (1.014,2.467,21.157,.091,.164,.226),
            (1.032,2.484,21.024,.055,.102,.186), (.956,2.417,20.930,.012,.026,.131)], s, side)
        _leaf(gold, bronze, [
            (.712,1.810,21.446,.020,.064,.175), (.796,1.985,21.429,.102,.166,.196),
            (.917,2.097,21.283,.140,.200,.227), (1.013,2.207,21.150,.122,.184,.206),
            (1.047,2.257,21.030,.076,.125,.195), (.944,2.217,20.941,.019,.043,.145)], s, side)
        _leaf(gold, bronze, [
            (.799,1.586,21.373,.013,.031,.131), (.836,1.697,21.279,.074,.122,.181),
            (.873,1.794,21.184,.095,.167,.207), (.946,1.909,21.090,.094,.140,.185),
            (.942,1.986,21.016,.053,.098,.172), (.856,2.038,20.952,.013,.029,.129)], s, side)
        # Openwork lower jaw. A pierced V leaves black between chin and stem.
        _leaf(gold, bronze, [
            (.126,.777,21.047,.022,.047,.120), (.239,.916,21.131,.102,.152,.194),
            (.497,1.038,21.205,.130,.159,.223), (.778,1.240,21.251,.127,.153,.191),
            (.844,1.511,21.267,.129,.177,.198), (.792,1.761,21.302,.112,.153,.230),
            (.709,1.885,21.331,.043,.063,.270)], s, V(.20,0,1))
        _leaf(gold, bronze, [
            (.566,1.111,21.325,.024,.042,.140), (.515,1.006,21.319,.054,.093,.160),
            (.390,.948,21.282,.075,.099,.183), (.261,.987,21.203,.072,.092,.199),
            (.234,1.087,21.175,.046,.059,.162), (.286,1.142,21.149,.011,.034,.114)], s)
        _leaf(gold, bronze, [
            (.423,.958,21.229,.019,.032,.106), (.268,.843,21.192,.067,.098,.146),
            (.179,.751,21.120,.104,.131,.191), (.155,.590,21.075,.093,.088,.163),
            (.215,.453,21.020,.079,.066,.108), (.207,.334,20.998,.041,.055,.095),
            (.150,.282,20.977,.015,.025,.083)], s)
        # A split pendant, not a solid boss: leave the bronze centreline
        # of the cutwater visible to the lookout scope through the open V.
        _leaf(gold, bronze, [
            (.134,.825,21.054,.014,.029,.093), (.095,.728,21.125,.052,.108,.159),
            (.106,.598,21.117,.075,.149,.199), (.117,.476,21.068,.065,.137,.181),
            (.080,.338,21.035,.045,.123,.138), (.040,.260,20.995,.015,.046,.083)], s)
        # An inward roll outside the jaw echoes the little Roman volutes at
        # the sides of the approved mask rather than adding another crest.
        _leaf(gold, bronze, [
            (.631,1.961,21.574,.018,.043,.081), (.789,1.910,21.557,.052,.070,.121),
            (.918,1.791,21.479,.066,.092,.157), (.988,1.606,21.403,.075,.077,.164),
            (.998,1.432,21.321,.091,.116,.165), (.951,1.304,21.296,.081,.128,.140),
            (.866,1.249,21.328,.055,.109,.153), (.790,1.276,21.353,.050,.076,.095),
            (.781,1.350,21.405,.029,.043,.073), (.827,1.379,21.454,.010,.024,.071)], s)
        # Second, smaller line of tooling, cut back toward the eye socket.
        _leaf(gold, bronze, [
            (.435,2.051,21.812,.009,.017,.052), (.579,2.018,21.798,.039,.063,.127),
            (.701,2.037,21.765,.050,.074,.144), (.804,2.093,21.742,.054,.078,.165),
            (.893,2.220,21.621,.041,.061,.153), (.901,2.314,21.555,.012,.024,.127)], s)
    # Four chased tusks flank one untouched bronze tooth. The forward
    # lookout shoots down the central channel through the original casting.
    for i in (-2,-1,1,2):
        x = i * .207
        tip = 1.185 if abs(i)==2 else 1.241
        _leaf(gold, bronze, [
            (x,1.799,21.664,.051,.070,.104), (x,1.712,21.702,.091,.104,.106),
            (x,1.623,21.751,.085,.057,.161), (x,1.533,21.789,.084,.037,.180),
            (x,1.428,21.742,.075,.021,.161), (x,1.352,21.678,.067,.016,.095),
            (x,tip,21.568,.019,.021,.041)])
    # Fine spear of light on the nasal ridge.
    _leaf(gold, bronze, [
        (0,2.426,22.069,.009,.032,.064), (0,2.315,22.174,.051,.065,.138),
        (0,2.236,22.254,.071,.023,.163), (0,2.133,22.185,.052,.020,.155),
        (0,2.042,22.083,.012,.019,.101)])
