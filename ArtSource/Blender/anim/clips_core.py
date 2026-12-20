"""Core movement and reaction clips: walks, crouch, guards and hit reactions.
State clips that loop (walks, crouch, guards) cycle on their own; the rest stretch over the sim's action."""
from pose_lib import merged
from clips_basic import STANCE

# ---------------------------------------------------------------- walks (the sim moves the body; feet shuffle)
# Forward: lead foot slides out first, rear foot follows. 32-frame cycle.
WF_LEAD_UP = merged(STANCE, hips=(0.0, 0.02, -0.10),
                    leg_L=dict(ankle=(0.05, -0.40, 0.07)), leg_R=dict(ankle=(-0.08, 0.30, 0.0)))
WF_WIDE = merged(STANCE, hips=(0.0, 0.03, -0.13), spine=(7, 0, -4),
                 leg_L=dict(ankle=(0.05, -0.42, 0.0)), leg_R=dict(ankle=(-0.08, 0.33, 0.0)))
WF_REAR_UP = merged(STANCE, hips=(0.0, 0.02, -0.10),
                    leg_L=dict(ankle=(0.05, -0.30, 0.0)), leg_R=dict(ankle=(-0.08, 0.17, 0.07)))

# Back: rear foot reaches back first, lead foot follows; guard a little higher, weight back.
WB_BASE = merged(STANCE, spine=(3, 0, -4), head=(-2, 0, 14),
                 arm_L=dict(hand=(-0.2, -0.55, 0.81)), arm_R=dict(hand=(0.35, -0.55, 0.76)))
WB_REAR_UP = merged(WB_BASE, hips=(0.0, 0.05, -0.10),
                    leg_L=dict(ankle=(0.05, -0.31, 0.0)), leg_R=dict(ankle=(-0.08, 0.40, 0.07)))
WB_WIDE = merged(WB_BASE, hips=(0.0, 0.06, -0.13),
                 leg_L=dict(ankle=(0.05, -0.33, 0.0)), leg_R=dict(ankle=(-0.08, 0.40, 0.0)))
WB_LEAD_UP = merged(WB_BASE, hips=(0.0, 0.04, -0.10),
                    leg_L=dict(ankle=(0.05, -0.19, 0.06)), leg_R=dict(ankle=(-0.08, 0.30, 0.0)))

# ---------------------------------------------------------------- crouch and guards
CROUCH = merged(STANCE, hips=(0.0, 0.08, -0.32), hips_rot=(0, 0, -30), spine=(16, 0, -4), chest=(6, 0, -4),
                neck=(-10, 0, 12), head=(-10, 0, 14),
                leg_L=dict(ankle=(0.10, -0.30, 0.0), pole=(0.6, -1, 0.0)),
                leg_R=dict(ankle=(-0.12, 0.25, 0.0), pole=(-0.6, -1, 0.0)),
                arm_L=dict(upper=(0.25, -0.65, -0.72), hand=(-0.2, -0.7, 0.68)))
CROUCH_DOWN = merged(CROUCH, hips=(0.0, 0.08, -0.335), spine=(18, 0, -4))

# Standing guard: forearms up in front of the face, chin tucked, weight a little back.
BLOCK = merged(STANCE, hips=(0.0, 0.05, -0.13), spine=(2, 0, -6), chest=(2, 0, -6), head=(6, 0, 16),
               arm_L=dict(upper=(0.10, -0.80, -0.59), lower=(-0.30, -0.15, 0.94), hand=(-0.25, -0.2, 0.95)),
               arm_R=dict(upper=(-0.15, -0.70, -0.70), lower=(0.30, -0.20, 0.93), hand=(0.25, -0.25, 0.94)))
BLOCK_DOWN = merged(BLOCK, hips=(0.0, 0.05, -0.14))
BLOCK_CROUCH = merged(CROUCH, head=(0, 0, 16),
                      arm_L=dict(upper=(0.10, -0.80, -0.59), lower=(-0.30, -0.15, 0.94), hand=(-0.25, -0.2, 0.95)),
                      arm_R=dict(upper=(-0.15, -0.70, -0.70), lower=(0.30, -0.20, 0.93), hand=(0.25, -0.25, 0.94)))
BLOCK_CROUCH_DOWN = merged(BLOCK_CROUCH, hips=(0.0, 0.08, -0.335))

# ---------------------------------------------------------------- hit reactions (stretched over hitstun)
# Head and chest snap back, arms fly loose, hands half open, then the fighter pulls back into guard.
HIT_SNAP = merged(STANCE, hips=(0.0, 0.10, -0.12), hips_rot=(0, 0, -20), spine=(-10, 0, 0), chest=(-10, 0, 4),
                  upperchest=(-4, 0, 0), neck=(-6, 0, 10), head=(-8, 0, 12),
                  arm_L=dict(upper=(0.45, -0.25, -0.86), lower=(0.10, -0.75, 0.65), hand=(0.0, -0.8, 0.6)),
                  arm_R=dict(upper=(-0.35, 0.05, -0.94), lower=(0.40, -0.55, 0.73), hand=(0.4, -0.6, 0.7)),
                  fist_L=0.45, fist_R=0.45)
HIT_HOLD = merged(HIT_SNAP, spine=(-6, 0, -2), chest=(-6, 0, 0), head=(-5, 0, 13), fist_L=0.6, fist_R=0.6)
HITC_SNAP = merged(CROUCH, hips=(0.0, 0.14, -0.37), spine=(-2, 0, 0), chest=(-8, 0, 4), neck=(-8, 0, 10),
                   head=(-8, 0, 12),
                   arm_L=dict(upper=(0.45, -0.30, -0.84), lower=(0.10, -0.75, 0.65), hand=(0.0, -0.8, 0.6)),
                   arm_R=dict(upper=(-0.35, 0.0, -0.94), lower=(0.40, -0.55, 0.73), hand=(0.4, -0.6, 0.7)),
                   fist_L=0.45, fist_R=0.45)
HITC_HOLD = merged(HITC_SNAP, spine=(4, 0, -2), head=(-5, 0, 13), fist_L=0.6, fist_R=0.6)

CLIPS = {
    "WalkForward": dict(frames=32, loop=True, keys=[
        (0, STANCE), (8, WF_LEAD_UP), (16, WF_WIDE), (24, WF_REAR_UP), (32, STANCE)]),
    "WalkBack": dict(frames=32, loop=True, keys=[
        (0, WB_BASE), (8, WB_REAR_UP), (16, WB_WIDE), (24, WB_LEAD_UP), (32, WB_BASE)]),
    "Crouch": dict(frames=48, loop=True, keys=[(0, CROUCH), (24, CROUCH_DOWN), (48, CROUCH)]),
    "BlockStand": dict(frames=24, loop=True, keys=[(0, BLOCK), (12, BLOCK_DOWN), (24, BLOCK)]),
    "BlockCrouch": dict(frames=24, loop=True, keys=[(0, BLOCK_CROUCH), (12, BLOCK_CROUCH_DOWN), (24, BLOCK_CROUCH)]),
    "HitStand": dict(frames=20, loop=False, keys=[(0, STANCE), (2, HIT_SNAP), (9, HIT_HOLD), (20, STANCE)]),
    "HitCrouch": dict(frames=20, loop=False, keys=[(0, CROUCH), (2, HITC_SNAP), (9, HITC_HOLD), (20, CROUCH)]),
}
