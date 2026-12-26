"""Kaito's victory: the disciplined one. A calm finishing stance. His entrance is in clips_kaito_entrance.py.
Clips land in Art/Animations/Kaito and fill only his Win slot."""
from pose_lib import merged
from clips_basic import STANCE
from clips_show import dense, UPRIGHT, UPRIGHT_FISTS

# Finishing stance: feet planted, the lead fist out in front of its own shoulder at the height of the belt, the rear fist pulled
# back to the hip. Both stand upright on straight wrists with the thumb on top: turned further they look wrung from the front.
FINISH_OUT = merged(
    UPRIGHT_FISTS, hips=(0.0, 0.0, -0.05), hips_rot=(0, 0, -8), spine=(2, 0, -4), chest=(0, 0, -4),
    leg_L=dict(ankle=(0.04, -0.18, 0.0), pole=(0.3, -1, 0.0), foot=(0.15, -1.0)),
    leg_R=dict(ankle=(-0.04, 0.14, 0.0), pole=(-0.4, -1, 0.0), foot=(-0.6, -0.8)),
    arm_L=dict(reach=(0.20, -0.56, 1.16), elbow=(0.35, 0.5, -1), hand=(-0.1, -1.0, 0.25), knuckles=(-0.45, 0.2, 1)),
    arm_R=dict(reach=(-0.27, -0.06, 1.04), elbow=(-0.3, 1.0, -0.4), hand=(0.05, -1.0, 0.1), knuckles=(0.25, 0, 1)),
)
# The rear fist swings out wide on its way from the chin to the hip.
GUARD_OPEN = merged(STANCE, arm_R=dict(reach=(-0.32, -0.34, 1.12), elbow=(-1, 0.0, -0.5)))
FINISH = merged(FINISH_OUT, neck=(8, 0, 0), head=(6, 0, 0),
                arm_L=dict(reach=(0.20, -0.51, 1.14)))
FINISH_IN = merged(FINISH, hips=(0.0, 0.0, -0.058), spine=(3, 0, -4),
                   arm_L=dict(reach=(0.20, -0.51, 1.13)))

CLIPS = {
    # 3 s: drop the guard, punch out slowly into the finishing stance, breathe once, hold.
    "Win": dict(frames=180, loop=False, keys=dense([
        (0, STANCE), (14, GUARD_OPEN), (30, FINISH_OUT), (48, FINISH), (110, FINISH_IN), (180, FINISH)])),
}
