"""Getting up off the floor, from the back over one side, from the back over the rear hand, and from the front.
The weight always lies over something that touches the floor: first the back, then the rear forearm or hand and the lead
foot, then both feet. Both feet come down on the spots they have in the stance and stay there, and the guard comes up last.
The clips are as long as KnockdownFrames, one clip frame for every frame of the knockdown."""
import math

from pose_lib import merged
from clips_basic import STANCE
from footsteps import HEEL, down, flat, hand_down, steps, tipped

FLOOR_FRAMES = 72  # RulesConfig.KnockdownFrames

# Where the feet of the idle stance are on the fighters. Their arms weigh more than those of this rig, which shifts a standing
# body a little in Unity; the clips here keep their feet on the spot, so they have to end on the shifted ones.
LEAD, REAR = (0.033, -0.307, 0.0), (-0.082, 0.234, 0.0)
# a hand that carries weight lies flat, by the share claw_mix gives
PALMS = dict(claw_L=(0.08, 0.12, 0.08), claw_R=(0.08, 0.12, 0.08), spread_L=10, spread_R=10)
FLOORED = merged(STANCE, balance=0, fist_L=0.25, fist_R=0.1, upperchest=(2, 0, 0))

# ---------------------------------------------------------------- on the back
ON_BACK = merged(FLOORED, hips=(0.0, 0.42, -0.73), hips_rot=(-80, 0, -5), spine=(-4, 0, 0), chest=(-2, 0, 0), neck=(4, 0, 4), head=(6, 0, 6),
                 arm_L=dict(reach=(0.74, 1.19, 0.10), elbow=(0.3, 1, 0.3), hand=(0.85, 0.5, 0.0), knuckles=(0.31, 0.14, 0.94)),
                 arm_R=dict(reach=(-0.64, 1.26, 0.10), elbow=(-0.3, 1, 0.3), hand=(-0.8, 0.6, 0.0), knuckles=(-0.27, 0.19, 0.94)),
                 leg_L=dict(ankle=(0.12, -0.36, 0.02), pole=(0.3, 0.0, 1.0), foot=(0.3, -1.0), pitch=60),
                 leg_R=dict(ankle=(-0.16, -0.28, 0.015), pole=(-0.3, 0.0, 1.0), foot=(-0.3, -1.0), pitch=60), fist_L=0.3, fist_R=0.3)
# over on to the rear side: the forearm is down, the lead foot is planted, the lead arm swings across and carries the body round
SIDE = merged(ON_BACK, hips=(-0.03, 0.42, -0.715), hips_rot=(-72, -38, -8), spine=(14, 0, 0), chest=(12, 0, 0), neck=(10, 0, 0), head=(12, 0, 6),
              arm_L=dict(reach=(0.02, 0.50, 0.46), elbow=(1, 0.4, 0.6), hand=(-0.3, -0.9, 0.0), knuckles=(-0.3, 0, 1)),
              arm_R=dict(reach=(-0.36, 0.74, 0.10), elbow=(-0.5, 1, -0.2), hand=(-0.6, -0.75, -0.28), knuckles=(0.78, -0.6, 0.0)),
              leg_L=dict(ankle=LEAD, pole=(0.2, -0.5, 1.0), foot=STANCE["leg_L"]["foot"], pitch=0),
              leg_R=dict(ankle=(-0.10, -0.02, 0.0), pole=(-0.8, -0.6, 0.5), foot=(-0.8, -0.6), pitch=0), fist_R=0.1, claw_mix_R=1.0)
# up on the straight rear arm, still sitting
PROP = merged(SIDE, hips=(-0.02, 0.38, -0.70), hips_rot=(-42, -20, -14), spine=(18, 0, 0), chest=(12, 0, 0), neck=(4, 0, 6), head=(4, 0, 10),
              arm_L=dict(reach=(0.22, 0.06, 0.52), elbow=(1, 0.3, 0.0), hand=(0.0, -0.9, -0.3), knuckles=(-0.5, 0, 0.9)),
              arm_R=dict(reach=(-0.36, 0.74, 0.10), elbow=(-0.15, 1, 0.0), hand=(-0.9, 0.3, -0.28), knuckles=(-0.3, -0.95, 0.0)),
              leg_R=dict(ankle=(-0.10, 0.06, 0.02)))
