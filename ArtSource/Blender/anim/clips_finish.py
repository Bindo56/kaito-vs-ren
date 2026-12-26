"""The finishers: what the winner and the loser do in them that no clip of the fight shows. Sampled by time on the clock of each shot
(View/Finishers); the kicks, the walk and the victory pose in between are the clips of the fight.

  DazedDrop     the loser's legs give way: from the stance down on one knee, DROP frames long
  Dazed         the loser on that knee: a loop, entered on frame DROP; he pants and nearly goes under
  KOSlump       nobody finished him: off the knee and down on the face
  FinishLift    a kick from below takes him off the knee and on to his feet
  FinishReel    on his feet between two kicks: a loop
  FinishBreath  Kaito breathes in and out, and drives a fist into the road on frame BLOW; stays down
  FinishFreeze  the loser held by the ice: looks down, pulls at one leg, then the other, twists, and stops
  FinishFire    Ren strikes the fire alight on frame SNAP, throws both arms down and stamps
  FinishTide    Kaito goes low and lifts the water with both arms
  FinishDrown   the loser swept off his feet, up into the water, then limp in it
  FinishTouch   Kaito raises an open hand and lays it on the chest in front of him
  FinishCoal    the loser burnt stiff in the middle of a movement
"""
import math
from clips_basic import STANCE
from clips_entrance import CONTROLS, add, ease
from clips_entrance2 import alive, pose, through
from clips_landing import KAITO as KNEE_STYLE, _on_knee
from clips_getup import ON_FRONT, PALMS, TOES_L, TOES_R
from clips_feel_reactions import TOPPLE, down, steps
from pose_lib import blend, merged

BLOW, SNAP, DROP = 122, 34, 52

FEET = dict(leg_L=dict(STANCE["leg_L"], pitch=0), leg_R=dict(STANCE["leg_R"], pitch=0))
GUARD = {**CONTROLS, **STANCE, **FEET, "fist_L": 1.0, "fist_R": 1.0, "balance": 0.0}

# ---------------------------------------------------------------- weight
# How a part follows where the poses want it: swings a second, and how soon they die down (1: no swing at all). The further
# from the hips, the looser: the head and the hands arrive last and go past the mark.
SPRINGS = {"hips": (2.9, 0.68), "hips_rot": (2.5, 0.58), "spine": (2.2, 0.50), "chest": (1.95, 0.45), "upperchest": (1.95, 0.45), "neck": (1.65, 0.40),
           "head": (1.4, 0.34), "reach": (1.55, 0.42), "elbow": (1.6, 0.62), "hand": (1.3, 0.40), "knuckles": (1.3, 0.50)}
FIRM = 1.6                                                 # a fighter who is awake: how much quicker everything follows
EARLY = 0.6                                                # share of the delay that is taken off again, so that the timing stays


def loose(keys, firm=1.0, exact=(), end=None, give=False):
    """`keys` (one pose per frame) with weight: trunk, head and arms are drawn after the poses on springs. Legs stay as they are.
    exact: (control, from, to) where a part has to be on its spot, as a hand that holds something. end: frames before the last one over
    which everything comes back to the poses, so that the next clip can go on from there. give: the arms are limp and never lock straight."""
    first, last = keys[0][0], keys[-1][0]
    poses = dict(keys)
    out = {f: dict(p) for f, p in keys}

    def follow(name, get, put):
        spring = SPRINGS[name.split(".")[-1]]
        w, z = 2 * math.pi * spring[0] * firm / 60.0, spring[1] + (1 - spring[1]) * (0.0 if firm == 1.0 else 0.35)
        ahead, n = EARLY * 2 * z / w, 4

        def want(f):
            f = min(max(f, first), last)
            a, t = int(math.floor(f)), f - math.floor(f)
            va = get(poses[a])
            return va if t == 0 else tuple(x + (y - x) * t for x, y in zip(va, get(poses[min(a + 1, last)])))
        at, speed = list(want(first)), [0.0] * len(want(first))
        for f in range(first, last + 1):
            if f > first:
                for k in range(n):
                    goal = want(f - 1 + (k + 1) / n + ahead)
                    for i in range(len(at)):
                        speed[i] += (w * w * (goal[i] - at[i]) - 2 * z * w * speed[i]) / n
                        at[i] += speed[i] / n
            held = 0.0
            for control, a, b in exact:
                if control == name or control == name.split(".")[0]:
                    held = max(held, ease(f, a - 8, a) * (1 - ease(f, b, b + 8)) if b < last else ease(f, a - 8, a))
            if end:
                held = max(held, ease(f, last - end, last))
            put(out[f], tuple(x + (y - x) * held for x, y in zip(at, want(f))))

    for c in ("hips", "hips_rot", "spine", "chest", "upperchest", "neck", "head"):
        follow(c, lambda p, c=c: p[c], lambda p, v, c=c: p.__setitem__(c, v))
    for arm in ("arm_L", "arm_R"):
        for part in ("reach", "elbow", "hand", "knuckles"):
            follow(arm + "." + part, lambda p, a=arm, b=part: tuple(p[a][b]), lambda p, v, a=arm, b=part: p.__setitem__(a, {**p[a], b: v}))
    if give:
        for f in out:
            for arm in ("arm_L", "arm_R"):
                out[f][arm] = {**out[f][arm], "give": 1.0}
    return [(f, out[f]) for f in range(first, last + 1)]


# ---------------------------------------------------------------- the loser
# Down on the rear knee, the back round, the chin on the chest. The lead hand holds on to the raised knee; the rear arm hangs beside the hip. The wrists are loose, not bent: each hand goes on nearly the way its forearm does.
KNEE, TOES = KNEE_STYLE["knee"], KNEE_STYLE["ankle"]


