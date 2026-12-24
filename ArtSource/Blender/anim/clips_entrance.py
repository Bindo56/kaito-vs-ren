"""The match entrance: both fighters walk in side by side, show who they are, meet fists and drop into the guard.

Every control of the body has its own track of keys and is drawn through them as one smooth curve. Pose-to-pose keys stop the
whole body at each key, which reads as robotic; here the hips can lead, the chest follow and the hands arrive last, and nothing
stands still while another part moves. A layer of breathing and small weight shifts lies over all of it.

One clock runs through both clips, in frames from the start of the match intro (MatchIntro.cs has the same numbers):
  WalkIn  0 to SPLIT        the walk, with every footstep planted on the ground the stage moves the fighter over
  Intro   SPLIT to CUT      the gestures, the fist bump on BUMP and the guard
The other fighter always stands on the right hand side: player 1 is shown mirrored.
"""
import bisect
import math
from mathutils import Vector
from pose_lib import blend, _rot
from clips_basic import STANCE

SPLIT, BUMP, GUARD, CUT = 200, 512, 580, 630
WALK_END, DISTANCE, EASE_FROM = 192, 3.0, 0.75           # frames, metres on this rig, share of the walk at full pace


def walked(f):
    """Metres walked by frame f: steady, then easing to a stop. MatchIntro.Walked is the same curve."""
    u = min(f / WALK_END, 1.0)
    pace = DISTANCE / (EASE_FROM + (1 - EASE_FROM) * 0.5)
    if u <= EASE_FROM:
        return pace * u
    e = (u - EASE_FROM) / (1 - EASE_FROM)
    return pace * (EASE_FROM + (1 - EASE_FROM) * (e - 0.5 * e * e))


# ---------------------------------------------------------------- curves
def curve(keys):
    """Smooth curve through (frame, value) keys, no overshoot between them (monotone cubic); values are numbers or tuples."""
    keys = sorted(keys, key=lambda k: k[0])
    t = [k[0] for k in keys]
    many = isinstance(keys[0][1], (tuple, list))
    columns = list(zip(*[k[1] if many else (k[1],) for k in keys]))
    slopes = []
    for v in columns:
        d = [(v[i + 1] - v[i]) / (t[i + 1] - t[i]) for i in range(len(v) - 1)]
        m = [0.0] * len(v)
        for i in range(1, len(v) - 1):
            if d[i - 1] * d[i] > 0:
                a, b = t[i] - t[i - 1], t[i + 1] - t[i]
                m[i] = 3 * (a + b) / ((2 * b + a) / d[i - 1] + (b + 2 * a) / d[i])
        slopes.append(m)

    def at(f):
        if f <= t[0]:
            out = [v[0] for v in columns]
        elif f >= t[-1]:
            out = [v[-1] for v in columns]
        else:
            i = bisect.bisect_right(t, f) - 1
            h = t[i + 1] - t[i]
            x = (f - t[i]) / h
            h00, h10 = (1 + 2 * x) * (1 - x) ** 2, x * (1 - x) ** 2
            h01, h11 = x * x * (3 - 2 * x), x * x * (x - 1)
            out = [h00 * v[i] + h10 * h * m[i] + h01 * v[i + 1] + h11 * h * m[i + 1] for v, m in zip(columns, slopes)]
        return tuple(out) if many else out[0]
    return at


def ease(f, a, b):
    x = min(max((f - a) / (b - a), 0.0), 1.0)
    return x * x * (3 - 2 * x)


# ---------------------------------------------------------------- the walk
def strides(first, every=32, reach=0.29):
    """Footsteps in world metres: {side: [(frame the heel lands, place)]}. The last step closes up beside the other foot."""
    out = {"L": [], "R": []}
    side, f = first, -every
    while f < WALK_END - 20:
        pace = (walked(f + 1) - walked(f)) / (walked(1) - walked(0))
        out[side].append((f, walked(f) + reach * (0.35 + 0.65 * pace)))
        side, f = ("R" if side == "L" else "L"), f + every
    last = max(p for s in out.values() for _, p in s)
    out[side].append((WALK_END - 2, last - 0.05))
    return out


