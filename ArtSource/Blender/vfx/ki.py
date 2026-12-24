"""Builds the ki kit: Kaito's ki as sculpted, spinning paint. Same layers, axes and UV sets as fire.py, whose textures it uses.

    blender -b --factory-startup -P ki.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: ki_ball1..8, ki_trail1..8, ki_gather1..8 (loops: drawing 8 leads back into drawing 1), ki_burst1..5, ki_splash1..6,
ki_guard1..5, ki_fade1..5 (successive moments), ki_rise1..8, ki_swirl1..8, ki_limb1..8 (loops, bent along the way of a fist or
foot by the game), ki_foot1..5 (moments), ki_storm1..8, ki_wisp1..8 (loops), ki_floor. A name without a number builds all its drawings.

Where fire licks upwards and tears, ki turns: bands wound round a bright ball, ribbons that run off it like the thread of a
screw, and waves that roll over into a curl, with fingers on the crest and drops thrown off it. In a loop everything goes
round the axis of flight once.
"""
import math, os, sys
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from drive_impact import clear, join, export, run, PARTS
from fire import Layer, finish, unit, ease, GOLD

TURN = 2 * math.pi
R = .19
DEEP = .66  # round shapes are a little flat in depth, like everything in the kit


def stroke(layer, P, W, heat, seed=0., start=0., out=None):
    """A brush stroke along the points P with the half widths W. heat: at its start and its end. out: the way across it."""
    P = np.asarray(P, float); W = np.broadcast_to(np.asarray(W, float), (len(P),))
    T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-9
    length = float(np.linalg.norm(np.diff(P, axis=0), axis=1).sum())
    O = np.cross((0, 1, 0), T) if out is None else np.cross(np.asarray(out, float), T)
    O /= np.linalg.norm(O, axis=1, keepdims=True) + 1e-9
    n = len(P) - 1
    layer.paths.append(([(P[i], float(W[i]), O[i], i / n) for i in range(n + 1)], length, heat, seed, start, 0.))


def brush(t, width, tip=1.1, foot=.12):
    """Half widths of a loaded stroke: round where it is set down, drawn out to a point."""
    t = np.asarray(t, float)
    return np.maximum(.0001, width * np.minimum(1, (t / foot) ** .6 if foot > 0 else 1) * np.maximum(0, 1 - t) ** tip * (1 + .35 * np.sin(math.pi * np.minimum(1, t * 1.3))))


def drop(layer, at, r, ahead=(0, 0, 1), stretch=2.2, heat=.7, seed=0.):
    """A round drop with a short tail behind it."""
    at, d = np.asarray(at, float), unit(ahead)
    t = np.linspace(0, 1, 5)
    stroke(layer, at - d * r * stretch * t[:, None], np.maximum(.001, r * (1 - t) ** .8), (heat, heat), seed)


def wave(layer, root, ahead, side, length, width, curl, heat, seed=0., cut=0., fingers=0, bend=.3, drops=None, start=0.):
    """A wave: it runs ahead, rises and rolls over towards side. curl: how far the crest turns in on itself, radians.
    cut: share of its foot that has let go."""
    ahead = unit(ahead); side = np.asarray(side, float); side = unit(side - ahead * side.dot(ahead))
    n = 34
    p, pts, dirs = np.asarray(root, float).copy(), [], []
    for i in range(n + 1):
        t = i / n
        turn = -bend * math.sin(math.pi * min(1, t * 1.6)) + curl * max(0, (t - .28) / .72) ** 1.7
        d = ahead * math.cos(turn) + side * math.sin(turn)
        if i: p = p + d * length / n * (1.3 - .75 * t)
        pts.append(p.copy()); dirs.append(d)
    pts, dirs = np.array(pts), np.array(dirs)
    t = np.linspace(0, 1, n + 1)
    left = np.clip((t - cut) / (1 - cut + 1e-6), 0, 1)
    W = width * np.minimum(1, (left / (.1 if cut <= 0 else .5)) ** .7) * (1 - t) ** 1.25 * (1 + .45 * np.sin(math.pi * np.minimum(1, t * 1.7)))
    W[t < cut] = .0001
    stroke(layer, pts, np.maximum(W, .0001), heat, seed, start)
    outer = -(side[None] * np.sum(dirs * ahead, 1)[:, None] - ahead[None] * np.sum(dirs * side, 1)[:, None])  # the back of the crest
    for f in range(fingers):  # foam: short claws on the back of the crest that lean the way it rolls
        i = int(n * (.46 + .36 * f / max(1, fingers - 1)))
        if t[i] < cut + .1: continue
        q = pts[i] + outer[i] * W[i] * .5
        s = np.linspace(0, 1, 9)
        far = length * (.15 - .025 * f)
        arc = np.array([q + (dirs[i] * math.sin(.5 + 1.5 * a) * a + outer[i] * math.cos(.5 + 1.5 * a) * a) * far for a in s])
        stroke(layer, arc, np.maximum(.0005, W[i] * .42 * (1 - s) ** .9), heat, (seed + .3 * f) % 1, start)
    if drops:
        count, reach, r = drops
        for j in range(count):
            k = (seed * 7 + j * GOLD) % 1
            i = int(n * (.5 + .4 * k))
            v = unit(dirs[i] * .6 + outer[i])
            drop(layer, pts[i] + v * (W[i] + reach * (.35 + .8 * k)), r * (.5 + .8 * ((k * 5.3) % 1)), v, 2.4, heat[1], k)
    return pts


