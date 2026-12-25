"""The second match entrance: Kaito waits on his knees, Ren comes in alone out of the dark, and their kicks cross.

Built like the first one (clips_entrance.py): every control of the body runs through its keys as one smooth curve, the hips lead and
the hands and the head arrive last, and breath, a wandering weight and small movements lie over all of it, on the knees as well.

One clock runs through both clips, in frames from the start of the intro (KicksIntro.cs has the same numbers). A clip is made of
sections, one for each run of shots its fighter is in; GAP frames nobody sees lie between two of them, so that neither the
sampling nor the roll of the arms carries over a cut. Kaito is on the left; the stage mirrors everything when he is not.
The poses come first, the movement through them below.
"""
import math
from clips_basic import STANCE
from clips_entrance import CONTROLS, OVERLAP, SIDE_L, SIDE_R, add, breath_at, curve, ease, on_chest, on_head
from pose_lib import blend, merged

FEET = dict(leg_L=dict(ankle=(-0.03, 0.0, 0.0), pole=(0.15, -1, 0.05), foot=(0.22, -1.0), pitch=0),
            leg_R=dict(ankle=(0.03, 0.0, 0.0), pole=(-0.15, -1, 0.05), foot=(-0.22, -1.0), pitch=0))
STAND = {**CONTROLS, "balance": 0.0, "hips": (0, 0, -0.012), "fist_L": 0.25, "fist_R": 0.25,
         "arm_L": dict(SIDE_L), "arm_R": dict(SIDE_R), **FEET}


def pose(**over):
    return merged(STAND, **over)


# ---------------------------------------------------------------- Kaito
# Seiza: sat back on the heels, the soles up, the knees two fists apart, the back long.
KNEEL = pose(
    hips=(0, 0.06, -0.640), hips_rot=(4, 0, 0), spine=(3, 0, 0), chest=(-3, 0, 0), neck=(6, 0, 0), head=(9, 0, 0),
    arm_L=dict(reach=(0.165, -0.085, 0.325), elbow=(0.75, 0.65, -0.2), hand=(-0.22, -1, -0.38), knuckles=(-1, 0.2, 0.1)),
    arm_R=dict(reach=(-0.165, -0.085, 0.325), elbow=(-0.75, 0.65, -0.2), hand=(0.22, -1, -0.38), knuckles=(1, 0.2, 0.1)),
    fist_L=0.12, fist_R=0.12,
    leg_L=dict(ankle=(-0.075, 0.055, -0.072), pole=(0.24, -1, -0.12), foot=(0.18, -1.0), pitch=-178),
    leg_R=dict(ankle=(0.075, 0.055, -0.072), pole=(-0.24, -1, -0.12), foot=(-0.18, -1.0), pitch=-178))
WAKE = merged(KNEEL, neck=(0, 0, 0), head=(1, 0, 0), chest=(-5, 0, 0))
# Up over the left foot: the weight has just come onto it, the right knee leaves the floor.
RISE = pose(
    hips=(0.035, -0.06, -0.37), hips_rot=(12, 2, -6), spine=(10, 0, 2), chest=(4, 0, 2), neck=(-9, 0, 4), head=(-10, 0, 8),
    arm_L=dict(reach=(0.36, -0.36, 0.72), elbow=(1, 0.35, -0.1), hand=(-0.35, -1, 0.10), knuckles=(-1, 0.35, 0)),
    arm_R=dict(reach=(-0.36, -0.27, 0.66), elbow=(-1, 0.4, -0.1), hand=(0.30, -1, 0.05), knuckles=(1, 0.3, 0)),
    fist_L=0.06, fist_R=0.06,
    leg_L=dict(ankle=(-0.02, -0.30, 0.0), pole=(0.28, -1, 0.1), foot=(0.18, -1.0)),
    leg_R=dict(ankle=(0.03, 0.30, 0.158), pole=(-0.25, -1, -0.5), foot=(-0.12, -1.0), pitch=-42))
# Tall, the breath going out: both palms press down in front of the hips, the head has turned to Ren.
BREATH = pose(
    hips=(0, 0.01, -0.035), hips_rot=(0, 0, 4), spine=(1, 0, 4), chest=(-4, 0, 6), neck=(0, 0, 20), head=(2, 0, 34),
    arm_L=dict(reach=(0.27, -0.30, 1.00), elbow=(1, 0.30, 0.0), hand=(-0.75, -0.75, 0.10), knuckles=(-0.7, 0.75, 0), shrug=(0, 3, 0)),
    arm_R=dict(reach=(-0.27, -0.30, 1.00), elbow=(-1, 0.30, 0.0), hand=(0.75, -0.75, 0.10), knuckles=(0.7, 0.75, 0), shrug=(0, -3, 0)),
    fist_L=0.08, fist_R=0.08,
    leg_L=dict(ankle=(0.03, -0.02, 0.0)), leg_R=dict(ankle=(-0.03, 0.03, 0.0)))
FACE_K = pose(
    hips=(0.02, 0.0, -0.025), hips_rot=(0, 2, -8), spine=(2, -1, -3), chest=(-1, 0, -4), neck=(4, 0, 6), head=(7, 0, 9),
    arm_L=dict(reach=(0.30, -0.10, 0.90), elbow=(0.6, 1, -0.1), hand=(0.05, -0.3, -1), knuckles=(-0.3, -1, 0.2)),
    arm_R=dict(reach=(-0.30, -0.02, 0.89), elbow=(-0.6, 1, -0.1), hand=(-0.05, -0.2, -1), knuckles=(0.3, -1, 0.2)),
    leg_L=dict(ankle=(-0.02, -0.12, 0.0)), leg_R=dict(ankle=(-0.02, 0.12, 0.0), foot=(-0.6, -0.8), pole=(-0.4, -1, 0)))