def on_knee(p):
    p = _on_knee(p, KNEE, TOES)
    return {**p, "balance": 0.0, "leg_L": dict(p["leg_L"], pitch=0)}


KNELT = merged(
    GUARD, hips=(0.0, 0.13, 0.0), hips_rot=(12, -2, -12), spine=(20, 0, 0), chest=(15, 0, 3), upperchest=(4, 0, 0), neck=(10, 0, 4), head=(14, 0, 6),
    arm_L=dict(reach=(0.255, -0.255, 0.540), elbow=(1.0, 0.7, 0.1), hand=(-0.06, -0.92, -0.36), knuckles=(-1, 0.1, 0.1)),
    arm_R=dict(reach=(-0.285, -0.225, 0.375), elbow=(-0.7, 0.8, 0.0), hand=(0.06, -0.22, -1), knuckles=(0.45, -1, 0.2)),
    leg_L=dict(ankle=(0.05, -0.29, 0.0), pole=(0.45, -1, 0.3), foot=(0.25, -1.0), pitch=0),
    fist_L=0.25, fist_R=0.25)
SLACK = on_knee(KNELT)
LOOP = 240


def dazed(f):
    """He hangs over the knee, loose from the hips up: the trunk goes round, the head and the hanging arm swing after it. Once in every loop the
    head sinks away and he catches it. The forearm stays where it lies. His breath is a layer of its own in the game (Heaving)."""
    a = 2 * math.pi * f / LOOP

    def late(by, times=2):
        return math.sin(times * a - by)

    def odd(by):                                           # not the same swing twice
        return 0.95 * late(by, 2) + 0.55 * late(1.7 * by + 0.8, 3)
    x = (f % LOOP) / LOOP
    nod = ease(x, 0.50, 0.72) * (1 - ease(x, 0.735, 0.80)) - 0.25 * ease(x, 0.75, 0.81) * (1 - ease(x, 0.82, 0.95))
    arm = KNELT["arm_R"]
    return on_knee(merged(
        KNELT, hips=add(KNELT["hips"], (0.016 * odd(0), 0.018 * odd(1.3) + 0.010 * nod, 0)),
        hips_rot=add(KNELT["hips_rot"], (2.2 * odd(1.6), 3.2 * odd(0.1), 2.6 * odd(0.7))),
        spine=add(KNELT["spine"], (2.8 * odd(1.9) + 4 * nod, -4.0 * odd(0.6), 2.8 * odd(1.1))),
        chest=add(KNELT["chest"], (2.4 * odd(2.4) + 4 * nod, -4.2 * odd(1.1), 4 * odd(1.6))),
        neck=add(KNELT["neck"], (3.5 * odd(2.9) + 7 * nod, 5.0 * odd(1.6), 4 * odd(2.0))),
        head=add(KNELT["head"], (5.0 * odd(3.4) + 13 * nod, 9 * odd(2.1), 7 * odd(2.5))),
        arm_L=dict(hand=add(KNELT["arm_L"]["hand"], (0.05 * odd(2.2), 0, 0.08 * odd(2.8))), shrug=(0, 2.5 * odd(1.4), 0)),
        arm_R=dict(arm, reach=add(arm["reach"], (0.042 * odd(1.8), 0.050 * odd(2.8), 0.010 * late(0.6, 5))), hand=add(arm["hand"], (0.12 * odd(2.8), 0.18 * odd(3.8), 0)),
                   shrug=(0, 3.0 * odd(1.4), 0))))


def drop():
    """Straight on from the blow, still leaning back from it: the arms fall, the weight comes forward on to the lead leg, which holds it for a
    moment, and then the rear knee goes to the road and everything above it follows."""
    limp = dict(fist_L=0.35, fist_R=0.35)
    reel = merged(GUARD, hips=(0.0, 0.160, -0.165), hips_rot=(-3, 1, -30), spine=(-9, 0, -8), chest=(-8, 0, -8), neck=(-6, -6, -4), head=(-10, -6, -8),
                  arm_L=dict(reach=(0.30, -0.36, 1.06), elbow=(0.9, 0.6, -0.5), hand=(0.10, -0.75, -0.45), knuckles=(-0.6, -0.6, 0.6)),
                  arm_R=dict(reach=(-0.42, 0.02, 0.98), elbow=(-0.8, 0.7, -0.4), hand=(-0.20, -0.45, -0.80), knuckles=(0.5, -0.8, 0.5)),
                  leg_R=dict(ankle=(-0.08, 0.36, 0.0)), fist_L=0.6, fist_R=0.6)
    tip = merged(reel, hips=(0.025, 0.045, -0.165), hips_rot=(7, 3, -20), spine=(11, 2, -3), chest=(8, 0, -2), neck=(8, 0, 6), head=(14, 4, 10),
                 arm_L=dict(reach=(0.30, -0.24, 0.84), elbow=(0.7, 0.8, -0.4), hand=(0.03, -0.35, -0.95), knuckles=(-0.5, -0.9, 0.4)),
                 arm_R=dict(reach=(-0.34, -0.10, 0.81), elbow=(-0.7, 0.8, -0.3), hand=(-0.05, -0.30, -0.95), knuckles=(0.5, -0.9, 0.4)), **limp)
    hold = merged(tip, hips=(0.045, -0.005, -0.200), hips_rot=(9, 5, -16), spine=(15, 3, -2), chest=(11, 1, 0), head=(16, 6, 12),
                  leg_R=dict(ankle=(-0.07, 0.355, 0.045), foot=(-0.4, -1.0), pitch=-20))
    buckle = merged(hold, hips=(0.0, 0.085, -0.330), hips_rot=(13, 0, -14), spine=(16, 0, 0), chest=(11, 0, 2), neck=(3, 0, 6), head=(4, 0, 8),
                    arm_L=dict(reach=(0.31, -0.40, 0.68), hand=(-0.03, -0.70, -0.70), knuckles=(-0.9, -0.3, 0.3)),
                    arm_R=dict(reach=(-0.34, -0.16, 0.60), elbow=(-0.7, 0.8, -0.2), hand=(-0.08, -0.30, -0.95), knuckles=(0.4, -1, 0.3)),
                    leg_L=KNELT["leg_L"], leg_R=dict(ankle=(-0.01, 0.335, 0.115), pole=(-0.2, -1, -0.3), foot=(-0.1, -1.0), pitch=-42), fist_L=0.25, fist_R=0.25)
    landed = on_knee(merged(KNELT, hips=(0.0, 0.105, 0.0), spine=(17, 0, 0), chest=(11, 0, 2), neck=(4, 0, 4), head=(6, 0, 6)))
    deep = on_knee(merged(KNELT, hips=(0.0, 0.155, 0.0), spine=(26, 0, 0), chest=(20, 0, 3), neck=(15, 0, 4), head=(24, 0, 6)))
    KNEE_AT = 31
    at = through([(-10, reel), (0, reel), (13, tip), (20, hold), (27, buckle), (KNEE_AT, landed), (37, deep), (46, dazed(46)), (DROP, dazed(DROP)), (DROP + 10, dazed(DROP + 10))])
    keys = [(f, {**blend(at(f), dazed(f), ease(f, 40, 48)), "balance": 0.0}) for f in range(DROP + 1)]
    keys = loose(keys, exact=[("arm_L", 38, DROP), ("hips", KNEE_AT, DROP), ("hips_rot", KNEE_AT, DROP)], end=10)
    return dict(frames=DROP, loop=False, keys=[(f, on_knee(p) if f >= KNEE_AT else p) for f, p in keys])


