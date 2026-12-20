"""Standing and crouching normals (besides 5LP). Timing uses Kaito's frame data; the sim stretches each clip over
the move's startup + active - 1 + recovery, so the strike pose lands on the first active frame for both fighters."""
from pose_lib import merged
from clips_basic import STANCE
from clips_core import CROUCH


def move(base, chamber, strike, startup, active, recovery, follow=None):
    """Keys: base > chamber > strike (held through the active frames) > follow-through > base."""
    frames = startup + active - 1 + recovery
    hit = startup - 1
    keys = [(0, base)]
    if hit >= 2:
        keys.append((max(1, hit - max(1, startup // 3)), chamber))
    keys += [(hit, strike), (hit + active - 1, strike) if active > 1 else None]
    keys = [k for k in keys if k]
    back = hit + active - 1 + max(2, recovery * 2 // 5)
    keys.append((back, follow or chamber))
    keys.append((frames, base))
    return dict(frames=frames, loop=False, keys=keys)


# ---------------------------------------------------------------- standing punches (rear hand)
MP_CHAMBER = merged(STANCE, hips_rot=(0, 0, -30), chest=(3, 0, -8),
                    arm_R=dict(upper=(-0.25, 0.15, -0.95), lower=(0.35, -0.55, 0.76), hand=(0.3, -0.7, 0.65)))
MP_OUT = merged(STANCE, hips=(0.0, 0.0, -0.11), hips_rot=(0, 0, -5), spine=(8, 0, 4), chest=(4, 0, 8),
                upperchest=(2, 0, 4), neck=(-4, 0, -2), head=(-4, 0, 0),
                arm_L=dict(upper=(0.3, -0.35, -0.89), lower=(-0.2, -0.3, 0.93), hand=(-0.2, -0.4, 0.9)),
                arm_R=dict(upper=(0.06, -0.99, 0.0), lower=(0.06, -0.99, 0.02), hand=(0.06, -0.98, 0.05),
                           twist=70, shrug=(0, 0, 10)),
                leg_R=dict(foot=(-0.45, -0.9)))
HP_CHAMBER = merged(STANCE, hips=(0.0, 0.05, -0.12), hips_rot=(0, 0, -35), spine=(4, 0, -10), chest=(2, 0, -10),
                    arm_R=dict(upper=(-0.35, 0.3, -0.89), lower=(0.3, -0.45, 0.84), hand=(0.25, -0.6, 0.76)))
HP_OUT = merged(STANCE, hips=(0.0, -0.08, -0.14), hips_rot=(0, 0, 5), spine=(12, 0, 6), chest=(4, 0, 10),
                upperchest=(2, 0, 6), neck=(-6, 0, -6), head=(-6, 0, -4),
                arm_L=dict(upper=(0.35, -0.2, -0.91), lower=(-0.1, -0.2, 0.97), hand=(-0.1, -0.3, 0.95)),
                arm_R=dict(upper=(0.08, -0.97, 0.22), lower=(0.08, -0.97, 0.22), hand=(0.08, -0.96, 0.26),
                           twist=70, shrug=(0, 0, 14)),
                leg_L=dict(ankle=(0.05, -0.36, 0.0)), leg_R=dict(ankle=(-0.08, 0.30, 0.0), foot=(-0.2, -1.0), pitch=25))

# ---------------------------------------------------------------- standing kicks
LK_CHAMBER = merged(STANCE, hips=(0.0, 0.05, -0.10), spine=(2, 0, -4),
                    leg_L=dict(ankle=(0.05, -0.12, 0.30), pole=(0.2, -1, 0.3)))
LK_OUT = merged(STANCE, hips=(0.0, 0.07, -0.09), spine=(-4, 0, -4), chest=(0, 0, -4),
                leg_L=dict(ankle=(0.05, -0.62, 0.22), pole=(0.1, -1, 0.6), foot=(0.0, -1.0), pitch=30))
MK_CHAMBER = merged(STANCE, hips=(0.0, 0.02, -0.08), hips_rot=(0, 0, -5), spine=(0, 0, 0),
                    leg_R=dict(ankle=(-0.05, -0.10, 0.40), pole=(0.0, -1, 0.5), foot=(0.0, -1.0)))
MK_OUT = merged(STANCE, hips=(0.0, 0.04, -0.07), hips_rot=(0, 0, 15), spine=(-8, 0, 4), chest=(-2, 0, 4),
                arm_R=dict(upper=(-0.4, 0.3, -0.87), lower=(0.3, -0.4, 0.87), hand=(0.3, -0.5, 0.8)),
                leg_L=dict(foot=(0.5, -0.85)),
                leg_R=dict(ankle=(0.0, -0.78, 0.42), pole=(0.0, -0.5, 1.0), foot=(0.0, -1.0), pitch=20))
HK_CHAMBER = merged(STANCE, hips=(0.0, 0.03, -0.08), hips_rot=(0, 0, 10), spine=(-4, 0, 4),
                    leg_L=dict(foot=(0.7, -0.7)),
                    leg_R=dict(ankle=(-0.30, -0.15, 0.55), pole=(-0.8, -0.4, 0.4), foot=(-0.3, -1.0)))
HK_OUT = merged(STANCE, hips=(0.0, 0.05, -0.06), hips_rot=(0, 0, 45), spine=(-16, 0, 10), chest=(-6, 0, 8),
                neck=(6, 0, -10), head=(6, 0, -12),
                arm_L=dict(upper=(0.6, -0.2, -0.77), lower=(0.1, -0.6, 0.79), hand=(0.0, -0.7, 0.7)),
                arm_R=dict(upper=(-0.7, 0.5, -0.5), lower=(-0.5, 0.6, -0.6), hand=(-0.5, 0.6, -0.6)),
                leg_L=dict(foot=(0.9, -0.4)),
                leg_R=dict(ankle=(0.05, -0.70, 0.78), pole=(-1.0, 0.0, 0.3), foot=(0.6, -0.8), pitch=10))

# ---------------------------------------------------------------- crouching normals
C2LP_CHAMBER = merged(CROUCH, arm_L=dict(upper=(0.22, -0.7, -0.68), lower=(-0.15, -0.85, 0.5), hand=(-0.12, -0.9, 0.42)))
C2LP_OUT = merged(CROUCH, chest=(6, 0, -9), neck=(-10, 0, 16), head=(-10, 0, 18),
                  arm_L=dict(upper=(-0.04, -0.99, 0.05), lower=(-0.04, -0.99, 0.05), hand=(-0.04, -0.99, 0.1),
                             twist=-70, shrug=(0, 0, -10)))
C2MP_CHAMBER = merged(CROUCH, chest=(6, 0, -8),
                      arm_R=dict(upper=(-0.25, 0.15, -0.95), lower=(0.35, -0.55, 0.76), hand=(0.3, -0.7, 0.65)))
C2MP_OUT = merged(CROUCH, hips_rot=(0, 0, -8), spine=(18, 0, 4), chest=(6, 0, 8), neck=(-10, 0, 0), head=(-10, 0, 2),
                  arm_R=dict(upper=(0.06, -0.99, -0.05), lower=(0.06, -0.99, -0.02), hand=(0.06, -0.99, 0.0),
                             twist=70, shrug=(0, 0, 10)))
C2HP_CHAMBER = merged(CROUCH, hips=(0.0, 0.08, -0.36), chest=(8, 0, -10),
                      arm_R=dict(upper=(-0.2, 0.0, -0.98), lower=(0.2, -0.3, -0.93), hand=(0.2, -0.4, -0.9)))
C2HP_OUT = merged(CROUCH, hips=(0.0, 0.0, -0.18), hips_rot=(0, 0, 0), spine=(-2, 0, 8), chest=(-6, 0, 10),
                  neck=(4, 0, -4), head=(8, 0, -4),
                  arm_R=dict(upper=(0.1, -0.75, 0.65), lower=(0.0, -0.2, 0.98), hand=(0.0, -0.1, 0.99),
                             twist=90, shrug=(0, 0, 8)),
                  leg_L=dict(ankle=(0.10, -0.30, 0.0)), leg_R=dict(ankle=(-0.12, 0.25, 0.0), pitch=20))
C2LK_CHAMBER = merged(CROUCH, leg_L=dict(ankle=(0.10, -0.38, 0.12)))
C2LK_OUT = merged(CROUCH, hips=(0.0, 0.10, -0.33), spine=(10, 0, -4),
                  leg_L=dict(ankle=(0.08, -0.62, 0.04), pole=(0.3, -1, 0.3), foot=(0.0, -1.0), pitch=-10))
C2MK_CHAMBER = merged(CROUCH, leg_R=dict(ankle=(-0.05, 0.0, 0.15), pole=(-0.3, -1, 0.0)))
C2MK_OUT = merged(CROUCH, hips=(0.0, 0.0, -0.36), hips_rot=(0, 0, -10), spine=(20, 0, -2),
                  leg_L=dict(ankle=(0.12, -0.15, 0.0)),
                  leg_R=dict(ankle=(0.02, -0.92, 0.04), pole=(0.0, -0.3, 1.0), foot=(0.0, -1.0), pitch=-15))
C2HK_CHAMBER = merged(CROUCH, hips=(0.0, 0.05, -0.42), hips_rot=(0, 0, -50), spine=(24, 0, -10),
                      arm_L=dict(upper=(0.3, -0.4, -0.87), lower=(0.3, -0.4, -0.87), hand=(0.3, -0.4, -0.87)),
                      leg_R=dict(ankle=(-0.45, 0.15, 0.03), pole=(-1, 0, 0.3)))
C2HK_OUT = merged(CROUCH, hips=(0.0, 0.0, -0.44), hips_rot=(0, 0, 20), spine=(26, 0, 6), chest=(6, 0, 6),
                  arm_L=dict(upper=(0.2, -0.3, -0.93), lower=(0.2, -0.3, -0.93), hand=(0.2, -0.3, -0.93)),
                  leg_L=dict(ankle=(0.10, -0.10, 0.0)),
                  leg_R=dict(ankle=(0.10, -0.95, 0.03), pole=(0.0, 0.0, 1.0), foot=(0.6, -0.8), pitch=-10))

CLIPS = {
    "5MP": move(STANCE, MP_CHAMBER, MP_OUT, 6, 4, 11),
    "5HP": move(STANCE, HP_CHAMBER, HP_OUT, 10, 5, 18),
    "5LK": move(STANCE, LK_CHAMBER, LK_OUT, 5, 3, 11),
    "5MK": move(STANCE, MK_CHAMBER, MK_OUT, 9, 3, 18),
    "5HK": move(STANCE, HK_CHAMBER, HK_OUT, 12, 4, 20),
    "2LP": move(CROUCH, C2LP_CHAMBER, C2LP_OUT, 4, 2, 9),
    "2MP": move(CROUCH, C2MP_CHAMBER, C2MP_OUT, 6, 4, 13),
    "2HP": move(CROUCH, C2HP_CHAMBER, C2HP_OUT, 9, 6, 22),
    "2LK": move(CROUCH, C2LK_CHAMBER, C2LK_OUT, 5, 2, 10),
    "2MK": move(CROUCH, C2MK_CHAMBER, C2MK_OUT, 8, 3, 19),
    "2HK": move(CROUCH, C2HK_CHAMBER, C2HK_OUT, 9, 3, 23),
}
