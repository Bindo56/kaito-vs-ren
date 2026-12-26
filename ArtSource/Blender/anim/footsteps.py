"""Feet that step instead of sliding. A foot is on the floor or in the air, never both: while it is down one point of it, the
ball or the heel, stays exactly where it is, however the heel lifts, the foot turns or the body moves over it. In between it is
lifted, carried through the air and set down on its next spot. The same goes for a hand that props the body up. The poses give
the body; this gives what it stands on."""
import math

BALL, HEEL = (0.148, -0.065), (-0.05, -0.09)  # joint of the toes and back of the heel from the ankle, in a flat foot: ahead, up


def _smooth(t):
    return t * t * (3 - 2 * t)


def _mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def _from_ankle(foot, pitch, point):
    """Where a point of the foot is from the ankle."""
    n = math.hypot(*foot)
    c, s = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    ahead, up = c * point[0] - s * point[1], s * point[0] + c * point[1]
    return foot[0] / n * ahead, foot[1] / n * ahead, up


def tipped(leg, pitch, toe=1.0, foot=None):
    """The leg with its heel raised or lowered to this pitch, and the foot turned, about the ball of the foot, which stays."""
    was, foot = _from_ankle(leg["foot"], leg.get("pitch", 0.0), BALL), foot or leg["foot"]
    now = _from_ankle(foot, pitch, BALL)
    return {**leg, "ankle": tuple(a + b - c for a, b, c in zip(leg["ankle"], was, now)), "foot": foot, "pitch": pitch, "toe": toe}


def flat(leg, **over):
    """The leg with its whole foot on the floor."""
    return {**leg, "ankle": tuple(leg["ankle"][:2]) + (0.0,), "pitch": 0.0, "toe": 0.0, **over}


def _set(leg):
    """(ankle, heading of length 1, pitch, toe) of a leg."""
    n = math.hypot(*leg["foot"])
    return leg["ankle"], (leg["foot"][0] / n, leg["foot"][1] / n), leg.get("pitch", 0.0), leg.get("toe", 0.0)


def down(start, end, leg, to=None, point=BALL):
    """On the floor from start to end, turning and tipping from the way it stands in `leg` to the way it stands in `to`.
    Only the spot of `leg` counts."""
    return start, end, _set(leg), _set(to or leg), point


def _standing(stand, f):
    start, end, (ankle, foot, pitch, toe), (_, foot1, pitch1, toe1), point = stand
    t = _smooth((f - start) / (end - start)) if end > start else 1.0
    at = tuple(a + b for a, b in zip(ankle, _from_ankle(foot, pitch, point)))
    foot, pitch, toe = _mix(foot, foot1, t), pitch + (pitch1 - pitch) * t, toe + (toe1 - toe) * t
    return tuple(a - b for a, b in zip(at, _from_ankle(foot, pitch, point))), foot, pitch, toe


def steps(keys, leg, stands, lift=0.07):
    """`keys` with the foot of `leg` on the floor for every one of `stands`, and in the air between them. A stand that begins
    on the frame another ends goes on from there without a step. `lift` is how high it goes, in metres, or one height per step."""
    fixed = []
    for stand in stands:
        if fixed and stand[0] == fixed[-1][1]:
            before = _standing(fixed[-1], stand[0])
            stand = (stand[0], stand[1], before, stand[3], stand[4])
        fixed.append(stand)
    lifts, out = {}, []
    for a, b in zip(fixed, fixed[1:]):
        if b[0] > a[1]:
            lifts[a[1]] = lift[min(len(lifts), len(lift) - 1)] if isinstance(lift, tuple) else lift
    for f, pose in keys:
        now = next((s for s in fixed if s[0] <= f <= s[1]), None)
        if now is not None:
            ankle, foot, pitch, toe = _standing(now, f)
        else:
            a = max((s for s in fixed if s[1] < f), key=lambda s: s[1], default=None)
            b = min((s for s in fixed if s[0] > f), key=lambda s: s[0], default=None)
            if a is None or b is None:
                out.append((f, pose))
                continue
            t = (f - a[1]) / (b[0] - a[1])
            (p, foot, pitch, toe), (p1, foot1, pitch1, toe1) = _standing(a, a[1]), _standing(b, b[0])
            s = t ** 3 * (6 * t * t - 15 * t + 10)
            # level early and tipped late, with the toes up meanwhile, so that they do not hang down to the floor
            turn = _smooth(min(t * 1.6, 1.0) if abs(pitch1) < abs(pitch) else max(t * 1.6 - 0.6, 0.0))
            x, y, z = _mix(p, p1, s)
            ankle, foot = (x, y, z + lifts[a[1]] * math.sin(math.pi * t) ** 0.8), _mix(foot, foot1, s)
            pitch, toe = pitch + (pitch1 - pitch) * turn, max(toe * (1.0 - t), toe1 * min(2.5 * t, 1.0))
        out.append((f, {**pose, leg: {**pose[leg], "ankle": ankle, "foot": foot, "pitch": pitch, "toe": toe}}))
    return out


FINGERS = 0.15  # from the wrist to where the fingers press on the floor


def _unit(v):
    n = math.sqrt(sum(x * x for x in v))
    return tuple(x / n for x in v)


def hand_down(keys, arm, start, tips, end, spot, up=None, away=7, lift=0.05):
    """
    A palm that carries weight stays where `spot` has it from start on. From tips to end the wrist comes up over the fingers,
    which stay, until the hand points along `up`; then it leaves the floor, and `away` frames later it is where the poses want it.
    """
    side, first = arm[-1], _unit(spot["hand"])
    last = _unit(up) if up else first
    grip = {"fist_" + side: 0.1, "claw_mix_" + side: 1.0}

    def held(f):
        t = _smooth(min(max((f - tips) / (end - tips), 0.0), 1.0)) if up else 0.0
        way = _unit(_mix(first, last, t))
        return tuple(w + FINGERS * (a - b) for w, a, b in zip(spot["reach"], first, way)), way

    out = []
    for f, pose in keys:
        if start <= f <= end:
            reach, way = held(f)
            pose = {**pose, arm: {**pose[arm], "reach": reach, "hand": way, "knuckles": spot["knuckles"]}, **grip}
        elif end < f < end + away:
            t = (f - end) / away
            s, (reach, way) = _smooth(t), held(end)
            mine = pose[arm]
            x, y, z = _mix(reach, mine["reach"], s)
            pose = {**pose, arm: {**mine, "reach": (x, y, z + lift * math.sin(math.pi * t)), "hand": _mix(way, _unit(mine["hand"]), s),
                                  "knuckles": _mix(_unit(spot["knuckles"]), _unit(mine["knuckles"]), s)},
                    **{k: v + (pose.get(k, 0.0) - v) * s for k, v in grip.items()}}
        out.append((f, pose))
    return out
