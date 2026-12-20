"""Shared poses for the entrance and victory clips: standing tall, arms hanging, and the step into the guard."""
import math
from pose_lib import merged, blend


def dense(keys, step=3):
    """Fill the gaps between keys with eased pose-space in-betweens. Bone rotations blended by Blender swing a
    forearm through the chest on long moves; blending the controls instead moves the fists along straight lines
    in space, through the via points the keys set."""
    out = []
    for (fa, a), (fb, b) in zip(keys, keys[1:]):
        out.append((fa, a))
        for f in range(fa + step, fb - 1, step):
            t = (f - fa) / (fb - fa)
            out.append((f, blend(a, b, t * t * (3 - 2 * t))))
    out.append(keys[-1])
    return out
from clips_basic import STANCE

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
# Fists brought up in front of the belly: the way from the sides to the guard, so the forearms pass clear of the chest.
RISE = merged(UPRIGHT_FISTS, hips=(0.0, 0.0, -0.04),
              arm_L=dict(reach=(0.27, -0.38, 1.04), elbow=(1, 0.0, -0.6)),
              arm_R=dict(reach=(-0.27, -0.38, 1.04), elbow=(-1, 0.0, -0.6)))
# Half way into the guard: the lead foot slides forward and the fists come up.
STEP_IN = merged(STANCE, hips=(0.0, 0.0, -0.06), hips_rot=(0, 0, -20),
                 leg_L=dict(ankle=(0.03, -0.16, 0.06)),
                 arm_L=dict(reach=(0.16, -0.30, 1.12)), arm_R=dict(reach=(-0.16, -0.36, 1.22), elbow=(-0.8, -0.1, -1)))
# Between RISE and the guard: the rear fist comes up on the outside, so the forearm never crosses the chest.
RISE_OUT = merged(STEP_IN, arm_R=dict(reach=(-0.27, -0.42, 1.14), elbow=(-1, 0.0, -0.6)))


def walk_in(swing=0.12, sway=4.0, chin=0.0, bounce=0.03, frames=64, stride=0.30):
    """Upright, relaxed walk on the spot for the match walk-in (no root motion: the stage moves the fighter).
    One cycle is two steps; the planted foot slides back at a steady rate while the other swings through.
    swing: how far the fists swing (m), sway: hip/shoulder counter-turn (deg), chin: head tilt back (deg)."""
    half = frames // 2

    def key(lead, phase):
        # phase 0 = lead heel strikes in front, 1 = the other heel strikes; the lead foot is planted throughout.
        s = 1 if lead == "L" else -1
        plant_y = -stride + 2 * stride * phase                  # front to back
        swing_y = stride - 2 * stride * phase                   # back to front
        lift = 0.10 * math.sin(math.pi * phase)                 # highest at the pass
        low = bounce * math.cos(2 * math.pi * phase)            # low at contact, high at the pass
        arm = swing * (1 - 2 * phase)                           # opposite arm forward at contact
        plant = dict(ankle=(0.0, plant_y, 0.0), pole=(0.1 * s, -1, 0.0), foot=(0.12 * s, -1.0))
        free = dict(ankle=(0.0, swing_y, lift + 0.01), pole=(-0.1 * s, -1, 0.2), foot=(-0.12 * s, -1.0),
                    pitch=-12 * (1 - phase) + 8 * phase)
        legs = dict(leg_L=plant, leg_R=free) if lead == "L" else dict(leg_L=free, leg_R=plant)
        turn = sway * s * (1 - 2 * phase)
        return merged(
            UPRIGHT, hips=(0.0, 0.0, -0.035 - low * 0.5), hips_rot=(0, 0, turn),
            spine=(2, 0, -turn * 0.6), chest=(0, 0, -turn * 0.6), neck=(-chin * 0.5, 0, 0), head=(-chin * 0.5, 0, 0),
            arm_L=dict(reach=(0.32 + 0.35 * abs(arm), -0.05 + arm * s, 0.92 + abs(arm) * 0.2)), fist_L=0.6, fist_R=0.6,
            arm_R=dict(reach=(-0.32 - 0.35 * abs(arm), -0.05 - arm * s, 0.92 + abs(arm) * 0.2)),
            balance=0.3, **legs)

    keys = []
    for i, lead in enumerate(("L", "R")):
        for j in range(4):
            keys.append((i * half + j * half // 4, key(lead, j / 4)))
    keys.append((frames, keys[0][1]))
    return dict(frames=frames, loop=True, keys=keys)