# The round kick with the right leg, shin across at the height of the head. The support foot has turned out, the hip is over it
# and tipped up, the trunk leans away and the arms open the other way to pay for the leg.
KICK = pose(
    hips=(0.045, 0.01, -0.005), hips_rot=(-10, 30, 58), spine=(-10, 6, -8), chest=(-7, 4, -14), upperchest=(-2, 0, -6), neck=(12, -14, -14), head=(8, -14, -20),
    arm_L=dict(reach=(0.30, 0.16, 1.27), elbow=(0.6, 0.7, -0.9), hand=(-0.1, -0.45, 1), knuckles=(0.4, 0.8, 0.4)),
    arm_R=dict(reach=(-0.50, 0.24, 1.10), elbow=(-0.5, 0.9, 0.4), hand=(-0.7, 0.5, -0.6), knuckles=(0.1, -0.8, -0.5)),
    fist_L=0.22, fist_R=0.22,
    leg_L=dict(ankle=(-0.085, 0.03, 0.022), pole=(0.85, -0.5, 0.0), foot=(0.95, 0.15), pitch=-14),
    leg_R=dict(ankle=(0.24, -0.70, 1.30), pole=(0.15, 0.25, 1.0), foot=(0.45, -0.85), pitch=-10))


def mirrored(p):
    """The same pose with left and right changed over."""
    flip = lambda v: (-v[0], *v[1:])
    turn = lambda v: (v[0], -v[1], -v[2])
    side = lambda k: k[:-1] + {"L": "R", "R": "L"}[k[-1]] if k[-2:] in ("_L", "_R") else k
    out = {}
    for k, v in p.items():
        if isinstance(v, dict):
            v = {a: flip(b) if isinstance(b, tuple) else b for a, b in v.items()}
        elif isinstance(v, tuple):
            v = flip(v) if k == "hips" else turn(v)
        out[side(k)] = v
    return out


# Kaito kicks with the left leg and Ren with the right, so that both chests and both faces are open to the audience.
KICK_K = mirrored(KICK)
# Back on the floor and sliding: low, wide, the weight over the rear leg, open hands up.
SLIDE = pose(
    hips=(-0.02, 0.10, -0.27), hips_rot=(10, 0, -40), spine=(12, 0, 0), chest=(5, 0, 2), neck=(-8, 0, 16), head=(-10, 0, 20),
    arm_L=dict(reach=(0.12, -0.56, 1.12), elbow=(0.5, 0.2, -1), hand=(-0.05, -0.75, 0.75), knuckles=(-0.55, 0.65, 0.6)),
    arm_R=dict(reach=(-0.20, -0.20, 0.98), elbow=(-0.9, 0.5, -0.6), hand=(0.15, -0.85, 0.45), knuckles=(0.1, 0.45, 1)),
    fist_L=0.18, fist_R=0.18,
    leg_L=dict(ankle=(0.05, -0.44, 0.0), pole=(0.45, -1, 0.1), foot=(0.2, -1.0)),
    leg_R=dict(ankle=(-0.10, 0.42, 0.0), pole=(-0.9, -0.55, 0.1), foot=(-0.85, -0.5)))
VERSUS_K = merged(FACE_K, hips_rot=(0, 0, -22), chest=(2, 0, -8), neck=(3, 0, 13), head=(8, 0, 17))

# ---------------------------------------------------------------- Ren
# Hands laced behind the head: the wrists beside it, the fingers meeting at the back, the elbows wide.
LACED = {s: dict(reach=(0.105 * x, 0.085, 1.580), elbow=(x, -0.18, 0.42), hand=(-0.92 * x, 0.40, 0.12), knuckles=(0, 0.35, -1)) for s, x in (("L", 1), ("R", -1))}


def laced(p):
    """The pose with both hands laced behind its head, however the head is held."""
    return {**p, "arm_L": on_head(p, LACED["L"], 1.0), "arm_R": on_head(p, LACED["R"], 1.0), "fist_L": 0.30, "fist_R": 0.30}


WALK = laced(pose(
    hips=(0.022, -0.02, -0.050), hips_rot=(-2, 4, -7), spine=(-3, -2, 4), chest=(-6, -3, 7), neck=(4, 3, 0), head=(3, 5, -4),
    leg_L=dict(ankle=(-0.075, -0.30, 0.0), foot=(0.16, -1.0), pitch=8),
    leg_R=dict(ankle=(0.060, 0.27, 0.125), foot=(-0.16, -1.0), pitch=-30)))
NECK = laced(pose(
    hips=(-0.050, -0.01, -0.020), hips_rot=(-2, -5, 5), spine=(-3, 3, -2), chest=(-7, 4, -3), neck=(2, 9, 3), head=(-3, 13, 8),
    leg_L=dict(ankle=(0.030, -0.07, 0.0), foot=(0.45, -1.0), pole=(0.35, -1, 0)),
    leg_R=dict(ankle=(0.020, 0.02, 0.0))))
TOES = pose(
    hips=(0.01, -0.035, 0.030), hips_rot=(0, 2, -6), spine=(2, 0, 2), chest=(-2, 0, 4), neck=(0, 0, 4), head=(-4, 4, 6),
    arm_L=dict(reach=(0.33, -0.16, 1.00), elbow=(0.7, 0.8, -0.2), hand=(0.15, -0.6, -0.8), knuckles=(-0.5, -0.7, 0.5)),
    arm_R=dict(reach=(-0.34, -0.10, 0.95), elbow=(-0.7, 0.8, -0.2), hand=(-0.2, -0.4, -0.9), knuckles=(0.5, -0.8, 0.4)),
    leg_L=dict(ankle=(-0.02, -0.05, 0.055), pitch=-34), leg_R=dict(ankle=(0.02, 0.04, 0.060), pitch=-36))
