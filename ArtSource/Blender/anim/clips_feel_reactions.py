"""Guards that take the blow on the forearms, and launches, knockdowns and K.O. falls that open on the impact they come
from: thrown back by a blow to the head, folded over one to the body, or with the legs swept from under them.
Frame 0 of the falls is the impact itself, which the sim holds through the freeze."""
from pose_lib import blend, merged
from clips_basic import STANCE
from clips_core import CROUCH, BLOCK, BLOCK_CROUCH
from clips_air import FALLING, LYING, LYING_SETTLE
from footsteps import down, flat, steps, tipped
from clips_getup import LEAD_DOWN, ON_BACK, ON_FRONT, PALMS, SEATED, SPREAD, TOES_L, TOES_R, over_the_side, over_the_hand, off_the_front, off_the_wall, turning_round
from clips_moves import AIR_HIT_A, AIR_HIT_B, CRUMPLE_CLUTCH, CRUMPLE_BUCKLE, CRUMPLE_KNEEL, CRUMPLE_SLUMP, SPLAT_HIT, SPLAT_SAG
from clips_feel import _sample, _ease, _ease_out, HEAD_H, BODY_H, BODY_H_PEAK, LEG_H, LEG_H_PEAK, IMPACT


# Every pose of a fall says where the wrists are. A pose that gives the direction of upper arm and forearm instead cannot be
# mixed with one that gives the wrist: the wrist wins until the last frame, and the arms jump there.
def arms(pose, left, right):
    """left, right: (wrist, elbow, direction of the hand, thumb side)."""
    part = lambda a: dict(zip(("reach", "elbow", "hand", "knuckles"), a))
    return {**pose, "arm_L": part(left), "arm_R": part(right)}


FALLING = arms(FALLING, ((0.63, 0.66, 1.24), (0.4, 0.79, -0.46), (0.6, 0.0, 0.8), (-0.4, -0.27, 0.86)),
               ((-0.45, 0.80, 1.21), (-0.37, 0.75, -0.55), (-0.6, 0.1, 0.79), (0.25, -0.3, 0.92)))
AIR_HIT_A = arms(AIR_HIT_A, ((0.61, 0.66, 1.34), (0.6, 0.45, -0.66), (0.5, 0.1, 0.86), (-0.69, -0.17, 0.7)),
                 ((-0.61, 0.68, 1.33), (-0.6, 0.45, -0.66), (-0.5, 0.1, 0.86), (0.69, -0.17, 0.7)))
AIR_HIT_B = arms(AIR_HIT_B, ((0.63, 0.76, 1.23), (0.46, 0.46, -0.76), (0.6, 0.2, 0.77), (-0.58, -0.17, 0.8)),
                 ((-0.48, 0.72, 1.31), (-0.63, 0.48, -0.61), (-0.45, 0.1, 0.89), (0.6, 0.0, 0.8)))
SPLAT_HIT = arms(SPLAT_HIT, ((0.65, 0.65, 1.52), (0.45, 0.0, -0.9), (0.7, 0.4, 0.6), (0.03, -0.63, 0.78)),
                 ((-0.61, 0.69, 1.50), (-0.45, 0.0, -0.9), (-0.7, 0.4, 0.6), (0.03, -0.58, 0.81)))
SPLAT_SAG = arms(SPLAT_SAG, ((0.50, 0.28, 0.64), (0.3, 1, 0.0), (0.35, 0.2, -0.92), (0.19, -0.9, -0.38)),
                 ((-0.48, 0.33, 0.64), (-0.3, 1, 0.0), (-0.35, 0.2, -0.92), (-0.19, -0.9, -0.38)))
# the arms of a body on its back lie where the get-up takes them from
LYING, LYING_SETTLE = ({**p, "arm_L": ON_BACK["arm_L"], "arm_R": ON_BACK["arm_R"]} for p in (LYING, LYING_SETTLE))

