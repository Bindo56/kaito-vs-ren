"""Getting up off the floor, from the back over one side, from the back over the rear hand, and from the front.
The weight always lies over something that touches the floor: first the back, then the rear forearm or hand and the lead
foot, then both feet. Both feet come down on the spots they have in the stance and stay there, and the guard comes up last.
The clips are as long as KnockdownFrames, one clip frame for every frame of the knockdown."""
from pose_lib import merged
from clips_basic import STANCE

FLOOR_FRAMES = 72  # RulesConfig.KnockdownFrames

LEAD, REAR = STANCE["leg_L"]["ankle"], STANCE["leg_R"]["ankle"]
# a hand that carries weight lies flat, by the share claw_mix gives
PALMS = dict(claw_L=(0.08, 0.12, 0.08), claw_R=(0.08, 0.12, 0.08), spread_L=10, spread_R=10)
FLOORED = merged(STANCE, balance=0, fist_L=0.25, fist_R=0.1, upperchest=(2, 0, 0))

# ---------------------------------------------------------------- on the back
ON_BACK = merged(FLOORED, hips=(0.0, 0.42, -0.74), hips_rot=(-80, 0, -5), spine=(-4, 0, 0), chest=(-2, 0, 0), neck=(4, 0, 4), head=(6, 0, 6),
                 arm_L=dict(reach=(0.70, 1.17, 0.06), elbow=(0.3, -1, 0.1), hand=(0.85, 0.5, 0.15), knuckles=(0.3, -0.9, 0.2)),
                 arm_R=dict(reach=(-0.60, 1.22, 0.06), elbow=(-0.3, -1, 0.1), hand=(-0.8, 0.6, 0.15), knuckles=(-0.3, -0.9, 0.2)),
                 leg_L=dict(ankle=(0.12, -0.36, 0.02), pole=(0.3, 0.0, 1.0), foot=(0.3, -1.0), pitch=60),
                 leg_R=dict(ankle=(-0.16, -0.28, 0.06), pole=(-0.3, 0.0, 1.0), foot=(-0.3, -1.0), pitch=60), fist_L=0.3, fist_R=0.3)
# over on to the rear side: the forearm is down, the lead foot is planted, the lead arm swings across and carries the body round
SIDE = merged(ON_BACK, hips=(-0.03, 0.42, -0.715), hips_rot=(-72, -38, -8), spine=(14, 0, 0), chest=(12, 0, 0), neck=(10, 0, 0), head=(12, 0, 6),
              arm_L=dict(reach=(0.02, 0.50, 0.46), elbow=(1, 0.4, 0.6), hand=(-0.3, -0.9, 0.0), knuckles=(-0.3, 0, 1)),
              arm_R=dict(reach=(-0.36, 0.74, 0.07), elbow=(-0.7, 0.8, -0.2), hand=(-0.95, -0.3, -0.03), knuckles=(0.3, -0.95, 0.0)),
              leg_L=dict(ankle=LEAD, pole=(0.2, -0.5, 1.0), foot=STANCE["leg_L"]["foot"], pitch=0),
              leg_R=dict(ankle=(-0.10, -0.02, 0.0), pole=(-0.8, -0.6, 0.5), foot=(-0.8, -0.6), pitch=0), fist_R=0.1, claw_mix_R=1.0)
# up on the straight rear arm, still sitting
PROP = merged(SIDE, hips=(-0.02, 0.38, -0.70), hips_rot=(-42, -20, -14), spine=(18, 0, 0), chest=(12, 0, 0), neck=(4, 0, 6), head=(4, 0, 10),
              arm_L=dict(reach=(0.22, 0.06, 0.52), elbow=(1, 0.3, 0.0), hand=(0.0, -0.9, -0.3), knuckles=(-0.5, 0, 0.9)),
              arm_R=dict(reach=(-0.36, 0.74, 0.07), elbow=(-1, 0.5, 0.0), hand=(-0.95, 0.3, -0.05), knuckles=(-0.3, -0.95, 0.0)),
              leg_R=dict(ankle=(-0.10, 0.06, 0.02)))
# hips off the floor between the rear hand and the lead foot, the rear foot pulled in under them
LIFT = merged(PROP, hips=(-0.02, 0.25, -0.55), hips_rot=(-20, -24, -24), spine=(18, 0, 0), chest=(12, 0, 0), neck=(0, 0, 8), head=(0, 0, 12),
              arm_L=dict(reach=(0.24, -0.16, 0.60), elbow=(1, 0.3, -0.3), hand=(0.0, -0.8, -0.5)),
              arm_R=dict(reach=(-0.36, 0.72, 0.07)),
              leg_R=dict(ankle=(REAR[0], REAR[1], 0.06), pole=(-0.8, -1, 0.1), foot=STANCE["leg_R"]["foot"], pitch=-25, toe=1.0))
