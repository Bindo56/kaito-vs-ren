"""Ren's throw: two knees to the body in the clinch, then a two-handed shove onto their back."""
from pose_lib import merged
from clips_basic import STANCE
from clips_ren_moves import KB_SHOVE
from clips_feel import BODY_H, HEAD_H, _ease, _ease_out, _swing
from clips_feel_specials import sampled
from clips_feel_throws import GRIP, HELD, falling

CLINCH = merged(GRIP, hips=(0.0, 0.04, -0.13), spine=(8, 0, 0))
KNEE = merged(CLINCH, hips=(0.0, -0.18, -0.05), hips_rot=(-8, 0, 24), spine=(4, 0, -8), chest=(2, 0, -8), neck=(-4, 0, -8), head=(-6, 0, -8),
              arm_L=dict(reach=(0.10, -0.40, 1.30)), arm_R=dict(reach=(-0.10, -0.40, 1.30)),
              leg_L=dict(ankle=(0.06, -0.12, 0.0), pole=(0.5, -1, 0.0), foot=(0.5, -0.85)),
              leg_R=dict(ankle=(-0.08, -0.26, 0.56), pole=(-0.05, -1, 0.7), foot=(0.0, -1.0), pitch=-45))
COCK = merged(CLINCH, hips=(0.0, 0.06, -0.14), hips_rot=(0, 0, -16), leg_R=dict(ankle=(-0.12, 0.34, 0.06), pitch=-40))
SHOVE = merged(KB_SHOVE, hips=(0.0, -0.20, -0.16), spine=(14, 0, 0), arm_L=dict(reach=(0.14, -0.82, 1.28)), arm_R=dict(reach=(-0.10, -0.82, 1.28)),
               leg_L=dict(ankle=(0.06, -0.48, 0.0)))
HURT = merged(HELD, hips=(0.0, 0.14, -0.10), hips_rot=(8, 0, -6), spine=(20, 0, 0), chest=(16, 0, 0), neck=(-4, 0, 0), head=(-4, 0, 0),
              leg_L=dict(ankle=(0.05, -0.18, 0.08), pitch=-25), leg_R=dict(ankle=(-0.08, 0.20, 0.06), pitch=-40))
HURT_MORE = merged(HURT, hips=(0.0, 0.16, -0.02), spine=(24, 0, 0), leg_L=dict(ankle=(0.05, -0.16, 0.18)), leg_R=dict(ankle=(-0.08, 0.18, 0.14)))
SENT = merged(HEAD_H, balance=0, hips=(0.0, 0.10, -0.08), hips_rot=(-16, 0, -14), spine=(-8, 0, 0), chest=(-10, 0, 0),
              arm_L=dict(reach=(0.34, -0.46, 1.24)), arm_R=dict(reach=(-0.36, -0.40, 1.22)), leg_L=dict(ankle=(0.05, -0.28, 0.08), pitch=0))

CLIPS = {
    "ThrowHold": sampled(60, [
        (0, CLINCH, _ease), (3, COCK, _ease_out), (7, KNEE, _swing), (9, KNEE, _ease), (12, COCK, _ease_out), (15, KNEE, _swing), (17, KNEE, _ease),
        (22, SHOVE, _swing), (32, SHOVE, _ease), (44, merged(SHOVE, arm_L=dict(reach=(0.20, -0.52, 1.20)), arm_R=dict(reach=(-0.14, -0.44, 1.22))), _ease),
        (60, STANCE, _ease)]),
    "ThrowVictim": sampled(30, [
        (0, HELD, _ease), (5, HELD, _ease), (7, HURT, _ease_out), (12, HELD, _ease), (13, HELD, _ease), (15, HURT_MORE, _ease_out), (18, HURT, _ease),
        (22, SENT, _ease_out), (30, falling(), _ease)]),
}
