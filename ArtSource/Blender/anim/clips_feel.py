"""Strikes that land and the reactions to them: 5MP, 5HP, 5HK and the eight zone reactions.

strike() keys every frame with the body parts a frame or two apart (hips, then chest, then the striking limb), one
frame of overshoot on the first active frame, a settle, a follow-through of its own and an eased return. The older
clips keep using move(), which writes all parts on the same frames.
The fist or foot runs a little to the camera side (-X) of the centre line, so where it sinks into the opponent the
overlap is drawn in front."""
from pose_lib import blend, merged
from clips_basic import STANCE
from clips_core import CROUCH

CHEST = ("spine", "chest", "upperchest", "neck", "head")


def _group(control, limb):
    """0: hips and legs lead, 1: chest and head follow, 2: the striking limb (and the arms) arrive last."""
    if control in CHEST:
        return 1
    if control == limb or control.startswith(("arm_", "fist_", "claw_", "spread_")):
        return 2
    return 0


def _ease_out(t):
    return 1 - (1 - t) * (1 - t)


def _ease(t):
    return t * t * (3 - 2 * t)


def _swing(t):
    return t ** 1.7  # still accelerating when it lands


def _sample(keys, f):
    """keys: [(frame, pose, easing into it)]"""
    if f <= keys[0][0]:
        return keys[0][1]
    for (fa, a, _), (fb, b, ease) in zip(keys, keys[1:]):
        if f <= fb:
            return blend(a, b, ease((f - fa) / (fb - fa)))
    return keys[-1][1]


STRIKE_FIRM = 20.0  # how much more a strike frame holds on to its knuckle line than the frames around it


def strike(chamber, out, settle, follow, startup, active, recovery, limb, base=STANCE, swing=3):
    """Full extension of every part on clip frame startup - 1, the move's first active frame."""
    total = startup + active - 1 + recovery
    hit, last = startup - 1, startup + active - 2
    swing = max(1, min(swing, hit - 3))
    keys = []
    timelines = []
    for g in range(3):
        lead = 2 - g            # hips land two frames before the limb, the chest one
        lag = 2 - g             # and leave the strike later: the limb comes back first
        land = hit - lead
        load = max(1, land - swing)
        back = last + max(3, round(recovery * 0.32)) + lag
        timelines.append([(0, base, _ease), (load, chamber, _ease_out), (land, out, _swing),
                          (hit, out, _ease), (hit + 2, settle, _ease_out), (max(last, hit + 2), settle, _ease),
                          (back, follow, _ease_out), (total, base, _ease)])
    for tl in timelines:  # drop repeated frames (a part that lands on the hit frame needs no hold)
        tl[:] = [k for i, k in enumerate(tl) if i == 0 or k[0] > tl[i - 1][0]]
    controls = set().union(base, chamber, out, settle, follow)
    for f in range(total + 1):
        pose = {}
        for g in range(3):
            p = _sample(timelines[g], f)
            pose.update({k: v for k, v in p.items() if (k in controls or k.startswith("claw_mix_")) and _group(k, limb) == g})
        pose["balance"] = 0.0
        pose["firm"] = STRIKE_FIRM if hit <= f <= last else 1.0
        keys.append((f, pose))
    return dict(frames=total, loop=False, keys=keys)


REACTION_FRAMES = 24
IMPACT = 2  # the reaction opens on this frame and holds it through hitstop


def reaction(base, impact, peak, hold):
    """The hands give a little on the impact and are fists again by the time the body stops reeling."""
    hold = merged(hold, fist_L=1.0, fist_R=1.0)
    tl = [(0, base, _ease), (IMPACT, impact, _ease_out), (IMPACT + 3, peak, _ease_out), (IMPACT + 9, hold, _ease),
          (REACTION_FRAMES, base, _ease)]
    keys = [(f, {**_sample(tl, f), "balance": 0.0}) for f in range(REACTION_FRAMES + 1)]
    return dict(frames=REACTION_FRAMES, loop=False, keys=keys)


