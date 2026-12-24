"""Builds the fire kit: sculpted flame meshes and the fire paint textures. Same helpers and axes as drive_impact.py.

    blender -b --factory-startup -P fire.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: fire_ball1..8, fire_trail1..8, fire_lick1..8, fire_wisp1..8 (loops: drawing 8 leads back into drawing 1), fire_burst1..5,
fire_splash1..6, fire_guard1..5, fire_fade1..5 (successive moments), fire_rise1..8, fire_swirl1..8, fire_limb1..8 (loops that
the game bends along the way of a fist or foot), fire_foot1..5 (moments), fire_storm1..8 (loop), fire_floor, fire_textures. A name without a number
builds all its drawings.

Flames are bundles of tongues: broad at the belly, drawn out to a sharp tip along an S-curve, with smaller licks leaving
their sides. In a loop every tongue lives
once per round, out of step with the others, so the flames run along the shape without a visible restart.

UV sets, read by the VfxFire shader:
    UV0  along the flow, across it, both in metres
    UV1  x: distance from where the fire comes from (0..1), for drawing it on      y: heat (0 smoke, 1 white hot)
    UV2  x: depth layer (0 back .. 1 front)      y: random number per tongue
"""
import math, os, sys
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import drive_impact as di
from drive_impact import clear, capsule, field_mesh, set_uv, join, export, run, PARTS

GOLD = .61803
FLAT = .62  # flames are thinner in depth than they are high
SWAY = .5  # how far a tongue swings, radians


def unit(v):
    v = np.asarray(v, float)
    return v / (np.linalg.norm(v) + 1e-9)


def ease(a, b, x):
    x = np.clip((x - a) / (b - a), 0, 1)
    return x * x * (3 - 2 * x)


class Layer:
    """One depth layer: tongues that melt into each other where they are close."""
    def __init__(self, depth, order, blend=.035):
        self.depth, self.order, self.blend = depth, order, blend
        self.paths, self.holes = [], []

    def tongue(self, root, ahead, side, length, width, bend=0., hook=0., heat=(.8, .2), cut=0., wave=0., seed=0., start=0., drift=0., split=True, late=.5, tail=.12):
        """root: where it leaves the fire. ahead: the way it runs, side: the way it swings (positive bend and hook).
        cut: share of it that has let go at the root. start: metres it is already along the flow."""
        root, ahead = np.asarray(root, float), unit(ahead)
        side = np.asarray(side, float); side = unit(side - ahead * side.dot(ahead))
        deep = np.cross(ahead, side)
        n = 24
        phase, sway = (seed * 13.7 % 1) * 2.4 - 1.9, SWAY * (.7 + .6 * (seed * 5.1 % 1))
        p, pts = root.copy(), []
        for i in range(n + 1):
            t = i / n
            # an S: it leans one way, swings back, and only the very tip follows the hot air over
            turn = bend * t + sway * math.sin(t * 5.2 + phase) * (.35 + .65 * t) + .38 * hook * ease(late, 1.05, t) + wave * math.sin(t * 9 + seed * 20) * (.2 + .6 * t)
            d = ahead * math.cos(turn) + side * math.sin(turn)
            if i: p = p + d * length / n + deep * drift / n
            left = (t - cut) / (1 - cut)  # along what is still there
            body = 0 if left < 0 else 1 if cut <= 0 else min(1, .08 + left * 1.9)  # once it has let go, both ends are points
            l = max(0, left)
            belly = .74 + .5 * math.sin(math.pi * min(1, l * 1.55)) if cut <= 0 else 1
            w = width * body * belly * (1 - l) ** 1.2 * (1 + .07 * math.sin(t * 9 + seed * 31))
            pts.append((p.copy(), w, np.cross(deep, d), t))
        self.paths.append((pts, length, heat, seed, start, np.asarray(root).dot(side)))
        if split and length > .2:  # smaller licks leave its sides and run along with it
            for at, s, share in ((.14, -1, .6), (.34, 1, .46), (.54, -1, .3)):
                share *= .75 + .5 * ((seed * 9.7 + at * 3) % 1)
                if cut > at: continue
                q, w, out, t = pts[int(at * n)]
                d = unit(pts[int(at * n) + 1][0] - q)
                self.tongue(q, d + out * s * .4, out * s, length * share, w * .66, -.5, abs(hook) * .3, (heat[0] + (heat[1] - heat[0]) * at, heat[1]), 0, wave, (seed * 7.3 + at) % 1, start + at * length, drift, False, .4)
        return pts

    def hole(self, at, along, length, width):
        """A teardrop burnt out of the layer."""
        self.holes.append((np.asarray(at, float), unit(along), length, width))

    def build(self, voxel, target, origin, reach, heat_shift=0.):
        """origin, reach: UV1.x is the distance from origin over reach."""
        squash = np.array((1, 1 / FLAT, 1))
        all_ = [(q * squash, w) for pts, *_ in self.paths for q, w, _, _ in pts if w > .002]
        if not all_: return None
        P = np.array([a[0] for a in all_]); W = np.array([a[1] for a in all_])
        lo, hi = (P - W[:, None]).min(0) - voxel * 5, (P + W[:, None]).max(0) + voxel * 5
        axes = [np.arange(lo[k], hi[k], voxel) for k in range(3)]
        di.VOXEL = voxel
        D = np.full([len(a) for a in axes], voxel * 4, np.float32)
        for pts, *_ in self.paths:
            for (a, wa, *_), (b, wb, *_) in zip(pts, pts[1:]):
                if max(wa, wb) > voxel * .35: capsule(D, axes, a * squash, b * squash + 1e-6, max(wa, .001), max(wb, .001), self.blend)
        for at, along, length, width in self.holes:
            H = np.full_like(D, voxel * 4)
            for i in range(6):
                f0, f1 = i / 6, (i + 1) / 6
                r = lambda f: width * math.sin(math.pi * min(1, f * .85 + .12)) ** .8 * (1 - .5 * f)
                capsule(H, axes, (at + along * length * f0) * squash, (at + along * length * f1) * squash, r(f0), r(f1), .01)
            # right through the layer: the same hole at every depth
            H = np.repeat(H.min(1, keepdims=True), D.shape[1], 1)
            D = np.maximum(D, -H)
        if D.min() >= 0: return None
        ob = field_mesh(D, np.array([a[0] for a in axes]), voxel, target, "flame")
        me = ob.data
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        if len(co) == 0: return None

        # brush coordinates and heat come from the tongues nearby
        S, A, C, H, R, W2 = [], [], [], [], [], []
        for pts, length, heat, seed, start, across in self.paths:
            for q, w, out, t in pts:
                if w <= .002: continue
                S.append(q * squash); A.append(start + t * length); C.append((out, across)); H.append(heat[0] + (heat[1] - heat[0]) * t ** .8); R.append(seed); W2.append(w)
        S, A, H, R, W2 = map(np.array, (S, A, H, R, W2))
        out = np.array([c[0] for c in C]); base = np.array([c[1] for c in C])
        uv0, heat_, rand = np.empty((len(co), 2)), np.empty(len(co)), np.empty(len(co))
        for i0 in range(0, len(co), 2000):
            v = co[i0:i0 + 2000]
            diff = v[:, None] - S[None]
            d = np.linalg.norm(diff, axis=2) - W2
            k = np.exp(-(d - d.min(1, keepdims=True)) / .014)
            k /= k.sum(1, keepdims=True)
            uv0[i0:i0 + 2000, 0] = (k * A).sum(1)
            uv0[i0:i0 + 2000, 1] = (k * ((diff * out[None]).sum(2) + base)).sum(1)
            heat_[i0:i0 + 2000] = (k * H).sum(1)
            rand[i0:i0 + 2000] = R[d.argmin(1)]
        co = co / squash + np.array((0, self.depth, 0))
        me.vertices.foreach_set("co", co.astype(np.float32).ravel())
        me.update()
        far = np.linalg.norm((co - np.asarray(origin)) * (1, 0, 1), axis=1) / reach
        set_uv(me, "UV0", uv0)
        set_uv(me, "UV1", np.stack([np.clip(far, 0, 1), np.clip(heat_ + heat_shift, 0, 1)], 1))
        set_uv(me, "UV2", np.stack([np.full(len(co), self.order), rand], 1))
        return ob