# The freeze holds a block half faded in from the stance, whose elbows are tucked back and whose rear fist is up beside the
# chin. On the impact the arms reach past the block pose by as much, so that what is seen is forearms out at the blow:
# (offset of the fist, offset of the elbow direction) for the lead and the rear arm.
REACH_OUT = {"stand": (((0.01, 0.0, -0.02), (0.05, -0.35, 0.0)), ((-0.02, 0.03, -0.02), (-0.2, -0.3, 0.0))),
             "crouch": (((0.0, 0.01, -0.01), (0.05, -0.35, 0.0)), ((-0.01, 0.09, 0.055), (-0.2, -0.3, 0.0)))}


def reach_out(pose, stance):
    add = lambda a, b: tuple(x + y for x, y in zip(a, b))
    return merged(pose, **{arm: dict(reach=add(pose[arm]["reach"], fist), elbow=add(pose[arm]["elbow"], elbow))
                           for arm, (fist, elbow) in zip(("arm_L", "arm_R"), REACH_OUT[stance])})


def guard(base, impact, peak, frames=24):
    """Opens on the impact (frame 2, held through the freeze), gives a little more, then pushes back to the guard."""
    impact = reach_out(impact, "stand" if base is BLOCK else "crouch")
    tl = [(0, base, _ease), (IMPACT, impact, _ease_out), (IMPACT + 3, peak, _ease_out), (frames, base, _ease)]
    return dict(frames=frames, loop=False, keys=[(f, {**_sample(tl, f), "balance": 0.0}) for f in range(frames + 1)])


def fall(*keys):
    """keys: (frame, pose); eased, keyed on every frame so hands and feet travel in straight lines."""
    tl = [(f, p, _ease_out if i == 1 else _ease) for i, (f, p) in enumerate(keys)]
    last = keys[-1][0]
    return dict(frames=last, loop=False, keys=[(f, {**_sample(tl, f), "balance": 0.0}) for f in range(last + 1)])


def heavy(clip, start, slap):
    """The arms of a falling body lag behind it: from frame start they swing down after the back and slap the floor at slap,
    instead of stopping dead together with the hips. They lie where LYING has them."""
    held = dict(clip["keys"])[start]
    out = []
    for f, pose in clip["keys"]:
        if start < f <= slap:
            t = (f - start) / (slap - start)
            t = t * t * (2.4 - 1.4 * t)  # slow to follow, and still moving when the floor stops them
            pose = {**pose, **{k: blend(held, LYING, t)[k] for k in ("arm_L", "arm_R", "fist_L", "fist_R")}}
        out.append((f, pose))
    return {**clip, "keys": out}


# ---------------------------------------------------------------- standing guard, high: both forearms up in front of the face
HIGH_L = merged(BLOCK, hips=(0.0, 0.08, -0.14), spine=(0, 0, -8), chest=(0, 0, -8), head=(8, 0, 18),
                arm_L=dict(reach=(0.07, -0.33, 1.53), elbow=(0.3, -0.7, -1), hand=(-0.15, -0.15, 1.0)),
                arm_R=dict(reach=(-0.08, -0.28, 1.51), elbow=(-0.4, -0.7, -1), hand=(0.2, -0.2, 0.95)))
HIGH_L_PEAK = merged(HIGH_L, hips=(0.0, 0.11, -0.15), spine=(-3, 0, -8))
HIGH_H = merged(HIGH_L, hips=(0.0, 0.12, -0.17), hips_rot=(0, 0, -32), spine=(-4, 0, -10), chest=(-4, 0, -8), head=(14, 0, 22),
                arm_L=dict(reach=(0.05, -0.31, 1.52)), arm_R=dict(reach=(-0.08, -0.26, 1.50)),
                leg_R=dict(ankle=(-0.08, 0.34, 0.0)))
HIGH_H_PEAK = merged(HIGH_H, hips=(0.0, 0.18, -0.19), spine=(-9, 0, -10), leg_R=dict(ankle=(-0.08, 0.40, 0.0)))