def foot(steps, f):
    """(metres in front of the hips, height, pitch) of a foot: heel lands, sole rolls, heel peels off, leg swings through."""
    i = max(k for k, (at, _) in enumerate(steps) if at <= f)
    place = steps[i][1]
    ahead = place - walked(f)
    if i + 1 == len(steps):
        return ahead, 0.0, 14 * (1 - ease(f, steps[i][0], steps[i][0] + 7)) if steps[i][0] < WALK_END - 20 else 0.0
    landed, (nxt, goal) = f - steps[i][0], steps[i + 1]
    swing = min(27, nxt - steps[i][0] - 34)                # frames in the air
    lift = nxt - swing
    if f < lift:
        peel = ease(f, lift - 13, lift)                    # the heel comes up over the ball of the foot
        return ahead + 0.035 * peel, 0.075 * peel, 14 * (1 - ease(landed, 0, 7)) - 30 * peel
    x = (f - lift) / swing
    x2 = x * x * (3 - 2 * x)
    y = place + 0.035 + (goal - place - 0.035) * x2 - walked(f)
    return y, 0.075 * (1 - x) ** 1.5 + 0.075 * math.sin(math.pi * x) * (1 - 0.35 * x) + 0.02 * x * (1 - x), -30 * (1 - x) ** 2 + 14 * x * x


def walk(steps, f, swagger):
    """Hips, legs and swinging arms of the walk at frame f, as offsets that fade out when the walk stops."""
    on = 1 - ease(f, WALK_END - 34, WALK_END + 6)
    (ly, lz, lp), (ry, rz, rp) = foot(steps["L"], f), foot(steps["R"], f)
    phase = math.pi * (f - steps["L"][0][0]) / 32          # 0 when the left heel lands, pi when the right one does
    c, s = math.cos(phase), math.sin(phase)
    late = math.cos(phase - 0.45)                           # the chest and arms trail the hips
    return dict(
        # The weight goes over the standing foot; the free hip drops a little; the body is lowest just after the heel lands.
        hips=(0.020 * s * on * (1 + swagger), 0.0, (-0.030 - 0.017 * math.cos(2 * phase - 0.5)) * on - 0.018),
        hips_rot=(0.0, 2.6 * s * on * (1 + swagger * 0.6), -5.0 * c * on),
        chest=(0.0, -2.4 * s * on * (1 + swagger * 1.2), (4.0 + 5.0 * swagger) * late * on),
        arm=0.15 * late * on * (1 + 0.45 * swagger),
        legs=((ly, lz, lp), (ry, rz, rp)))


# ---------------------------------------------------------------- putting a fighter together
CONTROLS = {                                                 # value of a control no track names
    "hips": (0, 0, 0), "hips_rot": (0, 0, 0), "spine": (0, 0, 0), "chest": (0, 0, 0), "upperchest": (0, 0, 0),
    "neck": (0, 0, 0), "head": (0, 0, 0), "fist_L": 0.45, "fist_R": 0.45,
}
SIDE_L = dict(reach=(0.31, -0.06, 0.89), elbow=(0.45, 1, -0.1), hand=(0.06, -0.12, -1), knuckles=(-0.25, -1, 0.1), shrug=(0, 0, 0))
SIDE_R = dict(reach=(-0.31, -0.06, 0.89), elbow=(-0.45, 1, -0.1), hand=(-0.06, -0.12, -1), knuckles=(0.25, -1, 0.1), shrug=(0, 0, 0))


def arm_track(side, keys):
    """Keys are (frame, dict); a key only names what changes, the rest carries on from the key before."""
    now, out = dict(SIDE_L if side == "L" else SIDE_R), {}
    for f, spec in keys:
        now = {**now, **spec}
        for k, v in now.items():
            out.setdefault(k, []).append((f, v))
    return {k: curve(v) for k, v in out.items()}


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


# ---------------------------------------------------------------- hands that ride on another part
TRUNK = (("hips_rot", (0, 0, 0.87)), ("spine", (0, 0, 0.98)), ("chest", (0, 0, 1.10)), ("upperchest", (0, 0, 1.24)),
         ("neck", (0, -0.005, 1.44)), ("head", (0, -0.02, 1.55)))


def on_head(p, arm, share):
    """An arm spec given for an upright head, carried along with the head of pose p. A hand in the hair stays there when it nods."""
    if share <= 0:
        return arm
    turn, place, last = None, Vector(TRUNK[0][1]) + Vector(p["hips"]), Vector(TRUNK[0][1])
    for control, joint in TRUNK:
        if turn is not None:
            place = place + turn @ (Vector(joint) - last)
        turn = _rot(p[control]) if turn is None else _rot(p[control]) @ turn
        last = Vector(joint)
    out = dict(arm)
    out["reach"] = tuple(Vector(arm["reach"]).lerp(place + turn @ (Vector(arm["reach"]) - last), share))
    for k in ("hand", "knuckles"):
        out[k] = tuple(Vector(arm[k]).normalized().lerp((turn @ Vector(arm[k])).normalized(), share))
    return out