def finish(name, layers, origin=(0, 0, 0), reach=1., voxel=.0075):
    obs = [l.build(voxel, target, origin, reach) for l, target in layers]
    export(join([o for o in obs if o], name), name)


# ---------------------------------------------------------------- the ball: flies towards +X, the flames run back over it

def ball(k):
    clear()
    phase = (k - 1) / 8
    R = .19
    smoke, outer, middle, core, front = Layer(.2, 0, .022), Layer(.1, .25, .02), Layer(.02, .5, .018), Layer(-.06, .75, .016), Layer(-.17, 1, .008)
    rng = np.random.default_rng(3)

    def run_back(layer, count, turn, size, length, width, hook, heat, from_, seed0, lift=.1):
        """Tongues born at the nose that slide back over the ball, stretch, lift their tips and tear off behind it."""
        for j in range(count):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / count + .13 * seed) % 1
            a = turn + 2 * math.pi * (j * GOLD * 2 % 1)
            radial = np.array((0, math.cos(a) * .8, math.sin(a)))
            x = from_ - (from_ + .3) * p ** .9
            r = size * math.sqrt(max(.1, 1 - (x / (size * 1.5)) ** 2)) * (1 - .3 * p)
            alive = math.sin(math.pi * min(1, p * 1.02 + .06)) ** .5
            long = length * (.4 + .95 * p) * alive * (.45 + 1. * (seed * 3.7 % 1))
            root = np.array((x, 0, 0)) + radial * r * .8
            ahead = np.array((-1, 0, 0)) + radial * (.62 - .75 * p) + np.array((0, 0, lift))
            up = np.array((0, radial[1] * .4, 1.))
            s = 1 if radial[2] > -.35 or j % 2 else -1
            # out from the ball, back along the flight, and the tip up again
            layer.tongue(root, ahead, up * s, long, width * alive * (.75 + .5 * seed), -.45 * s if radial[2] > 0 else .1, hook * (.6 + .8 * seed), heat, max(0, p - .7) * 2.2, .16, seed, .3 - x, 0)

    # smoke and ink: the largest shapes, furthest back
    run_back(smoke, 6, .3, R * 1.02, .86, .085, 1.3, (.2, .04), .08, .11, .2)
    smoke.tongue((.1, 0, 0), (-1, 0, 0), (0, 0, 1), .34, .2, 0, 0, (.1, .05), split=False)
    run_back(outer, 12, 1.1, R * 1.05, .98, .085, 1.3, (.74, .22), .13, .37, .14)
    outer.tongue((.12, 0, 0), (-1, 0, 0), (0, 0, 1), .36, .19, 0, 0, (.42, .3), split=False)
    run_back(middle, 11, 2.3, R * .92, .72, .066, 1.2, (.9, .44), .15, .59, .1)
    middle.tongue((.14, 0, 0), (-1, 0, 0), (0, 0, 1), .36, .165, 0, 0, (.62, .5), split=False)
    for j in range(4):  # burnt through behind the ball
        p = (phase + j / 4) % 1; a = j * 2.4 + .5
        z = math.sin(a) * .13
        if p < .85:
            for layer, w in ((outer, .032), (middle, .024)): layer.hole((-.08 - .3 * p, 0, z * (1 + .5 * p)), (-1, 0, .25 * math.sin(a)), .13 + .1 * p, w * math.sin(math.pi * min(1, p + .15)) ** .5)
    # the hot heart: a ball wound out of glowing strands
    core.tongue((.16, 0, 0), (-1, 0, 0), (0, 0, 1), .40, .135, 0, 0, (.86, .72), split=False)
    run_back(core, 10, .8, R * .7, .56, .044, 1.1, (1, .7), .17, .23, .05)
    # in front of it: thin licks that wind over the ball
    for j in range(7):
        seed = (.17 + j * GOLD) % 1
        p = (phase + j / 7) % 1
        alive = math.sin(math.pi * p) ** .6
        z = (seed - .5) * .32
        s = 1 if z > 0 else -1
        front.tongue((.17 - .3 * p, 0, z), (-1, 0, -.4 * s), (0, 0, s), .5 * alive, .013 * alive + .003, .7, 1.1, (1, .66) if j % 3 else (.5, .4), max(.02, (p - .7) * 2), .2, seed, .2, -.03, False)
    finish(f"FI_Ball{k}", [(smoke, 2600), (outer, 5200), (middle, 4600), (core, 2600), (front, 3000)], (.25, 0, 0), .95)


