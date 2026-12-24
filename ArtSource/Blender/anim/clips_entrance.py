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

SPLIT, BUMP, GUARD, CUT = 200, 536, 604, 654
WALK_END, DISTANCE, EASE_FROM = 192, 2.55, 0.75           # frames, metres on this rig, share of the walk at full pace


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
STEP = 38                                                  # frames from heel to heel: a stroll


def strides(first, every=STEP, reach=0.29):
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
    swing = min(31, nxt - steps[i][0] - 38)                # frames in the air
    lift = nxt - swing
    if f < lift:
        peel = ease(f, lift - 13, lift)                    # the heel comes up over the ball of the foot
        return ahead + 0.035 * peel, 0.075 * peel, 14 * (1 - ease(landed, 0, 7)) - 30 * peel
    x = (f - lift) / swing
    heel = 14 if nxt < WALK_END - 20 else 0                 # the last step is set down flat beside the other foot
    x2 = x * x * (3 - 2 * x)
    y = place + 0.035 + (goal - place - 0.035) * x2 - walked(f)
    return y, 0.075 * (1 - x) ** 1.5 + 0.075 * math.sin(math.pi * x) * (1 - 0.35 * x) + 0.02 * x * (1 - x), -30 * (1 - x) ** 2 + heel * x * x


def walk(steps, f, swagger):
    """Hips, trunk, legs and swinging arms of the walk at frame f, as offsets that fade out when the walk stops.

    The movement starts at the hips and runs up the body: every part does it a little later and in its own measure."""
    on = 1 - ease(f, WALK_END - 40, WALK_END + 14)
    (ly, lz, lp), (ry, rz, rp) = foot(steps["L"], f), foot(steps["R"], f)
    phase = math.pi * (f - steps["L"][0][0]) / STEP        # 0 when the left heel lands, pi when the right one does
    on_l = on * (1 + 0.10 * math.sin(f / 41.0 + 1.0))      # no two steps are the same size
    s, c = math.sin(phase), math.cos(phase)

    def late(by, wave=math.cos):
        return wave(phase - by) * on_l
    knock = math.cos(2 * phase - 1.5) * on                 # the step arriving in the shoulders
    arms = {}
    for side, sign, size in (("L", 1, 1.0), ("R", -1, 0.86)):
        swing = sign * late(0.55) * 0.195 * size * (1 + 0.17 * swagger)  # each arm goes with the other leg; + is backwards
        ahead, behind = max(-swing, 0.0), max(swing, 0.0)
        arms[side] = dict(
            # The forearm folds on the way forward and in across the body, and hangs long on the way back.
            reach=(-0.22 * ahead * sign + 0.06 * behind * sign, swing + 0.02 * behind, 1.05 * ahead * ahead / 0.135 + 0.22 * behind - 0.004 * knock),
            hand=sign * late(1.15) * 0.24 * size,           # the hand is dragged along behind the wrist
            shrug=(0, sign * (0.9 * knock - 0.8 * late(0.5, math.sin) * sign), -2.5 * late(0.5) * (1 + 0.5 * swagger)))
    return dict(
        # The weight goes over the standing foot; the free hip drops a little; the body is lowest just after the heel lands.
        hips=(0.027 * s * on * (1 + 0.7 * swagger), -0.006 * math.sin(2 * phase) * on, (-0.030 - 0.017 * math.cos(2 * phase - 0.5)) * on - 0.018),
        hips_rot=(0.8 * math.cos(2 * phase - 0.9) * on, 3.4 * s * on_l * (1 + swagger * 0.5), -5.5 * c * on_l),
        spine=(0.0, -1.6 * late(0.25, math.sin), 2.6 * late(0.3)),
        chest=(0.9 * math.cos(2 * phase - 1.6) * on, -2.2 * late(0.45, math.sin) * (1 + swagger), (5.0 + 3.0 * swagger) * late(0.5)),
        upperchest=(0.0, -1.0 * late(0.7, math.sin), (3.0 + 2.0 * swagger) * late(0.75)),
        arms=arms, legs=((ly, lz, lp), (ry, rz, rp)))