def entrance(first, swagger, tracks, arms, breath=1.0, sway=0.012):
    """{frame: pose} on the shared clock."""
    steps = strides(first)
    curves = {k: curve(v) for k, v in tracks.items()}
    hands = {s: arm_track(s, k) for s, k in arms.items()}
    stand = {s: (steps[s][-1][1] - DISTANCE) for s in "LR"}

    def at(f):
        w = walk(steps, f, swagger)
        p = {k: curves[k](f) if k in curves else v for k, v in CONTROLS.items()}
        # Alive while standing: a breath every 3.4 s, the weight drifting from foot to foot, the head never quite still.
        idle = ease(f, WALK_END - 20, WALK_END + 30) * (1 - ease(f, GUARD - 30, GUARD))
        b = math.sin(2 * math.pi * f / 204 - 1.0) * breath
        drift = math.sin(2 * math.pi * f / 270 + 0.6)
        p["hips"] = add(add(p["hips"], w["hips"]), (sway * drift * idle, 0, -0.003 * b * idle))
        p["hips_rot"] = add(add(p["hips_rot"], w["hips_rot"]), (0, 1.0 * drift * idle, 0))
        p["chest"] = add(add(p["chest"], w["chest"]), (-1.3 * b * idle, -0.8 * drift * idle, 0))
        p["upperchest"] = add(p["upperchest"], (-1.0 * b * idle, 0, 0))
        nod = (0.7 * math.sin(f / 23.0), 0.6 * math.sin(f / 37.0 + 1), 1.1 * math.sin(f / 31.0 + 2))
        p["head"] = add(p["head"], tuple(n * (0.4 + 0.6 * idle) for n in nod))
        p["neck"] = add(p["neck"], (0.6 * b * idle, 0, -0.35 * w["chest"][2]))
        for s, sign in (("L", 1), ("R", -1)):
            a = {k: c(f) for k, c in hands[s].items()}
            free = curves["swing_" + s](f) if "swing_" + s in curves else 1.0
            swing = sign * w["arm"] * free                   # each arm goes with the other leg
            a["reach"] = add(a["reach"], (0.05 * sign * abs(swing), swing - 0.03 * abs(swing), 0.45 * abs(swing) + 0.004 * b * idle))
            a["hand"] = add(a["hand"], (0, 1.6 * swing, 0))
            p["arm_" + s] = on_head(p, a, curves["ride_" + s](f)) if "ride_" + s in curves else a
            ahead, up, pitch = w["legs"][0 if s == "L" else 1]
            wide = 0.012 * sign * ease(f, WALK_END - 30, WALK_END)
            p["leg_" + s] = dict(ankle=(wide - 0.055 * sign * (1 - ease(f, WALK_END - 40, WALK_END)), -ahead, up),
                                 pole=(0.12 * sign, -1, 0.05), foot=(0.16 * sign, -1.0), pitch=pitch)
        p["balance"] = 0.0
        return p

    def to_guard(f):
        """The step into the guard: the lead foot steps out in front, then the rear foot slides back and turns out."""
        p = at(f)
        k = {"hips": ease(f, 534, 566), "legL": ease(f, 536, 556), "legR": ease(f, 552, 572),
             "chest": ease(f, 538, 570), "head": ease(f, 530, 556), "arm_L": ease(f, 540, 572), "arm_R": ease(f, 542, 577)}
        out = {}
        for c in set(p) | set(STANCE):
            if c.startswith("fist"):
                t = ease(f, 536, 556)
                goal = 1.0
            else:
                t = k[{"leg_L": "legL", "leg_R": "legR", "hips": "hips", "hips_rot": "hips", "arm_L": "arm_L", "arm_R": "arm_R",
                       "neck": "head", "head": "head"}.get(c, "chest")]
                goal = STANCE.get(c)
            if goal is None:
                out[c] = p[c]
                continue
            if isinstance(goal, dict):
                goal = {**{a: v for a, v in p[c].items() if a in ("shrug", "pitch")}, **goal}
                goal.update({a: (0, 0, 0) if a == "shrug" else 0.0 for a in ("shrug", "pitch") if a in goal})
            out[c] = blend({c: p[c]}, {c: goal}, t)[c]
        for leg, a, b in (("leg_L", 536, 556), ("leg_R", 552, 572)):
            x = min(max((f - a) / (b - a), 0.0), 1.0)
            ax, ay, az = out[leg]["ankle"]
            out[leg]["ankle"] = (ax, ay, az + 0.055 * math.sin(math.pi * x))
        # Lands a little deep, comes back up and bounces once.
        dip = 0.030 * math.sin(math.pi * ease(f, 556, 584)) + 0.012 * math.sin(math.pi * ease(f, 590, CUT))
        out["hips"] = add(out["hips"], (0, 0, -dip))
        for s in "LR":
            out["arm_" + s]["reach"] = add(out["arm_" + s]["reach"], (0, 0, -0.9 * dip))
        out["balance"] = 0.0
        return out

    def pose(f):
        return to_guard(f) if f >= 528 else at(f)
    return pose