def trail(k):
    """What the ball leaves behind: strips that tear into flakes and curls of smoke. Starts at the ball, 1.9 m long."""
    clear()
    phase = (k - 1) / 8
    back, mid, near = Layer(.16, 0, .015), Layer(.04, .4, .012), Layer(-.12, 1, .006)
    for layer, count, length, width, hook, heat, spread, seed0 in ((back, 6, .56, .05, 1.7, (.26, .06), .15, .1), (mid, 11, .62, .052, 1.4, (.78, .36), .12, .4), (near, 8, .36, .015, 1.3, (.72, .3), .13, .7)):
        for j in range(count):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / count) % 1
            x = -.18 - 1.45 * p ** .85
            z = (((j * GOLD * 1.7 + seed0) % 1) - .5) * 2 * spread * (1 + .9 * p) + .1 * p * p
            s = 1 if z > 0 else -1
            thin = (1 - p) ** .7 * min(1, p * 6 + .3)
            layer.tongue((x, (seed - .5) * .1, z), (-1, 0, .22 * s * p + .06), (0, 0, s), length * (.5 + .5 * thin) * (.7 + .6 * seed), width * thin * (.7 + .6 * seed), -.4, hook * (.6 + p), (heat[0] * (1 - .55 * p), heat[1] * (1 - p)), min(.5, p * .7), .22, seed, -x, 0, p < .6)
    finish(f"FI_Trail{k}", [(back, 2200), (mid, 3000), (near, 1200)], (-.1, 0, 0), 1.9)


# ---------------------------------------------------------------- upright fire, for bodies and the floor

def lick(k, name="FI_Lick", lean=0., wide=1., count=8, seed_=0.):
    """A flame half a metre high that clings to what it stands on. Origin at its foot, X the way it may lean."""
    clear()
    phase = (k - 1) / 8
    back, outer, inner, near = Layer(.07, 0, .02), Layer(.03, .3, .018), Layer(-.03, .7, .014), Layer(-.075, 1, .006)
    for layer, n, length, width, hook, heat, spread, seed0 in ((back, count - 3, .62, .056, 1.5, (.22, .04), .13, .2), (outer, count - 1, .72, .066, 1.4, (.82, .22), .1, .5), (inner, count - 2, .46, .046, 1.2, (1, .62), .06, .8), (near, count - 3, .4, .014, 1.4, (.8, .4), .12, .35)):
        for j in range(n):
            seed = (seed0 + seed_ + j * GOLD) % 1
            p = (phase + j / n) % 1
            x = (((j * GOLD * 1.3 + seed0) % 1) - .5) * 2 * spread * wide
            s = 1 if (j + int(seed0 * 10)) % 2 else -1
            alive = math.sin(math.pi * min(1, p + .06)) ** .55
            layer.tongue((x, (seed - .5) * .06, -.02 + .2 * p * p), (lean + .5 * x, 0, 1), (s, 0, 0), length * (.35 + .75 * p) * alive * (.5 + .95 * (seed * 3.7 % 1)), width * alive * (.75 + .5 * seed), -.5, hook * (.7 + .5 * seed), heat, max(0, p - .62) * 1.7, .2, seed, p * .3, 0)
    finish(f"{name}{k}", [(back, 1300), (outer, 2400), (inner, 1400), (near, 900)], (0, 0, 0), .8, .0075)


def wisp(k):
    """A slim lick for arms and shins, blown to one side."""
    lick(k, "FI_Wisp", -.55, .55, 6, .31)


# ---------------------------------------------------------------- moments: each number is the next picture

def fan(layer, count, a0, a1, length, width, hook, heat, moment, seed0, root=(0, 0, 0), start=0., rise=.0, uneven=.6, deep=.5, squash=1., spread=0., lift=0.):
    """Tongues thrown out between two angles (degrees). moment: 0 just thrown .. 1 torn off and burnt out.
    spread: share of the length over which their feet are strewn, so that they stand side by side as a wall of fire.
    lift: how much of the way they take is straight up."""
    for j in range(count):
        seed = (seed0 + j * GOLD) % 1
        a = math.radians(a0 + (a1 - a0) * (j + .5 + uneven * 2 * (seed - .5)) / count)
        d = np.array((math.cos(a), deep * (((j * GOLD * 3.1) % 1) - .5), math.sin(a) * squash))
        s = 1 if math.sin(a) * math.cos(a) + rise >= 0 else -1  # most tips sweep up
        if math.cos(a) < 0: s = -s
        if j % 6 == 5: s = -s
        side = np.array((-math.sin(a) * s, 0, math.cos(a) * s))
        far = length * (.42 + .85 * ((seed * 5.3) % 1))
        let = ease(.35, 1, moment)
        foot = spread * length * ((seed * 11.3) % 1)
        far *= 1 - .45 * foot / length
        r = np.asarray(root, float) + d * (start + foot + far * .5 * let) + np.array((0, 0, rise * moment * moment))
        layer.tongue(r, d + np.array((0, 0, rise * .5 * moment + lift * (.5 + (seed * 2.9) % 1))), side, far * (.75 + .4 * moment), width * (.7 + .75 * ((seed * 8.3) % 1)) * (1 - .85 * moment), -.25, hook * (.35 + .75 * moment) * (.5 + .7 * seed),
                     (max(0, heat[0] - .34 * moment), max(0, heat[1] - .16 * moment)), min(.42, let * .46), .16 + .5 * moment, seed, start, 0, width > .03)


