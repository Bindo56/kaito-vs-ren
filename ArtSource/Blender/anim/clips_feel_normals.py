"""The other nine standing and crouching normals, keyed like clips_feel.py: hips first, then chest, then the limb, with a
step or a weight shift into the opponent, an overshoot on the first active frame and a follow-through of their own.
Reach is keyed for the furthest range each move hits at, less the few centimetres the contact correction adds."""
from pose_lib import merged
from clips_basic import STANCE
from clips_core import CROUCH
from clips_feel import strike

FIST_FWD = dict(hand=(0.0, -1.0, 0.05))

# ---------------------------------------------------------------- 5LP: lead jab off the front foot, snapped back high
LP_CHAMBER = merged(STANCE, hips=(0.0, 0.04, -0.12), hips_rot=(0, 0, -20), chest=(3, 0, 0),
                    arm_L=dict(reach=(0.13, -0.40, 1.32), elbow=(0.6, 0.3, -1), hand=(-0.05, -0.9, 0.3), knuckles=(-0.7, 0, 0.7)))
LP_OUT = merged(STANCE, hips=(-0.01, -0.13, -0.14), hips_rot=(0, 0, -40), spine=(8, 0, -10), chest=(3, 0, -14), upperchest=(2, 0, -8),
                neck=(-5, 0, 28), head=(-5, 0, 32),
                arm_L=dict(reach=(-0.03, -1.01, 1.49), elbow=(0.8, 0.0, -0.8), hand=(0.0, -1.0, 0.05), knuckles=(-1, 0, 0.15), shrug=(0, 0, -16)),
                arm_R=dict(reach=(-0.14, -0.30, 1.33)),
                leg_L=dict(ankle=(0.05, -0.38, 0.0)), leg_R=dict(pitch=-12, ankle=(-0.08, 0.25, 0.03)))
LP_SETTLE = merged(LP_OUT, arm_L=dict(reach=(-0.02, -0.97, 1.48)))
LP_FOLLOW = merged(LP_OUT, hips=(0.0, -0.04, -0.12), hips_rot=(0, 0, -30), chest=(3, 0, -8),
                   arm_L=dict(reach=(0.12, -0.56, 1.38), elbow=(0.6, 0.0, -1)))

# ---------------------------------------------------------------- 5LK: lead-leg snap kick to the shin
LK_CHAMBER = merged(STANCE, hips=(-0.02, 0.06, -0.10), hips_rot=(-4, 0, -30), spine=(4, 0, -4),
                    leg_L=dict(ankle=(0.10, -0.12, 0.30), pole=(0.25, -1, 0.3), foot=(0.1, -1.0), pitch=-25),
                    leg_R=dict(pole=(-0.8, -0.7, 0.0)))
LK_OUT = merged(STANCE, hips=(-0.03, -0.04, -0.11), hips_rot=(-10, 0, -44), spine=(2, 0, -6), chest=(0, 0, -6), neck=(0, 0, 20), head=(2, 0, 26),
                arm_L=dict(reach=(0.22, -0.42, 1.20)), arm_R=dict(reach=(-0.16, -0.34, 1.32)),
                leg_L=dict(ankle=(-0.05, -0.72, 0.31), pole=(0.3, -0.8, 0.6), foot=(0.0, -1.0), pitch=20),
                leg_R=dict(pole=(-0.8, -0.7, 0.0), foot=(-0.9, -0.4)))
LK_SETTLE = merged(LK_OUT, leg_L=dict(ankle=(-0.04, -0.68, 0.29)))
LK_FOLLOW = merged(LK_OUT, hips=(-0.01, 0.0, -0.11), hips_rot=(-4, 0, -34), leg_L=dict(ankle=(0.05, -0.34, 0.24), pole=(0.3, -1, 0.3), pitch=-10))

# ---------------------------------------------------------------- 5MK: stepping side kick into the thigh and hip
MK_CHAMBER = merged(STANCE, hips=(0.01, -0.04, -0.10), hips_rot=(0, 4, 16), spine=(2, 0, 0), head=(-2, 0, 2),
                    arm_L=dict(reach=(0.20, -0.46, 1.26)), arm_R=dict(reach=(-0.24, -0.34, 1.26), elbow=(-1, 0.3, -0.6)),
                    leg_L=dict(ankle=(0.05, -0.34, 0.0), foot=(0.7, -0.7), pole=(0.8, -0.6, 0.0)),
                    leg_R=dict(ankle=(-0.10, -0.28, 0.46), pole=(-0.1, -1.0, 0.5), foot=(0.0, -1.0), pitch=-10))