def round_ball(theta, azimuth, r):
    """On the ball: theta from the nose (+X) to its back, azimuth round the axis of flight."""
    theta, azimuth = np.asarray(theta, float), np.asarray(azimuth, float)
    return np.stack([np.cos(theta) * r, np.sin(theta) * np.cos(azimuth) * r * DEEP, np.sin(theta) * np.sin(azimuth) * r], -1)


def solid(layer, at, r, heat):
    at = np.asarray(at, float)
    stroke(layer, [at + (r * .12, 0, 0), at, at - (r * .12, 0, 0)], r, (heat, heat))


# ---------------------------------------------------------------- the ball: flies towards +X and spins round that axis

def wound(bands, light, phase, size=1., twist=2.6, off=.36):
    """Bands of paint from the nose round the ball and off its back."""
    r = R * size
    for layer, j, wide, heat, lead in ((bands, 0, .05, (.6, .4), 0.), (bands, 1, .043, (.42, .22), .15), (bands, 2, .036, (.66, .44), -.1), (light, .5, .013, (.86, .8), 0.), (light, 1.55, .012, (.3, .16), .1)):
        t = np.linspace(0, 1, 40)
        on = np.minimum(1, t / .72)
        theta = math.radians(16) + math.radians(128) * on
        az = phase + (j + lead) * TURN / 3 + twist * t * 1.25
        P = round_ball(theta, az, r * (1.0 if layer is bands else 1.1))
        free = np.maximum(0, (t - .72) / .28)  # then it runs straight back, still turning
        away = np.stack([-free * off * (.45 + .45 * (j % 1.3)), np.cos(az) * free * .02, np.sin(az) * free * .03], -1)
        P = P + away * size
        W = wide * size * np.minimum(1, (t / .2) ** .8 + .15) * np.where(t < .72, 1, np.maximum(.02, 1 - free) ** .9)
        stroke(layer, P, W, heat, (j * GOLD + .2) % 1, 0, P / np.linalg.norm(P, axis=1, keepdims=True))


def ball(k):
    clear()
    phase = (k - 1) / 8 * TURN
    ink, shell, bands, light, crest = Layer(.12, 0, .02), Layer(0, .3, .02), Layer(0, .6, .008), Layer(0, .9, .004), Layer(.03, .45, .012)
    solid(ink, (-.03, 0, 0), R * 1.1, .12)
    solid(shell, (0, 0, 0), R * .97, .97)
    wound(bands, light, phase)
    # waves that roll off the rim, one after the other as it turns
    for j, (length, wide, curl, heat) in enumerate(((.8, .05, 4.2, (.5, .72)), (.42, .03, 4.6, (.42, .66)), (.6, .038, 4.4, (.34, .58)))):
        a = phase + j * TURN / 3 + .5
        rad = np.array((0, math.cos(a) * .7, math.sin(a)))
        along = np.array((0, -math.sin(a) * .7, math.cos(a)))  # it is flung off the turning ball, not dragged behind it
        ahead = along * .95 + rad * .2 - np.array((.62, 0, 0))
        root = np.array((.02, 0, 0)) + rad * R * .9 - along * .08
        wave(crest, root, ahead, rad, length, wide, curl, heat, (.2 + j * GOLD) % 1, 0, 1, .1, (2, .07, .014))
        wave(ink, root - rad * .01, ahead - rad * .05, rad, length * 1.08, wide * 1.4, curl * .92, (.12, .08), (.5 + j * GOLD) % 1, 0, 0, .1)
    # thin sickles that circle it
    for j in range(3):
        a = phase * 1. + j * TURN / 3 + 1.4
        t = np.linspace(0, 1, 16)
        th = math.radians(62 + 26 * j) + .5 * (t - .5)
        P = round_ball(th, a + 1.5 * t, R * (1.34 + .06 * j))
        stroke(light, P, np.maximum(.0005, .0135 * np.sin(math.pi * t) ** .7), (.98, .7) if j != 1 else (.6, .45), j * .3, 0, P)
    finish(f"KI_Ball{k}", [(ink, 2200), (shell, 900), (bands, 4600), (light, 2600), (crest, 4200)], (.2, 0, 0), .95)


