"""Throws. Thrower and victim are keyed frame for frame against each other, 0.62 m apart (ThrowPose.HoldDistance), hands
on the lapels until the release; the view does the last few centimetres of the grip. The victim's clip is the 30 frames
of the hold and runs into KnockdownLand; the thrower's runs on to 60. The back throw is the same for both fighters."""
import math
from pose_lib import merged
from clips_basic import STANCE
from clips_moves import THROWN_GRABBED, OPEN
from clips_kaito_moves import TH_GRIP
from clips_feel import _ease, _ease_out, _swing
from clips_feel_specials import sampled

HIP = 0.95
GRIP_L = dict(elbow=(0.8, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(-1, 0, 0.3))
GRIP_R = dict(elbow=(-0.8, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(1, 0, 0.3))
GRIP = merged(TH_GRIP, hips_rot=(0, 0, -8), arm_L=dict(reach=(0.12, -0.44, 1.36), **GRIP_L), arm_R=dict(reach=(-0.10, -0.44, 1.36), **GRIP_R))

# the victim's own hands on the thrower's wrists, weight already going
HELD = merged(THROWN_GRABBED, hips=(0.0, 0.02, -0.12), spine=(8, 0, 0), chest=(4, 0, 0),
              arm_L=dict(reach=(0.22, -0.34, 1.16)), arm_R=dict(reach=(-0.20, -0.32, 1.14)))


def carried(rx, z, dy=0.0, limp=0.0):
    """Off the floor at a flip angle (positive forward) and hip height; the limbs hang as they would from an upright
    body and are turned with it. limp 1 throws the arms and legs up toward the thrower."""
    a = math.radians(rx)
    c, s_ = math.cos(a), math.sin(a)

    def d(x, y, up):  # rig space: -Y is ahead, and leaning forward carries "up" toward -Y
        return (x, y * c - up * s_, y * s_ + up * c)

    def at(x, y, up):
        x, y, up = d(x, y, up)
        return (x, dy + y, HIP + z + up)

    def ankle(x, y, up):
        p = at(x, y, up)
        return (p[0] - 0.09 * (1 if x > 0 else -1), p[1] - 0.02, p[2] - 0.09)

    def mix(p, q):
        return tuple(i + (j - i) * limp for i, j in zip(p, q))

    return dict(HELD, balance=0, hips=(0.0, dy, z), hips_rot=(rx, 0, 0), spine=(6 - 14 * limp, 0, 0), chest=(4 - 10 * limp, 0, 0),
                upperchest=(0, 0, 0), neck=(6 - 14 * limp, 0, 0), head=(8 - 20 * limp, 0, 0),
                arm_L=dict(reach=at(*mix((0.34, -0.34, 0.30), (0.36, -0.50, 0.52))), elbow=d(1, 0.2, -0.3), hand=d(0.1, -0.9, 0.2)),
                arm_R=dict(reach=at(*mix((-0.32, -0.32, 0.28), (-0.38, -0.44, 0.54))), elbow=d(-1, 0.2, -0.3), hand=d(-0.1, -0.9, 0.2)),
                leg_L=dict(ankle=ankle(*mix((0.10, -0.14, -0.72), (0.12, -0.50, -0.56))), pole=d(0.2, -1, 0.3), foot=(0.1, -1.0), pitch=-25 - rx),
                leg_R=dict(ankle=ankle(*mix((-0.12, 0.10, -0.66), (-0.12, -0.36, -0.60))), pole=d(-0.2, -1, 0.3), foot=(-0.1, -1.0), pitch=-25 - rx))


def falling(turns=0.0):
    """About the first frame of KnockdownLand, after this many degrees of flip."""
    return carried(turns - 48, -0.20, 0.12, 1.0)


def flight(*track):
    """Every frame between (frame, flip angle, hip height, back, limp) points, so the limbs go round with the body."""
    keys = []
    for (fa, *a), (fb, *b) in zip(track, track[1:]):
        keys += [(f, carried(*(x + (y - x) * (f - fa) / (fb - fa) for x, y in zip(a, b))), _ease) for f in range(fa, fb)]
    return keys + [(track[-1][0], carried(*track[-1][1:]), _ease)]


# ---------------------------------------------------------------- back throw: under them, over the head, down behind
BT_LOAD = merged(GRIP, hips=(0.0, -0.10, -0.32), spine=(14, 0, 0), chest=(4, 0, 0), neck=(-8, 0, 4), head=(-10, 0, 4),
                 arm_L=dict(reach=(0.12, -0.46, 1.22)), arm_R=dict(reach=(-0.10, -0.46, 1.22)),
                 leg_L=dict(ankle=(0.14, -0.32, 0.0), pole=(0.7, -1, 0.0)), leg_R=dict(ankle=(-0.16, 0.16, 0.0), pole=(-0.7, -1, 0.0)))
BT_OVER = merged(BT_LOAD, hips=(0.0, -0.08, -0.14), hips_rot=(-6, 0, 0), spine=(-12, 0, 0), chest=(-14, 0, 0), neck=(-8, 0, 0), head=(-14, 0, 0),
                 arm_L=dict(reach=(0.16, -0.02, 1.80), elbow=(1, -0.4, 0.2), hand=(0.0, 0.2, 1.0), knuckles=(-1, 0, 0)),
                 arm_R=dict(reach=(-0.16, -0.02, 1.80), elbow=(-1, -0.4, 0.2), hand=(0.0, 0.2, 1.0), knuckles=(1, 0, 0)))
BT_HURL = merged(BT_OVER, hips=(0.0, -0.14, -0.20), hips_rot=(-16, 0, 0), spine=(-20, 0, 0), chest=(-18, 0, 0), neck=(-10, 0, 0),
                 arm_L=dict(reach=(0.18, 0.34, 1.62), hand=(0.0, 0.9, 0.3)), arm_R=dict(reach=(-0.18, 0.34, 1.62), hand=(0.0, 0.9, 0.3)))
BT_AFTER = merged(STANCE, hips=(0.0, 0.0, -0.18), hips_rot=(0, 0, -35), spine=(8, 0, -6), chest=(2, 0, -6),
                  arm_L=dict(reach=(0.40, -0.20, 1.12)), arm_R=dict(reach=(-0.40, 0.04, 1.14)))
CLIPS = {
    "BackThrowHold": sampled(60, [
        (0, GRIP, _ease), (6, BT_LOAD, _ease_out), (12, BT_OVER, _swing), (17, BT_HURL, _ease), (22, BT_HURL, _ease),
        (36, BT_AFTER, _ease), (60, STANCE, _ease)]),
    "BackThrowVictim": sampled(30, [(0, HELD, _ease), (5, merged(HELD, spine=(16, 0, 0)), _ease_out)] + flight(
        (8, 28, 0.10, 0, 0), (10, 62, 0.44, 0, 0), (13, 108, 0.84, 0, 0), (16, 160, 0.86, 0, 0.2), (20, 222, 0.62, 0, 0.5),
        (25, 276, 0.22, 0.06, 0.8), (30, 312, -0.20, 0.12, 1))),
}