MK_OUT = merged(STANCE, hips=(0.02, -0.25, -0.10), hips_rot=(-6, 18, 66), spine=(-10, 0, 0), chest=(-6, 0, 2), upperchest=(-2, 0, 0),
                neck=(10, 0, -24), head=(8, 0, -36),
                arm_L=dict(reach=(0.34, -0.16, 1.32), elbow=(0.5, 0.5, -1.0), hand=(0.2, -0.6, 0.7)),
                arm_R=dict(reach=(-0.20, -0.36, 1.02), elbow=(-0.9, 0.4, 0.1), hand=(-0.2, -0.4, -0.9)),
                leg_L=dict(ankle=(0.05, -0.36, 0.0), foot=(0.95, -0.2), pole=(0.9, -0.4, 0.0)),
                leg_R=dict(ankle=(-0.04, -1.05, 0.60), pole=(0.9, -0.2, 0.5), foot=(0.15, -1.0), pitch=22))
MK_SETTLE = merged(MK_OUT, hips=(0.02, -0.23, -0.11), leg_R=dict(ankle=(-0.03, -1.00, 0.59)))
MK_FOLLOW = merged(MK_OUT, hips=(0.01, -0.16, -0.11), hips_rot=(0, 6, 40), spine=(0, 0, 0), chest=(0, 0, 0), neck=(2, 0, -14), head=(2, 0, -18),
                   leg_R=dict(ankle=(-0.02, -0.50, 0.44), pole=(0.3, -1.0, 0.6), pitch=0))

# ---------------------------------------------------------------- 2LP: short lead jab to the belt from the crouch
C2LP_CHAMBER = merged(CROUCH, hips=(0.0, 0.08, -0.33), arm_L=dict(reach=(0.12, -0.42, 1.02), elbow=(0.6, 0.3, -1), hand=(-0.05, -0.9, 0.2), knuckles=(-0.7, 0, 0.7)))
C2LP_OUT = merged(CROUCH, hips=(0.0, -0.04, -0.33), hips_rot=(0, 0, -44), spine=(20, 0, -8), chest=(6, 0, -14), upperchest=(2, 0, -6),
                  neck=(-14, 0, 28), head=(-12, 0, 32),
                  arm_L=dict(reach=(-0.03, -0.96, 1.00), elbow=(0.8, 0.0, -0.8), hand=(0.0, -1.0, 0.0), knuckles=(-1, 0, 0.15), shrug=(0, 0, -14)),
                  leg_L=dict(ankle=(0.10, -0.36, 0.0)))
C2LP_SETTLE = merged(C2LP_OUT, arm_L=dict(reach=(-0.02, -0.92, 1.00)))
C2LP_FOLLOW = merged(C2LP_OUT, hips=(0.0, 0.02, -0.33), hips_rot=(0, 0, -36), arm_L=dict(reach=(0.12, -0.58, 1.02)))

# ---------------------------------------------------------------- 2LK: toe jab along the floor
C2LK_CHAMBER = merged(CROUCH, hips=(0.0, 0.10, -0.35), hips_rot=(0, 0, -26),
                      leg_L=dict(ankle=(0.12, -0.16, 0.08), pole=(0.6, -1, 0.3)), leg_R=dict(pole=(-1.0, -0.7, 0.0), foot=(-0.8, -0.6)))
C2LK_OUT = merged(CROUCH, hips=(0.0, 0.03, -0.38), hips_rot=(-6, 0, -44), spine=(18, 0, -4), chest=(4, 0, -4), head=(-8, 0, 24),
                  arm_L=dict(reach=(0.20, -0.44, 0.94)),
                  leg_L=dict(ankle=(-0.05, -0.74, 0.045), pole=(0.3, -0.7, 0.8), foot=(0.0, -1.0), pitch=22),
                  leg_R=dict(pole=(-1.0, -0.7, 0.0), foot=(-0.8, -0.6)))
C2LK_SETTLE = merged(C2LK_OUT, leg_L=dict(ankle=(-0.04, -0.70, 0.045)))
C2LK_FOLLOW = merged(C2LK_OUT, hips=(0.0, 0.07, -0.35), hips_rot=(0, 0, -34), leg_L=dict(ankle=(0.06, -0.42, 0.06), pole=(0.5, -1, 0.3), pitch=0))

# ---------------------------------------------------------------- 2MP: rear straight to the body, weight over the lead knee
C2MP_CHAMBER = merged(CROUCH, hips=(0.0, 0.10, -0.33), hips_rot=(0, 0, -42), chest=(6, 0, -10), neck=(-10, 0, 20), head=(-10, 0, 22),
                      arm_R=dict(reach=(-0.24, -0.10, 0.98), elbow=(-0.8, 0.8, -0.4), hand=(0.1, -0.9, 0.1), knuckles=(0.7, 0, 0.7)))