def trail(k):
    """Ribbons that run off the ball like the thread of a screw, then break into drops. 1.9 m long."""
    clear()
    phase = (k - 1) / 8
    back, mid, near = Layer(.14, 0, .012), Layer(.05, .45, .008), Layer(-.02, 1, .004)
    def thread(x, j, r):
        a = phase * TURN + j + (x + .1) * -TURN / .82
        return np.stack([x, np.cos(a) * r * .6, np.sin(a) * r], -1)
    for layer, count, length, width, heat, seed0, wide in ((back, 4, .62, .05, (.16, .08), .1, 1.1), (mid, 6, .6, .044, (.62, .4), .4, 1.), (near, 5, .5, .015, (.95, .66), .7, 1.05)):
        for j in range(count):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / count) % 1
            x0 = -.12 - 1.2 * p
            alive = min(1, p * 5 + .35) * (1 - p) ** .75
            long = length * (.55 + .7 * seed) * (.45 + .55 * alive)
            t = np.linspace(0, 1, 26)
            x = x0 - long * t
            r = (.1 + .1 * p + .05 * t) * wide
            P = thread(x, j * TURN * GOLD, r)
            stroke(layer, P, brush(t, width * alive, .8, .3 + .3 * p) + .0006, (heat[0] * (1 - .35 * p), heat[1] * (1 - .4 * p)), seed, .3 - x0)
            if layer is mid:  # its end rolls over
                e, d = P[-6], P[-6] - P[-9]
                rad = unit((0, P[-6][1], P[-6][2]))
                wave(layer, P[-14], d, rad, long * .55, width * alive * .75, 3.4, (heat[1] * (1 - .3 * p), heat[1]), (seed + .5) % 1, 0, 1 if p < .6 else 0, .0, (2, .08 + .12 * p, .016 * (1 - .5 * p)))
    for j in range(7):  # drops that have come loose
        p = (phase + j / 7) % 1; seed = (j * GOLD + .3) % 1
        x = -.6 - 1.2 * p
        at = thread(np.array([x]), j * 2.1, .13 + .14 * p)[0] - np.array((0, 0, .12 * p * p))
        drop(mid if j % 3 else back, at, .024 * math.sin(math.pi * min(1, p * .9 + .1)) * (.6 + .7 * seed) + .001, (1, 0, .3 * (seed - .5)), 3, .62 if j % 2 else .84, seed)
    finish(f"KI_Trail{k}", [(back, 1700), (mid, 4200), (near, 1200)], (-.1, 0, 0), 1.9)


def gather(k):
    """Energy drawn in between the palms: strokes that spiral inwards round a small ball, tilted away from the eye."""
    clear()
    phase = (k - 1) / 8
    back, mid, near, core, bands = Layer(.1, 0, .012), Layer(.03, .45, .01), Layer(-.03, 1, .004), Layer(0, .7, .015), Layer(0, .6, .006)
    lean = math.radians(28)
    def spiral(s, a0):
        """s: 0 far out .. 1 at the ball"""
        r = .43 * (1 - s) ** 1.25 + .1
        a = a0 + 3.9 * s
        u, v = np.cos(a) * r, np.sin(a) * r * .86
        return np.stack([u, v * math.sin(lean) + np.sin(a) * .02, v * math.cos(lean) + u * .12], -1)
    for layer, count, width, heat, seed0 in ((back, 3, .046, (.08, .16), .2), (mid, 4, .042, (.42, .66), .55), (near, 4, .013, (.7, .98), .85)):
        for j in range(count):
            p = (phase + j / count) % 1
            seed = (seed0 + j * GOLD) % 1
            t = np.linspace(0, 1, 26)
            s = np.clip(p * 1.25 - .32 + (.46 - .1 * p) * t, 0, 1)  # the whole stroke is pulled in
            P = spiral(s, j * TURN * GOLD + seed0 * 3)
            alive = math.sin(math.pi * min(1, .12 + p * .84)) ** .7
            stroke(layer, P, brush(1 - t, width * alive, .95, .3) + .0005, heat, seed)
    for j in range(5):
        p = (phase + j / 5) % 1
        at = spiral(np.array([p * .8]), j * 2.6)[0]
        drop(mid, at, .017 * math.sin(math.pi * min(1, p + .1)) + .001, at * -1, 2.6, .8, j * .2)
    solid(core, (0, 0, 0), .098, .98)
    a = phase * TURN
    for j in range(3):
        t = np.linspace(0, 1, 24)
        P = round_ball(math.radians(25) + math.radians(130) * t, a + j * TURN / 3 + 2.8 * t, .102)
        stroke(bands, P, .02 * np.sin(math.pi * (t * .9 + .05)) ** .5, (.62, .4) if j else (.4, .24), j * .3, 0, P)
    finish(f"KI_Gather{k}", [(back, 1300), (mid, 2600), (near, 1100), (core, 400), (bands, 1500)], (0, 0, 0), .6)


# ---------------------------------------------------------------- moments: each number is the next picture

