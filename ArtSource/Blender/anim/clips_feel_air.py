"""Jump attacks. All of them strike down and forward: the body pitches over the opponent so that the fist or foot is
where the attack's box is, at about the attacker's own feet, and meets a standing opponent's head or chest."""
from pose_lib import merged
from clips_moves import AIR
from clips_feel import strike

# legs folded up behind, so the body can hang lower over the opponent
FOLD = merged(AIR, hips=(0.0, 0.0, -0.14),
              leg_L=dict(ankle=(0.07, 0.10, 0.40), pole=(0.3, -1, 0.0), pitch=-35),
              leg_R=dict(ankle=(-0.09, 0.26, 0.44), pole=(-0.3, -1, 0.0), pitch=-40))

# ---------------------------------------------------------------- j.LP: quick lead jab, down past the lead knee
LP_CHAMBER = merged(FOLD, hips_rot=(8, 0, -14), spine=(16, 0, 2),
                    arm_L=dict(reach=(0.14, -0.42, 1.20), elbow=(0.6, 0.4, -1), hand=(0.0, -0.8, -0.3), knuckles=(-1, 0, 0.3)))
LP_OUT = merged(FOLD, hips=(0.0, -0.06, -0.20), hips_rot=(20, 0, -36), spine=(24, 0, -8), chest=(12, 0, -12), upperchest=(4, 0, -6),
                neck=(-18, 0, 26), head=(-20, 0, 26),
                arm_L=dict(reach=(-0.02, -0.90, 0.72), elbow=(0.8, 0.0, -0.6), hand=(0.0, -0.85, -0.53), knuckles=(-1, 0, 0.1), shrug=(0, 0, -14)),
                arm_R=dict(reach=(-0.28, -0.40, 1.00), elbow=(-0.9, 0.3, -0.8), hand=(0.05, -0.8, 0.5)))  # clear of the chin
LP_SETTLE = merged(LP_OUT, arm_L=dict(reach=(-0.01, -0.87, 0.71)))
LP_FOLLOW = merged(LP_OUT, hips_rot=(12, 0, -28), spine=(18, 0, -6), arm_L=dict(reach=(0.08, -0.62, 0.86)))

# ---------------------------------------------------------------- j.MP: rear straight, the shoulder behind it
MP_CHAMBER = merged(FOLD, hips_rot=(6, 0, -34), spine=(14, 0, -8), chest=(4, 0, -8), neck=(-8, 0, 20), head=(-10, 0, 20),
                    arm_R=dict(reach=(-0.24, -0.06, 1.24), elbow=(-0.8, 0.7, -0.2), hand=(0.0, -0.8, -0.2), knuckles=(1, 0, 0.3)))
MP_OUT = merged(FOLD, hips=(0.0, -0.08, -0.22), hips_rot=(24, 0, 16), spine=(26, 0, 10), chest=(14, 0, 12), upperchest=(4, 0, 6),
                neck=(-20, 0, -20), head=(-24, 0, -18),
                arm_L=dict(reach=(0.26, -0.42, 1.06), elbow=(0.9, 0.3, -0.8), hand=(-0.05, -0.8, 0.5)),
                arm_R=dict(reach=(-0.06, -0.96, 0.62), elbow=(-0.8, 0.0, -0.6), hand=(0.0, -0.8, -0.6), knuckles=(1, 0, 0.1), shrug=(0, 0, 14)))
MP_SETTLE = merged(MP_OUT, arm_R=dict(reach=(-0.05, -0.93, 0.60)))
MP_FOLLOW = merged(MP_OUT, hips_rot=(16, 0, 14), spine=(20, 0, 8), arm_R=dict(reach=(0.00, -0.64, 0.70)))

# ---------------------------------------------------------------- j.HP: overhead smash, the whole back folds into it
HP_CHAMBER = merged(FOLD, hips=(0.0, 0.0, -0.08), hips_rot=(-14, 0, -40), spine=(-4, 0, -12), chest=(-8, 0, -10), neck=(4, 0, 24), head=(6, 0, 26),
                    arm_L=dict(reach=(0.20, -0.48, 1.26), elbow=(0.8, 0.0, -1), hand=(0.0, -0.8, 0.5)),
                    arm_R=dict(reach=(-0.24, 0.02, 1.74), elbow=(-1, 0.3, 0.3), hand=(0.0, 0.2, 1.0), knuckles=(1, 0, 0)))
HP_OUT = merged(FOLD, hips=(0.0, -0.10, -0.20), hips_rot=(36, 0, 22), spine=(28, 0, 10), chest=(16, 0, 12), upperchest=(6, 0, 6),
                neck=(-24, 0, -20), head=(-28, 0, -20),
                arm_L=dict(reach=(0.36, -0.16, 1.02), elbow=(0.8, 0.8, 0.2), hand=(0.0, -0.8, 0.3), knuckles=(-0.25, 0.4, 1)),
                arm_R=dict(reach=(-0.06, -0.98, 0.52), elbow=(-0.9, 0.2, -0.2), hand=(0.0, -0.6, -0.8), knuckles=(1, 0, -0.1), shrug=(0, 0, 14)),
                leg_L=dict(ankle=(0.07, 0.30, 0.46)), leg_R=dict(ankle=(-0.09, 0.44, 0.52)))