# A big loose kick over head height with nobody in front of it: the whole body hangs back from the leg.
HIGHKICK = pose(
    hips=(0.045, -0.015, 0.000), hips_rot=(-18, 32, 52), spine=(-13, 8, -8), chest=(-9, 5, -12), upperchest=(-3, 0, -6), neck=(18, -14, -10), head=(12, -14, -18),
    arm_L=dict(reach=(0.52, 0.22, 1.02), elbow=(0.5, 0.8, -0.3), hand=(0.75, -0.55, -0.2), knuckles=(-0.3, 0.2, 0.9)),
    arm_R=dict(reach=(-0.50, 0.30, 1.08), elbow=(-0.5, 0.9, 0.4), hand=(-0.7, 0.55, -0.55), knuckles=(0.1, -0.8, -0.5)),
    fist_L=0.18, fist_R=0.18,
    leg_L=dict(ankle=(-0.085, 0.0, 0.030), pole=(0.85, -0.5, 0.0), foot=(0.95, 0.10), pitch=-18),
    leg_R=dict(ankle=(0.19, -0.56, 1.66), pole=(-0.05, 0.9, 0.6), foot=(0.25, -0.75), pitch=52))
# His back half to Kaito, weight on one hip, the head round over the left shoulder; the left hand turns up: you coming?
GRIN = pose(
    hips=(-0.045, 0.0, -0.022), hips_rot=(-1, -5, 8), spine=(-2, 3, 8), chest=(-4, 2, 12), upperchest=(0, 0, 5), neck=(-2, 4, 22), head=(-5, 8, 34),
    arm_L=dict(reach=(0.47, 0.03, 1.13), elbow=(0.15, 0.7, -1), hand=(1, 0.12, 0.10), knuckles=(-0.12, 1, 0.12)),
    arm_R=dict(reach=(-0.29, -0.05, 0.90), elbow=(-0.8, 0.8, 0), hand=(0.1, -0.35, -1), knuckles=(0.4, -1, 0.2)),
    fist_L=0.10, fist_R=0.30,
    leg_L=dict(ankle=(0.035, -0.08, 0.0), foot=(0.55, -1.0), pole=(0.4, -1, 0)), leg_R=dict(ankle=(0.02, 0.02, 0.0)))
FACE_R = pose(
    hips=(-0.03, -0.01, -0.025), hips_rot=(2, -3, 8), spine=(5, 1, 3), chest=(0, 2, 4), neck=(-2, 3, -6), head=(-7, 7, -9),
    arm_L=dict(reach=(0.32, 0.0, 0.90), elbow=(0.7, 1, -0.1), hand=(0.05, -0.2, -1), knuckles=(-0.3, -1, 0.2)),
    arm_R=dict(reach=(-0.32, -0.08, 0.91), elbow=(-0.7, 1, -0.1), hand=(-0.05, -0.3, -1), knuckles=(0.3, -1, 0.2)),
    leg_L=dict(ankle=(0.02, 0.10, 0.0), foot=(0.6, -0.8), pole=(0.4, -1, 0)), leg_R=dict(ankle=(0.02, -0.10, 0.0)))
KICK_R = merged(KICK, spine=(-13, 7, -8), chest=(-9, 4, -13), neck=(15, -14, -14),
                arm_L=dict(reach=(0.40, 0.16, 1.18), hand=(0.15, -0.6, 0.9)), arm_R=dict(reach=(-0.52, 0.20, 1.18)))
SLIDE_R = merged(SLIDE, hips=(-0.02, 0.12, -0.25), spine=(8, 0, 0), chest=(2, 0, 0), head=(-8, 4, 20),
                 arm_L=dict(reach=(0.22, -0.52, 1.18), hand=(0.05, -0.75, 0.6)), arm_R=dict(reach=(-0.42, 0.06, 1.02), elbow=(-0.8, 0.8, -0.2), hand=(-0.6, -0.4, -0.3), knuckles=(0.4, -0.5, 0.7)))
VERSUS_R = merged(FACE_R, hips_rot=(0, 0, -20), chest=(0, 0, -8), neck=(-1, 2, 12), head=(-3, 5, 16))

# ---------------------------------------------------------------- movement
# Frames at which the shots end (KicksIntro.cs): alone, behind him, eyes closed, hears him, no hurry, fire kick, eyes open, water rises,
# from above, face to face, kicks cross, thrown back, versus.
ENDS = (84, 144, 186, 258, 324, 384, 432, 510, 558, 618, 660, 714, 786)
CONTACT = 634                                              # the shins meet
CUT = ENDS[-1]
GAP, MARGIN = 40, 5                                        # frames between two sections, and how far each runs on past its shots
PACE = 0.0125                                              # metres Ren walks in a frame, on this rig


def flat(p):
    """{(control, part): value} of a pose."""
    out = {}
    for k, v in p.items():
        if isinstance(v, dict):
            for a, b in v.items():
                out[k, a] = b
        else:
            out[k, None] = v
    return out