def slump():
    """The last strength goes: over the front knee on to the hands, which give way, and down on the face. The body gives once on the road and
    lies still, the arms slide out a little."""
    flat = {**ON_FRONT, **PALMS}
    up = merged(flat, hips=add(flat["hips"], (0, 0, 0.022)), spine=add(flat["spine"], (-2.5, 0, 0)))
    keys = [(-8, SLACK), (0, SLACK), (8, on_knee(merged(KNELT, hips=(0.0, 0.085, 0.0), hips_rot=(22, 0, -10), spine=(27, 0, 0), chest=(19, 0, 2), neck=(16, 0, 4), head=(24, 0, 6)))),
            (12, merged(blend(SLACK, {**TOPPLE, **PALMS}, 0.55), arm_L=dict(reach=(0.27, -0.50, 0.40), elbow=(1, 0.5, 0.0), hand=(0.02, -0.72, -0.70)))),
            (17, {**TOPPLE, **PALMS}), (25, flat), (29, up), (34, flat), (70, flat)]
    at = through(keys)
    out = [(f, {**at(f), "balance": 0.0}) for f in range(71)]
    out = steps(out, "leg_L", [down(0, 5, SLACK["leg_L"]), down(27, 70, TOES_L)], 0.06)
    return dict(frames=70, loop=False, keys=steps(out, "leg_R", [down(0, 10, SLACK["leg_R"]), down(25, 70, TOES_R)], 0.08))


def lift():
    """Struck on frame 0: the head is thrown back, the body comes up after it, and he is on his feet again, reeling."""
    struck = on_knee(merged(KNELT, hips=(0.0, 0.17, 0.0), hips_rot=(-4, 0, -12), spine=(-2, 0, 0), chest=(-10, 0, 0), neck=(-16, 0, 4), head=(-24, 0, 6),
                            arm_L=dict(reach=(0.33, -0.18, 0.84), elbow=(1, 0.4, -0.3), hand=(0.2, -0.9, 0.1), knuckles=(-0.8, 0.0, 0.6)),
                            arm_R=dict(reach=(-0.36, 0.06, 0.82), elbow=(-1, 0.5, -0.1), hand=(-0.3, -0.6, -0.7), knuckles=(0.5, -0.8, 0.4))))
    fly = merged(struck, hips=(0.0, 0.18, -0.150), hips_rot=(-16, 0, -14), spine=(-12, 0, 0), chest=(-12, 0, 0), neck=(-14, 0, 4), head=(-20, 0, 6),
                 arm_L=dict(reach=(0.38, 0.00, 1.08), hand=(0.4, -0.8, 0.3)), arm_R=dict(reach=(-0.38, 0.26, 1.12), hand=(-0.5, -0.7, 0.1), knuckles=(0.5, -0.3, 0.8)),
                 leg_L=dict(ankle=(0.05, -0.29, 0.03), pitch=-14), leg_R=dict(ankle=(-0.05, 0.335, 0.11), pole=(-0.3, -1, 0.0), foot=(-0.3, -0.9), pitch=-40))
    keys = [(f, {**through([(-4, struck), (0, struck), (9, fly), (24, REELS), (34, reel(34)), (48, reel(48))])(f), "balance": 0.0}) for f in range(49)]
    keys = steps(keys, "leg_R", [down(0, 3, SLACK["leg_R"]), down(20, 48, reel(0)["leg_R"])], 0.10)
    keys = steps(keys, "leg_L", [down(0, 4, SLACK["leg_L"]), down(15, 48, reel(0)["leg_L"])], 0.06)
    return dict(frames=48, loop=False, keys=loose(keys, exact=[("hips", 0, 2)], end=8))


