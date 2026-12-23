"""Builds the paint meshes of the hit sparks. Same helpers, axes and UV sets as drive_impact.py.

    blender -b --factory-startup -P hit_sparks.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: all, or a comma list of the functions below (see run.ps1). Origin at the point where the fist or foot lands, X the way
the strike goes. Shapes with a number are the same paint at successive moments; the part swaps between them.
"""
import math, os, sys
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import drive_impact as di
from drive_impact import Strokes, clear, capsule, finish_field, solid, spike, run, PARTS


class Paint:
    """Colour layers of thick paint, each a field that tapered strokes and beads are blended into."""
    def __init__(self, x, z, voxel=.014, deep=.2):
        di.VOXEL = voxel
        self.axes = [np.arange(x[0], x[1], voxel), np.arange(-deep, deep, voxel), np.arange(z[0], z[1], voxel)]
        self.layers = {}

    def field(self, zone):
        return self.layers.setdefault(zone, np.full([len(a) for a in self.axes], di.VOXEL * 4, np.float32))

    def line(self, zone, points, blend=.04):
        """points: x, height, radius. The accent lies nearest to the camera, the main colour furthest away."""
        y = .04 - .08 * zone
        for (x0, z0, r0), (x1, z1, r1) in zip(points, points[1:]):
            capsule(self.field(zone), self.axes, np.array((x0, y, z0)), np.array((x1, y, z1)), r0, r1, blend)

    def bead(self, zone, x, z, r, lean=(.02, 0)):
        self.line(zone, [(x, z, r), (x + lean[0], z + lean[1], r * .8)], .008)

    def finish(self, name, target):
        finish_field(sorted(self.layers.items()), self.axes, name, target)


def finger(paint, zone, angle, reach, fat, bend, torn, start=.0):
    """One dab of a brush: it leaves the contact thin, is fattest two thirds out and ends in a point. torn (0..1) thins the
    root until, at 1, the dab has let go and flies on by itself."""
    c, s = math.cos(angle), math.sin(angle)
    first = start + (.5 - start) * max(0, torn - .5) * 2
    pts = []
    for g in np.linspace(0, 1, 13):
        f = first + (1 - first) * g
        shape = min(1, (g / .64) ** (.75 + .9 * torn)) if g < .64 else max(0, 1 - ((g - .64) / .36) ** 1.5)
        root = (1 - torn) * .5 * (1 - g)
        x, z = c * f * reach - s * bend * f * f, s * f * reach + c * bend * f * f
        pts.append((x, z, max(.004, fat * max(shape, root))))
    paint.line(zone, pts, .03)


def hit_flick():
    """Light: one comma of paint, a slim one under it and a drop."""
    for k, (reach, torn) in enumerate(((.7, .1), (.98, .85)), 1):
        clear()
        p = Paint((-.12, 1.3), (-.4, .5), .012)
        finger(p, 0, math.radians(3), reach, .088 - .022 * k, .2, torn)
        finger(p, .5, math.radians(-12), reach * .74, .055 - .014 * k, -.05, torn)
        if k == 2: p.bead(0, .9, -.1, .018, (.035, -.01))
        p.finish(f"HS_Flick{k}", 1100)


def hit_splash():
    """Medium and heavy: a ragged fan of brush dabs, thrown out, stretched, then torn off its root."""
    #       angle, reach, thickness, bend
    main = [(-41, .56, .045, -.10), (-27, .86, .072, -.10), (-12, .7, .05, .03), (1, 1.12, .1, .05), (14, .78, .06, .02), (25, 1.0, .085, .14), (41, .64, .05, .10), (57, .5, .034, .06)]
    second = [(-31, .5, .04, -.05), (-16, .78, .062, -.04), (-3, .6, .045, .03), (9, .82, .066, .07), (24, .55, .042, .08)]
    for k, (far, torn, fat) in enumerate(((.66, .1, 1.1), (1.0, .5, .95), (1.16, 1, .68)), 1):
        clear()
        p = Paint((-.2, 1.6), (-.85, .95), .014)
        for zone, rows in ((0, main), (.5, second)):
            for a, reach, w, bend in rows: finger(p, zone, math.radians(a), reach * far, w * fat, bend * far, torn)
            if k < 3:  # the paint still hangs together near the contact
                w = (.12 if zone == 0 else .075) / k
                p.line(zone, [(0, 0, .03), (.2 * far, .01, w), (.36 * far, .02, w * .8), (.5 * far, .03, .01)], .07)
        finger(p, 1, math.radians(2), .9 * far, .024, .05, torn, .25)
        if k > 1:
            for x, z, r in ((.98, .5, .022), (.74, -.56, .019), (1.2, -.14, .016)): p.bead(0, x * far, z * far, r)
        p.finish(f"HS_Splash{k}", 2600)