# ---------------------------------------------------------------- 5MP: stepping straight to the body
MP_CHAMBER = merged(STANCE, hips=(0.0, 0.05, -0.13), hips_rot=(0, 0, -36), spine=(8, 0, -6), chest=(3, 0, -10),
                    neck=(-4, 0, 18), head=(-4, 0, 20),
                    arm_R=dict(reach=(-0.20, -0.12, 1.20), elbow=(-0.6, 0.9, -0.4), hand=(0.1, -0.9, 0.2), knuckles=(0.7, 0, 0.7)),
                    leg_L=dict(ankle=(0.05, -0.33, 0.03)))
MP_OUT = merged(STANCE, hips=(-0.02, -0.21, -0.17), hips_rot=(0, 0, 24), spine=(12, 0, 10), chest=(4, 0, 14),
                upperchest=(2, 0, 8), neck=(-8, 0, -22), head=(-8, 0, -26),
                arm_L=dict(reach=(0.20, -0.42, 1.34), elbow=(0.8, 0.3, -1), hand=(-0.05, -0.8, 0.6), knuckles=(-0.25, 0.4, 1)),
                arm_R=dict(reach=(-0.10, -1.10, 1.22), elbow=(-0.8, 0.0, -0.8), hand=(0.0, -1.0, 0.05), knuckles=(1, 0, 0.15),
                           shrug=(0, 0, 14)),
                leg_L=dict(ankle=(0.05, -0.52, 0.0)), leg_R=dict(ankle=(-0.08, 0.20, 0.08), foot=(-0.2, -1.0), pitch=-32))
MP_SETTLE = merged(MP_OUT, hips=(-0.02, -0.19, -0.175),
                   arm_R=dict(reach=(-0.10, -1.06, 1.21)))
# the shoulder keeps turning while the elbow folds back in
MP_FOLLOW = merged(MP_OUT, hips=(0.0, -0.13, -0.16), hips_rot=(0, 0, 14), chest=(4, 0, 10),
                   arm_R=dict(reach=(-0.04, -0.66, 1.16), elbow=(-0.9, 0.2, -0.7)),
                   leg_L=dict(ankle=(0.05, -0.47, 0.0)))

# ---------------------------------------------------------------- 5HP: long lunge, fist through the face
HP_CHAMBER = merged(STANCE, hips=(0.0, 0.11, -0.15), hips_rot=(0, 0, -46), spine=(4, 0, -12), chest=(0, 0, -14),
                    neck=(-4, 0, 26), head=(-4, 0, 30),
                    arm_L=dict(reach=(0.14, -0.50, 1.32)),
                    arm_R=dict(reach=(-0.30, 0.10, 1.34), elbow=(-0.6, 1.0, 0.1), hand=(0.1, -0.9, 0.2), knuckles=(0.7, 0, 0.7)),
                    leg_L=dict(ankle=(0.05, -0.34, 0.06)))
HP_OUT = merged(STANCE, hips=(-0.03, -0.34, -0.14), hips_rot=(0, 0, 32), spine=(6, 0, 14), chest=(0, 0, 18),
                upperchest=(0, 0, 10), neck=(-8, 0, -28), head=(-8, 0, -36),
                # the lead fist rips back to the hip and drives the turn
                arm_L=dict(reach=(0.26, -0.10, 1.02), elbow=(0.3, 1.0, 0.0), hand=(0.1, -0.9, -0.1), knuckles=(-0.7, 0, 0.7)),
                arm_R=dict(reach=(-0.10, -1.22, 1.47), elbow=(-0.8, 0.0, -0.8), hand=(0.0, -1.0, 0.05), knuckles=(1, 0, 0.15),
                           shrug=(0, 0, 18)),
                leg_L=dict(ankle=(0.05, -0.64, 0.0)), leg_R=dict(ankle=(-0.10, 0.20, 0.09), foot=(-0.2, -1.0), pitch=-36))