def burst(k):
    """The launch: a ring of waves opens round the way of flight, turning, and two ribbons are dragged back under the arms."""
    clear()
    m = (0, .24, .5, .76, 1)[k - 1]; g = (.66, .9, 1.05, 1.15, 1.2)[k - 1]
    let = ease(.25, 1, m)
    back, mid, near, core = Layer(.2, 0, .02), Layer(.06, .45, .014), Layer(-.02, 1, .005), Layer(.02, .7, .02)
    for layer, count, r0, arc, width, heat, seed0 in ((back, 4, .37, 2.0, .06, (.14, .07), .15), (mid, 4, .36, 1.9, .05, (.66, .42), .3), (near, 4, .38, 1.5, .013, (.98, .7), .6)):
        for j in range(count):
            seed = (seed0 + j * GOLD) % 1
            a0 = j * TURN / count + seed0 * 4 + 1.1 * m
            t = np.linspace(0, 1, 26)
            a = a0 + arc * (.7 + .5 * seed) * t
            r = r0 * g * (.72 + .5 * t + .3 * m * t) * (.85 + .35 * seed)
            x = .08 + .3 * m - .24 * g * t ** 1.5 + .42 * np.cos(a) * r
            P = np.stack([x, np.cos(a) * r * -.6, np.sin(a) * r * .95], -1)
            cut = .55 * let
            tt = np.clip((t - cut) / (1 - cut), 0, 1)
            W = np.where(t < cut, .0001, brush(tt, width * g * (1 - .6 * m) * (.75 + .5 * seed), .85, .25))
            stroke(layer, P, W, (heat[0], heat[1]), seed)
            if layer is mid and count == 4 and k > 1 and P[-9][2] > -.1:
                rad = unit((0, P[-9][1], P[-9][2]))
                wave(mid, P[-9], P[-9] - P[-11], rad + np.array((-.6, 0, 0)), .3 * g, width * .5 * (1 - .7 * m), 3.3, (heat[1], .66), seed, 0, 1, 0, (2, .07 + .2 * m, .017 * (1 - .4 * m)))
    for j, z in enumerate((-.06, -.17, .05)):  # dragged back
        t = np.linspace(0, 1, 24)
        long = (.62, .5, .36)[j] * g
        a = t * 6.5 + j * 2 + 1.2 * m
        P = np.stack([-.05 - .22 * let - long * t, .08 + .03 * np.cos(a), z + .05 * np.sin(a) * (.4 + t)], -1)
        stroke(mid if j != 2 else back, P, brush(t, (.034, .026, .03)[j] * (1 - .8 * m), .9, .3) + .0005, (.62, .36) if j != 2 else (.14, .08), .3 * j)
    if k < 4: solid(core, (.06 + .1 * m, 0, 0), .12 * (1 - 1.2 * m) + .01, .98)
    finish(f"KI_Burst{k}", [(back, 2200), (mid, 4600), (near, 1300), (core, 400)], (0, 0, 0), 1.)


def splash(k):
    """The hit: a breaker goes through the opponent and rolls over behind their back, +X, throwing drops ahead."""
    clear()
    m = (0, .18, .38, .6, .82, 1)[k - 1]; g = (.5, .84, 1.02, 1.12, 1.18, 1.22)[k - 1]
    let = ease(.3, 1, m)
    back, outer, mid, near = Layer(.26, 0, .02), Layer(.12, .3, .016), Layer(.0, .6, .014), Layer(-.12, 1, .005)
    # angle it leaves at, length, width, curl (positive rolls up and back over)
    for i, (a, length, width, curl, seed) in enumerate(((24, 1.95, .15, 4.7, .45), (74, .9, .07, 4.3, .1), (-12, 1.3, .085, -4.2, .8))):
        d = np.array((math.cos(math.radians(a)), .12 * (seed - .5), math.sin(math.radians(a))))
        s = np.array((-d[2], 0, d[0]))
        root = d * (.02 + .34 * let * length) + np.array((0, 0, .1 * m * m))
        thin = (1 - .55 * m ** 1.3); far = length * g
        side = s if curl > 0 else -s
        c = abs(curl) * (.55 + .45 * ease(0, .5, m)) + .5 * m
        cut = min(.5, let * .55)
        wave(back, root * .94, d, side, far * 1.12, width * 1.3 * thin, c * .9, (.15, .07), seed, cut, 0, .35)
        wave(outer, root, d, side, far, width * thin, c, (.44, .4), (seed + .2) % 1, cut, 3 if i == 0 else 1, .35, (4 if i == 0 else 2, .1 + .42 * m, .03 * (1 - .5 * m)))
        wave(mid, root + side * width * .28, d, side, far * .88, width * .5 * thin, c * 1.02, (.86, .66), (seed + .4) % 1, cut, 0, .35)
        wave(near, root + side * width * .62, d, side, far * .8, width * .15 * thin, c * 1.05, (1, .9), (seed + .6) % 1, cut, 0, .35)
    if k < 5:  # it still turns where it came in
        t = np.linspace(0, 1, 34)
        for j in range(3):
            a = j * TURN / 3 + 2.4 * m + 3.4 * t
            r = (.07 + .3 * t) * g
            P = np.stack([.1 + np.cos(a) * r * .8, np.sin(a) * .05, np.sin(a) * r], -1)
            cut = .8 * m
            W = np.where(t < cut, .0001, brush(np.clip((t - cut) / (1 - cut), 0, 1), .04 * (1 - .6 * m), .8, .2))
            stroke((mid, outer, near)[j], P, W * (1 if j < 2 else .4), ((.98, .7), (.5, .4), (1, .9))[j], j * .3)
    finish(f"KI_Splash{k}", [(back, 2600), (outer, 5200), (mid, 2600), (near, 1300)], (0, 0, 0), 1.7)