def hit_crown():
    """Ink knocked out round the contact: brush marks standing in a broken ring, open towards the attacker."""
    clear()
    rng = np.random.default_rng(6)
    p = Paint((-.8, 1.0), (-.95, .95), .015, .12)
    n = 17
    for k in range(n):
        a = math.radians(-128 + 256 * k / (n - 1) + rng.uniform(-5, 5))
        ahead = .5 + .5 * math.cos(a)
        r0, r1 = .4 + rng.uniform(-.04, .04), .58 + .24 * ahead * rng.uniform(.6, 1) + rng.uniform(-.04, .04)
        w = rng.uniform(.026, .05)
        lean = math.radians(rng.uniform(4, 11))
        mid = (r0 + r1) / 2
        p.line(0, [(math.cos(a - lean) * r0, math.sin(a - lean) * r0, w * .8), (math.cos(a) * mid, math.sin(a) * mid, w), (math.cos(a + lean * .5) * r1, math.sin(a + lean * .5) * r1, .005)], .03)
    for a0, a1, w in ((-104, -38, .03), (-20, 48, .038), (66, 112, .026)):
        p.line(0, [(math.cos(a) * .42, math.sin(a) * .42, w * math.sin(math.pi * f) ** .6 + .005) for f, a in zip(np.linspace(0, 1, 9), np.radians(np.linspace(a0, a1, 9)))], .03)
    p.finish("HS_Crown", 2600)


def hit_lines():
    """Counter: long slim wedges straight through the contact, mostly along the strike."""
    clear()
    parts = []
    for deg, ahead, behind, w, zone in ((4, 1.75, .85, .034, 1), (-9, 1.35, .5, .022, .5), (17, 1.2, .62, .02, 1), (63, .62, .5, .018, .5), (-58, .55, .42, .016, 1)):
        a = math.radians(deg)
        d = (math.cos(a), 0, math.sin(a))
        parts.append(spike(ahead, w, zone, d, .3, .02 * zone))
        parts.append(spike(behind, w, zone, tuple(-v for v in d), .3, .02 * zone))
    solid(parts, "HS_Lines")


def hit_streak():
    """Counter and punish: paint knocked straight out of the back, long, thin and flat, with loose drops at the ends."""
    rows = [(-15, .95, .03, -.05, 0), (-6, 1.4, .042, -.03, 1), (1, 1.72, .055, .03, 1), (8, 1.25, .038, .05, 1), (18, .85, .026, .08, .5)]
    for k, (far, neck) in enumerate(((.62, .2), (1.0, .7), (1.08, 1)), 1):
        clear()
        p = Paint((-.1, 2.1), (-.5, .62), .014, .14)
        for a, reach, w, bend, zone in rows: finger(p, zone, math.radians(a), reach * far, w * (1.2 - .18 * k), bend, neck)
        if k > 1:
            for x, z, r in ((1.2, .2, .02), (1.52, -.2, .017), (.9, -.3, .015), (1.86, .1, .014)): p.bead(1, x * far, z * far, r, (.05, 0))
        p.finish(f"HS_Streak{k}", 1800)