# On his feet, but only just.
REELS = merged(GUARD, hips=(0.0, 0.12, -0.150), hips_rot=(3, 0, -18), spine=(10, 0, 0), chest=(8, 0, 0), neck=(8, 0, 6), head=(12, 0, 8),
               arm_L=dict(reach=(0.34, -0.24, 0.90), elbow=(0.7, 0.8, -0.4), hand=(0.03, -0.35, -0.95), knuckles=(-0.5, -0.9, 0.4)),
               arm_R=dict(reach=(-0.36, -0.12, 0.88), elbow=(-0.7, 0.8, -0.3), hand=(-0.05, -0.30, -0.95), knuckles=(0.5, -0.9, 0.4)),
               leg_L=dict(ankle=(0.05, -0.22, 0.0)), leg_R=dict(ankle=(-0.08, 0.36, 0.0)), fist_L=0.35, fist_R=0.35)


def reel(f):
    """He sways over his feet, and everything that hangs from him comes after."""
    a = 2 * math.pi * f / 120

    def late(by, times=1):
        return math.sin(times * a - by)
    return {**merged(
        REELS, hips=add(REELS["hips"], (0.030 * late(0), 0.045 * late(1.2), -0.012 - 0.012 * late(0.4, 2))), hips_rot=add(REELS["hips_rot"], (2.5 * late(1.5), 3 * late(0.2), 4 * late(0.6))),
        spine=add(REELS["spine"], (4 * late(1.9), -4 * late(0.5), 3 * late(1.0))), chest=add(REELS["chest"], (4 * late(2.3), -4 * late(0.9), 4 * late(1.4))),
        neck=add(REELS["neck"], (5 * late(2.7), 5 * late(1.3), 4 * late(1.8))), head=add(REELS["head"], (8 * late(3.1), 8 * late(1.7), 6 * late(2.2))),
        arm_L=dict(reach=add(REELS["arm_L"]["reach"], (0.045 * late(0.9), 0.065 * late(2.3), 0.012 * late(0.5, 2))), hand=add(REELS["arm_L"]["hand"], (0.10 * late(1.6), 0.16 * late(3.0), 0))),
        arm_R=dict(reach=add(REELS["arm_R"]["reach"], (0.045 * late(1.1), 0.065 * late(2.5), 0.012 * late(0.8, 2))), hand=add(REELS["arm_R"]["hand"], (0.10 * late(1.8), 0.16 * late(3.2), 0)))),
        "balance": 0.0}


def clip(frames, keys, first=0, firm=FIRM, exact=(), give=False, **life):
    at = through(keys)
    return dict(frames=frames, loop=False, keys=loose([(f, alive(at(f), f, **life)) for f in range(first, frames + 1)], firm, exact, give=give))


CLAW = dict(claw_L=(0.45, 0.75, 0.45), claw_R=(0.45, 0.75, 0.45), claw_mix_L=1.0, claw_mix_R=1.0, spread_L=9.0, spread_R=9.0)


def open_hands(p):
    return {**p, "fist_L": 0.22, "fist_R": 0.22}


# The statue: chest open, one hand up against the cold, the other still at the ice on his thigh, the face turned to the light.
STATUE = open_hands(merged(
    GUARD, hips=(-0.015, 0.05, -0.105), hips_rot=(-4, 3, -16), spine=(-7, -3, -6), chest=(-11, -3, -8), upperchest=(-4, 0, 0), neck=(-6, -3, 4), head=(-15, -5, 6),
    arm_L=dict(reach=(0.38, -0.44, 1.50), elbow=(1, 0.0, -0.7), hand=(0.10, -0.55, 1), knuckles=(-0.8, 0.3, 0.6)),
    arm_R=dict(reach=(-0.36, -0.20, 1.02), elbow=(-1, 0.5, 0.0), hand=(-0.25, -0.75, -0.55), knuckles=(0.4, -0.6, 0.6))))