# the fist swings on through and down while it is active
HP_SETTLE = merged(HP_OUT, hips_rot=(40, 0, 26), arm_R=dict(reach=(0.02, -0.84, 0.38), hand=(0.05, -0.35, -0.93)))
HP_FOLLOW = merged(HP_OUT, hips_rot=(26, 0, 26), spine=(24, 0, 12), arm_R=dict(reach=(0.16, -0.46, 0.56), hand=(0.2, -0.2, -0.95)))

# ---------------------------------------------------------------- j.LK: lead heel snapped down
LK_CHAMBER = merged(FOLD, hips_rot=(-6, 0, -22), leg_L=dict(ankle=(0.10, -0.16, 0.50), pole=(0.3, -1, 0.5), foot=(0.0, -1.0), pitch=-10))
LK_OUT = merged(FOLD, hips=(0.0, -0.08, -0.14), hips_rot=(-10, 0, -44), spine=(10, 0, -4), chest=(4, 0, -4), neck=(-4, 0, 22), head=(-6, 0, 24),
                arm_L=dict(reach=(0.26, -0.40, 1.18)), arm_R=dict(reach=(-0.16, -0.40, 1.30)),
                leg_L=dict(ankle=(-0.03, -0.74, 0.27), pole=(0.3, -0.5, 1.0), foot=(0.0, -1.0), pitch=10))
LK_SETTLE = merged(LK_OUT, leg_L=dict(ankle=(-0.02, -0.71, 0.25)))
LK_FOLLOW = merged(LK_OUT, hips_rot=(-4, 0, -30), leg_L=dict(ankle=(0.06, -0.40, 0.34), pole=(0.3, -1, 0.5)))

# ---------------------------------------------------------------- j.MK: long lead-leg thrust, leaning back from it
MK_CHAMBER = merged(FOLD, hips_rot=(0, 0, -16), leg_L=dict(ankle=(0.10, -0.20, 0.62), pole=(0.3, -0.6, 1.0), foot=(0.0, -1.0), pitch=-10))
MK_OUT = merged(FOLD, hips=(0.0, -0.14, -0.14), hips_rot=(-18, -8, -58), spine=(4, 0, -6), chest=(0, 0, -6), neck=(2, 0, 28), head=(0, 0, 34),
                arm_L=dict(reach=(0.34, -0.30, 1.10), elbow=(1, 0.2, -0.4)), arm_R=dict(reach=(-0.20, -0.34, 1.32)),
                leg_L=dict(ankle=(-0.05, -0.86, 0.32), pole=(0.6, -0.4, 0.8), foot=(-0.1, -1.0), pitch=14))
MK_SETTLE = merged(MK_OUT, leg_L=dict(ankle=(-0.04, -0.83, 0.30)))
MK_FOLLOW = merged(MK_OUT, hips_rot=(-8, 0, -40), leg_L=dict(ankle=(0.04, -0.48, 0.42), pole=(0.4, -0.8, 0.8)))

# ---------------------------------------------------------------- j.HK: flying side kick, the hip turned over behind the heel
HK_CHAMBER = merged(FOLD, hips_rot=(4, 0, 26), spine=(8, 0, 4), neck=(-4, 0, -14), head=(-4, 0, -16),
                    leg_R=dict(ankle=(-0.20, -0.14, 0.66), pole=(-0.5, -0.8, 0.6), foot=(0.0, -1.0), pitch=-10))
HK_OUT = merged(FOLD, hips=(0.02, -0.18, -0.16), hips_rot=(-16, 20, 74), spine=(-8, 0, 2), chest=(-4, 0, 2), neck=(8, 0, -28), head=(6, 0, -40),
                arm_L=dict(reach=(0.40, -0.06, 1.18), elbow=(0.6, 0.6, -0.8), hand=(0.2, -0.6, 0.7)),
                arm_R=dict(reach=(-0.16, -0.40, 0.98), elbow=(-0.9, 0.3, 0.0), hand=(-0.2, -0.4, -0.9)),
                leg_L=dict(ankle=(0.10, 0.06, 0.42), pole=(0.7, -0.8, 0.2), pitch=-30),
                leg_R=dict(ankle=(-0.04, -0.94, 0.36), pole=(0.9, 0.0, 0.5), foot=(0.2, -1.0), pitch=20))
HK_SETTLE = merged(HK_OUT, leg_R=dict(ankle=(-0.03, -0.91, 0.33)))
HK_FOLLOW = merged(HK_OUT, hips_rot=(-6, 8, 46), leg_R=dict(ankle=(0.0, -0.50, 0.44), pole=(0.3, -0.6, 0.8), pitch=0))

CLIPS = {
    "j.LP": strike(LP_CHAMBER, LP_OUT, LP_SETTLE, LP_FOLLOW, 4, 4, 10, "arm_L", AIR, swing=1),
    "j.LK": strike(LK_CHAMBER, LK_OUT, LK_SETTLE, LK_FOLLOW, 6, 5, 10, "leg_L", AIR, swing=2),
    "j.MP": strike(MP_CHAMBER, MP_OUT, MP_SETTLE, MP_FOLLOW, 8, 4, 12, "arm_R", AIR, swing=2),
    "j.MK": strike(MK_CHAMBER, MK_OUT, MK_SETTLE, MK_FOLLOW, 7, 5, 12, "leg_L", AIR, swing=2),
    "j.HP": strike(HP_CHAMBER, HP_OUT, HP_SETTLE, HP_FOLLOW, 9, 5, 14, "arm_R", AIR, swing=3),
    "j.HK": strike(HK_CHAMBER, HK_OUT, HK_SETTLE, HK_FOLLOW, 10, 6, 14, "leg_R", AIR, swing=3),
}