def through(keys):
    """{control: value} at any frame, each on its own smooth curve through the keyed poses. A key may leave controls out."""
    tracks = {}
    for f, p in keys:
        for k, v in flat(p).items():
            tracks.setdefault(k, []).append((f, v))
    curves = {k: curve(v) if len(v) > 1 else (lambda f, one=v[0][1]: one) for k, v in tracks.items()}

    def at(f):
        out = {}
        for (k, part), c in curves.items():
            v = c(f + OVERLAP.get(part or k, 0))
            if part is None:
                out[k] = v
            else:
                out.setdefault(k, {})[part] = v
        return out
    return at


def alive(p, f, life=1.0, sway=0.012, ride=1.0, breath=1.0):
    """The pose with breath, wandering weight and small movements laid over it. ride: how far the hands go along with the chest."""
    still, p = p, dict(p)
    b = breath_at(f) * breath * life
    drift = (math.sin(2 * math.pi * f / 270 + 0.6) + 0.45 * math.sin(2 * math.pi * f / 163 + 2.0)) * life

    def small(size, a, c, k):
        return size * life * (0.6 * math.sin(f / a + k) + 0.4 * math.sin(f / c + 2 * k))
    p["hips"] = add(p["hips"], (sway * drift, 0.3 * sway * math.sin(f / 57.0) * life, 0.0025 * b - 0.25 * sway * abs(drift)))
    p["hips_rot"] = add(p["hips_rot"], (0, 90 * sway * drift, 1.0 * math.sin(f / 49.0 + 1) * life))
    p["spine"] = add(p["spine"], (-0.7 * b + small(0.5, 17.0, 29.0, 1), -60 * sway * drift, small(0.7, 21.0, 34.0, 2)))
    p["chest"] = add(p["chest"], (-1.9 * b, -60 * sway * drift + small(0.5, 19.0, 31.0, 3), small(0.8, 25.0, 39.0, 4)))
    p["upperchest"] = add(p["upperchest"], (-1.6 * b, 0, 0))
    lean = [sum(p[c][i] - still[c][i] for c in ("hips_rot", "spine", "chest", "upperchest")) for i in range(3)]
    p["neck"] = add(p["neck"], tuple(-0.40 * v for v in lean))
    p["head"] = add(p["head"], (-0.25 * lean[0] + small(0.9, 23.0, 37.0, 5), -0.25 * lean[1] + small(0.9, 31.0, 47.0, 6), -0.30 * lean[2] + small(1.2, 27.0, 43.0, 7)))
    for s, sign in (("L", 1), ("R", -1)):
        arm = dict(still["arm_" + s])
        moved = on_chest(p, still, arm)["reach"]
        arm["reach"] = tuple(a + (m - a) * ride for a, m in zip(arm["reach"], moved))
        arm["shrug"] = add(arm.get("shrug", (0, 0, 0)), (0, -2.2 * sign * b, 0))
        p["arm_" + s] = arm
        if p["fist_" + s] < 0.95:
            p["fist_" + s] = max(0.0, p["fist_" + s] + small(0.05, 22.0, 35.0, 8 + sign))
    p["balance"] = 0.0
    return p


def swell(f, a, top, b):
    """0 to 1 and back: from a up to top, down again by b."""
    return ease(f, a, top) * (1 - ease(f, top, b))


# ---------------------------------------------------------------- Kaito
def part(p, *controls, **over):
    """Only some controls of a pose, for a key that leaves the others on their way."""
    return {**{c: p[c] for c in controls}, **over}


def waiting():
    """On his knees: a long breath, then the back grows and the head comes up last; he listens over his shoulder without looking."""
    listen = merged(WAKE, neck=(1, 2, 5), head=(3, 5, 9), chest=(-5, 0, 2))
    keys = through([(-10, merged(KNEEL, head=(12, 0, 0), neck=(7, 0, 0))), (50, KNEEL), (100, merged(KNEEL, spine=(2, 0, 0))), (158, WAKE), (196, WAKE),
                    (232, listen), (270, merged(listen, head=(2, 5, 10)))])
    return lambda f: alive(keys(f), f, sway=0.004, ride=0.35, breath=1.25)


# Up on both knees with the toes under him, then the left foot comes forward and takes the weight.
TUCKED = merged(KNEEL, hips=(0.0, -0.01, -0.455), hips_rot=(9, 0, 0), spine=(8, 0, 0), chest=(2, 0, 0), neck=(-4, 0, 0), head=(-5, 0, 0),
                arm_L=dict(reach=(0.27, -0.20, 0.56), elbow=(1, 0.5, -0.1), hand=(-0.1, -1, -0.4), knuckles=(-1, 0.1, 0.1)),
                arm_R=dict(reach=(-0.27, -0.17, 0.55), elbow=(-1, 0.5, -0.1), hand=(0.1, -1, -0.4), knuckles=(1, 0.1, 0.1)),
                leg_L=dict(ankle=(-0.05, 0.17, 0.215), pole=(0.24, -1, -0.3), foot=(0.18, -1.0), pitch=-70),
                leg_R=dict(ankle=(0.05, 0.24, 0.215), pole=(-0.24, -1, -0.4), foot=(-0.15, -1.0), pitch=-72))
UPRIGHT = merged(BREATH, neck=(-2, 0, 5), head=(-3, 0, 7), chest=(-4, 0, 3), leg_L=dict(ankle=(-0.02, -0.16, 0.0), foot=(0.18, -1.0), pole=(0.2, -1, 0)),
                 leg_R=dict(ankle=(0.01, 0.10, 0.0), foot=(-0.45, -1.0), pole=(-0.3, -1, 0), pitch=0))