def hit_guard():
    """Block: paint squashed flat on the guard. An upright smear that wraps it, with short spurts up, down and back."""
    for k, tall in enumerate((.34, .5), 1):
        clear()
        p = Paint((-.55, .45), (-.85, .85), .012, .12)
        def wrap(z): return .22 * (z / .5) ** 2 - .03
        gap = .0 if k == 1 else .75
        for zone, size, off in ((.5, 1, 0), (0, .8, -.075)):
            pts = []
            for f in np.linspace(-1, 1, 15):
                z = f * tall * size
                w = (.075 if zone else .042) * (1 - abs(f) ** 2.2) ** .5 + .008
                w *= 1 - gap * max(0, math.sin(f * 7.5 + .6)) ** 2 * (.9 if zone else .5)
                pts.append((wrap(z) + off, z, w))
            p.line(zone, pts, .03)
        for side in (1, -1):
            for a, reach, w, zone in ((97, .2, .022, .5), (122, .17, .018, 0), (148, .15, .014, .5)):
                a = math.radians(a) * side
                z = side * tall * (.95 if abs(a) < 2 else .6 if abs(a) < 2.3 else .3)
                x = wrap(z) - .03
                reach *= .7 + .4 * k
                p.line(zone, [(x, z, w), (x + math.cos(a) * reach * .6, z + math.sin(a) * reach * .6, w * .7), (x + math.cos(a) * reach, z + math.sin(a) * reach, .005)], .03)
        if k == 2:
            for x, z, r in ((-.24, .42, .02), (-.3, -.3, .016), (.12, .68, .018), (.13, -.66, .016)): p.bead(.5, x, z, r, (0, .02))
        p.finish(f"HS_Guard{k}", 1500)


def hit_half():
    """Two forces meeting: one fighter's half of the burst. It is cut off flat at the middle and thrown back towards them."""
    rows = [(97, .74, .05), (113, .5, .046), (130, .72, .06), (150, .5, .05), (167, .8, .072), (187, .54, .05), (206, .74, .064), (227, .5, .046), (246, .7, .056), (263, .66, .042)]
    for k, (far, neck, fat) in enumerate(((.66, .1, 1.2), (1.0, .5, 1.05), (1.14, 1, .75)), 1):
        clear()
        p = Paint((-1.1, .06), (-1.0, 1.0), .015, .16)
        for i, (a, reach, w) in enumerate(rows):
            finger(p, 0, math.radians(a), reach * far, w * fat, .05 * (-1) ** i, neck)
            if i % 2: finger(p, .5, math.radians(a + 4), reach * far * .74, w * fat * .7, 0, neck * .7)
        wall = .42 * min(far, 1)
        for zone, w in ((0, .07), (.5, .04)): p.line(zone, [(-w * .8, -wall, .008), (-w * .9, -wall * .5, w * .8), (-w, 0, w * 1.3), (-w * .9, wall * .5, w * .8), (-w * .8, wall, .008)], .05)
        for zone in p.layers:  # nothing crosses to the other half
            X = p.axes[0][:, None, None]
            p.layers[zone] = np.maximum(p.layers[zone], (X + .012).astype(np.float32))
        p.finish(f"HS_Half{k}", 2200)


def hit_smear():
    """Yellow brush marks trailing the fist that comes out of a Drive Rush. Origin at the knuckles."""
    clear()
    S = Strokes()
    S.add([(-1.05, .16, -.02, .008), (-.72, .15, .09, .05), (-.34, .14, .13, .075), (-.02, .13, .1, .06), (.1, .12, .0, .012)], 1, 0, .31, twist=.15, count=34)
    S.add([(-.85, .15, -.2, .006), (-.5, .14, -.13, .026), (-.16, .13, -.1, .03), (.05, .12, -.06, .008)], 1, .3, .67, twist=.15, count=24)
    S.add([(-.8, .17, .24, .005), (-.45, .16, .27, .017), (-.12, .15, .22, .005)], .5, .5, .12, twist=.2, count=20)
    S.finish("HS_FistSmear")


run("hit_flick,hit_splash,hit_crown,hit_lines,hit_streak,hit_guard,hit_half,hit_smear".split(",") if PARTS == ["all"] else PARTS, lambda part: globals()[part]())
