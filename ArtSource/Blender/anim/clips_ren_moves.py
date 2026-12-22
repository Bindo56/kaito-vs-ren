"""Ren's own moves: the knee bashes he finishes a grab with, Thunder Step (236K), Blazing Heel (SA1) and Inferno
Dragon (SA3, also his Critical Art). Clips land in Art/Animations/Ren; timing is his frame data."""
from pose_lib import merged
from clips_basic import STANCE
from clips_air import DIP
from clips_normals import move, HK_CHAMBER, HK_OUT, LK_OUT, MK_OUT
from clips_moves import RF_DIP, RF_RISE, RF_FALL, carry

# ---------------------------------------------------------------- knee bash (ThrowHold, after a grab connects)
# Both hands lock behind the opponent's head and drive the rear knee up into them, three times, then shove away.
KB_GRIP = merged(STANCE, hips=(0.0, -0.02, -0.12), hips_rot=(0, 0, -5), spine=(10, 0, 0), chest=(4, 0, 0),
                 neck=(-6, 0, 4), head=(-6, 0, 4),
                 arm_L=dict(reach=(0.10, -0.52, 1.44), elbow=(0.9, 0.0, -0.4), hand=(-0.4, -0.8, 0.0), knuckles=(0, 0, -1)),
                 arm_R=dict(reach=(-0.08, -0.52, 1.44), elbow=(-0.9, 0.0, -0.4), hand=(0.4, -0.8, 0.0), knuckles=(0, 0, -1)),
                 fist_L=0.6, fist_R=0.6)
KB_KNEE = merged(KB_GRIP, hips=(0.0, 0.02, -0.08), hips_rot=(0, 0, 10), spine=(18, 0, 2), chest=(6, 0, 2),
                 arm_L=dict(reach=(0.10, -0.46, 1.30)), arm_R=dict(reach=(-0.08, -0.46, 1.30)),
                 leg_L=dict(pole=(0.5, -1, 0.0), foot=(0.5, -0.85)),
                 leg_R=dict(ankle=(-0.13, -0.18, 0.46), pole=(-0.35, -1, 0.6), foot=(0.0, -1.0), pitch=-40))
KB_SHOVE = merged(STANCE, hips=(0.0, -0.04, -0.13), spine=(8, 0, 2),
                  arm_L=dict(reach=(0.14, -0.72, 1.30), elbow=(0.8, 0.0, -1), hand=(0.0, -0.4, 0.9)),
                  arm_R=dict(reach=(-0.08, -0.70, 1.28), elbow=(-0.8, 0.0, -1), hand=(0.0, -0.4, 0.9)),
                  fist_L=0.15, fist_R=0.15)

# ---------------------------------------------------------------- Thunder Step (236K)
# A long step in that carries straight into a high rear-leg roundhouse.
TS_STEP = merged(carry(HK_CHAMBER, dy=-0.08, dz=-0.02), spine=(-2, 0, 4),
                 leg_R=dict(ankle=(-0.26, -0.20, 0.62), pole=(-0.8, -0.4, 0.5)))
TS_OUT = merged(HK_OUT, spine=(-20, 0, 10), chest=(-8, 0, 8),
                leg_R=dict(ankle=(0.05, -0.68, 0.98), pole=(-1.0, 0.0, 0.4), foot=(0.6, -0.8), pitch=15))

# ---------------------------------------------------------------- Blazing Heel (SA1): four kicks, hits on 7, 10, 13, 16
BH_HIGH = merged(TS_OUT, leg_R=dict(ankle=(0.05, -0.66, 1.08)))

# ---------------------------------------------------------------- Inferno Dragon (SA3, Critical Art)
# The Rising Fist with a full-body corkscrew: two turns on the way up, one per two hits.
ID_TOP = carry(RF_RISE, dz=0.10)


def inferno(startup=7, active=13, recovery=40, turns=2.0):
    frames = startup + active - 1 + recovery
    hit, end = startup - 1, startup + active - 2
    keys = [(0, STANCE), (hit - 3, RF_DIP)]
    for f in range(hit - 1, end + 1):
        t = (f - (hit - 1)) / float(end - (hit - 1))
        rise = carry(RF_RISE, dz=-0.12 + 0.22 * t)
        keys.append((f, merged(rise, turn=360.0 * turns * t)))
    keys += [(end + 1, ID_TOP), (end + 14, RF_FALL), (end + 24, merged(DIP, balance=0)), (frames, STANCE)]
    return dict(frames=frames, loop=False, planted=True, keys=keys)


INFERNO = inferno()
CLIPS = {
    "ThrowHold": dict(frames=60, loop=False, planted=True, keys=[
        (0, KB_GRIP), (6, KB_KNEE), (12, KB_GRIP), (18, KB_KNEE), (24, KB_GRIP), (32, KB_KNEE), (40, KB_GRIP),
        (46, KB_SHOVE), (60, STANCE)]),
    "236LK": move(STANCE, TS_STEP, TS_OUT, 12, 3, 20, planted=True),
    "236MK": move(STANCE, TS_STEP, TS_OUT, 16, 3, 18, planted=True),
    "236HK": move(STANCE, TS_STEP, TS_OUT, 25, 3, 16, planted=True),
    "236KK": move(STANCE, TS_STEP, TS_OUT, 13, 3, 20, planted=True),
    "SA1": dict(frames=52, loop=False, planted=True, keys=[
        (0, STANCE), (4, HK_CHAMBER), (6, TS_OUT), (7, TS_OUT), (8, HK_CHAMBER), (9, MK_OUT), (10, MK_OUT),
        (11, HK_CHAMBER), (12, BH_HIGH), (13, BH_HIGH), (14, HK_CHAMBER), (15, BH_HIGH), (17, BH_HIGH),
        (30, HK_CHAMBER), (52, STANCE)]),
    "SA3": INFERNO,
    "CA": INFERNO,
}
