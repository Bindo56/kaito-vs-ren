"""Shared clips for the states and moves that had none: dashes, air hit, throws, Drive Parry, Drive Rush, crumple,
wall splat, jump attacks, the three special families (Ki Blast 236P, Rising Fist 623P, Cyclone Kick 214K) and Drive
Impact. Strength versions share one set of poses and are each keyed to their own frame data (Kaito's), so the strike
pose lands on the first active frame; the sim stretches every move clip over its total frames.
The sim moves the body (dash distance, jump arcs, Rising Fist's rise): clips only pose it."""
from pose_lib import merged
from clips_basic import STANCE
from clips_core import CROUCH, HIT_SNAP
from clips_air import TUCK, FALL, DIP
from clips_normals import move

OPEN = dict(fist_L=0.15, fist_R=0.15)
# Ki Blast hands on the way to and from the "flower": loosely open, the wrists free to cup the ball at the hip
CUPPED = dict(claw_L=(0.18, 0.21, 0.15), claw_R=(0.18, 0.21, 0.15), spread_L=0, spread_R=0, **OPEN)


def carry(pose, deg=0.0, dx=0.0, dy=0.0, dz=0.0):
    """The pose with the upper body turned by deg about the vertical axis and slid by (dx, dy, dz), the hands going
    with it: fists placed for one hip angle stay in front of the chest when the hips turn or the body steps."""
    import math
    c, s_ = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    hx, hy, hz = pose.get("hips", (0, 0, 0))
    out = dict(pose, hips=(hx + dx, hy + dy, hz + dz))
    rx, ry, rz = pose.get("hips_rot", (0, 0, 0))
    out["hips_rot"] = (rx, ry, rz + deg)

    def turn(v, about=(0.0, 0.0)):
        x, y = v[0] - about[0], v[1] - about[1]
        return (about[0] + x * c - y * s_, about[1] + x * s_ + y * c) + tuple(v[2:])

    for arm in ("arm_L", "arm_R"):
        spec = dict(pose.get(arm, {}))
        if "reach" in spec:
            x, y, z = turn(spec["reach"], (hx, hy))
            spec["reach"] = (x + dx, y + dy, z + dz)
        for k in ("elbow", "hand", "knuckles", "upper", "lower"):
            if k in spec:
                spec[k] = turn(spec[k])
        out[arm] = spec
    return out


# ---------------------------------------------------------------- dashes (MatchFrames: stretched over the dash)
# Forward: the rear foot drives, the body skims low with the lead foot reaching, then both feet land in stance.
DASH_F_PUSH = merged(STANCE, hips=(0.0, 0.0, -0.17), spine=(16, 0, -4), chest=(6, 0, -4), head=(-12, 0, 14),
                     leg_L=dict(ankle=(0.05, -0.40, 0.08), pole=(0.35, -1, 0.3)),
                     leg_R=dict(ankle=(-0.08, 0.38, 0.07), pitch=-35))
DASH_F_GLIDE = merged(STANCE, balance=0, hips=(0.0, -0.04, -0.12), spine=(12, 0, -4), head=(-8, 0, 14),
                      leg_L=dict(ankle=(0.05, -0.36, 0.06), pole=(0.35, -1, 0.3)),
                      leg_R=dict(ankle=(-0.08, 0.10, 0.12), pole=(-0.45, -1, 0.4), pitch=-30))
DASH_F_LAND = merged(STANCE, hips=(0.0, 0.03, -0.16), spine=(9, 0, -4))
# Back: weight rocks back, the rear foot reaches away, a short hop, and the guard stays up the whole way.
DASH_B_PUSH = merged(STANCE, hips=(0.0, 0.08, -0.15), spine=(-2, 0, -4), head=(4, 0, 14),
                     leg_L=dict(ankle=(0.05, -0.32, 0.06), pitch=-30),
                     leg_R=dict(ankle=(-0.08, 0.42, 0.07), pole=(-0.45, -1, 0.2)))
DASH_B_HOP = merged(STANCE, balance=0, hips=(0.0, 0.10, -0.08), spine=(-4, 0, -4), head=(4, 0, 14),
                    leg_L=dict(ankle=(0.05, -0.24, 0.12), pole=(0.35, -1, 0.4), pitch=-25),
                    leg_R=dict(ankle=(-0.08, 0.34, 0.06), pole=(-0.45, -1, 0.2)))