def rising():
    a = ENDS[6]
    keys = through([
        (a - 60, WAKE), (a - 4, WAKE),
        (a + 7, part(merged(WAKE, hips=(0, 0.045, -0.655), chest=(-8, 0, 0)), "hips", "spine", "chest", "head", "neck")),   # the breath before it
        (a + 22, TUCKED),
        (a + 30, dict(leg_L=dict(ankle=(-0.03, -0.12, 0.16), pole=(0.28, -1, 0.1), foot=(0.18, -1.0), pitch=-16))),
        (a + 37, dict(leg_L=dict(ankle=(-0.02, -0.29, 0.012), pole=(0.28, -1, 0.1), foot=(0.18, -1.0), pitch=6))),
        (a + 40, dict(leg_L=RISE["leg_L"] | dict(pitch=0), leg_R=dict(ankle=(0.04, 0.28, 0.205), pole=(-0.25, -1, -0.5), foot=(-0.12, -1.0), pitch=-62))),
        (a + 46, {**{k: v for k, v in RISE.items() if k != "leg_L"}, "leg_L": RISE["leg_L"] | dict(pitch=0)}),
        (a + 60, dict(leg_L=RISE["leg_L"] | dict(pitch=0), leg_R=dict(ankle=(0.03, 0.22, 0.13), pole=(-0.25, -1, -0.2), foot=(-0.2, -1.0), pitch=-34),
                      hips=(0.03, -0.10, -0.17), head=(-8, 0, 7))),
        (a + 74, dict(arm_R=dict(blend({"arm_R": RISE["arm_R"]}, {"arm_R": UPRIGHT["arm_R"]}, 0.7)["arm_R"], hand=(0.16, -1, -0.22)),
                      leg_L=RISE["leg_L"] | dict(pitch=0), leg_R=UPRIGHT["leg_R"], hips=(0.015, -0.06, -0.065), spine=(5, 0, 3), chest=(1, 0, 2), head=(-6, 0, 6))),
        (a + 92, merged(UPRIGHT, leg_L=RISE["leg_L"] | dict(pitch=0), hips=(0.01, -0.05, -0.05))),
    ])
    return lambda f: alive(keys(f), f, sway=0.004, ride=0.5, life=1 - 0.7 * swell(f, a + 4, a + 34, a + 84))


def facing(pose, start, end, first, last):
    """Standing across from the other: slow, from one held look into the next."""
    keys = through([(start - 12, merged(pose, **first)), (start + (end - start) * 0.45, pose), (end + 14, merged(pose, **last))])
    return lambda f: alive(keys(f), f, sway=0.011)


# ---------------------------------------------------------------- Ren
def strolling():
    """Hands behind his head: steps with the body swinging over them. The stage moves him PACE metres a frame."""
    every, stand = 40, 0.60                                 # frames from heel to heel, share of a stride a foot is down

    def foot(f, late):
        u = ((f - late) / (2.0 * every)) % 1.0
        half = PACE * 2 * every * stand / 2
        if u < stand:
            peel = ease(u, stand - 0.17, stand)
            return half - u * 2 * every * PACE + 0.035 * peel, 0.095 * peel, 14 * (1 - ease(u, 0, 0.09)) - 26 * peel
        x = (u - stand) / (1 - stand)
        back, front = -half + 0.035, half
        return (back + (front - back) * x * x * (3 - 2 * x), 0.095 * (1 - x) ** 1.5 + 0.075 * math.sin(math.pi * x) * (1 - 0.35 * x) + 0.02 * x * (1 - x),
                -26 * (1 - x) ** 2 + 14 * x * x)

    def at(f):
        phase = math.pi * f / every                         # 0 when the left heel lands
        s, c = math.sin(phase), math.cos(phase)

        def late(by, wave=math.cos):
            return wave(phase - by)
        p = pose(
            hips=(0.030 * s, -0.006 * math.sin(2 * phase), -0.046 - 0.017 * math.cos(2 * phase - 0.5)),
            hips_rot=(-2, 4.2 * s, -6 * c), spine=(-3, -2.0 * late(0.25, math.sin), 2.8 * late(0.3)),
            chest=(-6 + 0.9 * math.cos(2 * phase - 1.6), -3 * late(0.45, math.sin), 6.5 * late(0.5)), upperchest=(0, -1.2 * late(0.7, math.sin), 3 * late(0.75)),
            neck=(4, 2.4 * late(0.8, math.sin), -2 * late(0.6)), head=(2 + 0.8 * math.cos(2 * phase - 2.2), 3 + 2.5 * late(1.1, math.sin), -3 - 2 * late(0.9)))
        for side, sign, wait in (("L", 1, 0), ("R", -1, every)):
            ahead, up, pitch = foot(f, wait)
            p["leg_" + side] = dict(ankle=(-0.065 * sign, -ahead, up), pole=(0.14 * sign, -1, 0.05), foot=(0.18 * sign, -1.0), pitch=pitch)
        return laced(alive(p, f, life=0.5, sway=0.0))
    return at


def loosening():
    """The head goes over to one side and rolls on, the weight settles into the hip."""
    a, b = ENDS[3], ENDS[4]
    bare = {k: v for k, v in NECK.items() if not k.startswith("arm")} | dict(arm_L=dict(SIDE_L), arm_R=dict(SIDE_R))
    keys = through([
        (a - 10, merged(bare, hips=(-0.020, 0, -0.012), hips_rot=(-1, -2, 3), chest=(-5, 1, -1), neck=(3, -4, 1), head=(4, -5, 2))),
        (a + 18, merged(bare, hips=(-0.044, -0.005, -0.018), neck=(5, 4, 2), head=(5, 6, 4))),
        (a + 42, bare),
        (b + 12, merged(bare, neck=(-1, 6, 4), head=(-6, 8, 10), chest=(-8, 3, -2)))])
    return lambda f: laced(alive(keys(f), f, sway=0.007))