def drips(layer, count, x0, x1, z, moment, seed0):
    """Wet paint that runs off the underside: a thin thread with a drop at its end, which falls as the fire goes."""
    if moment < .1: return
    for j in range(count):
        seed = (seed0 + j * GOLD) % 1
        x = x0 + (x1 - x0) * (j + seed) / count
        long = (.08 + .2 * seed) * (.35 + .9 * min(1, moment * 1.6))
        top = np.array((x, (seed - .5) * .1, z * (.55 + .6 * ((seed * 3.3) % 1)) - .5 * max(0, moment - .45) ** 2))
        r = (.011 + .012 * ((seed * 7.1) % 1)) * (1 - .55 * moment)
        layer.tongue(top - np.array((0, 0, long)), (0, 0, 1), (1, 0, 0), long, r, .1, 0, (.72, .62), 0, .04, seed, 0, 0, False)
        layer.tongue(top - np.array((0, 0, long + r * .8)), (0, 0, 1), (1, 0, 0), r * 3.2, r * 1.5, 0, 0, (.8, .7), 0, 0, seed, 0, 0, False)


def burst(k):
    """The throw: fire bursts from between the hands, a cup of flames forwards and long licks back along the arms."""
    clear()
    m = (0, .22, .48, .74, 1)[k - 1]; g = (.6, .95, 1.1, 1.16, 1.2)[k - 1]
    back, outer, mid, core, near = Layer(.24, 0, .025), Layer(.12, .25, .035), Layer(.02, .5, .03), Layer(-.05, .75, .025), Layer(-.2, 1, .01)
    wet = Layer(.08, .4, .004)
    fan(back, 6, 40, 320, .74 * g, .12, 1.7, (.2, .04), m, .2, rise=.22, spread=.2, lift=.4)
    fan(outer, 10, 25, 335, .95 * g, .115, 1.6, (.8, .24), m, .5, rise=.26, spread=.25, lift=.35)
    fan(outer, 3, 160, 205, 1.1 * g, .085, 1., (.74, .34), m, .9, rise=.1)
    drips(wet, 5, -.34, .3, -.2 * g, m, .27)
    fan(mid, 9, 15, 345, .68 * g, .09, 1.4, (.95, .46), m, .8, rise=.2, spread=.3, lift=.3)
    if k < 4: fan(core, 7, 0, 360, .4 * g, .075, 1., (1, .74), m, .1)
    if k < 3: core.tongue((-.1, 0, 0), (1, 0, 0), (0, 0, 1), .26, .13 * (1.1 - m), 0, 0, (1, .85), split=False)
    fan(near, 7, 95, 265, .42 * g, .024, 1.9, (.9, .5), m, .35, start=.12, rise=.1)
    finish(f"FI_Burst{k}", [(back, 2600), (outer, 4600), (mid, 3400), (core, 1800), (near, 1200), (wet, 500)], (0, 0, 0), 1.2)


def splash(k):
    """The hit: fire goes through the opponent and out of the back, +X, then curls up and tears off."""
    clear()
    m = (0, .16, .36, .58, .8, 1)[k - 1]; g = (.55, .9, 1.08, 1.18, 1.24, 1.28)[k - 1]
    back, outer, mid, core, near = Layer(.3, 0, .025), Layer(.16, .25, .05), Layer(.02, .5, .045), Layer(-.08, .75, .03), Layer(-.24, 1, .01)
    wet = Layer(.1, .4, .004)
    fan(back, 7, -50, 100, .96 * g, .15, 1.9, (.2, .04), m, .3, rise=.42, spread=.45, lift=.6)
    fan(outer, 13, -42, 88, 1.16 * g, .16, 1.8, (.82, .24), m, .6, rise=.42, spread=.5, lift=.7)
    drips(wet, 7, .12, .95, -.22 * g, m, .4)
    fan(mid, 12, -36, 72, .92 * g, .125, 1.6, (.97, .46), m, .15, rise=.34, spread=.5, lift=.6)
    if k < 5: fan(core, 9, -28, 54, .7 * g, .082, 1.2, (1, .74), m, .45, rise=.2, spread=.5, lift=.4)
    fan(near, 8, -46, 80, .62 * g, .036, 1.3, (1, .6), m, .75, start=.16, rise=.3, spread=.4, lift=.5)
    fan(back, 4, 110, 230, .36 * g, .07, 2.2, (.7, .36), m, .1, rise=.3)
    if 1 < k < 6:  # burnt through
        for j in range(5):
            a = math.radians(-34 + 18 * j); r = (.3 + .11 * (j % 3)) * g + .25 * m
            for layer, w in ((outer, .036), (mid, .026)): layer.hole((math.cos(a) * r, 0, math.sin(a) * r + .2 * m * m), (math.cos(a), 0, math.sin(a) + .2), .2, w * (.8 + m))
    finish(f"FI_Splash{k}", [(back, 3200), (outer, 5600), (mid, 4000), (core, 1800), (near, 1600), (wet, 700)], (0, 0, 0), 1.7)


def guard(k):
    """Blocked: the ball is flattened on the guard and its flames run up, down and back round it. X = 0 is the guard, the fire
    comes from -X."""
    clear()
    m = (0, .24, .5, .76, 1)[k - 1]; g = (.6, .95, 1.1, 1.17, 1.2)[k - 1]
    back, outer, mid, core, near = Layer(.2, 0, .04), Layer(.1, .25, .03), Layer(.0, .5, .025), Layer(-.08, .75, .02), Layer(-.18, 1, .01)
    for layer, n, length, width, hook, heat, seed0 in ((back, 3, .56, .075, 2.5, (.2, .04), .2), (outer, 5, .68, .078, 2.3, (.8, .24), .5), (mid, 4, .5, .062, 2.0, (.94, .55), .8), (core, 3, .32, .05, 1.6, (1, .74), .1), (near, 4, .42, .015, 2.2, (.9, .5), .4)):
        if layer is core and k > 3: continue
        for up in (1, -1):
            for j in range(n):
                seed = (seed0 + j * GOLD + .3 * up) % 1
                let = ease(.3, 1, m)
                far = length * g * (.6 + .7 * seed) * (1 if up > 0 else .8)
                slope = (j + .5) / n  # the first ones run flat along the guard, the last ones turn back
                d = np.array((-.02 - 1.5 * slope ** 1.6, .5 * (((j * GOLD * 3.1) % 1) - .5), up))
                root = np.array((-.03 - .04 * slope, 0, up * .03)) + unit(d) * far * .7 * let + np.array((0, 0, .12 * m * m))
                layer.tongue(root, d, (-1, 0, 0), far * (.8 + .3 * m), width * 1.5 * (.7 + .6 * seed) * (1 - .9 * m ** .8), -.1, hook * (.3 + .4 * m), (max(0, heat[0] - .3 * m), max(0, heat[1] - .1 * m)), min(.5, let * .55), .16 + .3 * m, seed, 0, 0, width > .03)
    if k < 3: core.tongue((-.03, 0, -.16 * g), (0, 0, 1), (-1, 0, 0), .32 * g, .06 * (1.2 - m), 0, 0, (1, .85), split=False)
    finish(f"FI_Guard{k}", [(back, 2200), (outer, 3800), (mid, 2800), (core, 1300), (near, 1100)], (0, 0, 0), 1.)