# ---------------------------------------------------------------- putting a fighter together
CONTROLS = {                                                 # value of a control no track names
    "hips": (0, 0, 0), "hips_rot": (0, 0, 0), "spine": (0, 0, 0), "chest": (0, 0, 0), "upperchest": (0, 0, 0),
    "neck": (0, 0, 0), "head": (0, 0, 0), "fist_L": 0.45, "fist_R": 0.45,
}
SIDE_L = dict(reach=(0.265, -0.015, 0.870), elbow=(0.25, 1, -0.1), hand=(0.06, -0.12, -1), knuckles=(-0.25, -1, 0.1), shrug=(0, 3, -2))
SIDE_R = dict(reach=(-0.265, -0.015, 0.870), elbow=(-0.25, 1, -0.1), hand=(-0.06, -0.12, -1), knuckles=(0.25, -1, 0.1), shrug=(0, -3, 2))


def arm_track(side, keys):
    """Keys are (frame, dict); a key only names what changes, the rest carries on from the key before."""
    now, out = dict(SIDE_L if side == "L" else SIDE_R), {}
    for f, spec in keys:
        now = {**now, **spec}
        for k, v in now.items():
            out.setdefault(k, []).append((f, v))
    tracks = {k: curve(v) for k, v in out.items()}
    return lambda f: {k: at(f + OVERLAP.get(k, 0)) for k, at in tracks.items()}


# How many frames a part is ahead of the wrists' and chest's own keys: the hips start, the elbow lifts the arm, and the hand and
# the head come last.
OVERLAP = {"hips": 3, "hips_rot": 3, "spine": 2, "neck": -1, "head": -3, "elbow": 3, "hand": -3, "knuckles": -3}


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


# ---------------------------------------------------------------- hands that ride on another part
TRUNK = (("hips_rot", (0, 0, 0.87)), ("spine", (0, 0, 0.98)), ("chest", (0, 0, 1.10)), ("upperchest", (0, 0, 1.24)),
         ("neck", (0, -0.005, 1.44)), ("head", (0, -0.02, 1.55)))


def trunk(p, upto):
    """(rotation, place) of a joint of the trunk in pose p, and its place when the fighter stands upright."""
    turn, place, last = None, Vector(TRUNK[0][1]) + Vector(p["hips"]), Vector(TRUNK[0][1])
    for control, joint in TRUNK:
        if turn is not None:
            place = place + turn @ (Vector(joint) - last)
        turn = _rot(p[control]) if turn is None else _rot(p[control]) @ turn
        last = Vector(joint)
        if control == upto:
            break
    return turn, place, last


def on_head(p, arm, share):
    """An arm spec given for an upright head, carried along with the head of pose p. A hand in the hair stays there when it nods."""
    if share <= 0:
        return arm
    turn, place, last = trunk(p, "head")
    out = dict(arm)
    out["reach"] = tuple(Vector(arm["reach"]).lerp(place + turn @ (Vector(arm["reach"]) - last), share))
    for k in ("hand", "knuckles"):
        out[k] = tuple(Vector(arm[k]).normalized().lerp((turn @ Vector(arm[k])).normalized(), share))
    return out


def on_chest(p, still, arm):
    """The hands hang from the shoulders: what breath, weight and stride add to the chest (still is the pose without them)
    moves both hands along, so that they never freeze in the air and two hands that touch stay together."""
    turn, place, _ = trunk(p, "upperchest")
    turn0, place0, _ = trunk(still, "upperchest")
    return {**arm, "reach": tuple(place + turn @ turn0.inverted() @ (Vector(arm["reach"]) - place0))}


def breath_at(f):
    """-1 empty to 1 full, one breath every 3.2 s: in over the first 40 percent, a slow way out and a short rest at the bottom."""
    x = (f / 192.0 + 0.15) % 1.0
    return -math.cos(math.pi * x / 0.4) if x < 0.4 else math.cos(math.pi * min((x - 0.4) / 0.5, 1.0))