def guard(k):
    """Blocked: the ball is pressed flat and runs out in a turning ring along the guard, its rim rolling back. X = 0 is the guard,
    the ki comes from -X."""
    clear()
    m = (0, .24, .5, .76, 1)[k - 1]; g = (.42, .8, 1.02, 1.15, 1.22)[k - 1]
    let = ease(.2, 1, m)
    back, mid, near, core = Layer(.12, 0, .016), Layer(.03, .45, .012), Layer(-.05, 1, .005), Layer(0, .7, .02)
    def ring(a, r):  # a disc that faces the ball, turned a little towards the eye
        return np.stack([np.cos(a) * r * .5, np.cos(a) * r * -.5, np.sin(a) * r], -1)
    for layer, count, r0, arc, width, heat, seed0 in ((back, 4, .57, 2.1, .058, (.14, .07), .15), (mid, 4, .52, 2.3, .06, (.84, .38), .3), (mid, 3, .3, 2.3, .034, (.95, .6), .8), (near, 4, .57, 1.7, .013, (1, .8), .6)):
        for j in range(count):
            seed = (seed0 + j * GOLD) % 1
            t = np.linspace(0, 1, 28)
            a = j * TURN / count + seed0 * 5 + 1.3 * m + arc * (.75 + .45 * seed) * t
            r = r0 * g * (.7 + .42 * t) * (.88 + .3 * seed)
            P = ring(a, r) - np.stack([.05 + .32 * np.maximum(0, t - .45) ** 1.5 * (1 + m), 0 * t, 0 * t], -1)
            cut = .5 * let
            W = np.where(t < cut, .0001, brush(np.clip((t - cut) / (1 - cut), 0, 1), width * (1 - .55 * m) * (.8 + .4 * seed), 1.5, .22))
            stroke(layer, P, W, heat, seed)
            if layer is mid and count == 4 and P[-8][2] > -.1:
                rad = unit(P[-8] * (0, 0, 1) + (0, 0, 1e-6))
                wave(mid, P[-8], P[-8] - P[-10], rad + np.array((-1.2, 0, 0)), .3 * g, width * .36 * (1 - .6 * m), 3.8, (heat[1], .68), seed, 0, 1, 0, (2, .06 + .24 * m, .018 * (1 - .4 * m)))
    if k < 3: solid(core, (-.04, 0, 0), .15 * (1 - 2 * m), .98)
    finish(f"KI_Guard{k}", [(back, 1900), (mid, 4800), (near, 1300), (core, 400)], (0, 0, 0), .9)


def fade(k):
    """The ball comes undone in the air: its bands unwind into loose ribbons that turn on, thin out and drip away."""
    clear()
    m = (.04, .26, .5, .76, 1)[k - 1]
    let = ease(.1, 1, m)
    back, mid, near, core = Layer(.1, 0, .012), Layer(.02, .45, .008), Layer(-.04, 1, .004), Layer(0, .7, .015)
    for layer, count, width, heat, seed0, wide in ((back, 3, .055, (.15, .08), .2, 1.12), (mid, 4, .05, (.7, .42), .45, 1.), (near, 3, .014, (1, .7), .8, 1.1)):
        for j in range(count):
            seed = (seed0 + j * GOLD) % 1
            t = np.linspace(0, 1, 40)
            turn = 4.6 * (1 - .45 * let)
            a = j * TURN / count + seed0 * 4 + 2.2 * m + turn * t
            r = (R * np.sin(math.radians(18) + math.radians(134) * t) * (1 - let) + (.13 + .3 * t) * let) * wide * (.85 + .35 * seed)
            x = R * np.cos(math.radians(18) + math.radians(134) * t) * (1 - let) + (.3 - .78 * t) * let * (.8 + .5 * seed) + .08 * m
            P = np.stack([x, np.cos(a) * r * DEEP, np.sin(a) * r - .16 * m * m * t], -1)
            cut = .42 * let; end = 1 - .2 * let * seed
            s = np.clip((t - cut) / (end - cut), 0, 1)
            W = np.where((t < cut) | (t > end), .0001, width * np.sin(math.pi * np.clip(s * .92 + .04, 0, 1)) ** .7 * (1 - .75 * m))
            stroke(layer, P, W, heat, seed)
            for q in range(3 if m > .2 and layer is mid else 0):
                i = int(39 * (.15 + .3 * q + .1 * seed))
                rad = unit((0, P[i][1], P[i][2]))
                drop(layer, P[i] + rad * (.06 + .16 * m) - np.array((0, 0, .2 * m * m)), .022 * (1 - .45 * m) * (.6 + .6 * ((seed * 3 + q * GOLD) % 1)), rad, 2.4, .7, q * .3)
    if k < 3: solid(core, (0, 0, 0), R * (.9 - 1.9 * m), .98)
    finish(f"KI_Fade{k}", [(back, 1700), (mid, 3400), (near, 1300), (core, 400)], (0, 0, 0), .9)


# ---------------------------------------------------------------- along the way of a fist or foot, see fire.py: modelled straight, head at x = 0

