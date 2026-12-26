"""The finishers: what the winner and the loser do in them that no clip of the fight shows. Sampled by time on the clock of each shot
(View/Finishers); the kicks, the walk and the victory pose in between are the clips of the fight.

  Dazed         the loser, still on his feet after the last blow: a loop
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
from pose_lib import merged

BLOW, SNAP = 122, 34

FEET = dict(leg_L=dict(STANCE["leg_L"], pitch=0), leg_R=dict(STANCE["leg_R"], pitch=0))
GUARD = {**CONTROLS, **STANCE, **FEET, "fist_L": 1.0, "fist_R": 1.0, "balance": 0.0}

# ---------------------------------------------------------------- the loser
# Bent, both arms hanging in front of him, the chin on the chest.
SLACK = merged(
    GUARD, hips=(0.0, 0.05, -0.150), hips_rot=(8, 0, -20), spine=(15, 0, 0), chest=(13, 0, 2), upperchest=(4, 0, 0), neck=(8, 0, 6), head=(12, 0, 8),
    arm_L=dict(reach=(0.25, -0.40, 0.76), elbow=(0.6, 0.8, -0.3), hand=(0.02, -0.25, -1), knuckles=(-0.35, -1, 0.1)),
    arm_R=dict(reach=(-0.23, -0.31, 0.74), elbow=(-0.6, 0.8, -0.3), hand=(-0.02, -0.25, -1), knuckles=(0.35, -1, 0.1)),
    fist_L=0.28, fist_R=0.28)
LOOP = 120


def dazed():
    """The weight goes round over the feet, the trunk follows it, and head and arms swing after the trunk."""
    keys = []
    for f in range(LOOP + 1):
        a = 2 * math.pi * f / LOOP

        def late(by, times=1):
            return math.sin(times * a - by)
        p = merged(
            SLACK, hips=add(SLACK["hips"], (0.045 * late(0), 0.030 * late(1.3), -0.016 * late(0.4, 2))),
            hips_rot=add(SLACK["hips_rot"], (3.0 * late(1.6), 4.0 * late(0.1), 4 * late(0.7))),
            spine=add(SLACK["spine"], (3.0 * late(1.9), -3.5 * late(0.5), 3 * late(1.0))),
            chest=add(SLACK["chest"], (3.0 * late(2.3, 2), -3.0 * late(0.9), 4 * late(1.4))),
            neck=add(SLACK["neck"], (4 * late(2.6), 5 * late(1.2), 3 * late(1.6))), head=add(SLACK["head"], (6 * late(2.9), 9 * late(1.5), 7 * late(1.9))))
        for s, sign in (("L", 1), ("R", -1)):
            arm = SLACK["arm_" + s]
            p["arm_" + s] = dict(arm, reach=add(arm["reach"], (0.075 * late(1.5), 0.05 * late(2.6) - 0.02 * sign * late(1.0), 0.018 * late(0.6, 2))),
                                 hand=add(arm["hand"], (0.20 * late(2.4), 0.12 * late(3.2), 0)))
        keys.append((f, p))
    return dict(frames=LOOP, loop=True, keys=keys)


def clip(frames, keys, first=0, **life):
    at = through(keys)
    return dict(frames=frames, loop=False, keys=[(f, alive(at(f), f, **life)) for f in range(first, frames + 1)])


CLAW = dict(claw_L=(0.45, 0.75, 0.45), claw_R=(0.45, 0.75, 0.45), claw_mix_L=1.0, claw_mix_R=1.0, spread_L=9.0, spread_R=9.0)


def open_hands(p):
    return {**p, "fist_L": 0.22, "fist_R": 0.22}


# The statue: chest open, one hand up against the cold, the other still at the ice on his thigh, the face turned to the light.
STATUE = open_hands(merged(
    GUARD, hips=(-0.015, 0.05, -0.105), hips_rot=(-4, 3, -16), spine=(-7, -3, -6), chest=(-11, -3, -8), upperchest=(-4, 0, 0), neck=(-6, -3, 4), head=(-15, -5, 6),
    arm_L=dict(reach=(0.38, -0.44, 1.50), elbow=(1, 0.0, -0.7), hand=(0.10, -0.55, 1), knuckles=(-0.8, 0.3, 0.6)),
    arm_R=dict(reach=(-0.36, -0.20, 1.02), elbow=(-1, 0.5, 0.0), hand=(-0.25, -0.75, -0.55), knuckles=(0.4, -0.6, 0.6))))


def freeze():
    look = open_hands(merged(SLACK, hips=(0.0, 0.06, -0.12), hips_rot=(4, 0, -20), spine=(12, 0, 0), chest=(12, 0, 0), neck=(14, 0, 2), head=(24, 0, 2),
                             arm_L=dict(reach=(0.42, -0.30, 1.00), elbow=(0.9, 0.5, -0.2), hand=(0.4, -0.8, -0.2), knuckles=(-0.4, -0.3, 0.9)),
                             arm_R=dict(reach=(-0.42, -0.22, 0.98), elbow=(-0.9, 0.5, -0.2), hand=(-0.4, -0.8, -0.2), knuckles=(0.4, -0.3, 0.9))))
    pull_l = merged(look, hips=(-0.055, 0.10, -0.075), hips_rot=(10, -7, -34), spine=(20, 5, -6), chest=(14, 4, -4), neck=(6, 0, 10), head=(16, 0, 16),
                    arm_L=dict(reach=(0.20, -0.42, 0.68), elbow=(1, 0.5, 0.1), hand=(-0.35, -0.5, -0.9), knuckles=(-0.7, -0.4, 0.4)),
                    arm_R=dict(reach=(-0.02, -0.42, 0.72), elbow=(-1, 0.4, 0.2), hand=(0.35, -0.5, -0.9), knuckles=(0.7, -0.4, 0.4)))
    give = merged(pull_l, hips=(-0.03, 0.05, -0.150), spine=(26, 3, -4), head=(10, 0, 12))
    pull_r = merged(look, hips=(0.050, -0.01, -0.085), hips_rot=(8, 8, -4), spine=(20, -6, 4), chest=(13, -4, 6), neck=(4, 0, -8), head=(14, 0, -14),
                    arm_L=dict(reach=(0.10, -0.12, 0.78), elbow=(1, 0.3, 0.1), hand=(-0.35, -0.3, -0.9), knuckles=(-0.7, -0.4, 0.4)),
                    arm_R=dict(reach=(-0.24, -0.08, 0.72), elbow=(-1, 0.5, 0.2), hand=(0.35, -0.3, -0.9), knuckles=(0.7, -0.4, 0.4)))
    up = open_hands(merged(STATUE, hips=(0.0, 0.05, -0.115), spine=(4, 0, 8), chest=(-2, 0, 12), neck=(-4, 0, -4), head=(-4, 4, -10),
                           arm_L=dict(reach=(0.34, -0.42, 1.26)), arm_R=dict(reach=(-0.36, -0.40, 1.22), hand=(-0.1, -0.6, 0.8), knuckles=(0.7, 0.3, 0.6))))
    twist = merged(up, hips_rot=(-2, -4, -28), spine=(-2, -4, -14), chest=(-8, -4, -18), neck=(-4, -4, 10), head=(-12, -6, 14),
                   arm_L=dict(reach=(0.30, -0.50, 1.40)), arm_R=dict(reach=(-0.40, -0.18, 1.18)))
    back = merged(up, spine=(-4, 3, 4), chest=(-8, 3, 6), head=(-10, 4, -8), arm_L=dict(reach=(0.42, -0.38, 1.42)), arm_R=dict(reach=(-0.38, -0.26, 1.08)))
    keys = [(-10, SLACK), (6, SLACK), (18, look), (34, pull_l), (42, give), (49, pull_l), (66, pull_r), (74, merged(pull_r, hips=(0.03, 0.01, -0.14))), (81, pull_r),
            (96, up), (111, twist), (127, back), (142, merged(STATUE, head=(-10, -3, 2), arm_L=dict(reach=(0.36, -0.46, 1.46)))), (158, STATUE), (200, STATUE)]
    at = through(keys)
    out = []
    for f in range(171):
        on = 1 - ease(f, 128, 156)                          # colder and colder, and then not even breath
        p = alive(at(f), f, life=on, sway=0.004)
        shiver = 0.0035 * ease(f, 60, 100) * on
        out.append((f, {**p, "hips": add(p["hips"], (shiver * math.sin(f * 2.3), shiver * math.sin(f * 1.7), 0)),
                        "head": add(p["head"], (0, 260 * shiver * math.sin(f * 2.0), 0))}))
    return dict(frames=170, loop=False, keys=out)


def drown():
    """Hit by the water from the front and carried up; then nothing holds him, and arms and legs go where the water goes."""
    def leg(side, x, back, up, pitch, knee=0.5):
        s = 1 if side == "L" else -1
        return dict(ankle=(x * s, back, up), pole=(0.35 * s, -1, knee), foot=(0.25 * s, -1.0), pitch=pitch)
    hit = open_hands(merged(SLACK, hips=(0.0, 0.16, -0.12), hips_rot=(-10, 0, -14), spine=(16, 0, 0), chest=(14, 0, 0), neck=(10, 0, 0), head=(16, 0, 0),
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
    return clip(240, [(-8, SLACK), (4, SLACK), (14, hit), (34, rise), (56, fight), (76, rise), (104, limp), (150, drift), (196, limp), (240, sunk)], sway=0.0, ride=0.4, breath=0.0)


COAL = open_hands(merged(
    GUARD, hips=(0.0, 0.10, -0.150), hips_rot=(4, 0, -24), spine=(12, 3, -4), chest=(8, 3, -6), neck=(0, 0, 10), head=(-6, 4, 10),
    arm_L=dict(reach=(0.30, -0.50, 1.20), elbow=(1, 0.1, -0.5), hand=(0.05, -0.8, 0.6), knuckles=(-0.7, 0.2, 0.7)),
    arm_R=dict(reach=(-0.16, -0.34, 1.36), elbow=(-1, 0.1, -0.5), hand=(0.35, -0.3, 0.9), knuckles=(0.6, 0.6, 0.4))))


# ---------------------------------------------------------------- the winners
def breath():
    knee, ankle = KNEE_STYLE["knee"], KNEE_STYLE["ankle"]

    def down(name):
        p = _on_knee(KNEE_STYLE[name], knee, ankle)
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
    for f in range(181):
        if f < BLOW:
            p = alive(keys(f), f, life=0.4, sway=0.004, ride=0.4, breath=0)
            t = max(0.0, (f - 117) / (BLOW - 117))
            if t > 0:
                from pose_lib import blend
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
                sway=0.003, life=0.6)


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
    return clip(120, [(-8, calm), (6, calm), (28, raise_), (46, lay), (66, lay), (72, more), (90, more), (120, away)], sway=0.003, life=0.8)


CLIPS = {
    "Dazed": dazed(), "FinishBreath": breath(), "FinishFreeze": freeze(), "FinishFire": fire(), "FinishTide": tide(), "FinishDrown": drown(), "FinishTouch": touch(),
    "FinishCoal": dict(frames=60, loop=False, keys=[(0, COAL), (60, merged(COAL, head=(-4, 4, 11)))]),
}