# Before the kick: side on, the right foot behind, the arms just let down. Then the coil, the knee, the kick, and back onto the floor.
LOOSE = pose(
    hips=(0.02, 0.02, -0.04), hips_rot=(0, 2, -14), spine=(2, 0, -4), chest=(0, 0, -6), neck=(0, 0, 6), head=(-2, 0, 8),
    arm_L=dict(reach=(0.34, -0.20, 1.02), elbow=(0.7, 0.8, -0.2), hand=(0.2, -0.6, -0.6), knuckles=(-0.5, -0.6, 0.6)),
    arm_R=dict(reach=(-0.36, -0.06, 1.00), elbow=(-0.7, 0.8, -0.2), hand=(-0.2, -0.5, -0.7), knuckles=(0.5, -0.7, 0.5)),
    leg_L=dict(ankle=(-0.03, -0.08, 0.0), pole=(0.35, -1, 0.0), foot=(0.35, -1.0), pitch=0), leg_R=dict(ankle=(0.0, 0.26, 0.0), pole=(-0.3, -1, 0), foot=(-0.5, -0.9), pitch=0))
COIL = merged(
    LOOSE, hips=(0.045, 0.0, -0.095), hips_rot=(6, 4, -30), spine=(6, 0, -8), chest=(4, 0, -12), neck=(-3, 0, 16), head=(-4, 0, 20),
    arm_L=dict(reach=(0.28, -0.42, 1.18), elbow=(0.9, 0.3, -0.5), hand=(-0.2, -0.8, 0.5), knuckles=(-0.4, 0.4, 0.9)),
    arm_R=dict(reach=(-0.44, 0.18, 1.02), elbow=(-0.6, 0.9, 0.1), hand=(-0.6, 0.0, -0.6), knuckles=(0.3, -0.8, 0.2)),
    leg_L=dict(foot=(0.6, -0.8)), leg_R=dict(ankle=(0.02, 0.27, 0.055), foot=(-0.3, -1.0), pitch=-32))
SETTLED = pose(
    hips=(-0.005, -0.04, -0.05), hips_rot=(2, 0, 16), spine=(3, 0, 2), chest=(0, 0, 4), neck=(-1, 0, -4), head=(-3, 3, -8),
    arm_L=dict(reach=(0.36, -0.02, 0.98), elbow=(0.7, 0.8, -0.2), hand=(0.2, -0.4, -0.8), knuckles=(-0.5, -0.7, 0.5)),
    arm_R=dict(reach=(-0.33, -0.12, 0.97), elbow=(-0.7, 0.8, -0.2), hand=(-0.1, -0.5, -0.8), knuckles=(0.5, -0.7, 0.5)),
    leg_L=dict(ankle=(-0.05, 0.02, 0.0), pole=(0.75, -0.7, 0), foot=(0.9, -0.3), pitch=0), leg_R=dict(ankle=(0.03, -0.24, 0.0), pole=(-0.2, -1, 0), foot=(-0.1, -1.0), pitch=0))


def showing_off():
    a = ENDS[4]
    knee = dict(leg_R=dict(ankle=(-0.08, -0.22, 0.66), pole=(-0.25, -0.8, 0.9), foot=(0.1, -1.0), pitch=-20), leg_L=dict(HIGHKICK["leg_L"], foot=(0.85, -0.45), ankle=(-0.06, -0.03, 0.012), pitch=-8),
                hips=(0.05, -0.01, -0.030), hips_rot=(-6, 16, 8))
    keys = through([
        (a - 8, LOOSE), (a + 11, COIL), (a + 20, knee),
        (a + 25, dict(leg_R=dict(ankle=(0.06, -0.56, 1.10), pole=(-0.1, -0.1, 1.0), foot=(0.2, -0.9), pitch=20))),
        (a + 29, HIGHKICK),
        (a + 34, part(merged(HIGHKICK, hips_rot=(-17, 30, 60), chest=(-8, 5, -8), leg_R=dict(ankle=(0.27, -0.54, 1.58), pole=(0.05, 0.75, 0.8))), "hips", "hips_rot", "chest", "leg_R", "leg_L")),
        (a + 45, dict(leg_R=dict(ankle=(0.16, -0.50, 0.80), pole=(-0.1, -0.6, 0.9), foot=(0.2, -1.0), pitch=2), leg_L=dict(ankle=(-0.07, 0.0, 0.014), pole=(0.85, -0.5, 0), foot=(0.95, 0.0), pitch=-8),
                      hips=(0.025, -0.02, -0.045), hips_rot=(-3, 10, 42), spine=(0, 2, -4))),
        (a + 53, dict(leg_R=dict(ankle=(0.05, -0.27, 0.02), pole=(-0.2, -1, 0), foot=(-0.05, -1.0), pitch=6), leg_L=SETTLED["leg_L"] | dict(foot=(0.95, -0.15)), hips=(0.0, -0.05, -0.085))),
        (a + 58, dict(leg_R=SETTLED["leg_R"])),
        (a + 68, SETTLED)])
    return lambda f: alive(keys(f), f, sway=0.004, life=1 - 0.6 * swell(f, a, a + 26, a + 60))