# the weight has come forward over both feet: a deep squat, the rear hand just off the floor, the lead one pushing on the knee
SQUAT = merged(LIFT, hips=(0.0, 0.13, -0.47), hips_rot=(10, 0, -26), spine=(22, 0, -2), chest=(10, 0, -4), neck=(-10, 0, 12), head=(-10, 0, 14),
               arm_L=dict(reach=(0.24, -0.27, 0.58), elbow=(1, 0.3, 0.2), hand=(-0.1, -0.7, -0.7)),
               arm_R=dict(reach=(-0.26, -0.10, 0.36), elbow=(-1, 0.5, 0.2), hand=(-0.1, -0.5, -0.8), knuckles=(0.3, -0.7, 0.3)),
               leg_L=dict(pole=(0.5, -1, 0.0)), leg_R=dict(ankle=(REAR[0], REAR[1], 0.046), pole=(-0.6, -1, 0.0), pitch=-18), fist_L=0.4, fist_R=0.4, claw_mix_R=0.0)
# pushed up from the legs, the hands on their way to the guard
RISE = merged(SQUAT, hips=(0.0, 0.07, -0.29), hips_rot=(4, 0, -26), spine=(18, 0, -4), chest=(8, 0, -4),
              arm_L=dict(reach=(0.19, -0.40, 0.86), elbow=(0.5, 0.4, -1), hand=(-0.05, -0.8, 0.3), knuckles=(0.1, 0.5, 1)),
              arm_R=dict(reach=(-0.18, -0.24, 0.84), elbow=(-0.6, 0.4, -1), hand=(0.05, -0.8, 0.3), knuckles=(-0.1, 0.5, 1)),
              leg_L=dict(pole=(0.4, -1, 0.0)), leg_R=dict(ankle=REAR, pole=(-0.5, -1, 0.0), pitch=0), fist_L=0.9, fist_R=0.9)
UP = merged(STANCE, balance=0)
SUNK = merged(UP, hips=(0.0, 0.035, -0.135), spine=(8, 0, -4))

# sat up straight over the rear hand, without rolling to the side
SIT = merged(PROP, hips=(0.0, 0.42, -0.74), hips_rot=(-46, -6, -8), spine=(20, 0, 0), chest=(14, 0, 0), neck=(8, 0, 4), head=(6, 0, 8),
             arm_L=dict(reach=(0.26, 0.16, 0.50)), arm_R=dict(reach=(-0.36, 0.74, 0.07)),
             leg_R=dict(ankle=(-0.12, -0.18, 0.02), pole=(-0.5, -0.5, 1.0), foot=(-0.5, -1.0)))

# ---------------------------------------------------------------- on the front, after folding up on the knees
ON_FRONT = merged(FLOORED, hips=(0.0, 0.26, -0.75), hips_rot=(82, 0, 0), spine=(0, 0, 0), chest=(0, 0, 0), upperchest=(0, 0, 0), neck=(-4, 0, 10), head=(-6, 0, 40),
                  arm_L=dict(reach=(0.38, -0.36, 0.06), elbow=(1, 0.6, 0.1), hand=(0.1, -1, -0.05), knuckles=(-1, 0, 0)),
                  arm_R=dict(reach=(-0.38, -0.30, 0.06), elbow=(-1, 0.6, 0.1), hand=(-0.1, -1, -0.1), knuckles=(1, 0, 0)),
                  leg_L=dict(ankle=(0.02, 0.975, 0.11), pole=(0.3, -0.3, -1.0), foot=(0.2, -1.0), pitch=-50, toe=1.0),
                  leg_R=dict(ankle=(-0.04, 0.975, 0.11), pole=(-0.3, -0.3, -1.0), foot=(-0.2, -1.0), pitch=-50, toe=1.0), fist_L=0.1, fist_R=0.1, claw_mix_L=1.0, claw_mix_R=1.0)
# on hands and knees, hips up
ALL_FOURS = merged(ON_FRONT, hips=(0.0, 0.18, -0.46), hips_rot=(63, 0, -4), spine=(16, 0, 0), chest=(8, 0, 0), neck=(-6, 0, 6), head=(-8, 0, 14),
                   arm_L=dict(reach=(0.26, -0.40, 0.055), hand=(0.15, -1, -0.1)), arm_R=dict(reach=(-0.26, -0.36, 0.055), hand=(-0.15, -1, -0.1)),
                   leg_L=dict(ankle=(0.02, 0.62, 0.11), pole=(0.2, -1, -0.6), pitch=-50), leg_R=dict(ankle=(-0.06, 0.60, 0.11), pole=(-0.2, -1, -0.6), pitch=-50))
