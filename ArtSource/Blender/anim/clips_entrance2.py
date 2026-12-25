"""Key poses of the second match entrance: Kaito waits on his knees, Ren comes in alone out of the dark, and their kicks cross.

These are poses to choose camera shots from, not motion: one clip per fighter ("Intro2"), a pose every STEP frames, in the order of
KAITO and REN below (Intro2Shots.cs in the Unity editor scripts asks for them by name). The poses stand far apart, so that
no arm carries its roll over from the one before.
"""
from clips_entrance import CONTROLS, SIDE_L, SIDE_R, on_head
from pose_lib import merged

STEP = 60
ORDER = {
    "Kaito": ("kneel", "wake", "rise", "breath", "face", "kick", "slide", "versus"),
    "Ren": ("walk", "neck", "toes", "highkick", "grin", "face", "kick", "slide", "versus"),
}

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
    leg_R=dict(ankle=(0.24, -0.70, 1.30), pole=(-0.8, 0.0, 0.5), foot=(0.45, -0.85), pitch=-10))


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
KAITO = dict(kneel=KNEEL, wake=WAKE, rise=RISE, breath=BREATH, face=FACE_K, kick=KICK_K, slide=SLIDE, versus=VERSUS_K)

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
    leg_R=dict(ankle=(0.19, -0.56, 1.66), pole=(-0.8, 0.0, 0.5), foot=(0.25, -0.75), pitch=30))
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
REN = dict(walk=WALK, neck=NECK, toes=TOES, highkick=HIGHKICK, grin=GRIN, face=FACE_R, kick=KICK_R, slide=SLIDE_R, versus=VERSUS_R)


def clip(who, poses):
    keys = [(i * STEP, poses[n]) for i, n in enumerate(ORDER[who])]
    return {"Intro2": dict(frames=keys[-1][0], loop=False, keys=keys)}