C2MP_OUT = merged(CROUCH, hips=(-0.01, -0.12, -0.34), hips_rot=(0, 0, 14), spine=(22, 0, 10), chest=(6, 0, 14), upperchest=(2, 0, 8),
                  neck=(-14, 0, -20), head=(-12, 0, -22),
                  arm_L=dict(reach=(0.20, -0.40, 1.08), elbow=(0.8, 0.3, -1), hand=(-0.05, -0.8, 0.6), knuckles=(-0.25, 0.4, 1)),
                  arm_R=dict(reach=(-0.10, -1.04, 0.99), elbow=(-0.8, 0.0, -0.7), hand=(0.0, -1.0, 0.0), knuckles=(1, 0, 0.15), shrug=(0, 0, 14)),
                  leg_L=dict(ankle=(0.10, -0.42, 0.0)), leg_R=dict(ankle=(-0.12, 0.22, 0.05), foot=(-0.3, -1.0), pitch=-24))
C2MP_SETTLE = merged(C2MP_OUT, arm_R=dict(reach=(-0.10, -1.00, 0.98)))
C2MP_FOLLOW = merged(C2MP_OUT, hips=(0.0, -0.03, -0.33), hips_rot=(0, 0, 4), arm_R=dict(reach=(-0.06, -0.62, 1.00), elbow=(-0.9, 0.2, -0.6)))

# ---------------------------------------------------------------- 2MK: long low kick, sat back over the lead heel
C2MK_CHAMBER = merged(CROUCH, hips=(0.0, 0.0, -0.36), hips_rot=(0, 0, -4), spine=(20, 0, -4),
                      leg_L=dict(ankle=(0.12, -0.26, 0.0), pole=(1.0, -0.6, 0.0), foot=(0.8, -0.6)),
                      leg_R=dict(ankle=(-0.14, -0.12, 0.10), pole=(-0.3, -1, 0.2), foot=(0.0, -1.0)))
C2MK_OUT = merged(CROUCH, hips=(0.01, -0.14, -0.43), hips_rot=(-8, 0, 34), spine=(16, 0, -10), chest=(4, 0, -8), neck=(-6, 0, -8), head=(-6, 0, -10),
                  arm_R=dict(reach=(-0.26, -0.40, 0.88), elbow=(-1, 0.2, -0.4)), arm_L=dict(reach=(0.22, -0.52, 0.98)),
                  leg_L=dict(ankle=(0.12, -0.24, 0.0), pole=(1.0, -0.6, 0.0), foot=(0.85, -0.5)),
                  leg_R=dict(ankle=(-0.06, -0.95, 0.045), pole=(0.0, -0.3, 1.0), foot=(0.0, -1.0), pitch=24))
C2MK_SETTLE = merged(C2MK_OUT, leg_R=dict(ankle=(-0.05, -0.91, 0.045)))
C2MK_FOLLOW = merged(C2MK_OUT, hips=(0.0, -0.06, -0.38), hips_rot=(0, 0, 14), leg_R=dict(ankle=(-0.08, -0.46, 0.07), pole=(-0.2, -1, 0.5), pitch=0))

# ---------------------------------------------------------------- 2HP: uppercut from the floor, the legs drive it through the chin, palm toward the puncher
C2HP_CHAMBER = merged(CROUCH, hips=(0.0, 0.08, -0.40), hips_rot=(0, 0, -48), spine=(18, 0, -10), chest=(8, 0, -12), neck=(-10, 0, 24), head=(-10, 0, 28),
                      arm_R=dict(reach=(-0.24, -0.06, 0.74), elbow=(-0.7, 0.9, 0.0), hand=(0.1, -0.7, 0.3), knuckles=(-0.2, 0, 1)))
C2HP_OUT = merged(CROUCH, hips=(-0.01, -0.27, -0.15), hips_rot=(-2, 0, 22), spine=(-2, 0, 12), chest=(-6, 0, 12), upperchest=(-2, 0, 6),
                  neck=(6, 0, -20), head=(4, 0, -24),
                  arm_L=dict(reach=(0.30, -0.10, 1.00), elbow=(0.4, 1.0, -0.2), hand=(0.05, -0.9, 0.2), knuckles=(-0.2, 0, 1)),
                  arm_R=dict(reach=(-0.07, -0.885, 1.45), elbow=(-0.5, -0.3, -1), hand=(0.0, -0.35, 0.95), knuckles=(-1, 0, 0), shrug=(0, 0, 10)),
                  leg_L=dict(ankle=(0.08, -0.50, 0.0), pole=(0.4, -1, 0.0)), leg_R=dict(ankle=(-0.10, 0.10, 0.08), foot=(-0.3, -1.0), pitch=-34))