# ---------------------------------------------------------------- standing guard, body: elbows drop to cover the ribs
BODY_G_L = merged(BLOCK, hips=(0.0, 0.08, -0.17), spine=(10, 0, -8), chest=(8, 0, -6), neck=(-4, 0, 12), head=(4, 0, 18),
                  arm_L=dict(reach=(0.06, -0.42, 1.28), elbow=(0.1, -0.5, -1), hand=(-0.15, -0.15, 1.0)),
                  arm_R=dict(reach=(-0.09, -0.38, 1.24), elbow=(-0.2, -0.5, -1), hand=(0.2, -0.2, 0.95)))
BODY_G_L_PEAK = merged(BODY_G_L, hips=(0.0, 0.11, -0.18), spine=(13, 0, -8))
BODY_G_H = merged(BODY_G_L, hips=(0.0, 0.13, -0.20), hips_rot=(0, 0, -32), spine=(14, 0, -10), chest=(10, 0, -8),
                  arm_L=dict(reach=(0.05, -0.40, 1.22)), arm_R=dict(reach=(-0.09, -0.36, 1.18)), leg_R=dict(ankle=(-0.08, 0.34, 0.0)))
BODY_G_H_PEAK = merged(BODY_G_H, hips=(0.0, 0.20, -0.22), spine=(20, 0, -10), leg_R=dict(ankle=(-0.08, 0.41, 0.0)))

# ---------------------------------------------------------------- crouching guard, and low: the lead forearm drops over the shin
CR_L = merged(BLOCK_CROUCH, hips=(0.0, 0.11, -0.34), arm_L=dict(reach=(0.07, -0.37, 1.12), elbow=(0.2, -0.6, -1)),
              arm_R=dict(reach=(-0.09, -0.33, 1.12), elbow=(-0.3, -0.6, -1)))
CR_L_PEAK = merged(CR_L, hips=(0.0, 0.14, -0.35), spine=(12, 0, -4))
CR_H = merged(CR_L, hips=(0.0, 0.15, -0.36), spine=(12, 0, -8), head=(6, 0, 20), arm_L=dict(reach=(0.06, -0.33, 1.10)),
              arm_R=dict(reach=(-0.09, -0.29, 1.09)), leg_R=dict(ankle=(-0.12, 0.32, 0.0)))
CR_H_PEAK = merged(CR_H, hips=(0.0, 0.21, -0.38), spine=(6, 0, -8), leg_R=dict(ankle=(-0.12, 0.37, 0.0)))
LOW_L = merged(BLOCK_CROUCH, hips=(0.0, 0.10, -0.37), spine=(24, 0, -8), chest=(8, 0, -6), neck=(-14, 0, 14), head=(-10, 0, 18),
               arm_L=dict(reach=(0.07, -0.47, 0.42), elbow=(0.7, -0.3, 0.2), hand=(-0.1, -0.2, -1.0)),
               arm_R=dict(reach=(-0.09, -0.40, 1.06), elbow=(-0.3, -0.6, -1)))
LOW_L_PEAK = merged(LOW_L, hips=(0.0, 0.13, -0.38))
LOW_H = merged(LOW_L, hips=(0.0, 0.14, -0.39), spine=(26, 0, -10), arm_L=dict(reach=(0.07, -0.45, 0.40)), arm_R=dict(reach=(-0.09, -0.46, 1.07)), leg_R=dict(ankle=(-0.12, 0.31, 0.0)))
LOW_H_PEAK = merged(LOW_H, hips=(0.0, 0.19, -0.40), leg_R=dict(ankle=(-0.12, 0.36, 0.0)))