DASH_B_LAND = merged(STANCE, hips=(0.0, 0.06, -0.16), spine=(4, 0, -4))

# ---------------------------------------------------------------- air hit (loops while the body flies)
AIR_HIT_A = merged(STANCE, balance=0, hips=(0.0, 0.12, -0.20), hips_rot=(-48, 0, -12), spine=(-10, 0, 2),
                   chest=(-8, 0, 2), neck=(-8, 0, 6), head=(-12, 0, 8),
                   arm_L=dict(upper=(0.75, 0.25, 0.6), lower=(0.55, 0.1, 0.83), hand=(0.5, 0.1, 0.86)),
                   arm_R=dict(upper=(-0.75, 0.35, 0.55), lower=(-0.6, 0.2, 0.77), hand=(-0.55, 0.2, 0.81)),
                   leg_L=dict(ankle=(0.06, -0.42, 0.30), pole=(0.2, -0.6, 1.0), pitch=20),
                   leg_R=dict(ankle=(-0.10, -0.26, 0.20), pole=(-0.2, -0.6, 1.0), pitch=10),
                   fist_L=0.35, fist_R=0.35)
AIR_HIT_B = merged(AIR_HIT_A, hips_rot=(-54, 0, -8), head=(-16, 0, 6),
                   arm_L=dict(upper=(0.8, 0.35, 0.48), lower=(0.65, 0.2, 0.73), hand=(0.6, 0.2, 0.77)),
                   arm_R=dict(upper=(-0.7, 0.25, 0.67), lower=(-0.5, 0.1, 0.86), hand=(-0.45, 0.1, 0.89)),
                   leg_L=dict(ankle=(0.06, -0.34, 0.24)), leg_R=dict(ankle=(-0.10, -0.36, 0.30)))

# ---------------------------------------------------------------- throws
# The grab itself (Throw / BackThrow): the lead hand shoots out open at collar height with a short step.
GRAB_CHAMBER = merged(STANCE, hips_rot=(0, 0, -30), chest=(3, 0, -8),
                      arm_L=dict(reach=(0.12, -0.52, 1.30), hand=(0.0, -0.9, 0.4)))
