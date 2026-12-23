"""Kaito's throw: lifts them off the floor by the lapels and slams them down in front of him."""
from pose_lib import merged
from clips_basic import STANCE
from clips_feel import _ease, _ease_out, _swing
from clips_feel_specials import sampled
from clips_feel_throws import GRIP, BT_LOAD, HELD, flight

LIFT = merged(GRIP, hips=(0.0, -0.06, -0.04), hips_rot=(0, 0, 0), spine=(-6, 0, 0), chest=(-8, 0, 0), neck=(-6, 0, 0), head=(-10, 0, 0),
              arm_L=dict(reach=(0.13, -0.46, 1.78), elbow=(1, -0.3, -0.4), hand=(0.0, -0.4, 0.9)),
              arm_R=dict(reach=(-0.13, -0.46, 1.78), elbow=(-1, -0.3, -0.4), hand=(0.0, -0.4, 0.9)))
SLAM = merged(BT_LOAD, hips=(0.0, 0.08, -0.32), hips_rot=(6, 0, 0), spine=(26, 0, 0), chest=(14, 0, 0), neck=(-16, 0, 0), head=(-18, 0, 0),
              arm_L=dict(reach=(0.16, -0.62, 0.84), hand=(0.0, -0.6, -0.8)), arm_R=dict(reach=(-0.14, -0.62, 0.84), hand=(0.0, -0.6, -0.8)),
              leg_L=dict(ankle=(0.14, -0.34, 0.0)))
RISE = merged(STANCE, hips=(0.0, -0.06, -0.18), spine=(14, 0, 0), arm_L=dict(reach=(0.30, -0.46, 1.04)), arm_R=dict(reach=(-0.28, -0.38, 1.04)))

CLIPS = {
    "ThrowHold": sampled(60, [
        (0, GRIP, _ease), (6, BT_LOAD, _ease_out), (14, LIFT, _ease), (17, LIFT, _ease), (23, SLAM, _swing), (34, SLAM, _ease),
        (46, RISE, _ease), (60, STANCE, _ease)]),
    "ThrowVictim": sampled(30, [(0, HELD, _ease), (6, merged(HELD, hips=(0.0, 0.02, -0.18), spine=(14, 0, 0)), _ease_out)] + flight(
        (9, 0, 0.08, 0, 0), (14, -8, 0.44, 0, 0), (17, -14, 0.46, 0, 0), (22, -52, 0.10, 0.16, 0.1), (26, -62, -0.16, 0.22, 0.4), (30, -52, -0.24, 0.14, 0.9))),
}
