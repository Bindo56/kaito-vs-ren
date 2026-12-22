"""Standing and crouching normals (besides 5LP). Timing uses Kaito's frame data; the sim stretches each clip over
the move's startup + active - 1 + recovery, so the strike pose lands on the first active frame for both fighters."""
from pose_lib import merged
from clips_basic import STANCE
from clips_core import CROUCH


def move(base, chamber, strike, startup, active, recovery, follow=None, planted=False):
    """Keys: base > chamber > strike (held through the active frames) > follow-through > base."""
    frames = startup + active - 1 + recovery
    hit = startup - 1
    keys = [(0, base)]
    if hit >= 2:
        keys.append((max(1, hit - max(1, startup // 3)), chamber))
    keys += [(hit, strike), (hit + active - 1, strike) if active > 1 else None]
    keys = [k for k in keys if k]
    back = hit + active - 1 + max(2, recovery * 2 // 5)
    keys.append((back, follow or chamber))
    keys.append((frames, base))
    return dict(frames=frames, loop=False, keys=keys, planted=planted)


# ---------------------------------------------------------------- standing punches (rear hand)
# Rear straight: the rear heel lifts and pivots, hips and shoulders turn square, the rear fist drives in a straight
# line to the target and the lead fist comes back to the chin.
CHIN_GUARD_L = dict(reach=(0.15, -0.38, 1.38), elbow=(0.8, -0.2, -1), hand=(-0.05, -0.8, 0.6), knuckles=(-0.25, 0.4, 1))
MP_CHAMBER = merged(STANCE, hips_rot=(0, 0, -30), chest=(3, 0, -8),
                    arm_R=dict(reach=(-0.10, -0.26, 1.30), elbow=(-1, 0.4, -0.6), hand=(0.1, -0.9, 0.42), knuckles=(0.6, 0, 0.8)))
MP_OUT = merged(STANCE, hips=(0.0, -0.02, -0.12), hips_rot=(0, 0, 0), spine=(8, 0, 6), chest=(4, 0, 10),
                upperchest=(2, 0, 4), neck=(-4, 0, -4), head=(-4, 0, -2),
                arm_L=CHIN_GUARD_L,
                arm_R=dict(reach=(-0.02, -0.80, 1.30), elbow=(-0.6, 0.0, -1), hand=(0.0, -1.0, 0.2), knuckles=(1, 0, 0.15),
                           shrug=(0, 0, 10)),
                leg_R=dict(foot=(-0.2, -1.0), pitch=30))
HP_CHAMBER = merged(STANCE, hips=(0.0, 0.05, -0.12), hips_rot=(0, 0, -38), spine=(4, 0, -10), chest=(2, 0, -10),
                    arm_R=dict(reach=(-0.16, -0.18, 1.34), elbow=(-1, 0.5, -0.5), hand=(0.1, -0.9, 0.42), knuckles=(0.6, 0, 0.8)))
HP_OUT = merged(STANCE, hips=(0.0, -0.09, -0.15), hips_rot=(0, 0, 8), spine=(12, 0, 8), chest=(4, 0, 12),
                upperchest=(2, 0, 6), neck=(-6, 0, -8), head=(-6, 0, -6),
                arm_L=dict(CHIN_GUARD_L, reach=(0.21, -0.46, 1.38)),
                arm_R=dict(reach=(0.0, -0.92, 1.42), elbow=(-0.6, 0.0, -1), hand=(0.0, -1.0, 0.28), knuckles=(1, 0, 0.15),
                           shrug=(0, 0, 14)),
                leg_L=dict(ankle=(0.05, -0.36, 0.0)), leg_R=dict(ankle=(-0.08, 0.30, 0.0), foot=(-0.2, -1.0), pitch=35))

# ---------------------------------------------------------------- standing kicks
LK_CHAMBER = merged(STANCE, hips=(0.0, 0.05, -0.07), spine=(2, 0, -4),
                    leg_R=dict(pole=(-1.0, -0.45, 0.0), foot=(-0.85, -0.5)),
                    leg_L=dict(ankle=(0.17, -0.18, 0.30), pole=(0.5, -1, 0.3)))
LK_OUT = merged(STANCE, hips=(0.0, 0.07, -0.08), hips_rot=(0, 0, -45), spine=(-6, 0, -4), chest=(-2, 0, -4), head=(4, 0, 12),
                leg_R=dict(pole=(-1.0, -0.45, 0.0), foot=(-0.85, -0.5)),
                leg_L=dict(ankle=(0.20, -0.62, 0.22), pole=(0.6, -1, 0.5), foot=(0.0, -1.0), pitch=30))
MK_CHAMBER = merged(STANCE, hips=(0.0, 0.02, -0.08), hips_rot=(0, 0, 10), spine=(0, 0, -6),
                    leg_L=dict(foot=(0.8, -0.6), pole=(0.9, -0.5, 0.0)),
                    arm_R=dict(reach=(-0.22, -0.36, 1.26), elbow=(-1, 0.3, -0.6)), arm_L=dict(reach=(0.20, -0.46, 1.24)),
                    leg_R=dict(ankle=(-0.16, -0.14, 0.40), pole=(-0.4, -1, 0.5), foot=(0.0, -1.0)))
MK_OUT = merged(STANCE, hips=(0.0, 0.04, -0.08), hips_rot=(0, 0, 50), spine=(-10, 0, -12), chest=(-4, 0, -8), head=(8, 0, 6),
                arm_L=dict(reach=(0.30, -0.24, 1.40), elbow=(0.3, 0.3, -1.0), hand=(0.3, -0.4, 0.8)),
                arm_R=dict(reach=(-0.38, 0.02, 1.02), elbow=(-0.6, 0.6, -0.6), hand=(-0.2, 0.3, -0.9)),
                leg_L=dict(foot=(0.8, -0.6), pole=(0.9, -0.5, 0.0)),
                leg_R=dict(ankle=(-0.06, -0.78, 0.42), pole=(-0.2, -0.5, 1.0), foot=(0.0, -1.0), pitch=20))
HK_CHAMBER = merged(STANCE, hips=(0.0, 0.03, -0.08), hips_rot=(0, 0, 10), spine=(-4, 0, 4),
                    arm_R=dict(reach=(-0.22, -0.36, 1.26), elbow=(-1, 0.3, -0.6)), arm_L=dict(reach=(0.20, -0.46, 1.24)),
                    leg_L=dict(foot=(0.7, -0.7), pole=(0.7, -0.7, 0.0)),
                    leg_R=dict(ankle=(-0.30, -0.15, 0.55), pole=(-0.8, -0.4, 0.4), foot=(-0.3, -1.0)))
# The pelvis tips back under the kick (as in the reference) so the kicking thigh does not fold into the hip.
HK_OUT = merged(STANCE, hips=(0.0, 0.05, -0.08), hips_rot=(-14, 0, 70), spine=(-6, 0, 10), chest=(-4, 0, 8),
                neck=(6, 0, -10), head=(6, 0, -12),
                # the lead fist guards the face in front of the turned chest, elbow down
                arm_L=dict(reach=(0.34, -0.14, 1.40), elbow=(0.3, 0.4, -1.0), hand=(0.5, -0.3, 0.8)),
                # the rear arm swings down across the turned chest, opposite the kicking leg
                arm_R=dict(reach=(0.14, -0.26, 1.02), elbow=(0.0, -1.0, -0.5), hand=(0.6, -0.2, -0.7)),
                leg_L=dict(foot=(0.9, -0.4), pole=(0.9, -0.4, 0.0)),
                leg_R=dict(ankle=(0.05, -0.70, 0.78), pole=(-1.0, 0.0, 0.3), foot=(0.6, -0.8), pitch=10))

# ---------------------------------------------------------------- crouching normals
CROUCH_CHIN_L = dict(reach=(0.08, -0.36, 1.13), elbow=(0.8, -0.2, -1), hand=(-0.05, -0.8, 0.6), knuckles=(-0.25, 0.4, 1))
C2LP_CHAMBER = merged(CROUCH, arm_L=dict(reach=(0.10, -0.60, 1.10), hand=(-0.05, -0.9, 0.4), knuckles=(-0.6, 0, 0.8)))
C2LP_OUT = merged(CROUCH, chest=(6, 0, -10), neck=(-10, 0, 18), head=(-10, 0, 20),
                  arm_L=dict(reach=(0.06, -0.86, 1.08), elbow=(0.6, 0.0, -1), hand=(0.0, -1.0, 0.2), knuckles=(-1, 0, 0.15),
                             shrug=(0, 0, -10)))
C2MP_CHAMBER = merged(CROUCH, chest=(6, 0, -8),
                      arm_R=dict(reach=(-0.10, -0.30, 1.06), elbow=(-1, 0.4, -0.6), hand=(0.1, -0.9, 0.42), knuckles=(0.6, 0, 0.8)))
C2MP_OUT = merged(CROUCH, hips_rot=(0, 0, -6), spine=(18, 0, 6), chest=(6, 0, 10), neck=(-10, 0, 0), head=(-10, 0, 2),
                  arm_L=CROUCH_CHIN_L,
                  arm_R=dict(reach=(-0.02, -0.84, 1.06), elbow=(-0.6, 0.0, -1), hand=(0.0, -1.0, 0.2), knuckles=(1, 0, 0.15),
                             shrug=(0, 0, 10)))
# Uppercut: sink low, then the body rises and turns while the rear fist drives up in front of the face.
C2HP_CHAMBER = merged(CROUCH, hips=(0.0, 0.08, -0.36), chest=(8, 0, -12),
                      arm_R=dict(reach=(-0.10, -0.26, 0.86), elbow=(-0.8, 0.5, -0.5), hand=(0.1, -0.6, 0.8)))
C2HP_OUT = merged(CROUCH, hips=(0.0, 0.0, -0.18), hips_rot=(0, 0, 0), spine=(-2, 0, 8), chest=(-6, 0, 10),
                  neck=(4, 0, -4), head=(8, 0, -4),
                  # the other fist pulls down and back to the waist to drive the turn
                  arm_L=dict(reach=(0.28, -0.14, 0.98), elbow=(0.5, 0.8, -0.4), hand=(0.05, -0.9, 0.4),
                             knuckles=(-0.2, 0, 1)),
                  arm_R=dict(reach=(0.0, -0.44, 1.64), elbow=(-0.4, 0.4, -1), hand=(0.0, -0.15, 0.99), knuckles=(1, 0, 0),
                             shrug=(0, 0, 8)),
                  leg_L=dict(ankle=(0.10, -0.30, 0.0)), leg_R=dict(ankle=(-0.12, 0.25, 0.0), pitch=20))
# Crouching kicks skim the floor with the toes up. The support knee turns out so the two thighs stay clear of each other.
C2LK_CHAMBER = merged(CROUCH, hips=(0.0, 0.10, -0.33),
                      leg_L=dict(ankle=(0.16, -0.38, 0.06), pole=(0.6, -1, 0.0)),
                      leg_R=dict(pole=(-1.0, -0.7, 0.0), foot=(-0.8, -0.6)))
C2LK_OUT = merged(CROUCH, hips=(0.0, 0.10, -0.36), spine=(10, 0, -4),
                  leg_L=dict(ankle=(0.14, -0.55, 0.045), pole=(0.4, -1, 0.3), foot=(0.0, -1.0), pitch=30),
                  leg_R=dict(pole=(-1.0, -0.7, 0.0), foot=(-0.8, -0.6)))
C2MK_CHAMBER = merged(CROUCH, hips=(0.0, 0.05, -0.34), hips_rot=(0, 0, 0),
                      leg_L=dict(ankle=(0.12, -0.15, 0.0), pole=(1.0, -0.6, 0.0), foot=(0.8, -0.6)),
                      leg_R=dict(ankle=(-0.14, -0.10, 0.08), pole=(-0.4, -1, 0.0), foot=(0.0, -1.0)))
C2MK_OUT = merged(CROUCH, hips=(0.0, 0.0, -0.38), hips_rot=(0, 0, 25), spine=(18, 0, -10), chest=(6, 0, -8),
                  arm_R=dict(reach=(-0.10, -0.52, 1.02)), arm_L=dict(reach=(0.14, -0.62, 0.98)),
                  leg_L=dict(ankle=(0.12, -0.15, 0.0), pole=(1.0, -0.6, 0.0), foot=(0.8, -0.6)),
                  leg_R=dict(ankle=(-0.07, -0.72, 0.045), pole=(-0.2, -0.3, 1.0), foot=(0.0, -1.0), pitch=30))
C2HK_CHAMBER = merged(CROUCH, hips=(0.0, 0.05, -0.42), hips_rot=(0, 0, -50), spine=(24, 0, -10),
                      arm_R=dict(reach=(-0.28, -0.30, 0.90), elbow=(-1, 0.2, -0.4)),
                      arm_L=dict(upper=(0.3, -0.4, -0.87), lower=(0.3, -0.4, -0.87), hand=(0.3, -0.4, -0.87)),
                      leg_L=dict(pole=(1.0, -0.7, 0.0), foot=(0.7, -0.7)),
                      leg_R=dict(ankle=(-0.45, 0.15, 0.045), pole=(-1, 0, 0.3)))
C2HK_OUT = merged(CROUCH, hips=(0.0, 0.0, -0.44), hips_rot=(0, 0, 40), spine=(26, 0, -6), chest=(6, 0, -4),
                  arm_R=dict(reach=(-0.28, -0.40, 0.90), elbow=(-1, 0.2, -0.4)),
                  arm_L=dict(reach=(0.32, -0.50, 0.72), elbow=(1, 0, -0.3), hand=(0.2, -0.5, -0.84)),
                  leg_L=dict(ankle=(0.10, -0.10, 0.0), pole=(1.0, -0.5, 0.0), foot=(0.8, -0.6)),
                  leg_R=dict(ankle=(-0.08, -0.80, 0.045), pole=(-0.2, 0.0, 1.0), foot=(0.6, -0.8), pitch=-10))

CLIPS = {
    "5MP": move(STANCE, MP_CHAMBER, MP_OUT, 6, 4, 11),
    "5HP": move(STANCE, HP_CHAMBER, HP_OUT, 10, 5, 18),
    "5LK": move(STANCE, LK_CHAMBER, LK_OUT, 5, 3, 11, planted=True),
    "5MK": move(STANCE, MK_CHAMBER, MK_OUT, 9, 3, 18, planted=True),
    "5HK": move(STANCE, HK_CHAMBER, HK_OUT, 12, 4, 20, planted=True),
    "2LP": move(CROUCH, C2LP_CHAMBER, C2LP_OUT, 4, 2, 9),
    "2MP": move(CROUCH, C2MP_CHAMBER, C2MP_OUT, 6, 4, 13),
    "2HP": move(CROUCH, C2HP_CHAMBER, C2HP_OUT, 9, 6, 22),
    "2LK": move(CROUCH, C2LK_CHAMBER, C2LK_OUT, 5, 2, 10, planted=True),
    "2MK": move(CROUCH, C2MK_CHAMBER, C2MK_OUT, 8, 3, 19, planted=True),
    "2HK": move(CROUCH, C2HK_CHAMBER, C2HK_OUT, 9, 3, 23, planted=True),
}
