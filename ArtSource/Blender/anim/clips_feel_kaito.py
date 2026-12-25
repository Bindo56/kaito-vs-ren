"""Kaito's own strikes: Spear Kick (236K), Great Ki Blast (SA1) and Heavenly Rising Fist (SA3, CA)."""
from pose_lib import merged
from clips_basic import STANCE
from clips_air import DIP
from clips_moves import RF_DIP, RF_FALL
from clips_kaito_moves import SK_CHAMBER, GKB_CHAMBER
from clips_feel import strike, _ease, _ease_out, _swing
from clips_feel_specials import sampled, KI_DRIVE, KI_SETTLE, KI_RECOIL, RF_HIT, RF_TOP

# ---------------------------------------------------------------- Spear Kick: the hip turns over and drives the heel in
SK_LOAD = merged(SK_CHAMBER, hips=(0.0, -0.14, -0.10), leg_L=dict(ankle=(0.10, -0.26, 0.62)), leg_R=dict(ankle=(-0.06, -0.14, 0.0)))
SK_HIT = merged(STANCE, hips=(-0.02, -0.38, -0.06), hips_rot=(0, -26, -78), spine=(-12, 0, -6), chest=(-8, 0, -6),
                neck=(12, 0, 32), head=(10, 0, 44),
                arm_L=dict(reach=(0.12, -0.46, 1.06), elbow=(0.9, 0.3, 0.2), hand=(0.2, -0.5, -0.8)),
                arm_R=dict(reach=(-0.34, -0.12, 1.28), elbow=(-0.6, 0.5, -1.0), hand=(-0.1, -0.6, 0.7)),
                leg_L=dict(ankle=(-0.04, -1.26, 1.04), pole=(-0.9, -0.2, 0.4), foot=(-0.45, -0.9), pitch=35),
                leg_R=dict(ankle=(-0.06, -0.46, 0.0), foot=(-0.95, 0.1), pole=(-0.9, -0.4, 0.0)))
SK_SETTLE = merged(SK_HIT, hips=(-0.02, -0.37, -0.07), leg_L=dict(ankle=(-0.04, -1.22, 1.03)))
SK_FOLLOW = merged(SK_HIT, hips=(0.0, -0.30, -0.10), hips_rot=(0, -8, -56), spine=(0, 0, -6), chest=(0, 0, -4), neck=(0, 0, 24), head=(0, 0, 30),
                   leg_L=dict(ankle=(0.04, -0.68, 0.62), pole=(0.1, -1.0, 0.6), foot=(0.0, -1.0), pitch=0))

# ---------------------------------------------------------------- Great Ki Blast
GKB_OUT = merged(KI_DRIVE, spine=(12, 0, 2), arm_L=dict(reach=(0.02, -0.86, 1.20)), arm_R=dict(reach=(0.02, -0.85, 1.11)))
GKB_SETTLE = merged(KI_SETTLE, spine=(10, 0, 2), arm_L=dict(reach=(0.02, -0.82, 1.18)), arm_R=dict(reach=(0.02, -0.81, 1.09)))
GKB_RECOIL = merged(KI_RECOIL, arm_L=dict(reach=(0.08, -0.62, 1.18)), arm_R=dict(reach=(0.00, -0.60, 1.08)))

# ---------------------------------------------------------------- Heavenly Rising Fist: four blows, each higher than the last
HR_DIG = merged(RF_HIT, hips=(-0.01, -0.32, -0.26), spine=(16, 0, 10), chest=(6, 0, 12),
                arm_R=dict(reach=(-0.08, -0.965, 1.10), elbow=(-0.7, 0.0, -0.9), hand=(0.0, -1.0, 0.2), knuckles=(-1, 0, 0.15)),
                leg_L=dict(ankle=(0.06, -0.56, 0.0), pole=(0.4, -1, 0.0), pitch=0), leg_R=dict(ankle=(-0.10, 0.12, 0.08), pitch=-34))
HR_LOW = merged(HR_DIG, hips=(-0.01, -0.34, -0.18), spine=(6, 0, 12), chest=(0, 0, 12),
                arm_R=dict(reach=(-0.08, -0.925, 1.28), elbow=(-0.5, -0.3, -1), hand=(0.0, -0.45, 0.9), knuckles=(-0.8, -0.5, 0)))
HR_MID = merged(RF_HIT, hips=(-0.01, -0.36, -0.02), arm_R=dict(reach=(-0.08, -0.895, 1.50)))
HR_TOP = merged(RF_HIT, hips=(-0.01, -0.36, 0.10), spine=(-6, 0, 14), chest=(-8, 0, 14), arm_R=dict(reach=(-0.07, -0.825, 1.72)),
                leg_L=dict(ankle=(0.12, -0.44, 0.50)), leg_R=dict(ankle=(-0.12, 0.04, 0.16)))


def cock(pose, back=0.20, down=0.12):
    """The fist drawn back a little for the next blow."""
    x, y, z = pose["arm_R"]["reach"]
    hx, hy, hz = pose["hips"]
    rx, ry, rz = pose["hips_rot"]
    return merged(pose, hips=(hx, hy + 0.04, hz), hips_rot=(rx, ry, rz - 14), arm_R=dict(reach=(x - 0.03, y + back, z - down)))


CLIPS = {
    "236LK": strike(SK_LOAD, SK_HIT, SK_SETTLE, SK_FOLLOW, 14, 3, 22, "leg_L", swing=3),
    "236MK": strike(SK_LOAD, SK_HIT, SK_SETTLE, SK_FOLLOW, 18, 3, 22, "leg_L", swing=4),
    "236HK": strike(SK_LOAD, SK_HIT, SK_SETTLE, SK_FOLLOW, 27, 3, 20, "leg_L", swing=4),
    "236KK": strike(SK_LOAD, SK_HIT, SK_SETTLE, SK_FOLLOW, 17, 3, 30, "leg_L", swing=4),
    "SA1": strike(GKB_CHAMBER, GKB_OUT, GKB_SETTLE, GKB_RECOIL, 7, 1, 40, "arm_R", swing=2),
}
CLIPS["SA3"] = CLIPS["CA"] = sampled(57, [
    (0, STANCE, _ease), (2, RF_DIP, _ease_out), (4, HR_DIG, _swing), (6, cock(HR_LOW), _ease_out), (8, HR_LOW, _swing),
    (10, cock(HR_MID), _ease_out), (12, HR_MID, _swing), (14, cock(HR_TOP), _ease_out), (16, HR_TOP, _swing),
    (19, RF_TOP, _ease_out), (24, RF_TOP, _ease), (32, RF_FALL, _ease), (41, DIP, _ease_out), (57, STANCE, _ease)])
