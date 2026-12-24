"""Specials both fighters share: Ki Blast (236P), Rising Fist (623P), Cyclone Kick (214K) and Drive Impact.
Each has its full strike pose on the first active frame, with the step, the hips and the chest ahead of the limb."""
from pose_lib import merged
from clips_basic import STANCE
from clips_air import DIP
from clips_moves import (KI, RISING, CYCLONE, KI_CHAMBER, KI_OUT, RF_DIP, RF_RISE, RF_FALL, CK_HOP, CK_SPIN, DI_WIND, DI_OUT)
from clips_feel import strike, _sample, _ease, _ease_out, _swing


def sampled(total, keys):
    """A clip keyed on every frame from (frame, pose, easing into it)."""
    return dict(frames=total, loop=False, keys=[(f, {**_sample(keys, f), "balance": 0.0}) for f in range(total + 1)])


# ---------------------------------------------------------------- Ki Blast: the step carries both palms out
KI_DRIVE = merged(KI_OUT, hips=(0.0, -0.18, -0.27), hips_rot=(0, 0, 8), spine=(18, 0, 0), chest=(6, 0, 2),
                  arm_L=dict(reach=(0.02, -0.86, 1.05)), arm_R=dict(reach=(0.02, -0.87, 1.14)),
                  leg_L=dict(ankle=(0.12, -0.62, 0.0)), leg_R=dict(ankle=(-0.18, 0.36, 0.05), pitch=-20))
KI_SETTLE = merged(KI_DRIVE, hips=(0.0, -0.15, -0.28), arm_L=dict(reach=(0.02, -0.81, 1.03)), arm_R=dict(reach=(0.02, -0.82, 1.12)))
# the recoil pushes the shoulders back over the hips, palms still up
KI_RECOIL = merged(KI_DRIVE, hips=(0.0, -0.06, -0.24), spine=(8, 0, -2), chest=(2, 0, -2),
                   arm_L=dict(reach=(0.08, -0.60, 1.06)), arm_R=dict(reach=(0.00, -0.58, 1.15)))

# ---------------------------------------------------------------- Rising Fist: through the chin, then up, palm toward the puncher
# The back is half turned to the camera, so "toward the puncher" is toward the chest: the folded fingers show from the side.
RF_HIT = merged(STANCE, hips=(-0.01, -0.42, -0.06), hips_rot=(5, 0, 26), spine=(0, 0, 12), chest=(-4, 0, 12), upperchest=(-2, 0, 6),
                neck=(4, 0, -20), head=(4, 0, -26),
                arm_L=dict(reach=(0.32, -0.18, 1.04), elbow=(0.4, 1.0, -0.2), hand=(0.05, -0.9, 0.2), knuckles=(-0.2, 0, 1)),
                arm_R=dict(reach=(-0.08, -1.056, 1.42), elbow=(-0.5, -0.3, -1), hand=(0.0, -0.35, 0.95), knuckles=(-0.65, -0.76, 0), shrug=(0, 0, 12)),
                leg_L=dict(ankle=(0.10, -0.54, 0.26), pole=(0.4, -1, 0.5), pitch=-20),
                leg_R=dict(ankle=(-0.10, 0.10, 0.08), pole=(-0.4, -1, 0.0), foot=(-0.3, -1.0), pitch=-45))
RF_TOP = merged(RF_RISE, hips=(0.0, -0.20, 0.04), hips_rot=(10, 0, 26), spine=(-8, 0, 14), chest=(-8, 0, 14),
                arm_R=dict(reach=(-0.04, -0.62, 1.94), knuckles=(-0.6, -0.8, 0)),
                leg_L=dict(ankle=(0.15, -0.34, 0.50)), leg_R=dict(ankle=(-0.14, 0.02, 0.14)))

# ---------------------------------------------------------------- Drive Impact: the whole body behind one palm
DI_HIT = merged(DI_OUT, hips=(-0.02, -0.36, -0.25), hips_rot=(6, 0, 32), upperchest=(2, 0, 8), neck=(-8, 0, -26), head=(-8, 0, -30),
                arm_L=dict(reach=(0.32, -0.30, 1.12), elbow=(0.6, 0.9, -0.4)),
                arm_R=dict(reach=(-0.10, -1.16, 1.26), shrug=(0, 0, 16)),
                leg_L=dict(ankle=(0.10, -0.74, 0.0)), leg_R=dict(ankle=(-0.18, 0.24, 0.08), pitch=-30))
DI_SETTLE = merged(DI_HIT, hips=(-0.02, -0.34, -0.26), arm_R=dict(reach=(-0.10, -1.12, 1.25)))
DI_FOLLOW = merged(DI_HIT, hips=(0.0, -0.26, -0.22), hips_rot=(6, 0, 42), spine=(16, 0, 18),
                   arm_R=dict(reach=(0.10, -0.86, 1.10), elbow=(-0.9, -0.1, -0.4)), leg_L=dict(ankle=(0.10, -0.64, 0.0)))

# ---------------------------------------------------------------- Cyclone Kick
CK_OUT = merged(CK_SPIN, hips=(0.0, -0.10, 0.10), leg_L=dict(ankle=(0.06, -0.12, 0.48)), leg_R=dict(ankle=(-0.92, -0.14, 1.06)))


def cyclone(startup, active, recovery):
    """The leg comes round to point straight at the opponent on the first active frame, then carries on to a full turn."""
    frames, hit = startup + active - 1 + recovery, startup - 1
    end = hit + active + 1
    rate = 270.0 / (end - hit)
    keys = [(0, STANCE, _ease), (hit - 5, merged(CK_HOP, turn=-20.0), _ease_out)]
    keys += [(f, merged(CK_OUT, turn=90.0 + rate * (f - hit)), _ease) for f in range(hit - 1, end + 1)]
    land = end + max(3, recovery // 3)
    keys += [(land, merged(DIP, turn=360.0), _ease_out), (frames, merged(STANCE, turn=360.0), _ease)]
    keys[0] = (0, merged(STANCE, turn=0.0), _ease)
    return sampled(frames, keys)


CLIPS = {"DI": strike(DI_WIND, DI_HIT, DI_SETTLE, DI_FOLLOW, 26, 2, 35, "arm_R", swing=4)}
CLIPS.update({k: strike(KI_CHAMBER, KI_DRIVE, KI_SETTLE, KI_RECOIL, *v, "arm_R", swing=2) for k, v in KI.items()})
CLIPS.update({k: strike(RF_DIP, RF_HIT, RF_TOP, RF_FALL, *v, "arm_R", swing=1) for k, v in RISING.items()})
CLIPS.update({k: cyclone(*v) for k, v in CYCLONE.items()})