# the hips leave the floor first, the knees are drawn up under them
ARCHED = merged(ALL_FOURS, hips=(0.0, 0.21, -0.61), hips_rot=(75, 0, -2), spine=(6, 0, 0),
                leg_L=dict(ankle=(0.02, 0.87, 0.11)), leg_R=dict(ankle=(-0.05, 0.86, 0.11)))
# the lead foot comes through between the hands
STEP = merged(ALL_FOURS, hips=(0.0, 0.20, -0.42), hips_rot=(61, -4, -14), leg_L=dict(ankle=(0.06, 0.08, 0.10), pole=(0.5, -1, 0.2), foot=(0.2, -1.0), pitch=-30, toe=0.0),
             leg_R=dict(ankle=(-0.07, 0.52, 0.11)))
PUSH = merged(ALL_FOURS, hips=(0.0, 0.18, -0.45), hips_rot=(55, 0, -24), spine=(20, 0, -2), chest=(10, 0, 0),
              arm_L=dict(reach=(0.30, -0.36, 0.30), hand=(0.0, -0.8, -0.6)), arm_R=dict(reach=(-0.24, -0.32, 0.055)),
              leg_L=dict(ankle=LEAD, pole=(0.5, -1, 0.2), foot=STANCE["leg_L"]["foot"], pitch=0, toe=0.0),
              leg_R=dict(ankle=(REAR[0], REAR[1] + 0.02, 0.086), pole=(-0.5, -1, -0.3), foot=(-0.6, -0.8), pitch=-40), claw_mix_L=0.4)


DEFAULTS = {"fist_L": 1.0, "fist_R": 1.0, "claw_mix_L": 0.0, "claw_mix_R": 0.0, ("leg_L", "pitch"): 0.0, ("leg_R", "pitch"): 0.0, ("leg_L", "toe"): 0.0, ("leg_R", "toe"): 0.0}


def _flat(pose):
    out = {}
    for control, value in pose.items():
        if isinstance(value, dict):
            for part, v in value.items():
                out[control, part] = v
        else:
            out[control] = value
    return out


def _slopes(xs, ys):
    """Slopes of a curve that runs smoothly through its points and never past them: what stays put between two keys stays put."""
    step = [(b - a) / (xb - xa) for xa, xb, a, b in zip(xs, xs[1:], ys, ys[1:])]
    inner = [0.0 if a * b <= 0 else 3 * (wa + wb) / ((2 * wb + wa) / a + (wb + 2 * wa) / b)
             for a, b, wa, wb in zip(step, step[1:], (b - a for a, b in zip(xs, xs[1:])), (b - a for a, b in zip(xs[1:], xs[2:])))]
    return [0.0] + inner + [0.0]


def glide(keys):
    """keys: [(frame, pose)], every pose with the same controls. The body keeps moving through the keys instead of stopping at each."""
    xs, flats = [f for f, _ in keys], [_flat(p) for _, p in keys]
    curves = {}
    for name in set().union(*flats):
        ys = [f.get(name, DEFAULTS.get(name)) for f in flats]
        parts = [[y[i] for y in ys] for i in range(len(ys[0]))] if isinstance(ys[0], tuple) else [ys]
        curves[name] = (isinstance(ys[0], tuple), [(p, _slopes(xs, p)) for p in parts])
    out = []
    for f in range(xs[0], xs[-1] + 1):
        i = max(n for n in range(len(xs) - 1) if xs[n] <= f)
        w = xs[i + 1] - xs[i]
        t = (f - xs[i]) / w
        a, b, c, d = 2 * t ** 3 - 3 * t * t + 1, (t ** 3 - 2 * t * t + t) * w, 3 * t * t - 2 * t ** 3, (t ** 3 - t * t) * w
        pose = {}
        for name, (many, parts) in curves.items():
            v = tuple(a * y[i] + b * m[i] + c * y[i + 1] + d * m[i + 1] for y, m in parts)
            v = v if many else v[0]
            if isinstance(name, tuple):
                pose.setdefault(name[0], {})[name[1]] = v
            else:
                pose[name] = v
        out.append((f, {"claw_mix_L": 0.0, "claw_mix_R": 0.0, **pose, "balance": 0.0, **PALMS}))
    return out


def over_the_side(lies):
    return glide([(lies, ON_BACK), (28, ON_BACK), (36, SIDE), (43, PROP), (50, LIFT), (57, SQUAT), (64, RISE), (FLOOR_FRAMES, UP)])


def over_the_hand(lies):
    return glide([(lies, ON_BACK), (25, ON_BACK), (33, SIT), (41, PROP), (48, LIFT), (54, SQUAT), (61, RISE), (68, SUNK), (FLOOR_FRAMES, UP)])


def off_the_front(lies):
    return glide([(lies, ON_FRONT), (26, ON_FRONT), (33, ARCHED), (40, ALL_FOURS), (46, STEP), (51, PUSH), (57, SQUAT), (64, RISE), (FLOOR_FRAMES, UP)])
