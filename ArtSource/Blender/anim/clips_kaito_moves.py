"""Kaito's own moves: the shoulder throw he finishes a grab with, Spear Kick (236K), Great Ki Blast (SA1) and
Heavenly Rising Fist (SA3, also his Critical Art). Clips land in Art/Animations/Kaito; timing is his frame data."""
from pose_lib import merged
from clips_basic import STANCE
from clips_air import FALL, DIP
from clips_normals import move
from clips_moves import KI_CHAMBER, KI_OUT, KI_HOLD, RF_DIP, RF_RISE, RF_FALL, OPEN, carry

# ---------------------------------------------------------------- shoulder throw (ThrowHold, after a grab connects)
# Both hands on the collar, turn in and load the opponent over the shoulder, then fold forward to slam them down.
TH_GRIP = merged(STANCE, hips=(0.0, -0.02, -0.13), hips_rot=(0, 0, -15), spine=(8, 0, -4),
                 arm_L=dict(reach=(0.10, -0.56, 1.32), elbow=(0.8, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(-1, 0, 0.3)),
                 arm_R=dict(reach=(-0.06, -0.54, 1.30), elbow=(-0.8, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(1, 0, 0.3)),
                 fist_L=0.8, fist_R=0.8)
TH_LOAD = merged(carry(TH_GRIP, -70, dy=0.04, dz=-0.13), spine=(22, 0, -10), chest=(8, 0, -8),
                 neck=(-6, 0, 30), head=(-6, 0, 34),
                 leg_L=dict(ankle=(0.17, -0.24, 0.0), pole=(0.9, -1, 0.0), foot=(0.9, -0.4)),
                 leg_R=dict(ankle=(-0.21, 0.10, 0.0), pole=(-0.9, -1, 0.0), foot=(-0.6, -0.8)))
TH_LOAD["arm_L"] = dict(TH_LOAD["arm_L"], reach=TH_LOAD["arm_L"]["reach"][:2] + (1.50,))
TH_LOAD["arm_R"] = dict(TH_LOAD["arm_R"], reach=TH_LOAD["arm_R"]["reach"][:2] + (1.46,))
TH_SLAM = merged(carry(TH_LOAD, 10, dy=0.04, dz=-0.06), spine=(42, 0, -6), chest=(14, 0, -6),
                 neck=(-14, 0, 20), head=(-14, 0, 24))
TH_SLAM["arm_L"] = dict(TH_SLAM["arm_L"], reach=TH_SLAM["arm_L"]["reach"][:2] + (0.86,), hand=(0.0, -0.4, -0.9))
TH_SLAM["arm_R"] = dict(TH_SLAM["arm_R"], reach=TH_SLAM["arm_R"]["reach"][:2] + (0.84,), hand=(0.0, -0.4, -0.9))

# ---------------------------------------------------------------- Spear Kick (236K)
# A gliding step in, the lead knee chambers across the body, then a side kick drives the heel out at chest height.
SK_CHAMBER = merged(carry(STANCE, -45, dy=-0.06, dz=-0.01), balance=0.6, spine=(0, 0, -16),
                    chest=(-2, 0, -12), neck=(-4, 0, 36), head=(-4, 0, 40),
                    leg_L=dict(ankle=(0.18, -0.10, 0.52), pole=(1.0, -0.3, 0.4), foot=(0.6, -0.8), pitch=-10),
                    leg_R=dict(pole=(-0.8, -0.6, 0.0), foot=(-0.9, -0.4)))
SK_OUT = merged(carry(STANCE, -60, dy=-0.08, dz=-0.01), spine=(-14, 0, -18), chest=(-6, 0, -12),
                neck=(0, 0, 44), head=(0, 0, 48),
                leg_L=dict(ankle=(0.14, -0.86, 0.80), pole=(1.0, 0.0, 0.3), foot=(0.0, -1.0), pitch=45),
                leg_R=dict(pole=(-0.9, -0.4, 0.0), foot=(-0.9, -0.4)))

# ---------------------------------------------------------------- Great Ki Blast (SA1): the Ki Blast, bigger
GKB_CHAMBER = merged(KI_CHAMBER, hips=(0.0, 0.08, -0.22), hips_rot=(0, 0, -70), spine=(6, 0, -18),
                     leg_L=dict(ankle=(0.06, -0.40, 0.0), pole=(0.6, -1, 0.0)))
GKB_OUT = merged(KI_OUT, hips=(0.0, -0.06, -0.24), spine=(12, 0, 0),
                 arm_L=dict(reach=(0.04, -0.66, 1.27)), arm_R=dict(reach=(0.04, -0.62, 1.18)),
                 leg_L=dict(ankle=(0.06, -0.48, 0.0), pole=(0.6, -1, 0.0)), leg_R=dict(ankle=(-0.10, 0.34, 0.0)))
GKB_HOLD = merged(GKB_OUT, spine=(10, 0, 0), arm_L=dict(reach=(0.04, -0.63, 1.25)), arm_R=dict(reach=(0.04, -0.60, 1.16)))

# ---------------------------------------------------------------- Heavenly Rising Fist (SA3, Critical Art)
# A rear-hand dig to the body, then the Rising Fist climbs in steps, one per hit (frames 5, 9, 13, 17).
HR_DIG = merged(RF_DIP, hips=(0.0, -0.02, -0.21), hips_rot=(0, 0, -10), spine=(16, 0, 4),
                arm_R=dict(reach=(-0.02, -0.72, 1.00), elbow=(-0.6, 0.2, -1), hand=(0.0, -1.0, 0.1), knuckles=(1, 0, 0.2)))
HR_LOW = merged(carry(RF_RISE, dz=-0.18),
                arm_R=dict(reach=(-0.02, -0.52, 1.22), elbow=(-0.6, 0.4, -1), hand=(0.0, -0.4, 0.9)),
                leg_L=dict(ankle=(0.06, -0.20, 0.30)), leg_R=dict(ankle=(-0.06, 0.08, 0.02)))
HR_MID = merged(carry(RF_RISE, dz=-0.06), arm_R=dict(reach=(-0.02, -0.44, 1.66)))
HR_TOP = merged(carry(RF_RISE, dz=0.10), spine=(-8, 0, 10), chest=(-8, 0, 10))

CLIPS = {
    "ThrowHold": dict(frames=60, loop=False, planted=True, keys=[
        (0, TH_GRIP), (10, TH_LOAD), (20, TH_LOAD), (28, TH_SLAM), (42, TH_SLAM),
        (47, merged(TH_SLAM, spine=(24, 0, -6), arm_L=dict(reach=(0.40, -0.40, 1.02)), arm_R=dict(reach=(-0.42, -0.30, 1.00)))),
        (52, carry(STANCE, -35, dz=-0.06)), (60, STANCE)]),
    "236LK": move(STANCE, SK_CHAMBER, SK_OUT, 14, 3, 22, planted=True),
    "236MK": move(STANCE, SK_CHAMBER, SK_OUT, 18, 3, 22, planted=True),
    "236HK": move(STANCE, SK_CHAMBER, SK_OUT, 27, 3, 20, planted=True),
    "236KK": move(STANCE, SK_CHAMBER, SK_OUT, 17, 3, 30, planted=True),
    "SA1": move(STANCE, GKB_CHAMBER, GKB_OUT, 7, 1, 40, follow=GKB_HOLD, planted=True),
}
HEAVENLY = dict(frames=57, loop=False, planted=True, keys=[
    (0, STANCE), (2, RF_DIP), (4, HR_DIG), (8, HR_LOW), (12, HR_MID), (16, HR_TOP), (17, HR_TOP),
    (30, carry(RF_FALL, dz=0.08)), (40, merged(DIP, balance=0)), (57, STANCE)])
CLIPS["SA3"] = HEAVENLY
CLIPS["CA"] = HEAVENLY