# ---------------------------------------------------------------- the two kicks and the slide
def crossing(kick, slide, ready, side):
    """Knee up, shin across, a moment of push against push, and both are thrown back into a slide. side: the leg that kicks."""
    x = 1 if side == "L" else -1                            # the kicking leg's own side
    lead, post = "leg_" + side, "leg_" + ("R" if side == "L" else "L")
    c, b = CONTACT, ENDS[10]
    knee = {**kick, "hips": add(kick["hips"], (0, 0.02, -0.055)), "hips_rot": tuple(v * k for v, k in zip(kick["hips_rot"], (0.2, 0.4, 0.15))),
            "spine": (2, 0, 0), "chest": (0, 0, 4 * x), "neck": (2, 0, 0), "head": (0, 0, 0),
            "arm_L": dict(reach=(0.26, -0.34, 1.20), elbow=(0.9, 0.3, -0.6), hand=(-0.1, -0.7, 0.7), knuckles=(-0.3, 0.6, 0.7)),
            "arm_R": dict(reach=(-0.26, -0.34, 1.20), elbow=(-0.9, 0.3, -0.6), hand=(0.1, -0.7, 0.7), knuckles=(0.3, 0.6, 0.7)),
            "arm_" + side: dict(reach=(0.30 * x, -0.30, 1.16), elbow=(0.9 * x, 0.3, -0.6), hand=(0.35 * x, -0.85, -0.2), knuckles=(-0.6 * x, -0.2, -0.3)),
            lead: dict(ankle=(0.06 * x, -0.17, 0.58), pole=(0.25 * x, -1, 0.7), foot=(-0.1 * x, -1.0), pitch=-22),
            post: dict(kick[post], foot=(-0.55 * x, -0.85), ankle=(kick[post]["ankle"][0], kick[post]["ankle"][1], 0.010), pitch=-6)}
    push = merged(kick, hips=add(kick["hips"], (0, -0.012, -0.012)), chest=add(kick["chest"], (2, 0, 0)))
    front = slide["leg_L"] | dict(pitch=0)
    rear = slide["leg_R"] | dict(pitch=0)
    off = {**{k: slide[k] for k in ("neck", "head")}, "hips": (0, 0.10, -0.10), "hips_rot": (-4, 4 * -x, -14), "spine": (4, 0, 0), "chest": (0, 0, 0),
           "arm_" + side: dict(reach=(0.42 * x, -0.22, 1.08), elbow=(0.9 * x, 0.4, -0.5), hand=(0.5 * x, -0.85, 0.0), knuckles=(-0.6 * x, -0.35, 0.3)),
           "leg_L": dict(front, ankle=(0.05, -0.34, 0.24 if side == "L" else 0.05), pitch=-6),
           "leg_R": dict(rear, ankle=(-0.12, 0.18, 0.05 if side == "L" else 0.32), pitch=-24)}
    def hands(front_by, rear_by):                           # they follow the weight a little late, and never hang still
        return {k: dict(slide[k], reach=add(slide[k]["reach"], by)) for k, by in (("arm_L", front_by), ("arm_R", rear_by))}
    low = merged(slide, **hands((0.015, 0.03, -0.055), (0.0, 0.03, -0.05)), hips=add(slide["hips"], (0, 0.02, -0.045)), spine=add(slide["spine"], (5, 0, 0)), leg_L=front, leg_R=rear)
    up = merged(slide, **hands((-0.01, -0.035, 0.045), (0.02, -0.04, 0.05)), hips=add(slide["hips"], (0, -0.03, 0.06)), spine=add(slide["spine"], (-3, 0, 0)), leg_L=front, leg_R=rear)
    keys = through([(c - 34, ready), (c - 14, knee), (c, kick), (c + 9, push), (c + 16, {lead: dict(ankle=(0.10 * x, -0.42, 0.72), pole=(0.2 * x, -0.9, 0.7), foot=(-0.1 * x, -1.0), pitch=-10)}), (c + 22, off), (b + 7, dict(leg_L=front, leg_R=rear)), (b + 13, low), (b + 19, hands((0.01, 0.015, -0.045), (0.0, 0.02, -0.035))), (b + 36, merged(slide, leg_L=front, leg_R=rear)), (b + 44, hands((0, 0.004, 0.0), (0, 0.004, 0.002))), (b + 68, up)])
    # they tremble against each other while neither gives way
    return lambda f: _shaken(alive(keys(f), f, sway=0.003, life=0.4 + 0.6 * ease(f, b + 12, b + 34)), 0.004 * swell(f, c, c + 5, c + 12) * math.sin(f * 2.1))


def _shaken(p, much):
    return {**p, "hips": add(p["hips"], (0, much, 0.5 * much))}


def versus(pose, first, last):
    """Shoulders and head turn to the other one, slowly; then the guard comes up as the picture is painted over."""
    a = ENDS[11]
    keys = through([(a - 14, merged(pose, **first)), (a + 34, pose), (CUT, merged(pose, **last))])

    def at(f):
        p = alive(keys(f), f, sway=0.006, life=1 - ease(f, CUT - 26, CUT))
        when = {"hips": (30, 4), "hips_rot": (30, 4), "leg_L": (32, 17), "leg_R": (18, 3), "arm_L": (22, 0), "arm_R": (20, 0), "neck": (26, 4), "head": (24, 0)}
        out = {}
        for k in set(p) | set(STANCE):
            frm, to = when.get(k, (28, 2))
            t = ease(f, CUT - frm, CUT - to)
            goal = 1.0 if k.startswith("fist") else STANCE.get(k)
            if goal is None:
                out[k] = p[k]
                continue
            if isinstance(goal, dict):
                goal = {**p[k], **goal}
                goal.update({n: (0, 0, 0) if n == "shrug" else 0.0 for n in ("shrug", "pitch") if n in goal})
            out[k] = blend({k: p[k]}, {k: goal}, t)[k]
            if k.startswith("leg"):                         # a step, not a slide
                x = min(max((f - CUT + frm) / (frm - to), 0.0), 1.0)
                ax, ay, az = out[k]["ankle"]
                out[k]["ankle"] = (ax, ay, az + 0.045 * math.sin(math.pi * x))
        out["balance"] = 0.0
        return out
    return at


