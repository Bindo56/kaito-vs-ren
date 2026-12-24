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


def slash(paint, zone, root, angle, reach, fat, bend, torn, seed):
    """A torn brush mark: broad where it starts, ragged along its sides, split into two tips. It starts anywhere, not at the
    contact, so marks lie across each other instead of standing round a point."""
    rng = np.random.default_rng(seed)
    c, s = math.cos(angle), math.sin(angle)
    first = max(0, torn - .5) * .7
    def at(f, side=0):
        return root[0] + c * f * reach - s * (bend * f * f + side), root[1] + s * f * reach + c * (bend * f * f + side)
    pts = []
    for k, g in enumerate(np.linspace(0, 1, 12)):
        f = first + (1 - first) * g
        shape = min(1, .45 + g * 3.2) if g < .17 else (1 - (g - .17) / .83) ** .8
        shape *= 1 + rng.uniform(.12, .3) * (-1) ** k  # the bristles let go unevenly
        x, z = at(f, rng.uniform(-.16, .16) * fat)
        pts.append((x, z, max(.004, fat * shape)))
    paint.line(zone, pts, .012)
    for side in (1, -1):  # bristles that ran beside the main mark
        f0, f1 = rng.uniform(.2, .4), rng.uniform(.6, .88)
        w = fat * rng.uniform(.14, .26)
        (x0, z0), (x1, z1), (x2, z2) = at(max(first, f0), side * fat * .75), at((f0 + f1) / 2 + first * .3, side * fat * 1.05), at(f1 + first * .3, side * fat * 1.2)
        paint.line(zone, [(x0, z0, w * .5), (x1, z1, w), (x2, z2, .004)], .008)


def hit_half():
    """Two paints smashing together: one fighter's side. It piles up in a ragged ridge along the split and is thrown back
    from there in a few long, uneven marks with gaps between them. The other side is the same turned half round."""
    #        height on the split, angle, reach, thickness, bend, colour
    rows = [(.34, 112, 1.12, .085, .16, 0), (.12, 158, .62, .06, -.06, 0), (-.1, 187, 1.2, .092, .1, 0), (-.36, 236, .72, .07, -.1, 0), (-.5, 262, .66, .055, .04, 0),
            (.3, 119, .7, .04, .1, .5), (-.06, 181, .74, .045, .06, .5), (-.4, 247, .4, .032, 0, .5), (.42, 97, .5, .035, .05, .5)]
    for k, (far, torn, fat) in enumerate(((.62, .1, 1.15), (1.0, .45, 1.0), (1.12, 1, .72)), 1):
        clear()
        p = Paint((-1.5, .06), (-1.45, 1.5), .014, .16)
        for i, (z, a, reach, w, bend, zone) in enumerate(rows):
            slash(p, zone, (-.05, z * min(1, far * 1.1)), math.radians(a), reach * far, w * fat, bend * far, torn, 40 + i)
        rng = np.random.default_rng(6)
        for zone, tall, thick in ((0, .66, .085), (.5, .56, .05)):  # the ridge, broken once it lets go
            pts = []
            for f in np.linspace(-1, 1, 19):
                w = thick * fat * (1 - abs(f) ** 1.7) * rng.uniform(.45, 1.35) + .006
                if k == 3: w *= max(.05, math.sin(f * 8 + 1))
                pts.append((-w * .7, f * tall * min(1, far * 1.1), w))
            p.line(zone, pts, .012)
        if k > 1:
            for x, z, r in ((-.72, .5, .026), (-.4, -.95, .02), (-1.16, .22, .018), (-.12, 1.2, .022), (-.86, -.42, .016)): p.bead(0, x * far, z * far, r, (-.03, .01))
        for zone in p.layers:  # nothing crosses to the other side
            X = p.axes[0][:, None, None]
            p.layers[zone] = np.maximum(p.layers[zone], (X + .012).astype(np.float32))
        p.finish(f"HS_Half{k}", 3000)


def hit_smear():
    """Yellow brush marks trailing the fist or foot that comes out of a Drive Rush. Origin at the knuckles, laid straight back
    from them: the game bends it along the way the limb really takes (VfxTrail), so nothing may stand above or below that line."""
    clear()
    S = Strokes()
    S.add([(-1.05, .07, .0, .008), (-.72, .06, .012, .06), (-.34, .05, .0, .1), (-.06, .04, -.005, .085), (.06, .03, .0, .012)], 1, 0, .31, twist=.15, count=34)
    S.add([(-.9, .06, -.075, .006), (-.5, .05, -.1, .02), (-.16, .04, -.085, .022), (.0, .03, -.05, .006)], 1, .3, .67, twist=.15, count=24)
    S.add([(-.8, .08, .085, .005), (-.45, .07, .115, .017), (-.12, .06, .09, .005)], .5, .5, .12, twist=.2, count=20)
    S.finish("HS_FistSmear")


run("hit_flick,hit_splash,hit_lines,hit_streak,hit_guard,hit_half,hit_smear".split(",") if PARTS == ["all"] else PARTS, lambda part: globals()[part]())
