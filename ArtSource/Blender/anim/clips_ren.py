"""Ren's entrance and victory: the showman. He beckons the opponent in, and wins with a fist thrown overhead.
Clips land in Art/Animations/Ren and fill only his Intro and Win slots."""
from pose_lib import merged
from clips_basic import STANCE
from clips_basic import IDLE_DOWN
from clips_show import dense, walk_in, UPRIGHT, RISE, RISE_OUT, STEP_IN

LOOSE_A = merged(UPRIGHT, hips=(0.02, 0.0, -0.02), hips_rot=(0, 0, 6), neck=(0, 10, 0), head=(0, 12, 0),
                 leg_L=dict(ankle=(0.04, -0.08, 0.0)))
LOOSE_B = merged(LOOSE_A, neck=(0, -10, 0), head=(-4, -12, 0))
# The lead hand held out palm up, fingers curling him in.
BECKON_OPEN = merged(
    STANCE, hips=(0.0, 0.0, -0.06), hips_rot=(0, 0, -20), spine=(-4, 0, -4), neck=(-6, 0, 8), head=(-6, 0, 8),
    arm_L=dict(reach=(0.12, -0.56, 1.16), elbow=(0.4, 0.2, -1), hand=(0.0, -1.0, 0.15), knuckles=(1, 0, 0.1)),
    fist_L=0.05)
BECKON_OUT = merged(BECKON_OPEN, arm_R=dict(reach=(-0.27, -0.42, 1.14), elbow=(-1, 0.0, -0.6)))
BECKON_CURL = merged(BECKON_OPEN, fist_L=0.75, arm_L=dict(reach=(0.12, -0.52, 1.18)))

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
    # A loose swagger: wider arm swing, more shoulder roll, chin up.
    "WalkIn": walk_in(swing=0.16, sway=7.0, chin=6.0, bounce=0.035),
    # 3 s after the walk stops: roll the neck both ways, beckon twice, drop into the guard and settle.
    "Intro": dict(frames=180, loop=False, keys=dense([
        (0, LOOSE_A), (22, LOOSE_B), (44, LOOSE_A), (62, RISE), (70, BECKON_OUT), (78, BECKON_OPEN), (88, BECKON_CURL),
        (100, BECKON_OPEN), (112, BECKON_CURL), (128, RISE_OUT), (140, STEP_IN), (156, STANCE), (168, IDLE_DOWN),
        (180, STANCE)])),
    # 2.5 s: load, throw the fist overhead, settle and hold it there.
    "Win": dict(frames=150, loop=False, keys=dense([
        (0, STANCE), (7, GUARD_OUT), (18, WIND), (30, PUMP), (44, PUMP_SETTLE), (150, PUMP_SETTLE)])),
}
