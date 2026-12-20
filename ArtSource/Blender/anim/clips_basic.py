"""First clips on the shared rig: fight-stance idle and standing light punch (5LP).
Timing follows the sim (60 fps). 5LP = 4 startup / 3 active / 7 recovery."""
from pose_lib import merged

# Orthodox stance, left side leading (the rig faces -Y, +X is the fighter's left).
STANCE = dict(
    hips=(0.0, 0.03, -0.11), hips_rot=(0, 0, -25),
    spine=(6, 0, -4), chest=(3, 0, -4), upperchest=(2, 0, 0),
    neck=(-4, 0, 12), head=(-4, 0, 14),
    arm_L=dict(upper=(0.25, -0.55, -0.80), lower=(-0.25, -0.40, 0.88), hand=(-0.2, -0.6, 0.77), twist=0),
    arm_R=dict(upper=(-0.20, -0.20, -0.96), lower=(0.45, -0.40, 0.80), hand=(0.35, -0.60, 0.72), twist=0),
    leg_L=dict(ankle=(0.05, -0.29, 0.0), pole=(0.35, -1, 0.0), foot=(0.25, -1.0)),
    leg_R=dict(ankle=(-0.08, 0.27, 0.0), pole=(-0.45, -1, 0.0), foot=(-0.75, -0.65)),
)

# Breathing / bounce: weight sinks and the guard dips a little, once per 48 frames.
IDLE_DOWN = merged(
    STANCE, hips=(0.0, 0.03, -0.127), spine=(8, 0, -4), upperchest=(3, 0, 0),
    arm_L=dict(lower=(-0.25, -0.42, 0.86)), arm_R=dict(lower=(0.45, -0.42, 0.78)),
)

# Jab: lead shoulder drives forward, rear hand stays home.
JAB_OUT = merged(
    STANCE, hips_rot=(0, 0, -30), spine=(7, 0, -8), chest=(4, 0, -12), upperchest=(2, 0, -6),
    neck=(-4, 0, 22), head=(-6, 0, 24),
    arm_L=dict(upper=(-0.04, -0.97, 0.22), lower=(-0.04, -0.97, 0.22), hand=(-0.04, -0.96, 0.26), twist=-70,
               shrug=(0, 0, -12)),
)
JAB_CHAMBER = merged(STANCE, arm_L=dict(upper=(0.22, -0.65, -0.72), lower=(-0.15, -0.85, 0.50), hand=(-0.12, -0.9, 0.42)))

CLIPS = {
    "Idle": dict(frames=48, loop=True, keys=[(0, STANCE), (24, IDLE_DOWN), (48, STANCE)]),
    # Sim stretches move clips over startup + active - 1 + recovery = 13 frames; sim frame N samples clip
    # frame N-1, so the first active frame (4) is clip frame 3 and the fist stays out through clip frame 5.
    "5LP": dict(frames=13, loop=False, keys=[
        (0, STANCE), (2, JAB_CHAMBER), (3, JAB_OUT), (5, JAB_OUT), (8, JAB_CHAMBER), (13, STANCE)]),
}