HP_SETTLE = merged(HP_OUT, hips=(-0.03, -0.32, -0.15), arm_R=dict(reach=(-0.10, -1.17, 1.45)))
# the fist carries on across the body and down
HP_FOLLOW = merged(HP_OUT, hips=(0.0, -0.22, -0.16), hips_rot=(0, 0, 38), spine=(14, 0, 14), chest=(6, 0, 18),
                   arm_L=dict(reach=(0.30, 0.02, 1.06)),
                   arm_R=dict(reach=(0.18, -0.78, 1.14), elbow=(-0.9, -0.2, 0.2), hand=(0.6, -0.8, -0.2), knuckles=(0.6, 0.6, 0.3)),
                   leg_L=dict(ankle=(0.05, -0.56, 0.0)))

# ---------------------------------------------------------------- 5HK: stepping roundhouse to the ribs
HK_CHAMBER = merged(STANCE, hips=(0.02, -0.12, -0.10), hips_rot=(0, 6, 14), spine=(0, 0, 4), chest=(-2, 0, 4),
                    neck=(0, 0, -6), head=(0, 0, -8),
                    arm_L=dict(reach=(0.24, -0.46, 1.34)),
                    arm_R=dict(reach=(-0.30, -0.42, 1.30), elbow=(-1, 0.3, -0.6)),
                    leg_L=dict(ankle=(0.05, -0.42, 0.0), foot=(0.7, -0.7), pole=(0.7, -0.7, 0.0)),
                    leg_R=dict(ankle=(-0.16, -0.18, 0.52), pole=(0.0, -1.0, 0.5), foot=(-0.1, -1.0), pitch=-20))
HK_OUT = merged(STANCE, hips=(0.03, -0.35, -0.07), hips_rot=(0, 26, 76), spine=(-14, 0, 6), chest=(-10, 0, 6),
                upperchest=(-4, 0, 0), neck=(14, 0, -30), head=(12, 0, -42),
                arm_L=dict(reach=(0.36, -0.10, 1.30), elbow=(0.5, 0.6, -1.0), hand=(0.2, -0.6, 0.7)),
                # the kicking-side arm swings down and back against the leg
                arm_R=dict(reach=(-0.16, -0.40, 0.98), elbow=(-0.9, 0.4, 0.2), hand=(-0.2, -0.4, -0.9)),
                leg_L=dict(ankle=(0.05, -0.45, 0.0), foot=(0.95, -0.1), pole=(0.9, -0.4, 0.0)),
                leg_R=dict(ankle=(-0.02, -1.24, 0.93), pole=(0.97, -0.24, 0.25), foot=(0.35, -0.95), pitch=5))
HK_SETTLE = merged(HK_OUT, hips=(0.03, -0.34, -0.08), leg_R=dict(ankle=(0.00, -1.19, 0.91)))
# the hips roll over and the leg folds down in front before it steps back
HK_FOLLOW = merged(HK_OUT, hips=(0.02, -0.28, -0.10), hips_rot=(0, 10, 58), spine=(-2, 0, 4), chest=(-2, 0, 4), upperchest=(0, 0, 0),
                   neck=(2, 0, -22), head=(2, 0, -32),
                   leg_R=dict(ankle=(0.08, -0.62, 0.55), pole=(0.45, -1.0, 0.6), foot=(0.2, -1.0), pitch=-20))

# ---------------------------------------------------------------- standing reactions
# Head: the face whips round to the camera first, the body follows it back.
HEAD_L = merged(STANCE, hips=(0.0, 0.03, -0.12), spine=(0, 0, -6), chest=(-2, 0, -8), upperchest=(-2, 0, -4),
                neck=(-6, -6, -4), head=(-12, -10, -18),
                arm_L=dict(reach=(0.20, -0.42, 1.16)), arm_R=dict(reach=(-0.20, -0.32, 1.18)), fist_L=0.8, fist_R=0.8)