def freeze():
    knelt_look = on_knee(merged(KNELT, spine=(16, 0, 0), chest=(13, 0, -4), neck=(12, 0, -6), head=(18, 0, -14)))
    heave = open_hands(merged(GUARD, hips=(0.01, -0.02, -0.300), hips_rot=(18, 0, -14), spine=(20, 0, 0), chest=(8, 0, 0), neck=(-4, 0, 4), head=(0, 0, 6),
                              arm_L=dict(reach=(0.27, -0.42, 0.70), elbow=(1, 0.5, 0.0), hand=(-0.15, -0.75, -0.65), knuckles=(-1, 0.1, 0.3)),
                              arm_R=dict(reach=(-0.32, -0.28, 0.74), elbow=(-1, 0.5, 0.0), hand=(0.1, -0.7, -0.7), knuckles=(0.9, -0.3, 0.35)),
                              leg_L=KNELT["leg_L"], leg_R=dict(ankle=(-0.04, 0.315, 0.085), pole=(-0.3, -1, -0.1), foot=(-0.3, -0.9), pitch=-32)))
    look = open_hands(merged(GUARD, hips=(0.0, 0.06, -0.12), hips_rot=(4, 0, -20), spine=(12, 0, 0), chest=(12, 0, 0), neck=(14, 0, 2), head=(24, 0, 2),
                             arm_L=dict(reach=(0.42, -0.30, 1.00), elbow=(0.9, 0.5, -0.2), hand=(0.4, -0.8, -0.2), knuckles=(-0.4, -0.3, 0.9)),
                             arm_R=dict(reach=(-0.42, -0.22, 0.98), elbow=(-0.9, 0.5, -0.2), hand=(-0.4, -0.8, -0.2), knuckles=(0.4, -0.3, 0.9))))
    pull_l = merged(look, hips=(-0.055, 0.10, -0.075), hips_rot=(10, -7, -34), spine=(20, 5, -6), chest=(14, 4, -4), neck=(6, 0, 10), head=(16, 0, 16),
                    arm_L=dict(reach=(0.20, -0.40, 0.76), elbow=(1, 0.5, 0.1), hand=(-0.35, -0.5, -0.9), knuckles=(-0.7, -0.4, 0.4)),
                    arm_R=dict(reach=(-0.16, -0.32, 0.86), elbow=(-1, 0.4, 0.2), hand=(0.35, -0.5, -0.9), knuckles=(0.7, -0.4, 0.4)))
    give = merged(pull_l, hips=(-0.03, 0.05, -0.150), spine=(26, 3, -4), head=(10, 0, 12))
    pull_r = merged(look, hips=(0.050, -0.01, -0.085), hips_rot=(8, 8, -4), spine=(20, -6, 4), chest=(13, -4, 6), neck=(4, 0, -8), head=(14, 0, -14),
                    arm_L=dict(reach=(0.10, -0.12, 0.78), elbow=(1, 0.3, 0.1), hand=(-0.35, -0.3, -0.9), knuckles=(-0.7, -0.4, 0.4)),
                    arm_R=dict(reach=(-0.24, -0.08, 0.72), elbow=(-1, 0.5, 0.2), hand=(0.35, -0.3, -0.9), knuckles=(0.7, -0.4, 0.4)))
    up = open_hands(merged(STATUE, hips=(0.0, 0.05, -0.115), spine=(4, 0, 8), chest=(-2, 0, 12), neck=(-4, 0, -4), head=(-4, 4, -10),
                           arm_L=dict(reach=(0.34, -0.42, 1.26)), arm_R=dict(reach=(-0.36, -0.40, 1.22), hand=(-0.1, -0.6, 0.8), knuckles=(0.7, 0.3, 0.6))))
    twist = merged(up, hips_rot=(-2, -4, -28), spine=(-2, -4, -14), chest=(-8, -4, -18), neck=(-4, -4, 10), head=(-12, -6, 14),
                   arm_L=dict(reach=(0.30, -0.50, 1.40)), arm_R=dict(reach=(-0.40, -0.18, 1.18)))
    back = merged(up, spine=(-4, 3, 4), chest=(-8, 3, 6), head=(-10, 4, -8), arm_L=dict(reach=(0.42, -0.38, 1.42)), arm_R=dict(reach=(-0.38, -0.26, 1.08)))
    keys = [(-10, SLACK), (4, SLACK), (15, knelt_look), (20, knelt_look), (32, heave), (46, pull_l), (53, give), (59, pull_l), (72, pull_r), (79, merged(pull_r, hips=(0.03, 0.01, -0.14))), (85, pull_r),
            (98, up), (111, twist), (127, back), (142, merged(STATUE, head=(-10, -3, 2), arm_L=dict(reach=(0.36, -0.46, 1.46)))), (158, STATUE), (200, STATUE)]
    at = through(keys)
    out = []
    for f in range(171):
        on = 1 - ease(f, 128, 156)                          # colder and colder, and then not even breath
        p = alive(at(f), f, life=on, sway=0.004)
        shiver = 0.0035 * ease(f, 60, 100) * on
        out.append((f, p, shiver))
    drawn = loose([(f, p) for f, p, _ in out], 1.35, exact=[("hips", 0, 14)], end=20)
    return dict(frames=170, loop=False, keys=[(f, {**p, "hips": add(p["hips"], (k * math.sin(f * 2.3), k * math.sin(f * 1.7), 0)), "head": add(p["head"], (0, 260 * k * math.sin(f * 2.0), 0))})
                                              for (f, p), (_, _, k) in zip(drawn, out)])


def drown():
    """Hit by the water from the front and carried up; then nothing holds him, and arms and legs go where the water goes."""
    def leg(side, x, back, up, pitch, knee=0.5):
        s = 1 if side == "L" else -1
        return dict(ankle=(x * s, back, up), pole=(0.35 * s, -1, knee), foot=(0.25 * s, -1.0), pitch=pitch)
    hit = open_hands(merged(GUARD, hips=(0.0, 0.18, -0.24), hips_rot=(-10, 0, -14), spine=(16, 0, 0), chest=(14, 0, 0), neck=(10, 0, 0), head=(16, 0, 0),
                            arm_L=dict(reach=(0.30, -0.62, 1.16), elbow=(1, 0.2, -0.3), hand=(0.1, -1, 0.1), knuckles=(-0.9, 0, 0.4)),
                            arm_R=dict(reach=(-0.30, -0.60, 1.10), elbow=(-1, 0.2, -0.3), hand=(-0.1, -1, 0.1), knuckles=(0.9, 0, 0.4)),
                            leg_L=leg("L", 0.04, -0.34, 0.10, 6), leg_R=leg("R", 0.05, 0.02, 0.07, -14)))
    rise = open_hands(merged(hit, hips=(0, 0.04, 0.0), hips_rot=(-24, 4, -8), spine=(-10, 0, 0), chest=(-14, 0, 0), upperchest=(-6, 0, 0), neck=(-8, 0, 0), head=(-14, 0, 4),
                             arm_L=dict(reach=(0.50, -0.38, 1.50), elbow=(0.6, 0.6, -0.8), hand=(0.6, -0.5, 0.6), knuckles=(-0.6, 0.3, 0.7)),
                             arm_R=dict(reach=(-0.54, -0.20, 1.42), elbow=(-0.6, 0.6, -0.8), hand=(-0.7, -0.3, 0.5), knuckles=(0.6, 0.3, 0.7)),
                             leg_L=leg("L", 0.05, 0.10, 0.24, -34), leg_R=leg("R", 0.07, 0.26, 0.16, -44)))
    fight = open_hands(merged(rise, spine=(6, 4, 8), chest=(2, 2, 10), neck=(4, 0, 4), head=(4, 6, 10),
                              arm_L=dict(reach=(0.20, -0.42, 1.44), hand=(-0.4, -0.3, 0.9)), arm_R=dict(reach=(-0.18, -0.40, 1.36), hand=(0.4, -0.3, 0.9)),
                              leg_L=leg("L", 0.03, -0.12, 0.40, -20), leg_R=leg("R", 0.05, 0.26, 0.30, -50)))
    limp = open_hands(merged(rise, hips=(0, 0.02, 0.0), hips_rot=(3, -3, -12), spine=(5, 2, 2), chest=(4, 2, 2), upperchest=(2, 0, 0), neck=(8, 5, 5), head=(14, 9, 10),
                             arm_L=dict(reach=(0.60, -0.10, 1.40), elbow=(0.3, 0.7, -0.9), hand=(0.8, -0.15, -0.35), knuckles=(-0.2, -0.9, 0.2)),
                             arm_R=dict(reach=(-0.60, -0.04, 1.32), elbow=(-0.3, 0.7, -0.9), hand=(-0.8, -0.15, -0.45), knuckles=(0.2, -0.9, 0.2)),
                             leg_L=leg("L", 0.05, 0.06, 0.10, -48), leg_R=leg("R", 0.05, 0.20, 0.20, -54)))
    drift = merged(limp, hips_rot=(0, 4, -6), spine=(3, -3, -3), neck=(8, -3, -2), head=(10, -7, -4),
                   arm_L=dict(reach=(0.56, -0.18, 1.52), hand=(0.8, -0.2, 0.1)), arm_R=dict(reach=(-0.62, -0.12, 1.46), hand=(-0.8, -0.2, 0.0)),
                   leg_L=leg("L", 0.06, 0.16, 0.18, -52), leg_R=leg("R", 0.05, 0.08, 0.12, -48))
    sunk = merged(limp, head=(18, 4, 4), arm_L=dict(reach=(0.36, -0.10, 0.92), elbow=(0.6, 0.7, -0.4), hand=(0.15, -0.1, -1.0)), arm_R=dict(reach=(-0.36, -0.04, 0.90), elbow=(-0.6, 0.7, -0.4), hand=(-0.15, -0.1, -1.0)))
    return clip(240, [(-8, SLACK), (4, SLACK), (14, hit), (34, rise), (56, fight), (76, rise), (104, limp), (150, drift), (196, limp), (240, sunk)], firm=1.0, exact=[("hips", 0, 6), ("hips_rot", 0, 6)], give=True, sway=0.0, ride=0.4, breath=0.0)


