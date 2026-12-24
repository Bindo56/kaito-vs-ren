"""Builds the paint of the moves that belong to both fighters: the Drive Parry's guard, dust, the brush ring of a K.O. and the
mist of the walk-in. Same layers, axes and UV sets as fire.py and ki.py, whose textures and shader they use.

    blender -b --factory-startup -P moves.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: move_parry1..8, move_mist1..8 (loops: drawing 8 leads back into drawing 1), move_land1..5, move_fall1..6, move_ko1..6
(successive moments). A name without a number builds all its drawings.
"""
import math, os, sys
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from drive_impact import clear, run, PARTS
from fire import Layer, finish, unit, ease, GOLD
from ki import stroke, brush, drop, wave, TURN


def parry(k):
    """A guard of brush strokes that sweep up round the front, one after the other, X ahead. It stands outside the reach of
    the hands and leaves the fighter free. Origin at the middle of the body."""
    clear()
    phase = (k - 1) / 8
    back, mid, near = Layer(.1, 0, .014), Layer(0, .5, .012), Layer(-.05, 1, .005)
    def arc(a, r):  # an upright bow, a little closed over the head
        a = np.asarray(a, float)
        return np.stack([np.cos(a) * .82 * r - .04, -.16 * np.cos(a * 1.1), np.sin(a) * 1.02 * r], -1)
    for layer, n, r0, long, width, heat, seed0 in ((back, 2, 1.05, 1.5, .1, (.2, .05), .15), (mid, 3, 1., 1.25, .078, (.44, .74), .4), (mid, 3, .87, .85, .04, (.68, .9), .75), (near, 4, 1.02, .9, .014, (1, .84), .6)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1
            head = math.radians(-88 + 190 * p)  # where the brush is; the paint trails below it
            t = np.linspace(0, 1, 30)
            a = np.clip(head - long * (.8 + .4 * seed) * t, math.radians(-86), None)
            alive = math.sin(math.pi * min(1, p * .92 + .06)) ** .6
            P = arc(a, r0 * (1 + .05 * (seed - .5) + .06 * p))
            W = brush(t, width * alive, .8, .22) + .0005
            W[a <= math.radians(-85.9)] = .0005
            stroke(layer, P, W, heat, seed)
            if layer is mid and n == 3 and width > .05:  # the end of the stroke rolls outwards
                d = P[0] - P[2]
                wave(mid, P[1], d, unit((P[0][0] + .1, 0, P[0][2])), .34 * alive + .01, width * .6 * alive + .001, 3.9, (heat[0], .7), seed, 0, 1 if .15 < p < .7 else 0, .1, (2, .07, .017 * alive + .001))
    finish(f"MV_Parry{k}", [(back, 1500), (mid, 4200), (near, 1200)], (0, 0, 0), 1.3, .009)


def cloud(layers, side, m, count, far, high, r, seed0):
    """Dust thrown to one side: flat brush strokes that start at the feet, run out over the floor and roll up at their front,
    each a little further than the last. They let go of the floor from behind and are used up at the front last."""
    back, mid, near = layers
    out = .4 + .6 * ease(0, .7, m)
    for j in range(count):
        seed = (seed0 + j * GOLD) % 1
        u = (j + .5) / count
        left = 1 - ease(.3 + .3 * u, .72 + .3 * u, m)
        if left < .03: continue
        reach = far * (.35 + .65 * u) * out * (.85 + .3 * seed)
        lift = high * (.35 + .65 * (1 - u)) * (.7 + .6 * seed) * (.55 + .6 * m)
        t = np.linspace(.75 * ease(.1, .9, m), 1, 26)
        curl = np.maximum(0, t - .72) / .28  # the front turns up and back over itself
        x = side * reach * (.08 + .92 * t - .16 * curl ** 2.2)
        z = .025 + lift * (t ** 2.4 + .3 * curl)
        P = np.stack([x, np.full(26, .2 * (seed - .5)), z], -1)
        s = np.linspace(0, 1, 26)
        W = r * left * (.75 + .5 * ((seed * 4.7) % 1)) * s ** .75 * np.maximum(.004, 1 - s) ** .42 * 1.5
        lumps = 1 + .16 * np.sin(s * 15 + seed * 9)
        stroke(back, P + (side * r * .1, 0, r * .16), W * lumps * 1.22, (.18, .12), seed)
        stroke(mid, P, W * lumps * .92, (.42, .74), seed)
        stroke(near, P + (0, -r * .6, r * .1), r * .07 * left * np.sin(math.pi * s) ** .8 + .0006, (.8, .97), seed)
        if j % 2 == 0:  # a shred that came off the front
            drop(mid, P[-1] + (side * r * (.7 + m), 0, r * (.5 + .8 * m)), r * .2 * left, (side, 0, .5), 1.7, .6, seed)


def land(k):
    """Two feet set down: dust rolls away to both sides, ankle high. Origin on the floor."""
    clear()
    m = (.02, .22, .46, .72, .92)[k - 1]
    layers = Layer(.1, 0, .012), Layer(0, .5, .01), Layer(-.03, 1, .003)
    cloud(layers, -1, m, 5, .8, .26, .085, .3)
    cloud(layers, 1, m, 4, .68, .22, .078, .65)
    finish(f"MV_Land{k}", [(layers[0], 1600), (layers[1], 3000), (layers[2], 900)], (0, 0, 0), 1.1, .0085)


def fall(k):
    """A body hits the floor: broad banks of dust to both sides, a lower one between them, and crumbs of the floor."""
    clear()
    m = (.02, .16, .34, .55, .76, .94)[k - 1]
    layers = Layer(.14, 0, .016), Layer(0, .5, .014), Layer(-.05, 1, .004)
    cloud(layers, -1, m, 6, 1.5, .62, .15, .3)
    cloud(layers, 1, m, 6, 1.35, .54, .14, .65)
    for j in range(9):
        s = (.2 + j * GOLD) % 1; side = 1 if j % 2 else -1
        x = side * (.3 + 1.2 * s) * (.4 + .8 * m); z = .05 + (1.1 + 1.6 * ((s * 5.3) % 1)) * m * (1.02 - m) * 1.5
        drop(layers[0] if j % 3 == 0 else layers[1], (x, .1 * (s - .5), z), (.024 + .02 * ((s * 3.1) % 1)) * (1 - .5 * m), (side, 0, 1.2 - 2.4 * m), 1.8, .4, s)
    finish(f"MV_Fall{k}", [(layers[0], 3000), (layers[1], 5400), (layers[2], 1400)], (0, 0, 0), 2., .012)


def ko(k):
    """One stroke of a broad brush, round and not closed, thrown on behind the one who falls: loaded where it is set down, dry
    and split where it leaves the wall. Paint flies off along its way. X ahead is the way of the last blow."""
    clear()
    m = (0, .12, .3, .55, .8, 1)[k - 1]
    on = (.34, .78, 1, 1, 1, 1)[k - 1]; off = (0, 0, 0, .06, .26, .5)[k - 1]
    back, mid, light, near = Layer(.16, 0, .03), Layer(0, .5, .02), Layer(-.06, .8, .01), Layer(-.1, 1, .005)
    A0, SWEEP = math.radians(208), math.radians(-318)  # from the lower back up, over and down in front
    def ring(s, r):
        a = A0 + SWEEP * s
        grow = 1 + .1 * s + .06 * m
        return np.stack([np.cos(a) * r * 1.12 * grow, .1 * np.sin(a * 2), np.sin(a) * r * grow], -1)
    t = np.linspace(0, 1, 90)
    def lay(layer, r, width, s0, s1, heat, seed, tip=.8):
        s = s0 + (s1 - s0) * t
        press = np.minimum(1, (t / .07) ** .6) * (1.1 - .55 * t) * np.maximum(.004, 1 - t) ** (tip * .4) * (1 + .1 * np.sin(s * 17 + seed * 9))
        W = np.where((s > on) | (s < off), .0004, width * press * (1 - .35 * m))
        if on < 1: W = W * np.clip((on - s) / .1, 0, 1) ** .5 + .0004  # the front of the brush is round
        W = W * np.clip((s - off) / .12 + .02, 0, 1) ** .7 + .0004 if off > 0 else W
        stroke(layer, ring(s, r), W, heat, seed)
    lay(back, 1.17, .24, 0, .8, (.16, .05), .1)
    lay(mid, 1.18, .175, 0, .74, (.46, .5), .3)
    for r, w, s1, h in ((1.3, .055, 1, .5), (1.2, .06, .95, .6), (1.09, .045, .9, .44)): lay(mid, r, w, .4, s1, (h, h - .06), r)  # the hairs part
    lay(light, 1.14, .07, .015, .58, (.86, .72), .6)
    lay(near, 1.27, .016, .05, .7, (1, .84), .8)
    for j in range(11):  # flung off along the way, in twos and threes
        s = ((.1, .13, .3, .33, .36, .52, .55, .7, .73, .84, .88)[j])
        if s > on or s < off: continue
        p = ring(np.array([s]), 1.28)[0]; q = ring(np.array([s + .02]), 1.28)[0]
        k1 = (j * .37 + .2) % 1
        v = unit(unit(q - p) * 1.4 + unit(p) * (.3 + .9 * k1))
        r = (.016 + .05 * k1 ** 2) * (1 - .5 * m)
        drop(back if j % 4 == 0 else mid, p + v * (.05 + .3 * k1 + .55 * m * (.4 + k1)) - np.array((0, 0, .35 * m * m)), r, v, 3 + 2.5 * (1 - m), .52 if j % 2 else .7, s)
    for j in range(4):  # it runs down where the brush was fullest
        x = -1.2 + .3 * j; long = (.12 + .3 * ((j * GOLD + .3) % 1)) * ease(.1, 1, m)
        if long < .03 or off > .1: continue
        z = float(ring(np.array([.04 + .05 * j]), 1.12)[0][2]); x = float(ring(np.array([.04 + .05 * j]), 1.12)[0][0])
        stroke(mid, [(x, 0, z), (x, 0, z - long * .6), (x, 0, z - long)], [.02, .014, .022], (.5, .48), j * .2)
    finish(f"MV_Ko{k}", [(back, 2600), (mid, 5600), (light, 900), (near, 800)], (0, 0, 0), 1.7, .012)


def mist(k):
    """Mist as a painter does it: long flat strokes with soft, uneven backs that drift along the floor. 3 m long, knee high."""
    clear()
    phase = (k - 1) / 8
    back, mid, near = Layer(.2, 0, .03), Layer(0, .5, .02), Layer(-.1, 1, .005)
    t = np.linspace(0, 1, 60)
    for layer, n, long, width, heat, seed0 in ((back, 3, 1.9, .085, (.24, .14), .2), (mid, 4, 1.5, .055, (.44, .6), .5), (near, 3, 1.1, .01, (.8, .66), .8)):
        for j in range(n):
            seed = (seed0 + j * GOLD) % 1
            p = (phase + j / n) % 1
            alive = math.sin(math.pi * p) ** .8
            x = -1.6 + 1.2 * ((seed * 3.3) % 1) + .55 * p + long * (.7 + .5 * seed) * t
            z = .06 + .4 * seed + .05 * np.sin(x * 2.6 + seed * 9)
            lumps = 1 + .55 * np.sin(x * 9 + seed * 20) * np.sin(math.pi * t)
            stroke(layer, np.stack([x, 0 * t + .1 * (seed - .5), z + width * .5 * lumps], -1), width * alive * lumps * np.sin(math.pi * (t * .96 + .02)) ** .6 + .0008, heat, seed)
    finish(f"MV_Mist{k}", [(back, 900), (mid, 1700), (near, 400)], (-1.6, 0, 0), 3.4, .012)


DRAWINGS = {"parry": 8, "mist": 8, "land": 5, "fall": 6, "ko": 6}


def build(part):
    name = part[5:]
    shape = name.rstrip("0123456789")
    for k in ([int(name[len(shape):])] if name != shape else range(1, DRAWINGS[shape] + 1)): globals()[shape](k)


if __name__ == "__main__": run([f"move_{n}" for n in DRAWINGS] if PARTS == ["all"] else PARTS, build)
