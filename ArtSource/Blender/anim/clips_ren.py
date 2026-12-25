"""Ren's victory: the showman. He wins with a fist thrown overhead. His entrance is in clips_ren_entrance.py.
Clips land in Art/Animations/Ren and fill only his Win slot."""
from pose_lib import merged
from clips_basic import STANCE
from clips_show import dense, UPRIGHT

# Victory: dip and load the right fist low, then throw it straight overhead with the head back.
WIND = merged(
    STANCE, hips=(0.0, 0.0, -0.16), hips_rot=(0, 0, -10), spine=(14, 0, 0), chest=(4, 0, 0), neck=(-6, 0, 0),
    head=(-4, 0, 0),
    arm_L=dict(reach=(0.28, -0.04, 0.98), elbow=(1, 0.2, -0.2), hand=(0.0, -1.0, 0.2)),
    arm_R=dict(reach=(-0.27, -0.40, 0.88), elbow=(-1, 0.2, -0.6), hand=(0.2, -0.6, -0.6)))
# The rear fist leaves the chin on the outside on its way down.
GUARD_OUT = merged(STANCE, arm_R=dict(reach=(-0.30, -0.40, 1.10), elbow=(-1, 0.0, -0.6)))
PUMP = merged(
    UPRIGHT, hips=(0.0, 0.0, -0.02), hips_rot=(0, 0, -6), spine=(-8, 0, 0), chest=(-4, 0, 0), neck=(-8, 0, 0),
    head=(-12, 0, 0), fist_L=1.0, fist_R=1.0,
    leg_L=dict(ankle=(0.06, -0.12, 0.0), pole=(0.3, -1, 0.0)), leg_R=dict(ankle=(-0.06, 0.10, 0.0), pole=(-0.3, -1, 0.0)),
    arm_L=dict(reach=(0.29, -0.02, 0.99), elbow=(1, 0.2, -0.2), hand=(0.0, -1.0, 0.2)),
    arm_R=dict(reach=(-0.24, -0.08, 1.88), elbow=(-1, 0.2, 0.0), hand=(0.0, -0.15, 1.0), knuckles=(-1, 0, 0)))
PUMP_SETTLE = merged(PUMP, hips=(0.0, 0.0, -0.04), arm_R=dict(reach=(-0.25, -0.06, 1.84)))

CLIPS = {
    # 2.5 s: load, throw the fist overhead, settle and hold it there.
    "Win": dict(frames=150, loop=False, keys=dense([
        (0, STANCE), (7, GUARD_OUT), (18, WIND), (30, PUMP), (44, PUMP_SETTLE), (150, PUMP_SETTLE)])),
}