def rise(k):
    """A rising punch: two broad ribbons run off the fist like the thread of a screw, wider the further down, and waves roll off
    their outsides, flung the way they turn."""
    clear()
    phase = (k - 1) / 8
    back, mid, near, crest = Layer(.16, 0, .014), Layer(.02, .5, .01), Layer(-.05, 1, .004), Layer(.05, .45, .01)
    def wide(s): return .03 + .3 * ease(.05, 1.1, s)
    def thread(s, a0, share=1.):
        s = np.asarray(s, float)
        a = a0 + phase * TURN - s * TURN / 1.5
        r = np.array([wide(v) for v in s]) * share
        return np.stack([-s, np.cos(a) * r * .5, np.sin(a) * r], -1), a
    t = np.linspace(0, 1, 60)
    for layer, a0, width, heat, share, end in ((back, .5, .11, (.2, .07), 1.08, 2.1), (mid, 0, .1, (.66, .4), 1., 2.05), (near, -.25, .022, (1, .74), .92, 1.6),
                                               (back, math.pi + .4, .07, (.18, .08), 1.05, 1.5), (mid, math.pi, .066, (.86, .5), .96, 1.55), (near, math.pi + .3, .014, (1, .7), 1.02, 1.2)):
        P, _ = thread(.03 + (end - .03) * t, a0, share)
        W = width * np.minimum(1, (t / .2) ** .8 + .04) * np.maximum(.004, 1 - t) ** .7 * (1 + .14 * np.sin(t * 15 + a0 * 2))
        stroke(layer, P, W, heat, (.2 + a0 * GOLD) % 1)
    for j in range(6):  # waves off the outside
        p = (phase + j / 6) % 1; seed = (.3 + j * GOLD) % 1
        s = .35 + 1.45 * p
        side = 1 if j % 2 else -1
        alive = math.sin(math.pi * min(1, p * .95 + .08)) ** .7
        root = np.array((-s, .02, side * wide(s) * .7))
        long = (.44 + .3 * seed) * alive + .02
        wave(crest, root + np.array((.12, 0, -side * .06)), (-.9, 0, side * .75), (1, 0, side * .3), long * 1.25, (.04 + .016 * seed) * alive + .002, 4.0 + .6 * seed, (.5, .72), seed, max(0, p - .72) * 1.4, 1 if p < .7 else 0, .15, (2, .07 + .08 * p, .015 * alive + .002))
    for j in range(6):
        p = (phase + j / 6) % 1
        at, a = thread([.5 + 1.5 * p], j * 2.2, 1.35)
        drop(mid, at[0], .02 * math.sin(math.pi * min(1, p * .9 + .1)) + .001, (-1, 0, math.cos(a[0]) * .8), 2.8, .7, j * .17)
    finish(f"KI_Rise{k}", [(back, 1700), (mid, 4800), (near, 1500), (crest, 3400)], (0, 0, 0), 2.2, .009)


def swirl(k):
    """A kick: ribbons that run side by side off the foot, one over the other, and end in waves that roll over upwards."""
    clear()
    phase = (k - 1) / 8
    back, mid, near, crest = Layer(.09, 0, .014), Layer(.01, .5, .009), Layer(-.045, 1, .004), Layer(-.01, .45, .01)
    for layer, z0, width, heat, length, seed in ((back, .02, .085, (.2, .07), 1.95, .1), (mid, .085, .044, (.66, .4), 1.7, .3), (mid, -.005, .05, (.84, .5), 1.95, .5), (mid, -.085, .036, (.5, .3), 1.45, .8), (near, .045, .013, (1, .76), 1.5, .2), (near, -.045, .011, (1, .7), 1.2, .6)):
        t = np.linspace(0, 1, 50); s = .02 + length * t
        spread = np.array([ease(.05, .9, v) for v in s])
        z = z0 * (.25 + 1.1 * spread) + .03 * np.sin(s * TURN / 1.0 - phase * TURN + seed * 5) * spread
        P = np.stack([-s, .012 * np.cos(s * 6 + seed * 9), z], -1)
        stroke(layer, P, width * np.minimum(1, (t / .2) ** .8 + .06) * np.maximum(.004, 1 - t) ** .75, heat, seed)
    for j in range(5):
        p = (phase + j / 5) % 1; seed = (.3 + j * GOLD) % 1
        s = .2 + 1.5 * p
        alive = math.sin(math.pi * min(1, p * .95 + .08)) ** .7
        up = 1 if j != 3 else -1
        long = (.4 + .34 * seed) * alive + .02
        wave(crest, (-s + .14, 0, up * .02), (-1, 0, up * .3), (0, 0, up), long * 1.4, (.036 + .018 * seed) * alive + .002, 4.1 + .5 * seed, (.5, .74), seed, max(0, p - .72) * 1.4, 1 if p < .7 else 0, .1, (2, .07 + .08 * p, .015 * alive + .002))
    for j in range(5):
        p = (phase + j / 5) % 1
        drop(mid, (-.5 - 1.4 * p, 0, (.13 + .12 * p) * (1 if j % 2 else -1) - .08 * p * p), .019 * math.sin(math.pi * min(1, p * .9 + .1)) + .001, (-1, 0, .3 if j % 2 else -.4), 2.8, .7, j * .2)
    finish(f"KI_Swirl{k}", [(back, 1300), (mid, 4000), (near, 1300), (crest, 3200)], (0, 0, 0), 2., .009)