def fade(k):
    """The ball burns out in the air: its flames stand up, let go of it and roll into hooks of smoke, still drifting on."""
    clear()
    m = (.05, .28, .52, .78, 1)[k - 1]
    let = ease(.15, 1, m)
    back, outer, mid, near = Layer(.14, 0, .02), Layer(.06, .3, .018), Layer(-.03, .7, .015), Layer(-.13, 1, .006)
    for layer, n, length, width, hook, heat, seed0 in ((back, 7, .56, .085, 1.9, (.27, .06), .2), (outer, 11, .6, .085, 1.7, (.82, .22), .5), (mid, 9, .42, .066, 1.4, (1, .5), .8), (near, 7, .4, .016, 1.6, (.9, .46), .35)):
        if layer is mid and k == 5: continue
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            x, z = (((j * GOLD * 1.3 + seed0) % 1) - .5) * .36, (((j * GOLD * 2.9 + seed0) % 1) - .5) * .26
            a = math.radians(170 - 75 * ease(0, .5, m) + 30 * (seed - .5) - x * 130 * m)  # first back along the flight, then up
            d = np.array((math.cos(a), (seed - .5) * .5, math.sin(a)))
            s = 1 if x > 0 or j % 4 == 0 else -1
            root = np.array((x * (1 + .9 * let) + .16 * let, 0, z * (1 - .4 * let) + .34 * let * (.5 + seed)))
            layer.tongue(root, d, np.array((s, 0, .2)), length * (.6 + .6 * seed) * (1 + .25 * m), width * (.7 + .6 * seed) * (1 - .85 * m), -.3, hook * (.3 + .9 * m),
                         (max(0, heat[0] - .42 * m), max(0, heat[1] - .15 * m)), min(.55, let * .7), .2, seed, 0, 0, width > .03)
    if k < 3: mid.tongue((.14, 0, 0), (-1, 0, .3 * m), (0, 0, 1), .3, .13 * (1 - 1.6 * m), 0, 0, (1, .7), split=False)
    finish(f"FI_Fade{k}", [(back, 2200), (outer, 3400), (mid, 2200), (near, 900)], (0, 0, 0), .9)


# ---------------------------------------------------------------- along the way of a fist or foot: the head at x = 0, the rest behind it
# The game bends these along the way the limb really took (VfxTrail), so they are modelled dead straight.