def entrance(first, swagger, tracks, arms, breath=1.0, sway=0.016):
    """{frame: pose} on the shared clock."""
    steps = strides(first)
    curves = {k: curve(v) for k, v in tracks.items()}
    hands = {s: arm_track(s, k) for s, k in arms.items()}

    def at(f):
        w = walk(steps, f, swagger)
        p = {k: curves[k](f + OVERLAP.get(k, 0)) if k in curves else v for k, v in CONTROLS.items()}
        still = dict(p)
        # The layer that keeps them alive, over walk and gestures alike. A breath lifts the chest and the shoulders and rocks the
        # head back a little; standing, the weight wanders from foot to foot; and no part is ever quite still. It calms down for
        # the fists to meet.
        calm = 1 - 0.8 * ease(f, BUMP - 26, BUMP - 6) * (1 - ease(f, BUMP + 6, BUMP + 24))
        life = calm * (1 - ease(f, GUARD - 40, GUARD))
        idle = ease(f, WALK_END - 30, WALK_END + 40) * life
        b = breath_at(f) * breath * life * (0.6 + 0.4 * idle)
        drift = (math.sin(2 * math.pi * f / 270 + 0.6) + 0.45 * math.sin(2 * math.pi * f / 163 + 2.0)) * idle

        def small(size, a, c, k):
            return size * life * (0.6 * math.sin(f / a + k) + 0.4 * math.sin(f / c + 2 * k))
        for c in ("hips", "hips_rot", "spine", "chest", "upperchest"):
            if c in w:
                p[c] = add(p[c], w[c])
        p["hips"] = add(p["hips"], (sway * drift, 0.005 * math.sin(f / 57.0) * idle, 0.0025 * b - 0.004 * abs(drift)))
        p["hips_rot"] = add(p["hips_rot"], (0, 1.5 * drift, 1.2 * math.sin(f / 49.0 + 1) * idle))
        p["spine"] = add(p["spine"], (-0.7 * b + small(0.5, 17.0, 29.0, 1), -0.9 * drift, small(0.7, 21.0, 34.0, 2)))
        p["chest"] = add(p["chest"], (-1.9 * b, -0.9 * drift + small(0.5, 19.0, 31.0, 3), small(0.8, 25.0, 39.0, 4)))
        p["upperchest"] = add(p["upperchest"], (-1.6 * b, 0, 0))
        # The neck takes back most of what the trunk does: the eyes stay on what they look at.
        lean = [sum(p[c][i] - still[c][i] for c in ("hips_rot", "spine", "chest", "upperchest")) for i in range(3)]
        p["neck"] = add(p["neck"], (-0.40 * lean[0], -0.40 * lean[1], -0.40 * lean[2]))
        p["head"] = add(p["head"], (-0.25 * lean[0] + small(0.9, 23.0, 37.0, 5), -0.25 * lean[1] + small(0.9, 31.0, 47.0, 6), -0.30 * lean[2] + small(1.4, 27.0, 43.0, 7)))
        for s, sign in (("L", 1), ("R", -1)):
            a = on_chest(p, still, hands[s](f))
            free = curves["swing_" + s](f) if "swing_" + s in curves else 1.0
            arm = w["arms"][s]
            a["reach"] = add(a["reach"], tuple(free * v for v in arm["reach"]))
            if "meet" in curves:                             # both hands go half the way that is missing between them
                a["reach"] = add(a["reach"], tuple(-0.5 * sign * m for m in curves["meet"](f)))
            a["hand"] = add(a["hand"], (0, free * arm["hand"], 0))
            a["shrug"] = add(a["shrug"], add(tuple(free * v for v in arm["shrug"]), (0, -2.2 * sign * b, 0)))
            p["arm_" + s] = on_head(p, a, curves["ride_" + s](f)) if "ride_" + s in curves else a
            if p["fist_" + s] < 0.95:
                p["fist_" + s] += small(0.05, 22.0, 35.0, 8 + sign)
            ahead, up, pitch = w["legs"][0 if s == "L" else 1]
            wide = 0.012 * sign * ease(f, WALK_END - 30, WALK_END)
            p["leg_" + s] = dict(ankle=(wide - 0.055 * sign * (1 - ease(f, WALK_END - 40, WALK_END)), -ahead, up),
                                 pole=(0.12 * sign, -1, 0.05), foot=(0.16 * sign, -1.0), pitch=pitch)
        p["balance"] = 0.0
        return p

    def to_guard(f):
        """The step into the guard: the lead foot steps out in front, then the rear foot slides back and turns out."""
        p = at(f)
        k = {"hips": ease(f, 558, 590), "legL": ease(f, 560, 580), "legR": ease(f, 576, 596),
             "chest": ease(f, 562, 594), "head": ease(f, 554, 580), "arm_L": ease(f, 564, 596), "arm_R": ease(f, 566, 601)}
        out = {}
        for c in set(p) | set(STANCE):
            if c.startswith("fist"):
                t = ease(f, 560, 580)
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
        for leg, a, b in (("leg_L", 560, 580), ("leg_R", 576, 596)):
            x = min(max((f - a) / (b - a), 0.0), 1.0)
            ax, ay, az = out[leg]["ankle"]
            out[leg]["ankle"] = (ax, ay, az + 0.055 * math.sin(math.pi * x))
        # Lands a little deep, comes back up and bounces once.
        dip = 0.030 * math.sin(math.pi * ease(f, 580, 608)) + 0.012 * math.sin(math.pi * ease(f, 614, CUT))
        out["hips"] = add(out["hips"], (0, 0, -dip))
        for s in "LR":
            out["arm_" + s]["reach"] = add(out["arm_" + s]["reach"], (0, 0, -0.9 * dip))
        # Breathes in the guard too, and is back on the plain stance when the fight takes over.
        b = breath_at(f) * ease(f, GUARD - 14, GUARD + 8) * (1 - ease(f, CUT - 14, CUT))
        out["chest"] = add(out["chest"], (-1.6 * b, 0, 0))
        out["upperchest"] = add(out["upperchest"], (-1.2 * b, 0, 0))
        out["neck"] = add(out["neck"], (1.8 * b, 0, 0))
        for s, sign in (("L", 1), ("R", -1)):
            arm = out["arm_" + s]
            arm["reach"] = add(arm["reach"], (0, 0.004 * b, 0.007 * b))
            arm["shrug"] = add(arm.get("shrug", (0, 0, 0)), (0, -1.8 * sign * b, 0))
        out["balance"] = 0.0
        return out

    def pose(f):
        return to_guard(f) if f >= 552 else at(f)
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
BUMP_AT = (-0.416, -0.20, 1.20)
FIST_SIDE = dict(hand=(-1, -0.04, 0.05), knuckles=(0.0, -0.45, 1), elbow=(0.15, 0.75, -1))