def limb(k):
    """Ribbons that wind round the forearm or shin, from the wrist back. x = 0 is the knuckles; the hand stays free."""
    clear()
    phase = (k - 1) / 8
    back, mid, near = Layer(.03, .1, .008), Layer(.0, .5, .007), Layer(0, 1, .003)
    for layer, j, width, heat, r, long in ((back, .5, .02, (.24, .1), .085, .36), (mid, 0, .017, (.72, .42), .08, .42), (mid, 1, .013, (.56, .34), .08, .36), (near, .3, .006, (1, .8), .088, .34)):
        t = np.linspace(0, 1, 44)
        a = j * math.pi + phase * TURN + 7.5 * t  # a whole turn a round
        rr = r * (1 + .7 * np.maximum(0, t - .55) ** 1.2)
        P = np.stack([-.15 - long * t, np.cos(a) * rr * .85, np.sin(a) * rr], -1)
        stroke(layer, P, width * np.sin(math.pi * (t * .9 + .06)) ** .6, heat, j * .4, 0, P * (0, 1, 1) + 1e-6)
    for j in range(3):
        p = (phase + j / 3) % 1; a = j * 2.1 + 1.5 * p
        drop(mid, (-.25 - .3 * p, math.cos(a) * .06, math.sin(a) * (.1 + .09 * p)), .013 * math.sin(math.pi * p) + .001, (-1, 0, math.sin(a)), 2.5, .7, j * .3)
    finish(f"KI_Limb{k}", [(back, 700), (mid, 2000), (near, 600)], (0, 0, 0), .75)


def foot(k):
    """Where the fighter leaves the floor: a wave runs out behind them, rises and rolls over, and a small one in front.
    Origin on the floor."""
    clear()
    m = (0, .24, .5, .76, 1)[k - 1]; g = (.78, .95, 1.08, 1.16, 1.2)[k - 1]
    let = ease(.3, 1, m)
    back, mid, near = Layer(.14, 0, .014), Layer(.0, .5, .012), Layer(-.08, 1, .004)
    for side, long, curl, seed in ((-1, 1.15, 4.4, .3), (-1, .62, 4.6, .5), (1, .5, 4.1, .7)):
        lift = {.3: .3, .5: 1.1, .7: .75}[seed]
        root = np.array((.12 + side * (.05 + .3 * let), .1 * (seed - .5), .04 + .06 * m))
        d = np.array((side, 0, lift)); c = curl * (.6 + .4 * ease(0, .5, m)) + .4 * m
        thin = 1 - .6 * m ** 1.3; cut = min(.5, let * .55)
        wave(back, root, d, (0, 0, 1), long * g * 1.1, .085 * thin, c * .92, (.16, .08), seed, cut, 0, .3)
        wave(mid, root, d, (0, 0, 1), long * g, .062 * thin, c, (.6, .42), seed, cut, 2, .3, (3, .08 + .26 * m, .02 * (1 - .5 * m)))
        wave(near, root + np.array((0, 0, .02)), d, (0, 0, 1), long * g * .82, .013 * thin, c * 1.05, (1, .8), seed, cut, 0, .3)
    finish(f"KI_Foot{k}", [(back, 1500), (mid, 3600), (near, 900)], (0, 0, 0), 1.)


def storm(k):
    """The ki that a super calls up: a whirl round the place where the fighter stands, 2.4 m high. One broad ribbon climbs all
    the way, two smaller ones run after it, and big waves roll off their outsides. It turns once in a loop. Origin on the
    floor, all of it meant to stand behind the fighter."""
    clear()
    phase = (k - 1) / 8
    back, mid, near, crest = Layer(.12, 0, .02), Layer(0, .5, .014), Layer(-.05, 1, .005), Layer(.04, .45, .014)
    def wide(h): return .46 + .42 * np.maximum(0, 1 - h / .8) ** 1.5 + .26 * np.maximum(0, h - .9) ** 1.1
    def thread(h, a0, share=1.):
        h = np.asarray(h, float)
        a = a0 + phase * TURN + h * TURN / 1.75
        r = wide(h) * share
        return np.stack([np.cos(a) * r, np.sin(a) * r * .36, .03 + h * .96 + .16 * np.cos(a) * (.3 + h / 2.3)], -1)
    t = np.linspace(0, 1, 72)
    for a0, h0, h1, width, share in ((0, 0, 2.45, .15, 1.), (2.5, .12, 1.65, .085, .92), (4.2, 0, 1.0, .07, 1.12)):
        for layer, lead, w, heat, sh, cut in ((back, .28, width * 1.3, (.2, .06), 1.05, 1.), (mid, 0, width, (.8, .34), 1., .97), (near, -.24, .02, (1, .72), .96, .8)):
            P = thread(h0 + (h1 - h0) * cut * t, a0 + lead, share * sh)
            W = w * np.minimum(1, (t / .3) ** .9 + .03) * np.maximum(.003, 1 - t) ** .75 * (1.25 + .2 * np.sin(t * 11 + a0))
            stroke(layer, P, W, heat, (.2 + a0 * GOLD) % 1)
    for j in range(4):  # waves off the outside, climbing
        p = (phase + j / 4) % 1; seed = (.3 + j * GOLD) % 1
        side = 1 if j % 2 else -1
        h = .02 + 1.45 * p
        alive = math.sin(math.pi * min(1, p * .95 + .08)) ** .6
        long = (1.05 + .4 * seed) * alive + .02
        root = (side * float(wide(np.array(h))) * .7, .03, h)
        wave(crest, root, (side * .62, 0, .8), (side, 0, 0), long, (.075 + .02 * seed) * alive + .002, 4.1 + .5 * seed, (.5, .74), seed, max(0, p - .7) * 1.5, 2 if p < .7 else 0, .2, (3, .1 + .12 * p, .026 * alive + .002))
        wave(back, root, (side * .62, 0, .8), (side, 0, 0), long * 1.08, (.105 + .02 * seed) * alive + .002, 3.8 + .5 * seed, (.16, .08), seed, max(0, p - .7) * 1.5, 0, .2)
        wave(near, np.array(root) + (0, 0, .03), (side * .62, 0, .8), (side, 0, 0), long * .85, .014 * alive + .001, 4.2 + .5 * seed, (1, .8), seed, max(0, p - .7) * 1.5, 0, .2)
    for j in range(5):
        p = (phase + j / 5) % 1
        at = thread([.2 + 2 * p], j * 2.2, 1.35)[0]
        drop(mid, at, .03 * math.sin(math.pi * min(1, p * .9 + .1)) + .001, (.4 * np.sign(at[0]), 0, 1), 2.8, .7, j * .17)
    finish(f"KI_Storm{k}", [(back, 3400), (mid, 4600), (near, 1700), (crest, 3400)], (0, 0, 0), 2.6, .0105)