def rise(k):
    """What a rising punch leaves: one broad band of flame that winds round its way, wider the further down, a shorter one
    across from it, and tongues that leave their outer sides and climb."""
    clear()
    phase = (k - 1) / 8
    TAU = 2 * math.pi
    back, outer, mid, core, near = Layer(.2, 0, .025), Layer(.09, .3, .028), Layer(0, .55, .022), Layer(-.05, .8, .016), Layer(-.1, 1, .006)
    def wide(s): return .035 + .27 * ease(.05, 1.15, s) + .05 * ease(1.2, 2.1, s)
    def at(s, a, share=1.):
        r = wide(s) * share
        return np.array((-s, math.cos(a) * r * .5, math.sin(a) * r))
    def band(layer, a0, width, heat, share, s0, s1, seed):
        n = 46; pts = []
        for i in range(n + 1):
            t = i / n; s = s0 + (s1 - s0) * t
            a = a0 - TAU * s / 1.7 + phase * TAU
            p = at(s, a, share)
            q = at(s + .01, a - TAU * .01 / 1.7, share)
            d = unit(q - p); out = unit(np.cross(d, (0, 1, 0)))
            w = width * min(1, (t / .16) ** .8 + .02) * max(.02, 1 - t) ** .55 * (.55 + .65 * ease(0, .5, t)) * (1 + .12 * math.sin(s * 11 + seed * 9))
            pts.append((p, w, out, t))
        layer.paths.append((pts, s1 - s0, heat, seed, s0, 0.))
        return pts
    band(back, .45, .15, (.24, .06), 1.1, .12, 2.15, .1)
    band(outer, .12, .135, (.74, .28), 1., .05, 2.1, .4)
    band(mid, 0, .088, (.95, .5), .95, .03, 1.8, .7)
    band(core, -.12, .042, (1, .74), .9, .02, 1.2, .2)
    band(outer, math.pi + .1, .085, (.7, .24), 1., .1, 1.25, .75)
    band(mid, math.pi, .05, (.92, .5), .95, .08, 1.05, .3)
    # tongues off the outside of the bands: near the fist they are dragged behind it, further down they climb
    for layer, n, length, width, hook, heat, seed0 in ((back, 7, .74, .1, 1.5, (.24, .05), .2), (outer, 17, .86, .1, 1.4, (.78, .22), .5), (mid, 11, .62, .07, 1.2, (.95, .46), .85), (near, 6, .36, .014, 1.3, (.86, .42), .35)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1  # it slides down the way while it lives
            s = .25 + 1.75 * p
            alive = math.sin(math.pi * min(1, p * .95 + .08)) ** .6
            side = 1 if j % 2 else -1
            root = np.array((-s, (seed - .5) * .1, side * wide(s) * (.55 + .4 * seed)))
            climb = ease(.35, 1.1, s)
            ahead = np.array((-1 + 1.9 * climb, 0, side * (.42 + .35 * seed)))
            layer.tongue(root, ahead, (0, 0, side), length * alive * (.55 + .75 * (seed * 3.7 % 1)), width * alive * (.7 + .6 * seed), -.3, hook * (.5 + .5 * seed) * (-1 if climb > .5 else 1), heat, max(0, p - .7) * 1.6, .16, seed, s, 0)
    for j in range(4):  # burnt through further down
        p = (phase + j / 4) % 1; s = .9 + 1.1 * p
        for layer, w in ((outer, .035), (mid, .028)): layer.hole((-s, 0, wide(s) * .5 * (1 if j % 2 else -1)), (-1, 0, .3), .2, w * math.sin(math.pi * min(1, p + .1)) ** .5)
    finish(f"FI_Rise{k}", [(back, 2600), (outer, 5600), (mid, 3600), (core, 1500), (near, 1300)], (0, 0, 0), 2.2, .009)


def swirl(k):
    """What a kick leaves: a blade of flame that starts narrow at the foot, its upper edge torn into tongues that stand up and
    lie back. Up is up in the game as well, whichever way the foot goes."""
    clear()
    phase = (k - 1) / 8
    back, outer, mid, core, near = Layer(.12, 0, .022), Layer(.05, .3, .024), Layer(0, .55, .02), Layer(-.04, .8, .014), Layer(-.075, 1, .006)
    for layer, length, width, z, heat, seed in ((back, 2.0, .11, .0, (.24, .06), .1), (outer, 1.9, .098, .015, (.76, .3), .45), (mid, 1.6, .068, .01, (.96, .5), .7), (core, 1.15, .034, 0, (1, .76), .25)):
        n = 40; pts = []
        for i in range(n + 1):
            t = i / n; s = .02 + length * t
            p = np.array((-s, 0, z + .035 * math.sin(s * 5.5 - phase * 2 * math.pi + seed * 4) * ease(.1, .8, s)))
            w = width * min(1, (t / .24) ** .75 + .05) * max(.01, 1 - t) ** .8
            pts.append((p, w, np.array((0, 0, 1.)), t))
        layer.paths.append((pts, length, heat, seed, 0, 0.))
    for layer, n, length, width, hook, heat, seed0 in ((back, 6, .46, .066, 1.4, (.24, .05), .2), (outer, 12, .54, .07, 1.35, (.8, .24), .5), (mid, 8, .4, .05, 1.2, (.96, .48), .85), (near, 7, .36, .014, 1.3, (.9, .42), .35)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1
            s = .1 + 1.6 * p
            alive = math.sin(math.pi * min(1, p * .95 + .1)) ** .6
            up = 1 if j % 4 != 3 else -.7  # most stand up, a few hang under the edge
            root = np.array((-s, (seed - .5) * .06, up * .035))
            layer.tongue(root, (-1, 0, up * (.42 + .5 * ease(0, 1.2, s))), (0, 0, 1), length * alive * (.55 + .75 * (seed * 3.7 % 1)), width * alive * (.7 + .6 * seed), -.3 * up, hook * (.5 + .5 * seed), heat, max(0, p - .7) * 1.6, .18, seed, s, 0)
    finish(f"FI_Swirl{k}", [(back, 2200), (outer, 4800), (mid, 3200), (core, 1200), (near, 1200)], (0, 0, 0), 2.0, .009)


def limb(k):
    """Fire on the forearm or shin: licks that wind round it from the wrist back and leave it. The hand stays free: x = 0 is
    the knuckles, the fire begins at -0.15."""
    clear()
    phase = (k - 1) / 8
    outer, mid, near = Layer(.05, .25, .014), Layer(.0, .6, .012), Layer(-.02, 1, .005)
    for layer, n, length, width, hook, heat, r, seed0 in ((outer, 9, .4, .044, 1.4, (.78, .22), .07, .3), (mid, 7, .3, .03, 1.2, (1, .5), .066, .7), (near, 5, .28, .011, 1.2, (.98, .5), .074, .1)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1
            a = 2 * math.pi * (j * GOLD * 2 % 1) + 1.6 * p
            alive = math.sin(math.pi * min(1, p + .08)) ** .6
            radial = np.array((0, math.cos(a) * .8, math.sin(a)))
            if layer is not near and radial[1] < -.35: radial[1] *= -1  # the broad ones keep behind the arm
            s = 1 if radial[2] > 0 else -1
            root = np.array((-.15 - .24 * p, 0, 0)) + radial * r
            layer.tongue(root, np.array((-1, 0, 0)) + radial * (.35 + .5 * p), (0, radial[1] * .3, s), length * alive * (.6 + .6 * seed), width * alive * (.75 + .5 * seed), -.3, hook, heat, max(0, p - .65) * 1.8, .2, seed, .2 * p, 0, width > .02)
    finish(f"FI_Limb{k}", [(outer, 2200), (mid, 1500), (near, 700)], (0, 0, 0), .75)


def foot(k):
    """Where the fighter leaves the floor: flames that are swept back along it, long and low behind the fighter and short in
    front, and go out as they rise. Origin on the floor."""
    clear()
    m = (0, .24, .5, .76, 1)[k - 1]; g = (.85, 1.02, 1.14, 1.22, 1.26)[k - 1]
    back, outer, mid, near = Layer(.16, 0, .025), Layer(.06, .3, .026), Layer(-.03, .6, .022), Layer(-.1, 1, .007)
    for layer, n, length, width, hook, heat, seed0 in ((back, 4, .74, .08, 1.7, (.22, .05), .2), (outer, 7, .8, .082, 1.6, (.82, .24), .5), (mid, 5, .56, .062, 1.3, (1, .55), .8), (near, 4, .5, .015, 1.5, (.95, .5), .35)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            u = j / (n - 1)  # 0 furthest back, 1 in front
            let = ease(.3, 1, m)
            far = length * g * (.6 + .6 * (seed * 3.7 % 1)) * (1 - .55 * u)
            a = math.radians(168 - 118 * u ** 1.3 - 14 * m)
            d = np.array((math.cos(a), .4 * (seed - .5), math.sin(a)))
            root = np.array((.16 - .42 * (1 - u) * (.35 + .65 * seed), (seed - .5) * .12, .03)) + unit(d) * far * .5 * let + np.array((0, 0, .2 * m * m))
            layer.tongue(root, d, (0, 0, 1) if u < .75 else (-1, 0, .3), far, width * (.7 + .6 * seed) * (1 - .85 * m), -.25, hook * (.5 + .4 * m), (max(0, heat[0] - .3 * m), max(0, heat[1] - .14 * m)), min(.5, let * .55), .2, seed, 0, 0, width > .03)
    finish(f"FI_Foot{k}", [(back, 1500), (outer, 2800), (mid, 1800), (near, 700)], (0, 0, 0), 1.)


def storm(k):
    """The fire that a super calls up: it stands behind the fighter, 2.4 m high, higher at both sides than in the middle, where
    the head is. Hot at the floor, smoke and dark red at the top. Origin on the floor."""
    clear()
    phase = (k - 1) / 8
    back, outer, mid, core, near = Layer(.24, 0, .03), Layer(.1, .3, .035), Layer(0, .55, .028), Layer(-.05, .8, .02), Layer(-.12, 1, .007)
    for layer, n, length, width, hook, heat, reach, seed0 in ((back, 8, 1.15, .17, 1.4, (.22, .04), 1.35, .2), (outer, 16, 1.15, .15, 1.35, (.84, .2), 1.15, .5), (mid, 11, .82, .11, 1.2, (.98, .42), .8, .85), (near, 8, .62, .022, 1.4, (.9, .4), 1.2, .35)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1
            side = 1 if j % 2 else -1
            out = .05 + .56 * ((seed * 4.3) % 1)  # metres to the side
            x = side * out * (1 - .3 * p)
            alive = math.sin(math.pi * min(1, p * .95 + .08)) ** .55
            up = reach * p ** 1.15 * (.55 + .7 * out)
            layer.tongue((x, (seed - .5) * .16, .02 + up), (side * (.34 - .5 * p), 0, 1), (side, 0, 0), length * alive * (.7 + .75 * (seed * 3.7 % 1)), width * alive * (.8 + .6 * seed), -.35, hook * (.5 + .6 * seed), (heat[0] * (1 - .35 * p), heat[1] * (1 - .4 * p)), .06 + max(0, p - .5) * 1.1, .2, seed, up, 0)
    for layer, n, length, width, heat, seed0 in ((outer, 8, .62, .1, (.9, .3), .1), (mid, 6, .44, .075, (1, .62), .6), (core, 5, .3, .05, (1, .8), .3)):  # its foot spreads over the floor
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1
            side = 1 if j % 2 else -1
            alive = math.sin(math.pi * min(1, p + .06)) ** .6
            layer.tongue((side * (.12 + .5 * p), (seed - .5) * .2, .03), (side * (.9 - .5 * p), 0, .55 + .5 * seed), (0, 0, 1), length * alive * (.7 + .6 * seed), width * alive, -.2, 1.3, heat, max(0, p - .7) * 1.6, .16, seed, p * .4, 0)
    for j in range(4):  # burnt through
        p = (phase + j / 4) % 1; side = 1 if j % 2 else -1
        for layer, w in ((outer, .05), (mid, .04)): layer.hole((side * (.3 + .12 * (j // 2)), 0, .5 + 1.1 * p), (.1 * side, 0, 1), .3, w * math.sin(math.pi * min(1, p + .1)) ** .5)
    finish(f"FI_Storm{k}", [(back, 2800), (outer, 6000), (mid, 4000), (core, 900), (near, 1300)], (0, 0, 0), 2.6, .0115)


def fire_floor():
    """Flat things: a scorch mark, a pool of firelight, and the flakes that fly as embers."""
    clear()
    for name, seed0, heat, size, n in (("FI_Scorch1", .1, (.16, .02), .2, 11), ("FI_Scorch2", .6, (.18, .02), .2, 13), ("FI_Pool1", .3, (.62, .2), .34, 15), ("FI_Pool2", .8, (.62, .2), .34, 14)):
        l = Layer(0, 0, .03)
        fan(l, n, 0, 360, size * 1.6, size * .28, 1.4, heat, .1, seed0, start=size * .1, uneven=.45, deep=0)
        l.tongue((-size * .6, 0, 0), (1, 0, .1), (0, 0, 1), size * 1.3, size * .42, .1, 0, heat, split=False)
        for j in range(9):
            a = j * 2.4; r = size * (1.1 + .9 * ((j * GOLD) % 1))
            l.tongue((math.cos(a) * r, 0, math.sin(a) * r), (math.cos(a), 0, math.sin(a)), (0, 0, 1), size * .3, size * .09, .2, 0, heat, split=False, seed=(j * GOLD) % 1)
        ob = l.build(.008, 900, (0, 0, 0), size * 2.4)
        co = np.array([v.co for v in ob.data.vertices])
        flat = np.stack([co[:, 0], co[:, 2] * .55, np.maximum(0, -co[:, 1]) * .12], 1)  # laid down, seen at a low angle
        ob.data.vertices.foreach_set("co", flat.astype(np.float32).ravel()); ob.data.update()
        export(join([ob], name), name)
    for i, (length, width, hook) in enumerate(((.5, .09, 1.6), (.62, .055, -1.1), (.34, .12, .7)), 1):  # half a metre: the particles scale them
        l = Layer(0, .5, .02)
        l.tongue((-length * .5, 0, 0), (1, 0, 0), (0, 0, 1), length, width, .3, hook, (.95, .4), split=i == 1, seed=i * .3)
        ob = l.build(.012, 110, (0, 0, 0), 1)
        export(join([ob], f"FI_Flake{i}"), f"FI_Flake{i}")


# ---------------------------------------------------------------- textures

def fire_textures(size=1024):
    """T_FirePaint: R paint height laid by hundreds of bristled strokes along u, G torn blotches and splatter (ranked), B
    hatching drawn across the flow. T_FireNormal: the slope of the paint, for the light on it. Both tile."""
    rng = np.random.default_rng(5)
    height = np.zeros((size, size), np.float32)
    for n in range(760):  # each stroke lies on top of the ones before it
        big = n < 260
        L = rng.uniform(260, 620) if big else rng.uniform(90, 380)
        W = rng.uniform(20, 52) if big else rng.uniform(5, 22)
        cy, cx, tilt, bow = rng.uniform(0, size), rng.uniform(0, size), rng.normal(0, .035), rng.uniform(-26, 26)
        m, w = int(L / 2) + 2, int(W + abs(bow) + abs(tilt) * L / 2) + 3
        x = np.arange(-m, m + 1); y = np.arange(-w, w + 1)
        X, Y = np.meshgrid(x, y)
        u = X / (L / 2)
        v = (Y - tilt * X - bow * (u * u - .4)) / W
        hairs = np.interp(v, np.linspace(-1.1, 1.1, max(9, int(W * .8))), rng.uniform(.25, 1, max(9, int(W * .8))))
        run_out = np.interp(v, np.linspace(-1.1, 1.1, max(9, int(W * .7))), rng.uniform(.35, 1, max(9, int(W * .7))))  # each hair runs dry at its own length
        cover = (np.abs(v) < 1) & (u < run_out * 1.02) & (u > -1 + .14 * hairs)
        rim = np.exp(-((np.abs(v) - .9) / .1) ** 2) * .34  # paint squeezed out at the sides
        h = .16 + .5 * hairs * (1 - .55 * np.clip(u, 0, 1)) + rim + .22 * n / 760
        iy, ix = (np.arange(-w, w + 1) + int(cy)) % size, (np.arange(-m, m + 1) + int(cx)) % size
        sub = np.ix_(iy, ix)
        old = height[sub]
        height[sub] = np.where(cover, old * .22 + h * .78, old)
    lo, hi = np.percentile(height, (1, 99)); height = np.clip((height - lo) / (hi - lo), 0, 1)

    fy, fx = np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size, indexing="ij")
    f = np.hypot(fx * 1.7, fy) + 1e-6
    def shaped(c):
        n = np.real(np.fft.ifft2(np.fft.fft2(rng.normal(size=(size, size))) * np.exp(-(f / c) ** 2) * (f > .5))); return n / n.std()
    blotch = shaped(8) + .55 * shaped(24) + .3 * shaped(80)
    yy, xx = np.arange(size), np.arange(size)
    def spots(field, count, big, value):
        for _ in range(count):
            cy, cx = rng.integers(0, size, 2); r = 1.3 + big * rng.random() ** 6
            m = int(r * 1.6 + 3); iy, ix = np.arange(cy - m, cy + m + 1), np.arange(cx - m, cx + m + 1)
            a = np.arctan2(*np.meshgrid(iy - cy, ix - cx, indexing="ij")); d = np.hypot(*np.meshgrid(iy - cy, ix - cx, indexing="ij"))
            edge = r * (1 + .2 * np.sin(a * (2 + cx % 3) + cx) + .1 * np.sin(a * (4 + cy % 5) + cy))
            sub = np.ix_(iy % size, ix % size)
            field[sub] = np.where(d < edge, value, field[sub])
    spots(blotch, 900, 15, -2.6); spots(blotch, 500, 10, 2.6)
    rank = np.empty(size * size, np.float32); rank[np.argsort(blotch, axis=None, kind="stable")] = np.linspace(0, 1, size * size); blotch = rank.reshape(size, size)

    hatch = np.zeros((size, size), np.float32)
    for n in range(1500):  # short pen strokes, slanted across the flow
        L, W = rng.uniform(30, 95), rng.uniform(1.4, 3.4)
        cy, cx = rng.uniform(0, size, 2); slope = math.radians(rng.normal(62, 7))
        m = int(L / 2) + 4
        X, Y = np.meshgrid(np.arange(-m, m + 1), np.arange(-m, m + 1))
        a = X * math.cos(slope) + Y * math.sin(slope); b = -X * math.sin(slope) + Y * math.cos(slope) + 4 * (a / L) ** 2
        t = np.clip(a / L + .5, 0, 1)
        ink = np.clip((W * np.sin(math.pi * np.clip(t, .02, .98)) ** .6 - np.abs(b)) + .5, 0, 1) * (np.abs(a) < L / 2)
        sub = np.ix_((np.arange(-m, m + 1) + int(cy)) % size, (np.arange(-m, m + 1) + int(cx)) % size)
        hatch[sub] = np.maximum(hatch[sub], ink)

    def soft(a, r):
        return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-(np.hypot(fx, fy) / r) ** 2)))
    s = soft(height, 260) * 5.5 + soft(height, 60) * 5
    nx, ny = (np.roll(s, 1, 1) - np.roll(s, -1, 1)) * .5, (np.roll(s, 1, 0) - np.roll(s, -1, 0)) * .5
    ln = np.sqrt(nx * nx + ny * ny + 1)

    def save(name, r, g, b):
        img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
        img.colorspace_settings.name = "Non-Color"
        px = np.ones((size, size, 4), np.float32); px[..., 0], px[..., 1], px[..., 2] = r, g, b
        img.pixels.foreach_set(px.ravel())
        img.filepath_raw = os.path.join(di.TEX_DIR, name + ".png"); img.file_format = "PNG"; img.save()
    save("T_FirePaint", height, blotch, hatch)
    save("T_FireNormal", nx / ln * .5 + .5, ny / ln * .5 + .5, 1 / ln * .5 + .5)


DRAWINGS = {"ball": 8, "trail": 8, "lick": 8, "wisp": 8, "burst": 5, "splash": 6, "guard": 5, "fade": 5, "rise": 8, "swirl": 8, "limb": 8, "foot": 5, "storm": 8}


def build(part):
    name = part[5:]
    if name in ("floor", "textures"): return globals()[part]()
    shape = name.rstrip("0123456789")
    for k in ([int(name[len(shape):])] if name != shape else range(1, DRAWINGS[shape] + 1)): globals()[shape](k)


if __name__ == "__main__": run([f"fire_{n}" for n in (*DRAWINGS, "floor", "textures")] if PARTS == ["all"] else PARTS, build)