# ---------------------------------------------------------------- launched
# Chin driven up: the head leads, the back arches after it and the arms are left behind.
CHIN = merged(HEAD_H, balance=0, hips=(0.0, 0.02, -0.06), hips_rot=(-8, 0, -20), spine=(-12, 0, -4), chest=(-12, 0, -4), upperchest=(-6, 0, 0),
              neck=(-18, 0, 4), head=(-26, 0, 6),
              arm_L=dict(reach=(0.32, -0.30, 1.02), elbow=(1, 0.3, -0.4), hand=(0.2, -0.6, -0.4)),
              arm_R=dict(reach=(-0.36, -0.16, 1.00), elbow=(-1, 0.3, -0.4), hand=(-0.2, -0.6, -0.4)),
              leg_L=dict(ankle=(0.05, -0.24, 0.03), pitch=-25), leg_R=dict(ankle=(-0.08, 0.14, 0.05), pitch=-40), fist_L=0.4, fist_R=0.4)
CHIN_RISE = merged(CHIN, hips=(0.0, 0.08, -0.10), hips_rot=(-28, 0, -14), spine=(-14, 0, 0), chest=(-12, 0, 0),
                   arm_L=dict(reach=(0.46, -0.34, 1.16)), arm_R=dict(reach=(-0.46, -0.24, 1.14)),
                   leg_L=dict(ankle=(0.06, -0.34, 0.16), pitch=0), leg_R=dict(ankle=(-0.10, -0.08, 0.12), pitch=-15))
# Folded over the blow: hips shot back, arms and legs trailing toward the attacker.
FOLD = merged(BODY_H, balance=0, hips=(0.0, 0.16, -0.12), hips_rot=(4, 0, -18), spine=(17, 0, -4), chest=(13, 0, -4), neck=(4, 0, 6), head=(8, 0, 6),
              arm_L=dict(reach=(0.24, -0.58, 1.00)), arm_R=dict(reach=(-0.26, -0.52, 0.98)),
              leg_L=dict(ankle=(0.05, -0.32, 0.03), pitch=10), leg_R=dict(ankle=(-0.08, 0.06, 0.04), pitch=-15))
FOLD_FLY = merged(FOLD, hips=(0.0, 0.24, -0.16), hips_rot=(-6, 0, -14), spine=(26, 0, 0), chest=(20, 0, 0),
                  arm_L=dict(reach=(0.22, -0.50, 0.96)), arm_R=dict(reach=(-0.22, -0.46, 0.96)),
                  leg_L=dict(ankle=(0.06, -0.48, 0.26), pole=(0.2, -0.6, 1.0), pitch=25), leg_R=dict(ankle=(-0.10, -0.34, 0.20), pole=(-0.2, -0.6, 1.0), pitch=20))
# Legs taken: they fly up toward the attacker and the back drops.
SWEPT = merged(LEG_H, balance=0, hips=(0.0, 0.04, -0.20), hips_rot=(-8, 0, -20), spine=(10, 0, 4), chest=(4, 0, 0),
               arm_L=dict(reach=(0.44, -0.24, 1.04), elbow=(1, 0.2, -0.2)), arm_R=dict(reach=(-0.46, -0.06, 1.02), elbow=(-1, 0.2, -0.2)),
               leg_L=dict(ankle=(0.02, -0.26, 0.07), pole=(0.0, -1, 0.3), pitch=15), leg_R=dict(ankle=(-0.08, 0.10, 0.03), pitch=-15))
SWEPT_UP = merged(SWEPT, hips=(0.0, 0.14, -0.40), hips_rot=(-46, 0, -14), spine=(4, 0, 0), chest=(4, 0, 0), neck=(12, 0, 4), head=(14, 0, 6),
                  arm_L=dict(reach=(0.52, 0.24, 0.62), elbow=(1, 0.4, 0.2)), arm_R=dict(reach=(-0.50, 0.32, 0.60), elbow=(-1, 0.4, 0.2)),
                  leg_L=dict(ankle=(0.04, -0.62, 0.46), pole=(0.1, -0.3, 1.0), pitch=20), leg_R=dict(ankle=(-0.10, -0.42, 0.34), pole=(-0.1, -0.3, 1.0), pitch=10))

