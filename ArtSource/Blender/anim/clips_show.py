"""Shared poses for the victory clips: standing tall, arms hanging."""
from pose_lib import merged, blend, dense

# Standing tall, feet under the hips, arms hanging loose at the sides.
# Wrist points (not aim directions) so every move into and out of them blends in space, clear of the body.
HANG_L = dict(reach=(0.30, -0.05, 0.88), elbow=(0.5, 0.2, -1), hand=(0.08, -0.10, -1))
HANG_R = dict(reach=(-0.30, -0.05, 0.88), elbow=(-0.5, 0.2, -1), hand=(-0.08, -0.10, -1))
UPRIGHT = dict(
    hips=(0.0, 0.0, -0.015), hips_rot=(0, 0, 0),
    spine=(0, 0, 0), chest=(0, 0, 0), upperchest=(0, 0, 0), neck=(0, 0, 0), head=(0, 0, 0),
    arm_L=HANG_L, arm_R=HANG_R, fist_L=0.35, fist_R=0.35,
    leg_L=dict(ankle=(0.0, 0.0, 0.0), pole=(0.1, -1, 0.0), foot=(0.15, -1.0)),
    leg_R=dict(ankle=(0.0, 0.0, 0.0), pole=(-0.1, -1, 0.0), foot=(-0.15, -1.0)),
)
UPRIGHT_FISTS = merged(UPRIGHT, fist_L=1.0, fist_R=1.0)