HEAD_L_PEAK = merged(HEAD_L, hips=(0.0, 0.08, -0.125), spine=(-5, 0, -8), chest=(-6, 0, -10), head=(-14, -10, -24))
HEAD_H = merged(STANCE, hips=(0.0, 0.04, -0.13), hips_rot=(0, 0, -30), spine=(4, 0, -12), chest=(0, 0, -14), upperchest=(0, 0, -8),
                neck=(-8, -10, -14), head=(-16, -14, -30),
                arm_L=dict(reach=(0.16, -0.50, 1.20), elbow=(1, 0.2, -0.4), hand=(0.0, -0.9, 0.0)),
                arm_R=dict(reach=(-0.36, -0.26, 1.08), elbow=(-1, 0.3, -0.6), hand=(-0.3, -0.7, 0.2)), fist_L=0.7, fist_R=0.7)
HEAD_H_PEAK = merged(HEAD_H, hips=(0.0, 0.15, -0.17), hips_rot=(0, 0, -44), spine=(-16, 0, -14), chest=(-16, 0, -14),
                     upperchest=(-6, 0, -8), neck=(-12, -10, -10), head=(-18, -12, -20),
                     arm_L=dict(reach=(0.20, -0.42, 1.30)), arm_R=dict(reach=(-0.46, 0.10, 1.10)),
                     leg_R=dict(ankle=(-0.08, 0.38, 0.0)))
HEAD_H_HOLD = merged(HEAD_H_PEAK, spine=(-10, 0, -10), chest=(-10, 0, -10), head=(-8, -6, -10))

# Body: the hips are driven back and the chest folds over the blow.
BODY_L = merged(STANCE, hips=(0.0, 0.08, -0.13), spine=(13, 0, -4), chest=(10, 0, -4), upperchest=(4, 0, 0),
                neck=(4, 0, 10), head=(6, 0, 10),
                arm_L=dict(reach=(0.26, -0.36, 1.02), elbow=(1, 0.2, -0.4), hand=(-0.2, -0.9, -0.1)),
                arm_R=dict(reach=(-0.28, -0.30, 1.02), elbow=(-1, 0.3, -0.4), hand=(0.2, -0.9, -0.1)), fist_L=0.8, fist_R=0.8)
BODY_L_PEAK = merged(BODY_L, hips=(0.0, 0.16, -0.16), spine=(24, 0, -4), chest=(20, 0, -4), head=(10, 0, 10))
BODY_H = merged(STANCE, hips=(0.0, 0.13, -0.17), hips_rot=(6, 0, -25), spine=(17, 0, -6), chest=(14, 0, -6), upperchest=(6, 0, 0),
                neck=(4, 0, 8), head=(8, 0, 6),
                arm_L=dict(reach=(0.30, -0.56, 1.00), elbow=(1, 0.0, 0.2), hand=(-0.2, -0.9, -0.3)),
                arm_R=dict(reach=(-0.32, -0.48, 0.98), elbow=(-1, 0.1, 0.2), hand=(0.2, -0.9, -0.3)), fist_L=0.7, fist_R=0.7,
                leg_R=dict(ankle=(-0.08, 0.32, 0.0)))
BODY_H_PEAK = merged(BODY_H, hips=(0.0, 0.26, -0.24), spine=(32, 0, -8), chest=(26, 0, -8), head=(16, 0, 4),
                     arm_L=dict(reach=(0.20, -0.28, 0.86)), arm_R=dict(reach=(-0.20, -0.16, 0.88)),
                     leg_L=dict(ankle=(0.05, -0.22, 0.0)), leg_R=dict(ankle=(-0.08, 0.42, 0.0)))
BODY_H_HOLD = merged(BODY_H_PEAK, hips=(0.0, 0.22, -0.23), spine=(28, 0, -8), chest=(22, 0, -6))

# Leg: the lead knee gives way and the body drops over it.
LEG_L = merged(STANCE, hips=(0.03, 0.02, -0.19), hips_rot=(0, 6, -28), spine=(14, 0, 2), chest=(6, 0, 0),
               neck=(2, 0, 10), head=(6, 0, 10),
               arm_L=dict(reach=(0.20, -0.40, 1.04)), arm_R=dict(reach=(-0.16, -0.30, 1.14)),
               leg_L=dict(ankle=(0.05, -0.26, 0.0), pole=(-0.25, -1, 0.0)), fist_L=0.8, fist_R=0.8)
