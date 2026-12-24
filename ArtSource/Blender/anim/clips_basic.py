"""First clips on the shared rig: fight-stance idle and standing light punch (5LP).
Timing follows the sim (60 fps). 5LP = 4 startup / 3 active / 7 recovery."""
from pose_lib import merged

# Orthodox stance, left side leading (the rig faces -Y, +X is the fighter's left).
STANCE = dict(
    hips=(0.0, 0.03, -0.11), hips_rot=(0, 0, -25),
    spine=(6, 0, -4), chest=(3, 0, -4), upperchest=(2, 0, 0),
    neck=(-4, 0, 12), head=(-4, 0, 14),
    # Fists are placed in space (wrist points, rig space: -Y is toward the opponent, Z up) so they stay in front
    # of the body. A boxer's guard: forearms rising from elbows near the ribs, both fists upright on straight wrists with
    # the palms turned in, the rear fist just ahead of the chin and under the mouth, so that the face shows from the side, the lead fist further forward and a little lower.
    arm_L=dict(reach=(0.13, -0.44, 1.26), elbow=(0.15, 0.25, -1), hand=(-0.05, -0.35, 0.95), knuckles=(0.3, 0.69, 1.15)),
    arm_R=dict(reach=(-0.10, -0.33, 1.31), elbow=(-0.35, 0.2, -1), hand=(0.08, -0.3, 0.95), knuckles=(-0.38, 0.63, 1.05)),
    leg_L=dict(ankle=(0.05, -0.29, 0.0), pole=(0.35, -1, 0.0), foot=(0.25, -1.0)),
    leg_R=dict(ankle=(-0.08, 0.27, 0.0), pole=(-0.45, -1, 0.0), foot=(-0.75, -0.65)),
)

# Breathing / bounce: weight sinks and the guard dips a little, once per 48 frames.
IDLE_DOWN = merged(
    STANCE, hips=(0.0, 0.03, -0.127), spine=(8, 0, -4), upperchest=(3, 0, 0),
    arm_L=dict(reach=(0.13, -0.44, 1.245)), arm_R=dict(reach=(-0.10, -0.33, 1.295)),
)

# Jab: the lead fist travels in a straight line to face height while the lead shoulder rolls forward and the
# chin tucks behind it; the rear fist stays parked at the chin.
JAB_CHAMBER = merged(STANCE, chest=(3, 0, -7), arm_L=dict(reach=(0.10, -0.56, 1.36), hand=(-0.05, -0.9, 0.4), knuckles=(-0.6, 0, 0.8)))
JAB_OUT = merged(
    STANCE, hips=(0.0, 0.01, -0.11), hips_rot=(0, 0, -32), spine=(8, 0, -8), chest=(4, 0, -14), upperchest=(2, 0, -6),
    neck=(-2, 0, 22), head=(-2, 0, 24),
    arm_L=dict(reach=(0.05, -0.84, 1.40), elbow=(0.6, 0.0, -1), hand=(0.0, -1.0, 0.24), knuckles=(-1, 0, 0.15), shrug=(0, 0, -12)),
)
CLIPS = {
    "Idle": dict(frames=48, loop=True, keys=[(0, STANCE), (24, IDLE_DOWN), (48, STANCE)]),
    # Sim stretches move clips over startup + active - 1 + recovery = 13 frames; sim frame N samples clip
    # frame N-1, so the first active frame (4) is clip frame 3 and the fist stays out through clip frame 5.
    "5LP": dict(frames=13, loop=False, keys=[
        (0, STANCE), (2, JAB_CHAMBER), (3, JAB_OUT), (5, JAB_OUT), (8, JAB_CHAMBER), (13, STANCE)]),
}