# hips off the floor between the rear hand and the lead foot, the rear foot pulled in under them
LIFT = merged(PROP, hips=(-0.02, 0.25, -0.55), hips_rot=(-20, -24, -24), spine=(18, 0, 0), chest=(12, 0, 0), neck=(0, 0, 8), head=(0, 0, 12),
              arm_L=dict(reach=(0.24, -0.16, 0.60), elbow=(1, 0.3, -0.3), hand=(0.0, -0.8, -0.5)),
              arm_R=dict(reach=(-0.36, 0.72, 0.10), hand=(-0.5, -0.05, -0.85)),  # up on the fingertips, the wrist letting go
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
UP = merged(STANCE, balance=0, leg_L=dict(ankle=LEAD), leg_R=dict(ankle=REAR))
SUNK = merged(UP, hips=(0.0, 0.035, -0.135), spine=(8, 0, -4))

# sat up straight over the rear hand, without rolling to the side
SIT = merged(PROP, hips=(0.0, 0.42, -0.74), hips_rot=(-46, -6, -8), spine=(20, 0, 0), chest=(14, 0, 0), neck=(8, 0, 4), head=(6, 0, 8),
             arm_L=dict(reach=(0.26, 0.16, 0.50)), arm_R=dict(reach=(-0.36, 0.74, 0.10)),
             leg_R=dict(ankle=(-0.12, -0.18, 0.02), pole=(-0.5, -0.5, 1.0), foot=(-0.5, -1.0)))

# ---------------------------------------------------------------- on the front, after folding up on the knees
ON_FRONT = merged(FLOORED, hips=(0.0, 0.26, -0.725), hips_rot=(87, 0, 0), spine=(0, 0, 0), chest=(0, 0, 0), upperchest=(0, 0, 0), neck=(4, 0, 10), head=(2, 0, 40),
                  arm_L=dict(reach=(0.34, -0.38, 0.07), elbow=(1, 0.6, 0.1), hand=(0.1, -1, -0.05), knuckles=(-1, 0, 0)),
                  arm_R=dict(reach=(-0.34, -0.34, 0.07), elbow=(-1, 0.6, 0.1), hand=(-0.1, -1, -0.1), knuckles=(1, 0, 0)),
                  leg_L=dict(ankle=(0.02, 0.975, 0.11), pole=(0.3, -0.3, -1.0), foot=(0.2, -1.0), pitch=-50, toe=1.0),
                  leg_R=dict(ankle=(-0.04, 0.975, 0.11), pole=(-0.3, -0.3, -1.0), foot=(-0.2, -1.0), pitch=-50, toe=1.0), fist_L=0.1, fist_R=0.1, claw_mix_L=1.0, claw_mix_R=1.0)
# on hands and knees, hips up
ALL_FOURS = merged(ON_FRONT, hips=(0.0, 0.18, -0.46), hips_rot=(63, 0, -4), spine=(16, 0, 0), chest=(8, 0, 0), neck=(-6, 0, 6), head=(-8, 0, 14),
                   arm_L=dict(reach=(0.26, -0.40, 0.09), hand=(0.15, -1, -0.35)), arm_R=dict(reach=(-0.26, -0.36, 0.09), hand=(-0.15, -1, -0.35)),
                   leg_L=dict(ankle=(0.02, 0.62, 0.11), pole=(0.2, -1, -0.6), pitch=-50), leg_R=dict(ankle=(-0.06, 0.60, 0.11), pole=(-0.2, -1, -0.6), pitch=-50))
# the hips leave the floor first, the knees are drawn up under them
ARCHED = merged(ALL_FOURS, hips=(0.0, 0.21, -0.61), hips_rot=(75, 0, -2), spine=(6, 0, 0),
                leg_L=dict(ankle=(0.02, 0.87, 0.11)), leg_R=dict(ankle=(-0.05, 0.86, 0.11)))
# the lead foot comes through between the hands
STEP = merged(ALL_FOURS, hips=(0.0, 0.20, -0.42), hips_rot=(61, -4, -14), leg_L=dict(ankle=(0.06, 0.08, 0.10), pole=(0.5, -1, 0.2), foot=(0.2, -1.0), pitch=-8, toe=0.0),
             leg_R=dict(ankle=(-0.07, 0.52, 0.11)))
PUSH = merged(ALL_FOURS, hips=(0.0, 0.18, -0.45), hips_rot=(55, 0, -24), spine=(20, 0, -2), chest=(10, 0, 0),
              arm_L=dict(reach=(0.30, -0.36, 0.30), hand=(0.0, -0.8, -0.6)), arm_R=dict(reach=(-0.24, -0.32, 0.10), hand=(-0.1, -0.85, -0.5)),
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


def on_the_back(lies, until):
    """Lies there for a moment. From here to sitting takes a third of a second: the trunk has to be seen rolling up."""
    return [(lies, ON_BACK)] + ([(until, ON_BACK)] if until > lies else [])


def picked_up(keys, limb, start, end, height, drop=0.0, curl=0.0):
    """
    A hand or foot that moves to another spot on the floor is lifted there in an arc instead of being dragged along.
    `drop` lets the hand hang on the way, so that the wrist straightens once the palm carries no weight, and `curl` keeps its
    fingers off the floor meanwhile.
    """
    part = "reach" if limb.startswith("arm") else "ankle"
    out = []
    for f, pose in keys:
        if start < f < end:
            x, y, z = pose[limb][part]
            t = (f - start) / (end - start)
            up = math.sin(math.pi * t) ** (1.2 if curl else 2)
            loose = math.sin(math.pi * t / 0.9) ** 1.2 if curl and t < 0.9 else 0.0  # flat again before it touches
            moved = {part: (x, y, z + height * up)}
            if drop:
                hx, hy, hz = pose[limb]["hand"]
                moved["hand"] = (hx, hy, hz - drop * loose)
            pose = {**pose, limb: {**pose[limb], **moved}}
            if curl:
                fist = "fist_" + limb[-1]
                pose[fist] = pose.get(fist, 0.0) + curl * math.sqrt(loose)
                claw = "claw_mix_" + limb[-1]  # not a planted palm any more: the wrist keeps to the forearm
                pose[claw] = pose.get(claw, 1.0) * (1.0 - 0.8 * math.sqrt(loose))
        out.append((f, pose))
    return out


LEAD_DOWN, REAR_DOWN = flat(UP["leg_L"]), flat(UP["leg_R"])
REAR_TIPPED = tipped(REAR_DOWN, -25)  # on the ball of the foot, the heel still up
TUCKED = flat(SIDE["leg_R"])  # the rear foot drawn in beside the hips, the knee out


ON_FINGERS = (-0.55, 0.12, -0.83)  # the rear hand before it lets go: the wrist up over the fingers


def lead_foot(keys, lies, lifts, lands):
    """Lies on its heel, is drawn up through the air and put down where it stands to the end."""
    return steps(keys, "leg_L", [down(lies, lifts, ON_BACK["leg_L"], point=HEEL), down(lands, FLOOR_FRAMES, LEAD_DOWN)], 0.08)


def rear_foot(keys, lies, in_, under, stands):
    """Two steps: drawn in beside the hips, then under them; in_ and under are (lifts, lands), stands is when its heel is down."""
    return steps(keys, "leg_R", [down(lies, in_[0], ON_BACK["leg_R"], point=HEEL), down(in_[1], under[0], TUCKED),
                                 down(under[1], stands, REAR_TIPPED, REAR_DOWN), down(stands, FLOOR_FRAMES, REAR_DOWN)], 0.08)


def over_the_side(lies):
    """The weight comes on to the forearm first, so the hand lies along it, with the fingers to the front."""
    keys = glide(on_the_back(lies, 22) + [(38, SIDE), (45, merged(PROP, arm_R={k: SIDE["arm_R"][k] for k in ("hand", "knuckles")})), (52, LIFT), (58, SQUAT), (64, RISE), (FLOOR_FRAMES, UP)])
    keys = hand_down(picked_up(keys, "arm_R", 21, 40, 0.14, 0.14, 0.3), "arm_R", 40, 46, 52, SIDE["arm_R"], (-0.5, 0.1, -0.86))
    keys = picked_up(keys, "arm_L", 21, 36, 0.10, 0.0, 0.05)
    return rear_foot(lead_foot(keys, lies, 23, 32), lies, (27, 37), (45, 53), 64)


def over_the_hand(lies):
    keys = glide(on_the_back(lies, 19) + [(37, SIT), (45, PROP), (51, LIFT), (57, SQUAT), (63, RISE), (69, SUNK), (FLOOR_FRAMES, UP)])
    keys = hand_down(picked_up(keys, "arm_R", 19, 39, 0.13, 0.22, 0.3), "arm_R", 39, 45, 51, PROP["arm_R"], ON_FINGERS)
    keys = picked_up(keys, "arm_L", 19, 34, 0.10, 0.0, 0.05)
    return rear_foot(lead_foot(keys, lies, 22, 31), lies, (31, 41), (44, 52), 63)


# spots of the feet on the front and on hands and knees: up on the toes
TOES_L, TOES_R = ON_FRONT["leg_L"], ON_FRONT["leg_R"]
KNELT_R = ALL_FOURS["leg_R"]
PALM_L, PALM_R = ON_FRONT["arm_L"], ON_FRONT["arm_R"]


def off_the_front(lies):
    """The rear knee is drawn up under the hips, then the lead foot comes through between the hands, then the rear one follows."""
    keys = glide([(lies, ON_FRONT), (26, ON_FRONT), (33, ARCHED), (40, ALL_FOURS), (46, STEP), (51, PUSH), (57, SQUAT), (64, RISE), (FLOOR_FRAMES, UP)])
    keys = steps(keys, "leg_R", [down(lies, 27, TOES_R), down(36, 45, KNELT_R), down(53, 64, REAR_TIPPED, REAR_DOWN), down(64, FLOOR_FRAMES, REAR_DOWN)], (0.12, 0.08))
    keys = hand_down(keys, "arm_L", lies, 40, 47, PALM_L, (0.15, -0.6, -0.8))
    keys = hand_down(keys, "arm_R", lies, 44, 52, PALM_R, (-0.15, -0.6, -0.8))
    return steps(keys, "leg_L", [down(lies, 27, TOES_L), down(27, 33, TOES_L, tipped(TOES_L, -65)), down(44, FLOOR_FRAMES, LEAD_DOWN)], 0.14)


# ---------------------------------------------------------------- sat against the wall
SEATED = merged(FLOORED, hips=(0.0, 0.12, -0.72), hips_rot=(-8, 0, -8), spine=(12, 0, 0), chest=(8, 0, 0), neck=(12, 0, 4), head=(16, 0, 4),
                arm_L=dict(reach=(0.36, 0.12, 0.18), elbow=(1, 0.6, 0.2), hand=(0.42, -0.55, -0.72), knuckles=(-0.8, -0.6, 0)),
                arm_R=dict(reach=(-0.36, 0.14, 0.18), elbow=(-1, 0.6, 0.2), hand=(-0.42, -0.55, -0.72), knuckles=(0.8, -0.6, 0)),
                leg_L=dict(ankle=LEAD, pole=(0.4, -0.6, 1.0), foot=STANCE["leg_L"]["foot"]),
                leg_R=dict(ankle=(-0.08, -0.36, 0.0), pole=(-0.5, -0.6, 1.0), foot=(-0.5, -1.0)), claw_mix_L=1.0, claw_mix_R=1.0)
GATHER = merged(SEATED, arm_L=dict(reach=(0.34, 0.06, 0.21), hand=(0.2, -0.25, -0.95)), arm_R=dict(reach=(-0.34, 0.05, 0.21), hand=(-0.2, -0.2, -0.96)), hips=(0.0, 0.11, -0.68), hips_rot=(4, 0, -14), spine=(18, 0, 0), neck=(2, 0, 6), head=(0, 0, 8),
                leg_R=dict(ankle=(-0.09, -0.02, 0.0), pole=(-0.8, -0.8, 0.6), foot=(-0.8, -0.8)))
PRESS = merged(GATHER, hips=(0.0, 0.11, -0.55), hips_rot=(10, 0, -22), spine=(22, 0, 0), chest=(10, 0, 0), neck=(-6, 0, 8), head=(-6, 0, 12),
               arm_L=dict(reach=(0.30, -0.24, 0.52), elbow=(1, 0.3, 0.2), hand=(0.0, -0.8, -0.6), knuckles=(-0.5, 0, 0.9)),
               arm_R=dict(hand=(-0.15, -0.2, -0.96)),
               leg_R=dict(ankle=(REAR[0], REAR[1] - 0.08, 0.05), pole=(-0.7, -1, 0.1), foot=STANCE["leg_R"]["foot"], pitch=-20, toe=1.0), claw_mix_L=0.0)


SPREAD = flat(SEATED["leg_R"])  # the rear leg stretched out to the front


def off_the_wall(sits):
    keys = glide([(sits, SEATED), (25, SEATED), (34, GATHER), (44, PRESS), (53, SQUAT), (61, RISE), (68, SUNK), (FLOOR_FRAMES, UP)])
    keys = steps(keys, "leg_L", [down(sits, FLOOR_FRAMES, LEAD_DOWN)])
    keys = hand_down(keys, "arm_L", sits, 26, 34, SEATED["arm_L"], (0.35, -0.35, -0.87))
    keys = hand_down(keys, "arm_R", sits, 27, 36, SEATED["arm_R"], (-0.35, -0.35, -0.87))
    return steps(keys, "leg_R", [down(sits, 26, SPREAD), down(35, 37, flat(GATHER["leg_R"])), down(45, 61, REAR_TIPPED, REAR_DOWN),
                                 down(61, FLOOR_FRAMES, REAR_DOWN)], 0.08)


# ---------------------------------------------------------------- turning round on the way up, to an opponent behind the head
FEET = {"L": (0.17, 0.06), "R": (-0.17, 0.06)}  # ankles at rest


def step(side, x, y, z=0.0):
    """Ankle target from a spot on the floor."""
    return (x - FEET[side][0], y - FEET[side][1], z)


def flipped(pose):
    """The pose as it is once the fighter faces the other way: mirrored front to back, so that left and right change places."""
    out = {}
    for name, v in pose.items():
        base, _, side = name.rpartition("_")
        other = f"{base}_{'R' if side == 'L' else 'L'}" if side in ("L", "R") else name
        if name.startswith("arm_"):
            v = {k: ((p[0], -p[1], p[2]) if k != "shrug" else (p[0], -p[1], -p[2])) if isinstance(p, tuple) else p for k, p in v.items()}
        elif name.startswith("leg_"):
            v = dict(v)
            a = v["ankle"]
            v["ankle"] = step("R" if side == "L" else "L", FEET[side][0] + a[0], -(FEET[side][1] + a[1]), a[2])
            v["foot"] = (v["foot"][0], -v["foot"][1])
            if "pole" in v:
                v["pole"] = (v["pole"][0], -v["pole"][1], v["pole"][2])
        elif name == "hips":
            v = (v[0], -v[1], v[2])
        elif name == "hips_rot":
            v = (v[0], -v[1], -v[2] - 180.0)
        elif isinstance(v, tuple) and len(v) == 3 and not name.startswith("claw"):
            v = (v[0], -v[1], -v[2])
        out[other] = v
    return out


def swung(pose, deg):
    """The arms and knees of a pose carried round the hips."""
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    hx, hy = pose["hips"][:2]

    def way(v):
        return (c * v[0] - s * v[1], s * v[0] + c * v[1]) + tuple(v[2:])

    out = merged(pose, hips_rot=pose["hips_rot"][:2] + (pose["hips_rot"][2] + deg,))
    for arm in ("arm_L", "arm_R"):
        r = way((pose[arm]["reach"][0] - hx, pose[arm]["reach"][1] - hy))
        out[arm] = {**pose[arm], "reach": (r[0] + hx, r[1] + hy, pose[arm]["reach"][2]), **{k: way(pose[arm][k]) for k in ("elbow", "hand", "knuckles") if k in pose[arm]}}
    for leg in ("leg_L", "leg_R"):
        out[leg] = {**pose[leg], "pole": way(pose[leg]["pole"]), "foot": way(pose[leg]["foot"])}
    return out


# the right foot is pulled in under the hips while the hand still carries, then the left one steps round
PIVOT = merged(swung(LIFT, -12), hips=(-0.02, 0.25, -0.58), arm_R={**PROP["arm_R"], "hand": LIFT["arm_R"]["hand"]}, leg_L=dict(ankle=LEAD),
               leg_R=dict(ankle=step("R", -0.02, 0.24, 0.05), pitch=-20, toe=1.0))
TURNED = merged(swung(merged(SQUAT, hips=(0.10, 0.06, -0.46)), -80), leg_L=dict(ankle=LEAD, pitch=0),
                leg_R=dict(ankle=step("R", 0.22, 0.23, 0.03), pitch=-12, toe=1.0))
OTHER_UP = flipped(UP)
OTHER_RISE = flipped(RISE)
STEPPED = merged(swung(merged(SQUAT, hips=(0.03, -0.02, -0.40)), -118), leg_R=OTHER_RISE["leg_R"], leg_L=dict(ankle=step("L", 0.0, -0.34, 0.08), pitch=-10))


UNDER = flat(PIVOT["leg_R"], ankle=step("R", -0.06, 0.17))


def turning_round(lies):
    """The rear foot is drawn in under the hips and steps past the lead one, which turns on its ball and then steps round itself."""
    keys = glide(on_the_back(lies, 17) + [(35, SIT), (42, PROP), (48, PIVOT), (54, TURNED), (60, STEPPED), (66, OTHER_RISE), (FLOOR_FRAMES, OTHER_UP)])
    keys = hand_down(picked_up(keys, "arm_R", 17, 36, 0.12, 0.2, 0.3), "arm_R", 36, 42, 49, PROP["arm_R"], ON_FINGERS)
    keys = picked_up(keys, "arm_L", 17, 32, 0.10, 0.0, 0.05)
    over = flat(OTHER_RISE["leg_R"])
    keys = steps(keys, "leg_R", [down(lies, 30, ON_BACK["leg_R"], point=HEEL), down(40, 46, UNDER, tipped(UNDER, -20)),
                                 down(55, 62, tipped(over, -15), over), down(62, FLOOR_FRAMES, over)], (0.08, 0.13))
    return steps(keys, "leg_L", [down(lies, 19, ON_BACK["leg_L"], point=HEEL), down(28, 46, LEAD_DOWN),
                                 down(46, 56, LEAD_DOWN, {**TURNED["leg_L"], "pitch": -15, "toe": 1.0}),
                                 down(64, FLOOR_FRAMES, OTHER_RISE["leg_L"], OTHER_UP["leg_L"])], 0.08)