# ---------------------------------------------------------------- on the floor
SLAM = merged(LYING, hips=(0.0, 0.42, -0.74), hips_rot=(-80, 0, -5), neck=(8, 0, 4), head=(8, 0, 6),
              leg_L=dict(ankle=(0.12, -0.40, 0.34), pole=(0.3, 0.0, 1.0), foot=(0.3, -1.0), pitch=40),
              leg_R=dict(ankle=(-0.16, -0.30, 0.26), pole=(-0.3, 0.0, 1.0), foot=(-0.3, -1.0), pitch=40))
BOUNCE = merged(LYING, hips=(0.0, 0.44, -0.69), hips_rot=(-77, 0, -5), arm_L=dict(reach=(0.74, 1.19, 0.14)), arm_R=dict(reach=(-0.64, 1.26, 0.14)), leg_L=dict(ankle=(0.12, -0.38, 0.18)), leg_R=dict(ankle=(-0.16, -0.28, 0.14)))
# from the knees on to the hands, and down on the chest
TOPPLE = merged(CRUMPLE_SLUMP, hips=(0.0, 0.14, -0.58), hips_rot=(40, 0, -6), spine=(30, 0, 0), chest=(8, 0, 0), head=(-6, 0, 10),
                arm_L={**ON_FRONT["arm_L"], "elbow": (1, 0.5, 0.2)}, arm_R={**ON_FRONT["arm_R"], "elbow": (-1, 0.5, 0.2)}, fist_L=0.1, fist_R=0.1, claw_mix_L=1.0, claw_mix_R=1.0,
                leg_L=dict(ankle=(0.06, 0.56, 0.11), pole=(0.2, -1, -0.6), pitch=-50, toe=1.0), leg_R=dict(ankle=(-0.08, 0.56, 0.11), pole=(-0.2, -1, -0.6), pitch=-50, toe=1.0))


def floored(clip, rise):
    """The fall up to where the body lies, then the way up: rise gives the keys from a frame on."""
    lies = clip["frames"]
    up = rise(lies)
    return {**clip, "frames": up[-1][0], "keys": clip["keys"][:-1] + up}


def crumpled(clip):
    """Knocked back on to the rear foot, then the lead one steps back beside it and both knees go down over the toes."""
    knee_l, knee_r = CRUMPLE_KNEEL["leg_L"], CRUMPLE_KNEEL["leg_R"]
    end = clip["frames"]
    keys = steps(clip["keys"], "leg_R", [down(0, 1, BODY_H["leg_R"]), down(8, 32, tipped(knee_r, -25), knee_r), down(32, end, knee_r)], 0.05)
    return {**clip, "keys": steps(keys, "leg_L", [down(0, 10, LEAD_DOWN), down(24, 32, tipped(knee_l, -50), knee_l), down(32, end, knee_l)], 0.07)}


def toppled(clip):
    """The hands catch the weight, the legs come off the floor and stretch out behind."""
    keys = steps(clip["keys"], "leg_L", [down(0, 4, CRUMPLE_KNEEL["leg_L"]), down(13, clip["frames"], TOES_L)], 0.12)
    return {**clip, "keys": steps(keys, "leg_R", [down(0, 5, CRUMPLE_KNEEL["leg_R"]), down(14, clip["frames"], TOES_R)], 0.12)}


def slid_down(clip):
    """Down the wall: the feet give way one after the other."""
    keys = steps(clip["keys"], "leg_L", [down(0, 1, flat(SPLAT_SAG["leg_L"])), down(8, clip["frames"], LEAD_DOWN)], 0.05)
    return {**clip, "keys": steps(keys, "leg_R", [down(0, 3, flat(SPLAT_SAG["leg_R"])), down(13, clip["frames"], SPREAD)], 0.07)}