def clips(pose, step=2):
    def keys(a, b):
        frames = sorted(set(range(a, b, step)) | {b})
        return [(f - a, pose(f)) for f in frames]
    return {"WalkIn": dict(frames=SPLIT, loop=False, keys=keys(0, SPLIT)),
            "Intro": dict(frames=CUT - SPLIT, loop=False, keys=keys(SPLIT, CUT))}


# ---------------------------------------------------------------- what both fighters do
# A fist into the open palm in front of the breastbone: the palm looks across with the fingers up, the fist comes from the side.
PALM = dict(reach=(0.055, -0.375, 1.150), elbow=(0.5, 0.25, -1), hand=(-0.25, -0.45, 1), knuckles=(-0.25, 1, 0.3))
SMACK = dict(reach=(-0.078, -0.385, 1.235), elbow=(-1, 0.15, -0.5), hand=(1, -0.06, 0.05), knuckles=(0.0, 0.25, 1))


def shifted(spec, x=0.0, y=0.0, z=0.0):
    return {**spec, "reach": add(spec["reach"], (x, y, z))}


# The fist bump:
# The right fist swings from low behind the hip, out to the side, and meets the other one half way.
BUMP_AT = (-0.455, -0.20, 1.20)
FIST_SIDE = dict(hand=(-1, -0.04, 0.05), knuckles=(0.0, -0.45, 1), elbow=(0.15, 0.75, -1))


def bump_arm(out=BUMP_AT):
    x, y, z = out
    return [
        (490, dict(reach=(-0.27, 0.02, 1.02), elbow=(-0.35, 1, -0.5), hand=(-0.55, -0.8, -0.15), knuckles=(0.2, -0.3, 1))),
        (500, dict(reach=(-0.30, 0.00, 1.04), elbow=(-0.25, 1, -0.6), hand=(-0.8, -0.6, 0.0), knuckles=(0.1, -0.4, 1))),
        (BUMP, dict(reach=out, **FIST_SIDE)),
        (BUMP + 4, dict(reach=(x + 0.030, y, z + 0.005))),      # the knock runs back up the arm
        (BUMP + 10, dict(reach=(x + 0.006, y, z))),
        (BUMP + 20, dict(reach=(x + 0.004, y, z - 0.002))),
        (BUMP + 34, dict(reach=(-0.36, -0.30, 1.14), elbow=(-0.6, 0.2, -1), hand=(-0.4, -0.9, 0.2), knuckles=(0.2, 0.1, 1))),
    ]


BUMP_BODY = {
    "hips": [(476, (0, 0, 0)), (494, (0.016, 0, -0.022)), (BUMP, (-0.034, 0, -0.012)), (BUMP + 5, (-0.024, 0, -0.020)), (BUMP + 22, (-0.028, 0, -0.014))],
    "hips_rot": [(476, (0, 0, -3)), (494, (0, 0, -11)), (BUMP - 2, (0, 0, -1)), (BUMP + 22, (0, 0, -3))],
    "spine": [(478, (0, 0, -2)), (497, (3, 0, -7)), (BUMP, (1, -3, 0)), (BUMP + 22, (1, -2, -1))],
    "chest": [(480, (0, 0, -3)), (499, (2, 2, -12)), (BUMP, (0, -5, 3)), (BUMP + 5, (0, -3, 0)), (BUMP + 22, (0, -4, 1))],
}