# the fist carries on up past the face while it is active
C2HP_SETTLE = merged(C2HP_OUT, hips=(-0.01, -0.24, -0.08), spine=(-8, 0, 14), chest=(-10, 0, 14),
                     arm_R=dict(reach=(-0.02, -0.56, 1.82), elbow=(-0.6, 0.0, -0.8), hand=(0.0, -0.1, 1.0)))
C2HP_FOLLOW = merged(C2HP_OUT, hips=(0.0, -0.06, -0.16), hips_rot=(0, 0, 14), spine=(6, 0, 8), chest=(0, 0, 8),
                     arm_R=dict(reach=(-0.04, -0.42, 1.50), elbow=(-0.8, 0.2, -0.7), hand=(0.0, -0.5, 0.8)))

# ---------------------------------------------------------------- 2HK: sweep, the straight leg scythes in from the side
C2HK_CHAMBER = merged(CROUCH, hips=(0.0, -0.02, -0.44), hips_rot=(0, 0, -44), spine=(26, 0, -10), chest=(8, 0, -8), neck=(-10, 0, 24), head=(-10, 0, 28),
                      arm_R=dict(reach=(-0.30, -0.30, 0.90), elbow=(-1, 0.2, -0.4)), arm_L=dict(reach=(0.32, -0.52, 0.70), elbow=(1, 0, -0.3), hand=(0.2, -0.5, -0.84)),
                      leg_L=dict(ankle=(0.10, -0.26, 0.0), pole=(1.0, -0.7, 0.0), foot=(0.7, -0.7)),
                      leg_R=dict(ankle=(-0.62, 0.02, 0.045), pole=(-0.6, -0.2, 1.0), foot=(-0.7, -0.7)))
C2HK_OUT = merged(CROUCH, hips=(0.03, -0.24, -0.48), hips_rot=(-6, 0, 44), spine=(24, 0, -6), chest=(6, 0, -4), neck=(-6, 0, -14), head=(-6, 0, -18),
                  arm_R=dict(reach=(-0.34, -0.36, 0.86), elbow=(-1, 0.2, -0.3)), arm_L=dict(reach=(0.36, -0.42, 0.66), elbow=(1, 0, -0.3), hand=(0.2, -0.4, -0.9)),
                  leg_L=dict(ankle=(0.10, -0.26, 0.0), pole=(1.0, -0.5, 0.0), foot=(0.85, -0.5)),
                  leg_R=dict(ankle=(-0.05, -1.06, 0.045), pole=(0.3, 0.0, 1.0), foot=(0.45, -0.9), pitch=4))
C2HK_SETTLE = merged(C2HK_OUT, hips_rot=(-6, 0, 52), leg_R=dict(ankle=(0.10, -1.00, 0.045)))
C2HK_FOLLOW = merged(C2HK_OUT, hips=(0.03, -0.12, -0.44), hips_rot=(0, 0, 46), leg_R=dict(ankle=(0.22, -0.60, 0.05), pole=(0.5, -0.6, 1.0)))

CLIPS = {
    "5LP": strike(LP_CHAMBER, LP_OUT, LP_SETTLE, LP_FOLLOW, 4, 3, 7, "arm_L", swing=1),
    "5LK": strike(LK_CHAMBER, LK_OUT, LK_SETTLE, LK_FOLLOW, 5, 3, 11, "leg_L", swing=1),
    "5MK": strike(MK_CHAMBER, MK_OUT, MK_SETTLE, MK_FOLLOW, 9, 3, 18, "leg_R", swing=3),
    "2LP": strike(C2LP_CHAMBER, C2LP_OUT, C2LP_SETTLE, C2LP_FOLLOW, 4, 2, 9, "arm_L", CROUCH, swing=1),
    "2LK": strike(C2LK_CHAMBER, C2LK_OUT, C2LK_SETTLE, C2LK_FOLLOW, 5, 2, 10, "leg_L", CROUCH, swing=1),
    "2MP": strike(C2MP_CHAMBER, C2MP_OUT, C2MP_SETTLE, C2MP_FOLLOW, 6, 4, 13, "arm_R", CROUCH, swing=2),
    "2MK": strike(C2MK_CHAMBER, C2MK_OUT, C2MK_SETTLE, C2MK_FOLLOW, 8, 3, 19, "leg_R", CROUCH, swing=3),
    "2HP": strike(C2HP_CHAMBER, C2HP_OUT, C2HP_SETTLE, C2HP_FOLLOW, 9, 6, 22, "arm_R", CROUCH, swing=3),
    "2HK": strike(C2HK_CHAMBER, C2HK_OUT, C2HK_SETTLE, C2HK_FOLLOW, 9, 3, 23, "leg_R", CROUCH, swing=4),
}
