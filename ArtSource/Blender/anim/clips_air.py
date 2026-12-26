"""Jumps, landing, knockdown and KO. Non-looping state clips stretch over the sim's action (airtime, knockdown).
Leg IK targets are in armature space, so poses that tip the hips keep the feet where the body would put them."""
from pose_lib import merged
from clips_basic import STANCE
from clips_core import CROUCH, HIT_SNAP

# ---------------------------------------------------------------- jumps
DIP = merged(STANCE, hips=(0.0, 0.04, -0.22), spine=(12, 0, -4), chest=(4, 0, -4),
             arm_L=dict(reach=(0.14, -0.46, 1.16), hand=(-0.2, -0.5, 0.84)),
             arm_R=dict(reach=(-0.08, -0.38, 1.20), hand=(0.2, -0.6, 0.77)))
TAKEOFF = merged(STANCE, hips=(0.0, 0.0, -0.02), spine=(2, 0, -2), head=(-8, 0, 12),
                 leg_L=dict(ankle=(0.05, -0.12, -0.02), pitch=-45), leg_R=dict(ankle=(-0.08, 0.12, -0.02), pitch=-45))
TUCK = merged(STANCE, hips=(0.0, 0.0, -0.05), spine=(14, 0, -4), chest=(6, 0, -4), head=(-12, 0, 12),
              arm_L=dict(reach=(0.12, -0.48, 1.30)), arm_R=dict(reach=(-0.06, -0.39, 1.34)),
              leg_L=dict(ankle=(0.06, -0.12, 0.40), pole=(0.2, -1, 0.6), pitch=-20),
              leg_R=dict(ankle=(-0.08, 0.05, 0.34), pole=(-0.2, -1, 0.6), pitch=-20))
FALL = merged(STANCE, hips=(0.0, 0.0, -0.04), spine=(6, 0, -4), head=(-8, 0, 12),
              leg_L=dict(ankle=(0.05, -0.22, 0.10), pole=(0.3, -1, 0.2)),
              leg_R=dict(ankle=(-0.08, 0.18, 0.06), pole=(-0.3, -1, 0.2)))
# Forward jump: tight tuck with the chest driving over the knees.
TUCK_F = merged(TUCK, spine=(26, 0, -4), chest=(10, 0, -4), head=(-24, 0, 12),
                arm_L=dict(reach=(0.12, -0.60, 1.22)), arm_R=dict(reach=(-0.06, -0.52, 1.26)),
                leg_L=dict(ankle=(0.06, -0.20, 0.48)), leg_R=dict(ankle=(-0.08, -0.06, 0.44)))
# Back jump: lean away, legs trail toward the opponent.
TUCK_B = merged(TUCK, spine=(-8, 0, -4), chest=(-4, 0, -4), head=(4, 0, 12),
                leg_L=dict(ankle=(0.06, -0.30, 0.30)), leg_R=dict(ankle=(-0.08, -0.12, 0.30)))

# ---------------------------------------------------------------- knockdown and KO
FALLING = merged(STANCE, balance=0, hips=(0.0, 0.25, -0.42), hips_rot=(-40, 0, -15), spine=(-6, 0, 0), chest=(-6, 0, 0),
                 neck=(8, 0, 8), head=(10, 0, 10),
                 arm_L=dict(upper=(0.7, 0.2, 0.68), lower=(0.6, 0.0, 0.8), hand=(0.6, 0.0, 0.8)),
                 arm_R=dict(upper=(-0.7, 0.3, 0.65), lower=(-0.6, 0.1, 0.79), hand=(-0.6, 0.1, 0.79)),
                 leg_L=dict(ankle=(0.05, -0.30, 0.18), pole=(0.2, -0.6, 1.0)),
                 leg_R=dict(ankle=(-0.08, -0.12, 0.26), pole=(-0.2, -0.6, 1.0)),
                 fist_L=0.4, fist_R=0.4)
LYING = merged(STANCE, balance=0, hips=(0.0, 0.42, -0.73), hips_rot=(-80, 0, -5), spine=(-4, 0, 0), chest=(-2, 0, 0),
               upperchest=(0, 0, 0), neck=(10, 0, 4), head=(14, 0, 6),
               arm_L=dict(upper=(0.92, 0.35, -0.15), lower=(0.85, 0.5, -0.14), hand=(0.85, 0.5, -0.12)),
               arm_R=dict(upper=(-0.9, 0.4, -0.15), lower=(-0.8, 0.6, -0.14), hand=(-0.8, 0.6, -0.12)),
               leg_L=dict(ankle=(0.12, -0.36, 0.02), pole=(0.3, 0.0, 1.0), foot=(0.3, -1.0), pitch=60),
               leg_R=dict(ankle=(-0.16, -0.28, 0.015), pole=(-0.3, 0.0, 1.0), foot=(-0.3, -1.0), pitch=60),
               fist_L=0.3, fist_R=0.3)
LYING_SETTLE = merged(LYING, hips=(0.0, 0.42, -0.735), neck=(2, 0, 4), head=(4, 0, 8))
SITTING_UP = merged(CROUCH, balance=0, hips=(0.0, 0.20, -0.50), hips_rot=(-20, 0, -20), spine=(24, 0, -4),
                    leg_L=dict(ankle=(0.12, -0.30, 0.0)), leg_R=dict(ankle=(-0.14, 0.05, 0.0)))

CLIPS = {
    "PreJump": dict(frames=4, loop=False, keys=[(0, STANCE), (2, DIP), (4, DIP)]),
    "JumpNeutral": dict(frames=40, loop=False, keys=[(0, TAKEOFF), (10, TUCK), (28, TUCK), (40, FALL)]),
    "JumpForward": dict(frames=40, loop=False, keys=[(0, TAKEOFF), (10, TUCK_F), (28, TUCK_F), (40, FALL)]),
    "JumpBack": dict(frames=40, loop=False, keys=[(0, TAKEOFF), (10, TUCK_B), (28, TUCK_B), (40, FALL)]),
    "Landing": dict(frames=3, loop=False, keys=[(0, DIP), (3, STANCE)]),
    "Knockdown": dict(frames=44, loop=False, keys=[
        (0, HIT_SNAP), (6, FALLING), (11, LYING), (28, LYING_SETTLE), (35, SITTING_UP), (40, CROUCH), (44, STANCE)]),
    "KO": dict(frames=60, loop=False, keys=[(0, HIT_SNAP), (8, FALLING), (14, LYING), (60, LYING_SETTLE)]),
}