STAND_K = merged(FACE_K, hips_rot=(0, 0, 14), leg_L=dict(ankle=(0, 0.10, 0.0)), leg_R=dict(ankle=(0, -0.10, 0.0)))
STAND_R = merged(FACE_R, hips_rot=(0, 0, -14), leg_L=dict(ankle=(0, -0.10, 0.0)), leg_R=dict(ankle=(0, 0.14, 0.0)))

# (first frame, last frame, movement); KicksIntro.cs has the first frames.
KAITO = [
    (0, ENDS[3], waiting()),
    (ENDS[5], ENDS[7], rising()),
    (ENDS[7], ENDS[8], facing(FACE_K, ENDS[7], ENDS[8], dict(head=(10, 0, 5), chest=(1, 0, -6)), dict(head=(4, 0, 9), chest=(-2, 0, -3)))),
    (ENDS[8], ENDS[9], facing(FACE_K, ENDS[8], ENDS[9], dict(head=(11, 0, 9), neck=(5, 0, 6)), dict(head=(4, 1, 9), neck=(3, 0, 6), spine=(4, -1, -3)))),
    (ENDS[9], ENDS[11], crossing(KICK_K, SLIDE, STAND_K, "L")),
    (ENDS[11], CUT, versus(VERSUS_K, dict(head=(11, 0, 6), neck=(4, 0, 8)), dict(head=(6, 0, 18)))),
]
REN = [
    (ENDS[0], ENDS[3], strolling()),
    (ENDS[3], ENDS[4], loosening()),
    (ENDS[4], ENDS[5], showing_off()),
    (ENDS[7], ENDS[8], facing(FACE_R, ENDS[7], ENDS[8], dict(head=(-4, 4, -5), hips=(-0.015, -0.01, -0.02)), dict(head=(-8, 8, -9), hips=(-0.036, -0.01, -0.027)))),
    (ENDS[8], ENDS[9], facing(FACE_R, ENDS[8], ENDS[9], dict(head=(-5, 4, -9)), dict(head=(-9, 9, -9), spine=(7, 1, 3)))),
    (ENDS[9], ENDS[11], crossing(KICK_R, SLIDE_R, STAND_R, "R")),
    (ENDS[11], CUT, versus(VERSUS_R, dict(head=(-1, 2, 6), neck=(0, 1, 7)), dict(head=(-5, 7, 17)))),
]


def floored(p, up):
    """The whole pose, feet, hips and hands, so much higher: on the fighters' own legs a kneel comes out lower than on this rig."""
    out = dict(p, hips=add(p["hips"], (0, 0, up)))
    for k in ("leg_L", "leg_R"):
        out[k] = dict(p[k], ankle=add(p[k]["ankle"], (0, 0, up)))
    for k in ("arm_L", "arm_R"):
        if "reach" in p[k]:
            out[k] = dict(p[k], reach=add(p[k]["reach"], (0, 0, up)))
    return out


# How much higher each fighter has to be at a frame to stand on the floor, in metres, measured on the skin in Unity.
FLOOR_KAITO = [(0, 0.0641), (257, 0.0631), (384, 0.0632), (429, 0.0647), (432, 0.06), (435, 0.0667), (438, 0.0845), (441, 0.0729), (444, 0.0384),
    (447, 0.0161), (450, 0), (471, 0.0013), (474, 0.0054), (477, 0.0024), (480, 0.0028), (483, 0), (492, 0.0012), (495, 0.0075),
    (498, 0.0067), (501, 0.0004), (509, 0), (510, 0.0011), (594, 0), (606, 0.0023), (617, 0.0027), (618, 0.0103), (621, 0.0118),
    (624, 0.0218), (627, 0.0239), (630, 0.0305), (633, 0.0336), (636, 0.0375), (639, 0.036), (642, 0.0333), (645, 0.0367), (648, 0.0444),
    (657, 0.0477), (660, 0.0383), (663, 0.015), (666, 0.0001), (713, 0), (714, 0), (785, 0)]
FLOOR_REN = [(84, 0), (323, 0), (324, 0.0377), (327, 0.0588), (330, 0.0743), (333, 0.0818), (336, 0.053), (339, 0.0038), (342, 0.013), (345, 0.0227),
    (348, 0.0313), (351, 0.0429), (360, 0.0427), (363, 0.0351), (366, 0.0269), (369, 0.0179), (372, 0.0071), (375, 0.0024), (378, 0),
    (381, 0), (383, 0.0071), (510, 0.0015), (617, 0.0009), (618, 0.0108), (621, 0.0118), (624, 0.0219), (627, 0.0246), (630, 0.0307),
    (633, 0.0337), (636, 0.0366), (639, 0.0403), (642, 0.0346), (645, 0.0316), (648, 0.02), (651, 0), (687, 0.0026), (713, 0.0029),
    (714, 0), (785, 0)]


def clip(sections):
    keys = []
    lift = curve(FLOOR_KAITO if sections is KAITO else FLOOR_REN)
    for i, (first, last, move) in enumerate(sections):
        for f in range(first - (MARGIN if i else 0), last + (MARGIN if i + 1 < len(sections) else 0) + 1):
            keys.append((f - sections[0][0] + GAP * i, floored(move(f), lift(min(max(f, first), last - 1)))))
    return {"Intro2": dict(frames=keys[-1][0], loop=False, keys=keys)}