def knockdowns(rise):
    """The falls from a standing hit and out of the air, with the way this fighter gets up from the back."""
    return {
        "Knockdown": floored(heavy(fall((0, HEAD_H), (6, FALLING), (10, SLAM), (13, BOUNCE), (17, LYING), (21, ON_BACK)), 6, 14), rise),
        "KnockdownBody": floored(heavy(fall((0, BODY_H), (4, FOLD_FLY), (8, FALLING), (12, SLAM), (15, BOUNCE), (19, LYING), (23, ON_BACK)), 8, 16), rise),
        "KnockdownLand": floored(heavy(fall((0, AIR_HIT_A), (5, SLAM), (9, BOUNCE), (13, LYING), (17, ON_BACK)), 0, 10), rise),
    }


CLIPS = {
    "BlockHighLight": guard(BLOCK, HIGH_L, HIGH_L_PEAK),
    "BlockHighHeavy": guard(BLOCK, HIGH_H, HIGH_H_PEAK),
    "BlockBodyLight": guard(BLOCK, BODY_G_L, BODY_G_L_PEAK),
    "BlockBodyHeavy": guard(BLOCK, BODY_G_H, BODY_G_H_PEAK),
    "BlockCrouchLight": guard(BLOCK_CROUCH, CR_L, CR_L_PEAK),
    "BlockCrouchHeavy": guard(BLOCK_CROUCH, CR_H, CR_H_PEAK),
    "BlockLowLight": guard(BLOCK_CROUCH, LOW_L, LOW_L_PEAK),
    "BlockLowHeavy": guard(BLOCK_CROUCH, LOW_H, LOW_H_PEAK),
    "AirHit": fall((0, CHIN), (7, CHIN_RISE), (18, AIR_HIT_A), (30, AIR_HIT_B), (42, AIR_HIT_A), (60, AIR_HIT_B)),
    "AirHitBody": fall((0, FOLD), (6, FOLD_FLY), (14, FOLD_FLY), (28, AIR_HIT_A), (42, AIR_HIT_B), (60, AIR_HIT_A)),
    "AirHitLeg": fall((0, SWEPT), (7, SWEPT_UP), (20, AIR_HIT_A), (40, AIR_HIT_B), (60, AIR_HIT_A)),
    **knockdowns(over_the_side),
    "KnockdownLeg": floored(fall((0, SWEPT), (5, SWEPT_UP), (9, SLAM), (12, BOUNCE), (16, LYING), (20, ON_BACK)), over_the_hand),
    "KnockdownWall": floored(slid_down(fall((0, SPLAT_SAG), (12, {**SEATED, **PALMS}), (16, {**SEATED, **PALMS}))), off_the_wall),
    "KnockdownTurn": floored(heavy(fall((0, AIR_HIT_A), (5, SLAM), (9, BOUNCE), (13, LYING), (17, ON_BACK)), 0, 10), turning_round),
    "KnockdownSlump": floored(toppled(fall((0, CRUMPLE_SLUMP), (7, {**TOPPLE, **PALMS}), (14, {**ON_FRONT, **PALMS}))), off_the_front),
    "KO": heavy(fall((0, HEAD_H), (8, FALLING), (14, SLAM), (18, BOUNCE), (23, LYING), (60, LYING_SETTLE)), 8, 18),
    "KOBody": heavy(fall((0, BODY_H), (6, FOLD_FLY), (11, FALLING), (15, SLAM), (19, BOUNCE), (24, LYING), (60, LYING_SETTLE)), 11, 20),
    "KOLeg": fall((0, SWEPT), (7, SWEPT_UP), (13, SLAM), (17, BOUNCE), (22, LYING), (60, LYING_SETTLE)),
    "KOLand": fall((0, SLAM), (4, BOUNCE), (9, LYING), (60, LYING_SETTLE)),
    "Crumple": crumpled(fall((0, BODY_H), (5, BODY_H_PEAK), (12, CRUMPLE_CLUTCH), (22, CRUMPLE_BUCKLE), (32, CRUMPLE_KNEEL), (60, CRUMPLE_SLUMP))),
    "WallSplat": fall((0, BODY_H), (3, SPLAT_HIT), (24, SPLAT_HIT), (60, SPLAT_SAG)),
}