LEG_L_PEAK = merged(LEG_L, hips=(0.04, 0.03, -0.23), spine=(18, 0, 2))
LEG_H = merged(LEG_L, hips=(0.05, 0.04, -0.28), hips_rot=(4, 10, -30), spine=(20, 0, 6), chest=(10, 0, 4), head=(12, 0, 8),
               arm_L=dict(reach=(0.24, -0.40, 0.84), elbow=(1, 0.2, -0.2), hand=(-0.1, -0.5, -0.8)),
               arm_R=dict(reach=(-0.36, -0.22, 1.12), elbow=(-1, 0.3, -0.2)),
               leg_L=dict(ankle=(0.04, -0.18, 0.0), pole=(-0.45, -1, 0.0)), fist_L=0.7, fist_R=0.7)
LEG_H_PEAK = merged(LEG_H, hips=(0.06, 0.07, -0.36), spine=(26, 0, 6), leg_L=dict(ankle=(0.03, -0.10, 0.02)))

# ---------------------------------------------------------------- crouching reactions
CROUCH_L = merged(CROUCH, hips=(0.0, 0.12, -0.34), spine=(8, 0, -6), chest=(0, 0, -6), neck=(-6, -4, 2), head=(-12, -8, -8),
                  arm_L=dict(reach=(0.22, -0.42, 0.92)), arm_R=dict(reach=(-0.22, -0.28, 0.98)), fist_L=0.8, fist_R=0.8)
CROUCH_L_PEAK = merged(CROUCH_L, hips=(0.0, 0.15, -0.35), spine=(4, 0, -8), chest=(-4, 0, -6))
CROUCH_H = merged(CROUCH, hips=(0.0, 0.15, -0.36), spine=(4, 0, -12), chest=(-4, 0, -12), neck=(-8, -8, -10), head=(-16, -12, -24),
                  arm_L=dict(reach=(0.22, -0.46, 0.98), elbow=(1, 0.2, -0.4)),
                  arm_R=dict(reach=(-0.40, -0.14, 0.90), elbow=(-1, 0.3, -0.6)), fist_L=0.7, fist_R=0.7)
CROUCH_H_PEAK = merged(CROUCH_H, hips=(0.0, 0.21, -0.38), spine=(-6, 0, -12), chest=(-12, 0, -12), head=(-18, -10, -18),
                       leg_R=dict(ankle=(-0.12, 0.34, 0.0)))

CLIPS = {
    "5MP": strike(MP_CHAMBER, MP_OUT, MP_SETTLE, MP_FOLLOW, 6, 4, 11, "arm_R", swing=2),
    "5HP": strike(HP_CHAMBER, HP_OUT, HP_SETTLE, HP_FOLLOW, 10, 5, 18, "arm_R"),
    "5HK": strike(HK_CHAMBER, HK_OUT, HK_SETTLE, HK_FOLLOW, 12, 4, 20, "leg_R", swing=4),
    "HitHeadLight": reaction(STANCE, HEAD_L, HEAD_L_PEAK, HEAD_L),
    "HitHeadHeavy": reaction(STANCE, HEAD_H, HEAD_H_PEAK, HEAD_H_HOLD),
    "HitBodyLight": reaction(STANCE, BODY_L, BODY_L_PEAK, BODY_L),
    "HitBodyHeavy": reaction(STANCE, BODY_H, BODY_H_PEAK, BODY_H_HOLD),
    "HitLegLight": reaction(STANCE, LEG_L, LEG_L_PEAK, LEG_L),
    "HitLegHeavy": reaction(STANCE, LEG_H, LEG_H_PEAK, LEG_H),
    "HitCrouchLight": reaction(CROUCH, CROUCH_L, CROUCH_L_PEAK, CROUCH_L),
    "HitCrouchHeavy": reaction(CROUCH, CROUCH_H, CROUCH_H_PEAK, CROUCH_H),
}