COAL = open_hands(merged(
    GUARD, hips=(0.0, 0.10, -0.150), hips_rot=(4, 0, -24), spine=(12, 3, -4), chest=(8, 3, -6), neck=(0, 0, 10), head=(-6, 4, 10),
    arm_L=dict(reach=(0.30, -0.50, 1.20), elbow=(1, 0.1, -0.5), hand=(0.05, -0.8, 0.6), knuckles=(-0.7, 0.2, 0.7)),
    arm_R=dict(reach=(-0.16, -0.34, 1.36), elbow=(-1, 0.1, -0.5), hand=(0.35, -0.3, 0.9), knuckles=(0.6, 0.6, 0.4))))


# ---------------------------------------------------------------- the winners
def breath():
    knee, ankle = KNEE_STYLE["knee"], KNEE_STYLE["ankle"]

    def down(name):
        # the free forearm comes down on the raised knee
        free = dict(hit=(0.29, -0.36, 0.68), low=(0.22, -0.30, 0.545), rest=(0.23, -0.31, 0.56), look=(0.23, -0.31, 0.565))[name]
        p = _on_knee(merged(KNEE_STYLE[name], arm_L=dict(reach=free, elbow=(1.0, 0.6, 0.1), hand=(-0.35, -0.85, -0.25), knuckles=(-0.8, 0.2, 0.5))), knee, ankle)
        return {**GUARD, **p, "fist_L": 1.0, "fist_R": 1.0, "leg_L": dict(p["leg_L"], pitch=0)}
    low = open_hands(merged(GUARD, hips=(0.0, 0.03, -0.070), hips_rot=(0, 0, -12), spine=(2, 0, 0), chest=(0, 0, -2), neck=(0, 0, 6), head=(4, 0, 8),
                            arm_L=dict(reach=(0.33, -0.26, 0.98), elbow=(1, 0.4, -0.2), hand=(0.1, -1, -0.3), knuckles=(-1, 0.1, 0.2)),
                            arm_R=dict(reach=(-0.33, -0.16, 0.98), elbow=(-1, 0.4, -0.2), hand=(-0.1, -1, -0.3), knuckles=(1, 0.1, 0.2))))
    full = merged(low, hips=(0.0, 0.05, -0.035), spine=(-5, 0, 0), chest=(-12, 0, -2), upperchest=(-5, 0, 0), neck=(-2, 0, 4), head=(-8, 0, 6),
                  arm_L=dict(reach=(0.40, -0.14, 1.18), hand=(0.2, -0.8, 0.5)), arm_R=dict(reach=(-0.40, -0.06, 1.18), hand=(-0.2, -0.8, 0.5)))
    out = merged(low, hips=(0.0, -0.02, -0.120), spine=(9, 0, 0), chest=(7, 0, 0), neck=(-6, 0, 8), head=(-6, 0, 10),
                 arm_L=dict(reach=(0.26, -0.42, 0.90), hand=(-0.25, -1, -0.15)), arm_R=dict(reach=(-0.26, -0.34, 0.90), hand=(0.25, -1, -0.15)))
    wind = merged(GUARD, hips=(0.0, 0.10, -0.050), hips_rot=(-4, 0, -40), spine=(-6, 0, -8), chest=(-10, 0, -12), neck=(2, 0, 20), head=(4, 0, 24),
                  arm_L=dict(reach=(0.22, -0.52, 1.18), elbow=(1, 0.2, -0.4), hand=(0.0, -1, 0.0), knuckles=(-0.9, 0, 0.4)),
                  arm_R=dict(reach=(-0.30, 0.10, 1.68), elbow=(-1, 0.5, 0.2), hand=(0.2, -0.2, 1), knuckles=(0.6, 0.8, 0.0)), fist_L=0.4)
    fall = merged(down("hit"), hips=(0.0, 0.09, -0.24), hips_rot=(16, 0, 6), spine=(10, 0, 4), chest=(4, 0, 4),
                  arm_R=dict(reach=(-0.16, -0.36, 1.00), elbow=(-0.9, 0.3, 0.2), hand=(0.0, -0.4, -1), knuckles=(1, 0, 0)),
                  leg_R=dict(ankle=(-0.02, 0.33, 0.10), pole=(-0.1, -1, -0.4), foot=(0.0, -1.0), pitch=-42))
    keys = through([(-10, GUARD), (2, GUARD), (20, low), (42, full), (72, out), (84, merged(out, hips=(0.0, 0.0, -0.105))), (103, wind), (109, wind), (117, fall)])
    end = through([(0, down("hit")), (4, down("low")), (16, down("rest")), (30, down("look")), (120, down("look"))])
    out = []
    before = dict(loose([(f, alive(keys(f), f, life=0.4, sway=0.004, ride=0.4, breath=0)) for f in range(BLOW)], FIRM))
    for f in range(181):
        if f < BLOW:
            p = before[f]
            t = max(0.0, (f - 117) / (BLOW - 117))
            if t > 0:
                p = {**blend(p, down("hit"), t), "balance": 0.0}
        else:
            p = {**end(f - BLOW), "balance": 0.0}
            p = {**_on_knee(p, knee, ankle)}
        out.append((f, p))
    return dict(frames=180, loop=False, keys=out)