def wisp(k):
    """Ki that rises off a limb: small waves that roll over one after the other, blown to one side. Origin at its foot."""
    clear()
    phase = (k - 1) / 8
    back, mid, near = Layer(.04, 0, .012), Layer(0, .5, .009), Layer(-.05, 1, .004)
    for layer, n, length, width, heat, seed0 in ((back, 3, .62, .05, (.18, .08), .2), (mid, 4, .56, .04, (.6, .42), .5), (near, 3, .42, .01, (1, .74), .8)):
        for j in range(n):
            p = (phase + j / n) % 1; seed = (seed0 + j * GOLD) % 1
            alive = math.sin(math.pi * min(1, p * .95 + .06)) ** .6
            s = -1 if j % 3 else 1
            wave(layer, (.09 * (seed - .5) - .05 * p, 0, -.03 + .2 * p), (-.42, 0, 1), (s, 0, 0), length * alive * (.7 + .5 * seed) + .02, width * alive * (.8 + .4 * seed) + .001, 4. + .5 * seed, heat, seed, max(0, p - .68) * 1.5, 0, .2, (1, .06 + .08 * p, .013 * alive + .001) if layer is mid else None)
    finish(f"KI_Wisp{k}", [(back, 900), (mid, 1900), (near, 600)], (0, 0, 0), .8)


def ki_floor():
    """Flat and small things: wet brush marks for the floor, and the drops and sickles that fly."""
    clear()
    for name, seed0 in (("KI_Wet1", .15), ("KI_Wet2", .6)):
        l = Layer(0, 0, .02)
        for j in range(4):
            seed = (seed0 + j * GOLD) % 1
            t = np.linspace(0, 1, 20)
            long = .5 + .3 * seed
            x = -long * .5 + long * t + .16 * (seed - .5)
            z = (j - 1.5) * .085 + .035 * np.sin(t * 7 + seed * 6)
            stroke(l, np.stack([x, 0 * t, z], -1), .05 * np.sin(math.pi * (t * .94 + .03)) ** .6 * (.6 + .6 * seed), (.5, .3), seed)
        for j in range(7):
            seed = (seed0 * 2 + j * GOLD) % 1
            drop(l, ((seed - .5) * 1.1, 0, (((seed * 7.7) % 1) - .5) * .55), .012 + .022 * ((seed * 5) % 1), (1, 0, 0), 1.5, .5, seed)
        ob = l.build(.008, 700, (0, 0, 0), .8)
        co = np.array([v.co for v in ob.data.vertices])
        flat = np.stack([co[:, 0], co[:, 2] * .6, np.maximum(0, -co[:, 1]) * .1], 1)  # laid down
        ob.data.vertices.foreach_set("co", flat.astype(np.float32).ravel()); ob.data.update()
        export(join([ob], name), name)
    def small(name, make, tris):
        l = Layer(0, .5, .01); make(l)
        export(join([l.build(.012, tris, (0, 0, 0), 1)], name), name)
    t = np.linspace(0, 1, 18)
    small("KI_Drop1", lambda l: drop(l, (.12, 0, 0), .15, (1, 0, 0), 1.6, .7), 90)
    small("KI_Drop2", lambda l: drop(l, (.24, 0, 0), .1, (1, 0, .1), 4.6, .7), 100)
    small("KI_Curl1", lambda l: stroke(l, np.stack([.27 * np.cos(4.1 * t) * (1 - .45 * t), 0 * t, .27 * np.sin(4.1 * t) * (1 - .45 * t)], -1), .062 * np.sin(math.pi * (t * .9 + .08)) ** .8 + .002, (.8, .6)), 170)


DRAWINGS = {"ball": 8, "trail": 8, "gather": 8, "burst": 5, "splash": 6, "guard": 5, "fade": 5, "rise": 8, "swirl": 8, "limb": 8, "foot": 5, "storm": 8, "wisp": 8}


def build(part):
    name = part[3:]
    if name == "floor": return ki_floor()
    shape = name.rstrip("0123456789")
    for k in ([int(name[len(shape):])] if name != shape else range(1, DRAWINGS[shape] + 1)): globals()[shape](k)


if __name__ == "__main__": run([f"ki_{n}" for n in (*DRAWINGS, "floor")] if PARTS == ["all"] else PARTS, build)