def bump_arm(out=BUMP_AT):
    x, y, z = out
    return [
        (514, dict(reach=(-0.27, 0.02, 1.02), elbow=(-0.35, 1, -0.5), hand=(-0.55, -0.8, -0.15), knuckles=(0.2, -0.3, 1))),
        (524, dict(reach=(-0.30, 0.00, 1.04), elbow=(-0.25, 1, -0.6), hand=(-0.8, -0.6, 0.0), knuckles=(0.1, -0.4, 1))),
        (BUMP, dict(reach=out, **FIST_SIDE)),
        (BUMP + 4, dict(reach=(x + 0.030, y, z + 0.005))),      # the knock runs back up the arm
        (BUMP + 10, dict(reach=(x + 0.006, y, z))),
        (BUMP + 20, dict(reach=(x + 0.004, y, z - 0.002))),
        (BUMP + 34, dict(reach=(-0.36, -0.30, 1.14), elbow=(-0.6, 0.2, -1), hand=(-0.4, -0.9, 0.2), knuckles=(0.2, 0.1, 1))),
    ]


BUMP_BODY = {
    "hips": [(500, (0, 0, 0)), (518, (0.016, 0, -0.022)), (BUMP, (-0.034, 0, -0.012)), (BUMP + 5, (-0.024, 0, -0.020)), (BUMP + 22, (-0.028, 0, -0.014))],
    "hips_rot": [(500, (0, 0, -3)), (518, (0, 0, -11)), (BUMP - 2, (0, 0, -1)), (BUMP + 22, (0, 0, -3))],
    "spine": [(502, (0, 0, -2)), (521, (3, 0, -7)), (BUMP, (1, -3, 0)), (BUMP + 22, (1, -2, -1))],
    "chest": [(504, (0, 0, -3)), (523, (2, 2, -12)), (BUMP, (0, -5, 3)), (BUMP + 5, (0, -3, 0)), (BUMP + 22, (0, -4, 1))],
}