def fire():
    """Loose, the hand comes up and snaps; then the whole body throws itself down and the fire goes up round it."""
    easy = open_hands(pose(hips=(-0.03, 0.0, -0.03), hips_rot=(0, -3, -14), spine=(2, 0, -2), chest=(-2, 0, -4), neck=(-2, 0, 6), head=(-4, 5, 10),
                           arm_L=dict(reach=(0.30, -0.08, 0.92), elbow=(0.7, 0.9, -0.2), hand=(0.05, -0.4, -0.9), knuckles=(-0.4, -0.9, 0.2)),
                           arm_R=dict(reach=(-0.32, -0.12, 0.94), elbow=(-0.7, 0.9, -0.2), hand=(-0.05, -0.4, -0.9), knuckles=(0.4, -0.9, 0.2)),
                           leg_L=dict(ankle=(0.05, -0.14, 0.0), foot=(0.3, -1.0), pole=(0.35, -1, 0)), leg_R=dict(ankle=(-0.05, 0.14, 0.0), foot=(-0.6, -0.8), pole=(-0.4, -1, 0))))
    raised = merged(easy, hips=(-0.02, 0.01, -0.035), chest=(-5, 0, -10), head=(0, 6, 16),
                    arm_R=dict(reach=(-0.20, -0.44, 1.46), elbow=(-0.8, -0.1, -0.8), hand=(0.05, -0.35, 1), knuckles=(0.5, 0.6, 0.6)))
    snap = merged(raised, hips=(-0.02, 0.02, -0.055), head=(4, 6, 14), arm_R=dict(reach=(-0.23, -0.47, 1.40), hand=(0.1, -0.7, 0.8)), fist_R=0.75)
    coil = merged(easy, hips=(0.0, 0.04, 0.0), hips_rot=(-3, 0, -10), spine=(-6, 0, 0), chest=(-10, 0, 0), neck=(-2, 0, 0), head=(-8, 0, 4), fist_L=1.0, fist_R=1.0,
                  arm_L=dict(reach=(0.40, -0.20, 1.66), elbow=(1, 0.2, -0.3), hand=(-0.2, -0.2, 1), knuckles=(-0.6, 0.6, 0.3)),
                  arm_R=dict(reach=(-0.40, -0.14, 1.66), elbow=(-1, 0.2, -0.3), hand=(0.2, -0.2, 1), knuckles=(0.6, 0.6, 0.3)),
                  leg_L=dict(ankle=(0.07, -0.20, 0.24), pole=(0.35, -1, 0.3), foot=(0.3, -1.0), pitch=-16))
    slam = merged(coil, hips=(0.0, 0.0, -0.225), hips_rot=(8, 0, -8), spine=(14, 0, 0), chest=(8, 0, 0), neck=(-10, 0, 2), head=(-14, 0, 6),
                  arm_L=dict(reach=(0.52, -0.16, 0.84), elbow=(0.8, 0.7, 0.2), hand=(0.35, -0.4, -0.8), knuckles=(-0.6, -0.8, 0.3)),
                  arm_R=dict(reach=(-0.52, -0.10, 0.84), elbow=(-0.8, 0.7, 0.2), hand=(-0.35, -0.4, -0.8), knuckles=(0.6, -0.8, 0.3)),
                  leg_L=dict(ankle=(0.12, -0.26, 0.0), pole=(0.6, -1, 0), foot=(0.45, -1.0), pitch=0), leg_R=dict(ankle=(-0.12, 0.18, 0.0), pole=(-0.7, -1, 0)))
    hold = merged(slam, hips=(0.0, 0.01, -0.185), spine=(8, 0, 0), chest=(2, 0, 0), arm_L=dict(reach=(0.55, -0.12, 0.92)), arm_R=dict(reach=(-0.55, -0.06, 0.92)))
    return clip(96, [(-8, easy), (8, easy), (27, raised), (SNAP, snap), (42, merged(snap, fist_R=0.9)), (54, coil), (61, slam), (72, hold), (96, merged(hold, head=(-10, 3, 6)))],
                firm=2.1, sway=0.003, life=0.6)