GRAB_OUT = merged(STANCE, hips=(0.0, -0.04, -0.13), hips_rot=(0, 0, -18), spine=(10, 0, -4), chest=(4, 0, -6),
                  arm_L=dict(reach=(0.06, -0.80, 1.30), elbow=(0.6, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(-1, 0, 0.3)),
                  arm_R=dict(reach=(-0.06, -0.62, 1.24), elbow=(-0.6, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(1, 0, 0.3)),
                  leg_L=dict(ankle=(0.05, -0.36, 0.0)), **OPEN)
BACK_GRAB_OUT = merged(GRAB_OUT, hips_rot=(0, 0, -40), spine=(10, 0, -10), chest=(4, 0, -10))
# Being thrown (Thrown): yanked off balance by the collar, hands clutching the thrower's arm, then lifted away.
THROWN_GRABBED = merged(STANCE, balance=0, hips=(0.0, -0.04, -0.14), hips_rot=(0, 0, -10), spine=(18, 0, 0),
                        chest=(8, 0, 0), neck=(-14, 0, 0), head=(-16, 0, 2),
                        arm_L=dict(reach=(0.10, -0.50, 1.22), elbow=(1, 0.2, -0.5), hand=(0.0, -0.9, 0.4)),
                        arm_R=dict(reach=(-0.08, -0.46, 1.18), elbow=(-1, 0.2, -0.5), hand=(0.0, -0.9, 0.4)),
                        leg_L=dict(ankle=(0.05, -0.38, 0.05), pitch=-20), fist_L=0.6, fist_R=0.6)
THROWN_LIFTED = merged(THROWN_GRABBED, hips=(0.0, -0.08, -0.06), hips_rot=(-20, 0, -10), spine=(-4, 0, 0),
                       chest=(-6, 0, 0), neck=(-6, 0, 0), head=(-10, 0, 4),
                       arm_L=dict(reach=(0.32, -0.26, 1.42), elbow=(1, 0.3, -0.3), hand=(0.4, -0.5, 0.75)),
                       arm_R=dict(reach=(-0.30, -0.20, 1.40), elbow=(-1, 0.3, -0.3), hand=(-0.4, -0.5, 0.75)),
                       leg_L=dict(ankle=(0.05, -0.30, 0.22), pole=(0.3, -1, 0.5), pitch=10),
                       leg_R=dict(ankle=(-0.08, 0.02, 0.16), pole=(-0.3, -1, 0.5), pitch=0), fist_L=0.4, fist_R=0.4)
# Throw tech: both fighters slap the grab apart with open palms and spring back.
TECH_PUSH = merged(STANCE, hips=(0.0, -0.02, -0.13), hips_rot=(0, 0, -10), spine=(8, 0, -4),
                   arm_L=dict(reach=(0.16, -0.66, 1.30), elbow=(0.8, 0.0, -1), hand=(0.0, -0.4, 0.9)),
                   arm_R=dict(reach=(-0.10, -0.62, 1.26), elbow=(-0.8, 0.0, -1), hand=(0.0, -0.4, 0.9)), **OPEN)
TECH_BACK = merged(STANCE, hips=(0.0, 0.10, -0.15), spine=(-4, 0, -4), head=(6, 0, 14),
                   leg_L=dict(ankle=(0.05, -0.26, 0.02), pitch=-15))

# ---------------------------------------------------------------- Drive Parry and Drive Rush
# Parry: knees bent, both open hands pushed out in front of the chest, chin down behind them.
PARRY = merged(STANCE, hips=(0.0, 0.02, -0.17), hips_rot=(0, 0, -15), spine=(10, 0, -4), chest=(4, 0, -4),
               neck=(-6, 0, 8), head=(-6, 0, 10),
               arm_L=dict(reach=(0.20, -0.50, 1.32), elbow=(0.8, -0.2, -1), hand=(0.15, -0.35, 0.92)),
               arm_R=dict(reach=(-0.14, -0.46, 1.28), elbow=(-0.8, -0.2, -1), hand=(-0.15, -0.35, 0.92)),
               leg_L=dict(ankle=(0.08, -0.30, 0.0)), leg_R=dict(ankle=(-0.12, 0.28, 0.0)), **OPEN)
PARRY_DOWN = merged(PARRY, hips=(0.0, 0.02, -0.185), arm_L=dict(reach=(0.20, -0.52, 1.30)),
                    arm_R=dict(reach=(-0.14, -0.48, 1.26)))
# Parry recovery: released empty-handed, the hands drop and the fighter wobbles back into guard.
PARRY_OPEN = merged(STANCE, hips=(0.0, 0.08, -0.12), spine=(-6, 0, -2), chest=(-4, 0, 0), head=(-2, 0, 8),
                    arm_L=dict(reach=(0.36, -0.36, 1.10), elbow=(1, 0.2, -0.6), hand=(0.2, -0.6, -0.5)),
                    arm_R=dict(reach=(-0.36, -0.34, 1.08), elbow=(-1, 0.2, -0.6), hand=(-0.2, -0.6, -0.5)),
                    fist_L=0.3, fist_R=0.3)
# Drive Rush: a low sprint, chest over the lead knee and the guard up, one stride per 10 frames.
# Reference: a low run, the body pitched well forward over the lead leg, head up on the opponent.
RUSH_A = merged(STANCE, balance=0, hips=(0.0, -0.06, -0.22), hips_rot=(18, 0, -15), spine=(28, 0, -4),
                chest=(8, 0, -4), neck=(-24, 0, 10), head=(-26, 0, 12),
                arm_L=dict(reach=(0.16, -0.74, 0.98), hand=(-0.1, -0.85, 0.5)),
                arm_R=dict(reach=(-0.14, -0.62, 1.00), hand=(0.1, -0.85, 0.5)),
                leg_L=dict(ankle=(0.05, -0.42, 0.04), pole=(0.3, -1, 0.2)),
                leg_R=dict(ankle=(-0.08, 0.36, 0.14), pole=(-0.3, -1, 0.2), pitch=-40))
RUSH_B = merged(RUSH_A, hips=(0.0, -0.02, -0.14),
                leg_L=dict(ankle=(0.05, 0.22, 0.16), pole=(0.3, -1, 0.3), pitch=-40),
                leg_R=dict(ankle=(-0.08, -0.30, 0.04), pole=(-0.3, -1, 0.2), pitch=0))

# ---------------------------------------------------------------- crumple and wall splat
# Crumple: the gut gives, knees buckle and the fighter folds down onto the knees, arms hanging.
CRUMPLE_CLUTCH = merged(STANCE, balance=0, hips=(0.0, 0.06, -0.16), hips_rot=(0, 0, -10), spine=(20, 0, 0),
                        chest=(12, 0, 0), neck=(-6, 0, 0), head=(-4, 0, 2),
                        arm_L=dict(reach=(0.14, -0.30, 1.00), elbow=(1, 0.2, -0.4), hand=(-0.4, -0.3, -0.8)),
                        arm_R=dict(reach=(-0.12, -0.28, 1.02), elbow=(-1, 0.2, -0.4), hand=(0.4, -0.3, -0.8)),
                        fist_L=0.5, fist_R=0.5)
CRUMPLE_BUCKLE = merged(CRUMPLE_CLUTCH, hips=(0.0, 0.04, -0.36), spine=(26, 0, 0), chest=(10, 0, 0),
                        leg_L=dict(ankle=(0.07, -0.20, 0.0), pole=(0.4, -1, 0.0), pitch=-8),
                        leg_R=dict(ankle=(-0.10, 0.20, 0.0), pole=(-0.4, -1, 0.0), pitch=-10),
                        arm_L=dict(reach=(0.24, -0.20, 0.80), elbow=(1, 0.2, -0.2), hand=(0.1, -0.2, -1)),
                        arm_R=dict(reach=(-0.22, -0.16, 0.82), elbow=(-1, 0.2, -0.2), hand=(-0.1, -0.2, -1)),
                        fist_L=0.3, fist_R=0.3)
CRUMPLE_KNEEL = merged(CRUMPLE_BUCKLE, hips=(0.0, 0.10, -0.52), spine=(30, 0, 0), chest=(14, 0, 0), neck=(4, 0, 0),
                       head=(8, 0, 0),
                       leg_L=dict(ankle=(0.10, 0.18, 0.12), pole=(0.2, -1, -0.4), pitch=-75, toe=1.0),
                       leg_R=dict(ankle=(-0.12, 0.30, 0.12), pole=(-0.2, -1, -0.4), pitch=-75, toe=1.0),
                       arm_L=dict(reach=(0.22, -0.16, 0.50), elbow=(1, 0.2, 0.0), hand=(0.0, -0.1, -1)),
                       arm_R=dict(reach=(-0.20, -0.12, 0.52), elbow=(-1, 0.2, 0.0), hand=(0.0, -0.1, -1)),
                       fist_L=0.2, fist_R=0.2)
CRUMPLE_SLUMP = merged(CRUMPLE_KNEEL, hips=(0.0, 0.06, -0.55), spine=(40, 0, 0), chest=(16, 0, 0), head=(12, 0, 0),
                       arm_L=dict(reach=(0.20, -0.30, 0.36)), arm_R=dict(reach=(-0.18, -0.26, 0.38)))
# Wall splat: slammed flat with the back to the wall, arms flung out, then sagging down it.
SPLAT_HIT = merged(STANCE, balance=0, hips=(0.0, 0.16, -0.06), hips_rot=(-14, 0, -8), spine=(-14, 0, 0),
                   chest=(-10, 0, 0), upperchest=(-4, 0, 0), neck=(-10, 0, 4), head=(-14, 0, 6),
                   arm_L=dict(upper=(0.85, 0.35, 0.40), lower=(0.75, 0.40, 0.53), hand=(0.7, 0.4, 0.6)),
                   arm_R=dict(upper=(-0.85, 0.35, 0.40), lower=(-0.75, 0.40, 0.53), hand=(-0.7, 0.4, 0.6)),
                   leg_L=dict(ankle=(0.10, -0.16, 0.08), pole=(0.3, -1, 0.3), pitch=10),
                   leg_R=dict(ankle=(-0.12, 0.06, 0.04), pole=(-0.3, -1, 0.3)), fist_L=0.2, fist_R=0.2)
SPLAT_SAG = merged(SPLAT_HIT, hips=(0.0, 0.14, -0.30), hips_rot=(-6, 0, -8), spine=(6, 0, 0), chest=(4, 0, 0),
                   neck=(8, 0, 4), head=(14, 0, 4),
                   arm_L=dict(upper=(0.7, 0.3, -0.65), lower=(0.4, 0.2, -0.9), hand=(0.35, 0.2, -0.92)),
                   arm_R=dict(upper=(-0.7, 0.3, -0.65), lower=(-0.4, 0.2, -0.9), hand=(-0.35, 0.2, -0.92)),
                   leg_L=dict(ankle=(0.12, -0.24, 0.0), pole=(0.4, -1, 0.0)),
                   leg_R=dict(ankle=(-0.14, 0.0, 0.0), pole=(-0.4, -1, 0.0)))

# ---------------------------------------------------------------- jump attacks (on the jump tuck; the sim flies)
AIR = merged(TUCK, balance=0)
# Reference: air attacks pitch the body into the hit; the heavy punch dives almost flat, the kicks lean back.
J_LP = merged(AIR, hips_rot=(10, 0, -25), chest=(6, 0, -12), head=(-10, 0, 20),
              arm_L=dict(reach=(0.06, -0.78, 1.16), elbow=(0.6, 0.0, -1), hand=(0.0, -1.0, -0.2), knuckles=(-1, 0, 0.15)))
J_MP = merged(AIR, hips_rot=(12, 0, 0), spine=(18, 0, 6), chest=(6, 0, 8), head=(-14, 0, 0),
              arm_L=dict(reach=(0.18, -0.52, 1.28), elbow=(0.8, -0.2, -1), hand=(-0.05, -0.8, 0.6)),
              arm_R=dict(reach=(-0.02, -0.80, 1.08), elbow=(-0.6, 0.0, -1), hand=(0.0, -1.0, -0.3), knuckles=(1, 0, 0.15)))
J_HP_UP = merged(AIR, hips_rot=(0, 0, -35), spine=(6, 0, -10), chest=(-4, 0, -8),
                 arm_R=dict(reach=(-0.20, -0.02, 1.70), elbow=(-1, 0.4, 0.2), hand=(0.0, 0.2, 1.0)))
# Reference: one fist drives down and forward while the other pulls back beside the chest.
J_HP = merged(AIR, hips_rot=(32, 0, 10), spine=(22, 0, 8), chest=(8, 0, 8), head=(-30, 0, 0),
              arm_L=dict(reach=(0.32, -0.12, 1.08), elbow=(0.8, 0.6, -0.4), hand=(-0.2, -0.6, 0.7), knuckles=(-0.25, 0.4, 1)),
              arm_R=dict(reach=(-0.02, -0.88, 0.86), elbow=(-0.6, 0.4, -1), hand=(0.0, -0.7, -0.7), knuckles=(1, 0, 0.0)))
J_LK = merged(AIR, spine=(8, 0, -4),
              leg_L=dict(ankle=(0.08, -0.58, 0.30), pole=(0.2, -0.6, 1.0), foot=(0.0, -1.0), pitch=10))
J_MK = merged(AIR, hips_rot=(-12, 0, -45), spine=(2, 0, -8), chest=(-2, 0, -8), head=(-4, 0, 24),
              leg_L=dict(ankle=(0.12, -0.82, 0.22), pole=(0.6, -0.5, 0.6), foot=(0.0, -1.0), pitch=0),
              leg_R=dict(ankle=(-0.08, 0.05, 0.40), pole=(-0.2, -1, 0.6), pitch=-30))
J_HK_CHAMBER = merged(AIR, hips_rot=(0, 0, 10), leg_R=dict(ankle=(-0.30, -0.10, 0.50), pole=(-0.8, -0.4, 0.4)))
J_HK = merged(AIR, hips_rot=(-15, 0, 60), spine=(-6, 0, 10), chest=(-4, 0, 8), head=(4, 0, -14),
              arm_L=dict(reach=(0.40, -0.30, 1.30), elbow=(1, 0.2, -0.5), hand=(0.2, -0.8, 0.5)),
              arm_R=dict(reach=(0.10, -0.24, 1.10), elbow=(0.0, -1.0, -0.5), hand=(0.6, -0.2, -0.7)),
              leg_L=dict(ankle=(0.05, 0.05, 0.38), pole=(0.3, -1, 0.6), pitch=-30),
              leg_R=dict(ankle=(-0.02, -0.82, 0.62), pole=(-1.0, 0.0, 0.3), foot=(0.6, -0.8), pitch=10))

# ---------------------------------------------------------------- Ki Blast (236P)
# Both hands cup at the rear hip as the body coils, then the heels of both palms drive straight out.
# Reference: the chest opens fully to the camera on the coil, then the body turns through until the shoulders line up
# with the fight line (rear shoulder forward) in a long, low lunge with the rear leg straight.
KI_CHAMBER = merged(STANCE, hips=(0.0, 0.08, -0.22), hips_rot=(0, 0, -55), spine=(6, 0, -16), chest=(2, 0, -12),
                    neck=(-2, 0, 36), head=(-2, 0, 38),
                    leg_L=dict(ankle=(0.06, -0.42, 0.0), pole=(0.5, -1, 0.0)), leg_R=dict(ankle=(-0.10, 0.34, 0.0)),
                    arm_L=dict(reach=(-0.14, -0.34, 1.06), elbow=(0.6, -0.6, -1), hand=(-0.7, -0.2, 0.4)),
                    arm_R=dict(reach=(-0.30, -0.22, 1.00), elbow=(-0.8, 0.4, -1), hand=(0.4, -0.3, 0.8)), **CUPPED)
KI_OUT = merged(STANCE, hips=(0.0, -0.08, -0.27), hips_rot=(0, 0, 2), spine=(20, 0, -4), chest=(6, 0, -2),
                neck=(-6, 0, -22), head=(-6, 0, -24),
                # Reference: arms driven straight out, wrists together, both palms toward the opponent; the rear
                # (right) hand on top with fingers up, the lead (left) hand below with fingers down, so the arms
                # don't cross. (The solver reads the knuckle line little-to-index.)
                arm_L=dict(reach=(0.02, -0.74, 1.04), elbow=(0.2, 0.0, -1), hand=(0.0, -0.3, -0.95), knuckles=(1, 0, 0)),
                arm_R=dict(reach=(0.02, -0.75, 1.13), elbow=(-0.8, 0.0, -1), hand=(0.0, -0.3, 0.95), knuckles=(1, 0, 0)),
                # "flower" hands: fingers fanned wide and hooked at the middle and end joints
                claw_L=(0.3, 0.6, 0.45), claw_R=(0.3, 0.6, 0.45), spread_L=25, spread_R=25,
                leg_L=dict(ankle=(0.15, -0.56, 0.0), pole=(0.8, -1, 0.0), foot=(0.3, -1.0)),
                leg_R=dict(ankle=(-0.21, 0.44, 0.0), pole=(-0.8, -1, 0.0), foot=(-0.5, -0.85)), **OPEN)
KI_HOLD = merged(KI_OUT, spine=(17, 0, -2), arm_L=dict(reach=(0.02, -0.72, 1.02)), arm_R=dict(reach=(0.02, -0.73, 1.11)))

# ---------------------------------------------------------------- Rising Fist (623P)
# Dip with the rear fist low, then drive straight up: rear fist overhead, lead knee high, rear leg hanging.
RF_DIP = merged(CROUCH, hips=(0.0, 0.04, -0.30), hips_rot=(0, 0, -40), spine=(14, 0, -10), chest=(8, 0, -10),
                arm_R=dict(reach=(-0.12, -0.30, 0.82), elbow=(-0.8, 0.5, -0.5), hand=(0.1, -0.6, 0.8)))
# Reference: the body rises leaning well forward into the opponent, the fist driving up and forward, not straight up.
RF_RISE = merged(STANCE, balance=0, hips=(0.0, -0.06, 0.06), hips_rot=(22, 0, 15), spine=(-4, 0, 10), chest=(-6, 0, 10),
                 neck=(6, 0, -6), head=(10, 0, -6),
                 arm_L=dict(reach=(0.36, -0.18, 1.12), elbow=(0.8, 0.4, -0.4), hand=(0.05, -0.9, 0.4), knuckles=(-0.2, 0, 1)),
                 arm_R=dict(reach=(-0.02, -0.66, 1.86), elbow=(-0.4, 0.3, -1), hand=(0.0, -0.45, 0.9), knuckles=(1, 0, 0)),
                 leg_L=dict(ankle=(0.17, -0.20, 0.48), pole=(0.8, -1, 0.6), pitch=-30),
                 leg_R=dict(ankle=(-0.14, 0.12, 0.16), pole=(-0.5, -1, 0.3), pitch=-55))
RF_FALL = merged(FALL, balance=0, arm_L=dict(reach=(0.30, -0.42, 1.20)),
                 arm_R=dict(reach=(-0.10, -0.36, 1.50), elbow=(-0.8, 0.2, -0.6), hand=(0.0, -0.6, 0.8)))

# ---------------------------------------------------------------- Cyclone Kick (214K)
# Hop up and spin: the rear leg sweeps round straight out at hip height, the other leg tucked, arms in to spin fast.
CK_HOP = merged(carry(STANCE, -15, dz=0.09), balance=0, spine=(4, 0, -8),
                leg_L=dict(ankle=(0.05, -0.12, 0.22), pole=(0.3, -1, 0.5), pitch=-15),
                leg_R=dict(ankle=(-0.12, 0.12, 0.14), pole=(-0.3, -1, 0.3), pitch=-15))
# Reference: the body leans back away from the kicking leg, which sweeps round straight and a little above the hips.
CK_SPIN = dict(balance=0, hips=(0.0, 0.0, 0.10), hips_rot=(-20, 0, 0), spine=(-8, 0, 0), chest=(0, 0, 0),
               upperchest=(0, 0, 0), neck=(0, 0, 0), head=(0, 0, 0),
               arm_L=dict(reach=(0.30, -0.22, 1.44), elbow=(1, 0.2, -0.5), hand=(-0.3, -0.6, 0.7)),
               arm_R=dict(reach=(-0.28, -0.24, 1.42), elbow=(-1, 0.2, -0.5), hand=(0.3, -0.6, 0.7)),
               leg_L=dict(ankle=(0.06, -0.02, 0.48), pole=(0.3, -1, 0.5), foot=(0.2, -1.0), pitch=-40),
               leg_R=dict(ankle=(-0.86, -0.04, 1.04), pole=(0.0, 0.0, 1.0), foot=(-0.3, -1.0), pitch=0),
               fist_L=1.0, fist_R=1.0)


def cyclone(startup, active, recovery, spins=None):
    """Hop, spin through the active frames (half a turn per 3 frames, at least one full turn), drop and land.
    Keyed every frame through the spin so the leg sweeps a circle instead of cutting across it."""
    frames = startup + active - 1 + recovery
    hit = startup - 1
    end = hit + active - 1
    turns = spins or max(1, round(active / 6.0))
    keys = [(0, STANCE), (max(1, hit - 4), CK_HOP)]
    start_turn = 0.0  # the spin starts square; every pose before it is in the same (unturned) frame
    for f in range(hit - 2, end + 3):
        t = (f - (hit - 2)) / float(end + 2 - (hit - 2))
        keys.append((f, merged(CK_SPIN, turn=start_turn + 360.0 * turns * t)))
    land = end + max(3, recovery // 3)
    # land facing the way the spin ended (whole turns), so no in-between swings the body back round
    keys += [(land, merged(DIP, balance=0, turn=start_turn + 360.0 * turns)), (frames, STANCE)]
    return dict(frames=frames, loop=False, planted=True, keys=keys)


# ---------------------------------------------------------------- Drive Impact
# A huge wind-up (armoured), then a rear-hand straight through the opponent with the whole body behind it.
DI_WIND = merged(STANCE, hips=(0.0, 0.10, -0.16), hips_rot=(0, 0, -60), spine=(-2, 0, -16), chest=(-4, 0, -12),
                 neck=(0, 0, 34), head=(0, 0, 36),
                 arm_L=dict(reach=(0.16, -0.50, 1.30), elbow=(0.8, -0.2, -1), hand=(0.1, -0.5, 0.85)),
                 arm_R=dict(reach=(-0.44, 0.16, 1.24), elbow=(-0.6, 0.6, -0.6), hand=(0.2, -0.4, 0.9)),
                 leg_L=dict(ankle=(0.16, -0.20, 0.08), pole=(0.8, -1, 0.3)),
                 leg_R=dict(pole=(-1.0, -0.4, 0.0), foot=(-0.9, -0.4)))
# Reference: the hips and shoulders turn right through, rear shoulder leading, the head held on the opponent.
DI_OUT = merged(STANCE, hips=(0.0, -0.14, -0.24), hips_rot=(6, 0, 25), spine=(12, 0, 18), chest=(6, 0, 14),
                upperchest=(2, 0, 6), neck=(-8, 0, -22), head=(-8, 0, -22),
                arm_L=dict(reach=(0.30, -0.42, 1.18), elbow=(1, 0.2, -0.6), hand=(-0.2, -0.6, 0.7)),
                arm_R=dict(reach=(0.00, -0.88, 1.24), elbow=(-0.6, 0.0, -1), hand=(0.0, -1.0, 0.05), knuckles=(1, 0, 0.15),
                           shrug=(0, 0, 10)),
                leg_L=dict(ankle=(0.14, -0.50, 0.0), pole=(0.7, -1, 0.0), foot=(0.4, -0.9)),
                # rear foot stays flat on the floor, turned out with the hips (the reference pushes off a planted heel)
                leg_R=dict(ankle=(-0.20, 0.36, 0.0), pole=(-0.8, -1, 0.0), foot=(-0.65, -0.76)))

# Kaito's frame data per strength (startup, active, recovery).
KI = {"236LP": (16, 1, 30), "236MP": (14, 1, 30), "236HP": (12, 1, 30), "236PP": (12, 1, 30)}
RISING = {"623LP": (5, 10, 30), "623MP": (6, 7, 40), "623HP": (7, 8, 44), "623PP": (6, 8, 44)}
CYCLONE = {"214LK": (12, 6, 20), "214MK": (14, 6, 20), "214HK": (16, 8, 22), "214KK": (13, 6, 18)}

CLIPS = {
    "DashForward": dict(frames=18, loop=False, planted=True, keys=[
        (0, STANCE), (3, DASH_F_PUSH), (9, DASH_F_GLIDE), (14, DASH_F_LAND), (18, STANCE)]),
    "DashBack": dict(frames=18, loop=False, planted=True, keys=[
        (0, STANCE), (3, DASH_B_PUSH), (9, DASH_B_HOP), (14, DASH_B_LAND), (18, STANCE)]),
    "AirHit": dict(frames=24, loop=True, planted=True, keys=[(0, AIR_HIT_A), (12, AIR_HIT_B), (24, AIR_HIT_A)]),
    "Thrown": dict(frames=30, loop=False, planted=True, keys=[
        (0, STANCE), (3, THROWN_GRABBED), (14, merged(THROWN_GRABBED, spine=(22, 0, 0))), (26, THROWN_LIFTED),
        (30, THROWN_LIFTED)]),
    "ThrowTech": dict(frames=20, loop=False, planted=True, keys=[(0, STANCE), (3, TECH_PUSH), (7, TECH_PUSH), (13, TECH_BACK), (20, STANCE)]),
    "Throw": move(STANCE, GRAB_CHAMBER, GRAB_OUT, 5, 3, 23, planted=True),
    "BackThrow": move(STANCE, GRAB_CHAMBER, BACK_GRAB_OUT, 5, 3, 23, planted=True),
    "Parry": dict(frames=24, loop=True, planted=True, keys=[(0, PARRY), (12, PARRY_DOWN), (24, PARRY)]),
    "ParryRecovery": dict(frames=33, loop=False, planted=True, keys=[(0, PARRY), (5, PARRY_OPEN), (16, PARRY_OPEN), (33, STANCE)]),
    "DriveRush": dict(frames=20, loop=True, planted=True, keys=[(0, RUSH_A), (10, RUSH_B), (20, RUSH_A)]),
    "Crumple": dict(frames=60, loop=False, planted=True, keys=[
        (0, HIT_SNAP), (4, CRUMPLE_CLUTCH), (16, CRUMPLE_BUCKLE), (28, CRUMPLE_KNEEL), (60, CRUMPLE_SLUMP)]),
    "WallSplat": dict(frames=60, loop=False, planted=True, keys=[(0, HIT_SNAP), (3, SPLAT_HIT), (24, SPLAT_HIT), (60, SPLAT_SAG)]),
    "j.LP": move(AIR, AIR, J_LP, 4, 4, 10, follow=AIR, planted=True),
    "j.MP": move(AIR, AIR, J_MP, 8, 4, 12, follow=AIR, planted=True),
    "j.HP": move(AIR, J_HP_UP, J_HP, 9, 5, 14, follow=AIR, planted=True),
    "j.LK": move(AIR, AIR, J_LK, 6, 5, 10, follow=AIR, planted=True),
    "j.MK": move(AIR, AIR, J_MK, 7, 5, 12, follow=AIR, planted=True),
    "j.HK": move(AIR, J_HK_CHAMBER, J_HK, 10, 6, 14, follow=AIR, planted=True),
    "DI": move(STANCE, DI_WIND, DI_OUT, 26, 2, 35, follow=merged(DI_OUT, spine=(8, 0, 6), chest=(2, 0, 6)), planted=True),
}
CLIPS.update({k: move(STANCE, KI_CHAMBER, KI_OUT, *v, follow=KI_HOLD, planted=True) for k, v in KI.items()})
CLIPS.update({k: move(STANCE, RF_DIP, RF_RISE, *v, follow=RF_FALL, planted=True) for k, v in RISING.items()})
CLIPS.update({k: cyclone(*v) for k, v in CYCLONE.items()})
