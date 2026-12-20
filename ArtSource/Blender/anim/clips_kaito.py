"""Kaito's entrance and victory: the disciplined one. A bow before the fight, a calm finishing stance after it.
Clips land in Art/Animations/Kaito and fill only his Intro and Win slots."""
from pose_lib import merged
from clips_basic import STANCE
from clips_basic import IDLE_DOWN
from clips_show import dense, walk_in, UPRIGHT, UPRIGHT_FISTS, RISE, RISE_OUT, STEP_IN

BOW = merged(UPRIGHT, hips=(0.0, 0.05, -0.02), spine=(20, 0, 0), chest=(8, 0, 0), upperchest=(4, 0, 0),
             neck=(6, 0, 0), head=(8, 0, 0))

# Finishing stance: feet planted, the lead fist out at the solar plexus, the rear fist pulled back to the hip.
FINISH_OUT = merged(
    UPRIGHT_FISTS, hips=(0.0, 0.0, -0.05), hips_rot=(0, 0, -8), spine=(2, 0, -4), chest=(0, 0, -4),
    leg_L=dict(ankle=(0.04, -0.18, 0.0), pole=(0.3, -1, 0.0), foot=(0.15, -1.0)),
    leg_R=dict(ankle=(-0.04, 0.14, 0.0), pole=(-0.4, -1, 0.0), foot=(-0.6, -0.8)),
    arm_L=dict(reach=(0.06, -0.60, 1.14), elbow=(0.6, 0.0, -1), hand=(0.0, -1.0, 0.1), knuckles=(-1, 0, 0.15)),
    arm_R=dict(reach=(-0.31, 0.06, 1.00), elbow=(-0.2, 1.0, -0.4), hand=(0.0, -1.0, 0.2), knuckles=(0.2, 0, -1)),
)
# The rear fist swings out wide on its way from the chin to the hip.
GUARD_OPEN = merged(STANCE, arm_R=dict(reach=(-0.32, -0.34, 1.12), elbow=(-1, 0.0, -0.5)))
FINISH = merged(FINISH_OUT, neck=(8, 0, 0), head=(6, 0, 0),
                arm_L=dict(reach=(0.06, -0.54, 1.12)))
FINISH_IN = merged(FINISH, hips=(0.0, 0.0, -0.058), spine=(3, 0, -4),
                   arm_L=dict(reach=(0.06, -0.54, 1.11)))

CLIPS = {
    # Calm, even steps for the walk to the camera.
    "WalkIn": walk_in(swing=0.10, sway=3.0, chin=0.0, bounce=0.025),
    # 3 s after the walk stops: a still beat, a slow bow, rise with the fists closing, step into the guard and settle.
    "Intro": dict(frames=180, loop=False, keys=dense([
        (0, UPRIGHT), (24, UPRIGHT), (54, BOW), (80, BOW), (106, UPRIGHT_FISTS), (120, RISE), (130, RISE_OUT),
        (142, STEP_IN), (156, STANCE), (168, IDLE_DOWN), (180, STANCE)])),
    # 3 s: drop the guard, punch out slowly into the finishing stance, breathe once, hold.
    "Win": dict(frames=180, loop=False, keys=dense([
        (0, STANCE), (14, GUARD_OPEN), (30, FINISH_OUT), (48, FINISH), (110, FINISH_IN), (180, FINISH)])),
}