def tide():
    scoop = open_hands(merged(GUARD, hips=(0.0, 0.06, -0.290), hips_rot=(10, 0, -30), spine=(16, 0, -4), chest=(8, 0, -6), neck=(-10, 0, 14), head=(-12, 0, 18),
                              arm_L=dict(reach=(0.12, -0.40, 0.62), elbow=(1, 0.2, 0.0), hand=(-0.1, -0.9, -0.3), knuckles=(-1, 0, 0.3)),
                              arm_R=dict(reach=(-0.36, -0.18, 0.58), elbow=(-1, 0.4, 0.0), hand=(-0.1, -0.9, -0.3), knuckles=(1, 0, 0.3)),
                              leg_L=dict(ankle=(0.08, -0.36, 0.0), pole=(0.5, -1, 0)), leg_R=dict(ankle=(-0.12, 0.32, 0.0), pole=(-0.7, -1, 0))))
    lift = merged(scoop, hips=(0.0, -0.02, -0.170), hips_rot=(2, 0, -18), spine=(2, 0, 0), chest=(-4, 0, 0), neck=(-4, 0, 6), head=(-4, 0, 8),
                  arm_L=dict(reach=(0.24, -0.62, 1.12), hand=(0.0, -0.8, 0.6), knuckles=(1, 0, 0.3)), arm_R=dict(reach=(-0.26, -0.56, 1.08), hand=(0.0, -0.8, 0.6), knuckles=(-1, 0, 0.3)))
    high = merged(lift, hips=(0.0, -0.05, -0.095), hips_rot=(-4, 0, -14), spine=(-6, 0, 0), chest=(-12, 0, 0), upperchest=(-4, 0, 0), neck=(0, 0, 4), head=(-6, 0, 6),
                  arm_L=dict(reach=(0.32, -0.46, 1.66), elbow=(1, 0.0, -0.6), hand=(0.15, -0.3, 1), knuckles=(0.9, 0.3, 0.1)),
                  arm_R=dict(reach=(-0.34, -0.40, 1.64), elbow=(-1, 0.0, -0.6), hand=(-0.15, -0.3, 1), knuckles=(-0.9, 0.3, 0.1)))
    push = merged(high, hips=(0.0, -0.12, -0.170), hips_rot=(6, 0, -14), spine=(8, 0, 0), chest=(2, 0, 0), neck=(-8, 0, 4), head=(-8, 0, 8),
                  arm_L=dict(reach=(0.17, -0.80, 1.34), elbow=(1, 0.1, -0.7), hand=(0.05, -0.7, 0.9), knuckles=(-0.9, 0, 0.3)),
                  arm_R=dict(reach=(-0.17, -0.74, 1.32), elbow=(-1, 0.1, -0.7), hand=(-0.05, -0.7, 0.9), knuckles=(0.9, 0, 0.3)))
    return clip(120, [(-8, GUARD), (2, GUARD), (24, scoop), (32, merged(scoop, hips=(0, 0.05, -0.30))), (50, lift), (66, high), (78, merged(high, spine=(-8, 0, 0))), (90, push), (120, merged(push, hips=(0, -0.10, -0.16)))],
                sway=0.003, life=0.6)


def touch():
    calm = open_hands(pose(hips=(0.0, 0.0, -0.02), hips_rot=(0, 0, -8), chest=(-2, 0, -2), neck=(0, 0, 4), head=(3, 0, 5),
                           leg_L=dict(ankle=(0.0, -0.13, 0.0), pole=(0.2, -1, 0), foot=(0.18, -1.0)), leg_R=dict(ankle=(-0.02, 0.13, 0.0), pole=(-0.3, -1, 0), foot=(-0.4, -1.0))))
    raise_ = merged(calm, chest=(-3, 0, 2), hips=(0.0, 0.01, -0.025), arm_R=dict(reach=(-0.20, -0.36, 1.20), elbow=(-0.9, 0.4, -0.8), hand=(0.05, -0.75, 0.75), knuckles=(0.95, 0, 0.3)))
    lay = merged(calm, hips=(0.0, -0.05, -0.035), hips_rot=(1, 0, 10), spine=(3, 0, 4), chest=(0, 0, 8), neck=(0, 0, -8), head=(4, 0, -10),
                 arm_R=dict(reach=(-0.10, -0.62, 1.235), elbow=(-0.8, 0.2, -1), hand=(0.02, -0.55, 0.9), knuckles=(0.95, 0, 0.3)))
    more = merged(lay, hips=(0.0, -0.065, -0.04), arm_R=dict(reach=(-0.10, -0.655, 1.235)))
    away = merged(lay, hips=(0.0, 0.0, -0.025), chest=(-2, 0, 4), arm_R=dict(reach=(-0.20, -0.46, 1.16), hand=(0.0, -0.8, 0.4)))
    return clip(120, [(-8, calm), (6, calm), (28, raise_), (46, lay), (66, lay), (72, more), (90, more), (120, away)], exact=[("arm_R", 46, 90), ("hips", 46, 90)], sway=0.003, life=0.8)


CLIPS = {
    "DazedDrop": drop(), "Dazed": dict(frames=LOOP, loop=True, keys=[(f, dazed(f)) for f in range(LOOP + 1)]), "KOSlump": slump(), "FinishLift": lift(),
    "FinishReel": dict(frames=120, loop=True, keys=[(f, reel(f)) for f in range(121)]),
    "FinishBreath": breath(), "FinishFreeze": freeze(), "FinishFire": fire(), "FinishTide": tide(), "FinishDrown": drown(), "FinishTouch": touch(),
    "FinishCoal": dict(frames=60, loop=False, keys=[(0, COAL), (60, merged(COAL, head=(-4, 4, 11)))]),
}
