"""Posing helpers for the shared fighter rig (Unity-Humanoid bone names, A-pose rest, faces -Y, +X = left).

A pose is a dict of armature-space controls, so a key reads like a description of the body:
  hips      : (dx, dy, dz) metres from rest, and hips_rot (rx, ry, rz) degrees about armature axes
  spine/chest/upperchest/neck/head : (rx, ry, rz) degrees, added on top of the parent's rotation
                                     (+rx leans forward, -rz turns the left shoulder toward the opponent)
  arm_L / arm_R : dict(upper=dir, lower=dir, hand=dir, twist=deg, shrug=(rx,ry,rz))  aim directions, armature space,
                  or reach=(x,y,z) wrist point in armature space + elbow=pole dir (two-bone IK; hand/twist still apply)
                  knuckles=dir: little-to-index knuckle line, the way the thumb side faces; the forearm roll is solved to match it (replaces twist)
  leg_L / leg_R : dict(ankle=(dx,dy,dz) from rest ankle, pole=dir, foot=(hx,hy) heading, pitch=deg)  two-bone IK
                  toe=0..1 : how far the toes stay flat on the floor under a raised heel, instead of following the foot
                  hand is where the knuckles point. The wrist only follows it as far as FIST_BEND allows, so that a fist
                  always sits straight behind its knuckles; an open hand may bend further.
  fist_L / fist_R : 0 = open hand (rest), 1 = closed fist (default 1), see FIST and LOOSE.
  claw_L / claw_R : (proximal, intermediate, distal) curl in radians for the four fingers, replacing fist (thumb
                    keeps the plain curl, and the wrist bends freely to `hand`); spread_L / spread_R : degrees the fingers fan apart at the knuckles.
Every control is optional; missing bones keep the rotation they inherit from their parent.
"""
import math
from mathutils import Matrix, Quaternion, Vector, Euler

SPINE = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "Head"]
FINGERS = ("Thumb", "Index", "Middle", "Ring", "Little")
# full-fist curl per segment, radians about the bone's local X (the rig rolls finger bones so +X curls to the palm)
CURL = {"Proximal": 1.2, "Intermediate": 1.4, "Distal": 1.0}
THUMB_SCALE = 0.6
# Two hands, right side: rotation (w, x, y, z) of every finger bone from rest. The left is the mirror image (y and z negated).
# FIST is closed: every joint folded, the fingertips on the palm, the thumb across the index and middle fingers.
# LOOSE is a hand that is only partly closed; fist amounts up to FIRM_FROM are a share of it, and from there it tightens into FIST.
FIST = {
    "ThumbProximal": (0.9257, -0.0185, 0.0702, 0.3714), "ThumbIntermediate": (0.9874, 0.0054, 0.0818, 0.1357), "ThumbDistal": (0.9374, 0.0269, 0.0819, 0.3375),
    "IndexProximal": (0.7346, 0.6279, -0.1377, 0.2173), "IndexIntermediate": (0.5370, 0.8291, -0.0320, 0.1521), "IndexDistal": (0.7585, 0.6407, -0.0382, 0.1130),
    "MiddleProximal": (0.7413, 0.6447, -0.1157, 0.1465), "MiddleIntermediate": (0.5626, 0.7927, -0.0812, 0.2202), "MiddleDistal": (0.7641, 0.6173, -0.0955, 0.1610),
    "RingProximal": (0.7387, 0.6466, -0.0555, 0.1821), "RingIntermediate": (0.5682, 0.7674, -0.0991, 0.2802), "RingDistal": (0.7676, 0.5961, -0.1166, 0.2048),
    "LittleProximal": (0.7232, 0.6839, 0.0194, 0.0942), "LittleIntermediate": (0.5738, 0.7213, -0.1139, 0.3709), "LittleDistal": (0.7710, 0.5596, -0.1340, 0.2727),
}
FIRM_FROM = 0.6
LOOSE = {
    "ThumbProximal": (0.9825, 0.0490, -0.0325, 0.1767), "ThumbIntermediate": (0.9346, 0.0230, 0.0787, 0.3462), "ThumbDistal": (0.8932, 0.0337, 0.0768, 0.4417),
    "IndexProximal": (0.6222, 0.7060, -0.1561, 0.3003), "IndexIntermediate": (0.7189, 0.6834, -0.0372, 0.1218), "IndexDistal": (0.7834, 0.6110, -0.0388, 0.1070),
    "MiddleProximal": (0.6649, 0.7177, -0.1129, 0.1734), "MiddleIntermediate": (0.7253, 0.6593, -0.0930, 0.1749), "MiddleDistal": (0.7885, 0.5881, -0.0970, 0.1515),
    "RingProximal": (0.6618, 0.7175, -0.0484, 0.2116), "RingIntermediate": (0.7292, 0.6370, -0.1135, 0.2225), "RingDistal": (0.7917, 0.5676, -0.1184, 0.1927),
    "LittleProximal": (0.6422, 0.7610, 0.0416, 0.0823), "LittleIntermediate": (0.7332, 0.5983, -0.1305, 0.2957), "LittleDistal": (0.7948, 0.5328, -0.1361, 0.2568),
}
# Furthest the knuckles may point away from the line of the forearm, degrees: a closed fist, and what an open hand adds.
# A hand on its way to a fist (from FIRM_FROM) already keeps its wrist as straight as one.
FIST_BEND, OPEN_BEND = 8.0, 45.0
# Forearm roll over a clip (Poser._rolls): degrees either way the forearm turns freely, how strongly a frame holds on to the roll it
# asks for, the same for a pose that names no knuckle line, and how strongly neighbouring frames hold together.
ROLL_LIMIT, ROLL_SCALE, LOOSE_PULL, ROLL_STIFF = 110, 6500.0, 0.3, 4.0
# Upper arm roll over a clip: it turns so that the elbow bends about its own hinge, fully from this many degrees of bend; how strongly.
HINGE_FROM, HINGE_FULL, HINGE_PULL = 8.0, 33.0, 0.5
# The collarbone goes with a raised arm: past the first degrees away from rest it takes this share of the turn, up to a limit.
COLLAR_FREE, COLLAR_SHARE, COLLAR_LIMIT = 25.0, 0.35, 28.0
POSE_KEY = {"Spine": "spine", "Chest": "chest", "UpperChest": "upperchest", "Neck": "neck", "Head": "head"}


def _rot(deg):
    return Euler([math.radians(a) for a in deg], 'XYZ').to_matrix()


def _wrap(deg):
    return (deg + 180.0) % 360.0 - 180.0


def _within(line, want, limit):
    """`want`, turned towards `line` until it is no more than `limit` degrees off it."""
    if math.degrees(line.angle(want)) <= limit:
        return want
    axis = line.cross(want)
    return Quaternion(axis, math.radians(limit)) @ line if axis.length > 1e-4 else line


def _about(axis, a, b):
    """Signed angle in degrees from a to b, seen along the axis."""
    a, b = a - axis * a.dot(axis), b - axis * b.dot(axis)
    return math.degrees(math.atan2(a.cross(b).dot(axis), a.dot(b)))


def _aim(r_inherited, target, twist=0.0):
    """Rotate r_inherited (3x3, bone Y = length axis) so its Y axis points at target, then twist about it."""
    t = Vector(target).normalized()
    y = r_inherited.col[1].normalized()
    r = y.rotation_difference(t).to_matrix() @ r_inherited
    if twist:
        r = Quaternion(t, math.radians(twist)).to_matrix() @ r
    return r


def _give(d, length):
    """A limp arm never locks straight: from 86 % of its length on it gives way more and more, and about 25 degrees stay in the elbow."""
    near, far = 0.86 * length, 0.975 * length
    return d if d <= near else near + (far - near) * (1.0 - math.exp(-(d - near) / (far - near)))


class Poser:
    def __init__(self, rig):
        self.rig = rig
        self.bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.copy() for b in self.bones}
        self.keyed = {}  # last rotation keyed for each bone, and in which action

    def _inherit(self, name, posed):
        """Armature-space matrix a bone would have with an identity basis, given its parent's posed matrix."""
        b = self.bones[name]
        if b.parent is None:
            return self.rest[name].copy()
        p = b.parent.name
        return posed[p] @ self.rest[p].inverted() @ self.rest[name]

    @staticmethod
    def _with_rot(m, r3):
        out = r3.to_4x4()
        out.translation = m.translation
        return out

    def _hand(self, s, posed, spec, hd, limit):
        """Hand rotation for a posed forearm: knuckles along `hd`, but no more than `limit` degrees off the forearm's line.
        Without a limit the hand bone itself is aimed (palms and claws)."""
        h = self._inherit(f"{s}Hand", posed).to_3x3()
        if limit is None:
            return _aim(h, hd)
        rest_h = self.rest[f"{s}Hand"]
        knuckles = rest_h.to_3x3().inverted() @ (self.rest[f"{s}MiddleProximal"].translation - rest_h.translation)
        want = _within(Vector(spec["lower"]).normalized(), Vector(hd).normalized(), limit)
        return (h @ knuckles).rotation_difference(want).to_matrix() @ h

    def _knuckle_line(self, s, hd, thumb):
        """Direction from the wrist to the middle knuckle of a hand whose bone points along `hd`, thumb side towards `thumb`."""
        def frame(y, t):
            t = (t - y * t.dot(y)).normalized()
            return y, t, y.cross(t)
        rest = {n: self.rest[f"{s}{n}"].translation for n in ("Hand", "MiddleProximal", "IndexProximal", "LittleProximal")}
        if thumb is None or Vector(thumb).cross(hd).length < 0.1:
            return hd
        line = (rest["MiddleProximal"] - rest["Hand"]).normalized()
        own = frame(self.rest[f"{s}Hand"].to_3x3().col[1].normalized(), rest["IndexProximal"] - rest["LittleProximal"])
        return sum((a * line.dot(b) for a, b in zip(frame(hd, Vector(thumb)), own)), Vector((0.0, 0.0, 0.0)))

    def _forearm_roll(self, s, posed, spec, knuckles, limit):
        """Forearm roll (deg, within the anatomical +-120) that turns the little-to-index knuckle line toward `knuckles`."""
        rest_h = self.rest[f"{s}Hand"]
        line = rest_h.to_3x3().inverted() @ (self.rest[f"{s}IndexProximal"].translation
                                             - self.rest[f"{s}LittleProximal"].translation)
        target = knuckles.normalized()
        lo0 = self._inherit(f"{s}LowerArm", posed)
        hd = spec.get("hand", spec.get("lower"))
        best = (-2.0, 0.0)
        for tw in range(-120, 121, 2):
            trial = dict(posed); trial[f"{s}LowerArm"] = self._with_rot(lo0, _aim(lo0.to_3x3(), spec["lower"], tw))
            score = (self._hand(s, trial, spec, hd, limit) @ line).normalized().dot(target)
            if score > best[0]:
                best = (score, tw)
        return best[1]

    def _wanted_roll(self, side, pose):
        """(forearm direction, thumb side at no roll, roll the pose asks for in degrees, how much it matters from 0 to 1)."""
        arm = f"arm_{side[0]}"
        spec = pose.get(arm, {})

        def rolled(tw):
            m = self._solve({**pose, arm: {**spec, "roll": tw}})
            line = (m[f"{side}IndexProximal"].translation - m[f"{side}LittleProximal"].translation).normalized()
            return (m[f"{side}Hand"].translation - m[f"{side}LowerArm"].translation).normalized(), line

        fore, line = rolled(0.0)
        if spec.get("knuckles") is None:
            return fore, line, spec.get("twist", 0.0), LOOSE_PULL
        target = Vector(self._turned(pose)[arm]["knuckles"]).normalized()
        cos_part = sin_part = 0.0
        for tw in (0.0, 120.0, 240.0):  # the thumb side goes round with the roll, so three samples give the whole circle
            score = (line if tw == 0.0 else rolled(tw)[1]).dot(target)
            cos_part += score * math.cos(math.radians(tw)) * 2 / 3
            sin_part += score * math.sin(math.radians(tw)) * 2 / 3
        return fore, line, math.degrees(math.atan2(sin_part, cos_part)), math.hypot(cos_part, sin_part)

    def _wanted_hinge(self, side, pose):
        """The same for the upper arm: (its direction, the hinge of the elbow at no roll, roll that puts the hinge square to
        the bend, how much it matters). A straight arm has no bend to be square to."""
        arm = f"arm_{side[0]}"
        m = self._solve({**pose, arm: {**pose.get(arm, {}), "spin": 0.0, "roll": 0.0}})
        shoulder, elbow, wrist = (m[side + b].translation for b in ("UpperArm", "LowerArm", "Hand"))
        upper, fore = (elbow - shoulder).normalized(), (wrist - elbow).normalized()
        hinge = m[f"{side}UpperArm"].to_3x3() @ self._hinge(side)
        square, bend = upper.cross(fore), math.degrees(upper.angle(fore))
        if square.length < 1e-3:
            return upper, hinge, 0.0, 0.0
        matter = min(max((bend - HINGE_FROM) / (HINGE_FULL - HINGE_FROM), 0.0), 1.0)
        return upper, hinge, _about(upper, hinge, square), HINGE_PULL * matter

    def _hinge(self, side):
        """Axis the elbow bends about, in the upper arm's own space: the rest arm is a little bent."""
        shoulder, elbow, wrist = (self.rest[side + b].translation for b in ("UpperArm", "LowerArm", "Hand"))
        return self.rest[f"{side}UpperArm"].to_3x3().inverted() @ (elbow - shoulder).cross(wrist - elbow).normalized()

    def _rolls(self, keys):
        """The upper arm and forearm rolls of a whole clip, chosen together: each frame near the roll its pose asks for,
        without the arm ever flipping from one frame to the next. Strike frames ("firm") keep theirs.
        Seen from the body: an arm that kept still while the body spins under it would wind itself up."""
        out = [(f, dict(p)) for f, p in keys]
        frames = [f for f, _ in keys]
        for side in ("Left", "Right"):
            arm = f"arm_{side[0]}"
            for control, wanted_at in (("spin", self._wanted_hinge), ("roll", self._wanted_roll)):
                path = self._path(frames, [wanted_at(side, {**p, "turn": 0.0}) for _, p in out], [p.get("firm", 1.0) for _, p in keys])
                for (_, p), value in zip(out, path):
                    if arm in p:
                        p[arm] = {**p[arm], control: value}
        return out

    @staticmethod
    def _path(frames, wanted, firm):
        """Rolls in degrees, one per frame, from (direction, line at no roll, wanted roll, pull) per frame."""
        grid = list(range(-180, 180, 5))
        pull = [w[3] * k for w, k in zip(wanted, firm)]
        carry, stiff = [0.0], [0.0]  # what no roll at all already turns the line by since the frame before
        for fa, fb, a, b in zip(frames, frames[1:], wanted, wanted[1:]):
            carry.append(_about(b[0], a[0].rotation_difference(b[0]) @ a[1], b[1]))
            stiff.append(ROLL_STIFF / max(fb - fa, 1))

        def off(i, roll):
            past = max(abs(_wrap(roll)) - ROLL_LIMIT, 0.0)
            return pull[i] * ROLL_SCALE * (1.0 - math.cos(math.radians(roll - wanted[i][2]))) + past * past

        cost, back = [off(0, g) for g in grid], []
        for i in range(1, len(frames)):  # cheapest way through the frames
            turn = [stiff[i] * _wrap(5 * n + carry[i]) ** 2 for n in range(72)]
            came = [min(range(72), key=lambda j: cost[j] + turn[(g - j) % 72]) for g in range(72)]
            cost = [cost[j] + turn[(g - j) % 72] + off(i, grid[g]) for g, j in enumerate(came)]
            back.append(came)
        path = [min(range(72), key=cost.__getitem__)]
        for came in reversed(back):
            path.append(came[path[-1]])
        roll = [float(grid[j]) for j in reversed(path)]
        for _ in range(60):  # off the 5 degree grid
            for i in range(len(roll)):
                hold = pull[i] * ROLL_SCALE * math.radians(1.0)
                num, den = hold * math.sin(math.radians(roll[i] - wanted[i][2])), hold * math.radians(1.0) + 1e-6
                if i > 0:
                    num += 2 * stiff[i] * _wrap(roll[i] - roll[i - 1] + carry[i]); den += 2 * stiff[i]
                if i + 1 < len(roll):
                    num -= 2 * stiff[i + 1] * _wrap(roll[i + 1] - roll[i] + carry[i + 1]); den += 2 * stiff[i + 1]
                roll[i] -= num / den
        return roll

    def _raise_collar(self, s, posed, spec):
        """The collarbone rises and swings with the arm, so that a high punch lifts the whole shoulder."""
        arm = self._inherit(f"{s}UpperArm", posed)
        if "reach" in spec:
            to = Vector(spec["reach"]) - arm.translation
        elif spec.get("upper") is not None:
            to = Vector(spec["upper"])
        else:
            return
        rest, to = arm.to_3x3().col[1].normalized(), to.normalized()
        axis = rest.cross(to)
        if axis.length < 1e-3:
            return
        past = max(math.degrees(rest.angle(to)) - COLLAR_FREE, 0.0) * COLLAR_SHARE
        turn = COLLAR_LIMIT * math.tanh(past / COLLAR_LIMIT)
        m = posed[f"{s}Shoulder"]
        posed[f"{s}Shoulder"] = self._with_rot(m, Quaternion(axis.normalized(), math.radians(turn)).to_matrix() @ m.to_3x3())

    def solve(self, pose):
        """Returns {bone: armature-space pose matrix} for every bone in the rig.
        Balance: when a foot leaves the ground, the hips slide (feet stay planted) until the whole-body centre of
        mass sits over the planted foot. pose["balance"] scales it (1 = full, 0 = off, e.g. lying on the floor)."""
        return self._solve(self.balanced(pose))

    def balanced(self, pose):
        """The pose with its balance shift baked into the controls (and balance switched off)."""
        from balance import com, support_target
        weight = pose.get("balance", 1.0)
        m = self._solve(pose)
        if weight <= 0:
            return pose
        shift = Vector((0.0, 0.0))
        for _ in range(6):
            tgt, dist, feet = support_target(m, self.rest)
            if tgt is None or dist <= 0.005:
                break
            c = com(m)
            shift += tgt - Vector((c.x, c.y))
            m = self._solve(self._shifted(pose, shift))
        return {**self._shifted(pose, shift * min(weight, 1.0)), "balance": 0.0}

    def _shifted(self, pose, shift):
        """The pose with the hips slid by `shift` (xy). Fist targets and lifted feet ride along with the
        body, so a kick keeps its line to the target; only feet on the floor stay put."""
        hx, hy, hz = pose.get("hips", (0, 0, 0))
        out = {**pose, "hips": (hx + shift.x, hy + shift.y, hz)}
        for leg in ("leg_L", "leg_R"):
            spec = pose.get(leg)
            if spec and spec.get("ankle", (0, 0, 0))[2] > 0.03:
                x, y, z = spec["ankle"]
                out[leg] = {**spec, "ankle": (x + shift.x, y + shift.y, z)}
        for arm in ("arm_L", "arm_R"):
            spec = pose.get(arm)
            if spec and "reach" in spec:
                x, y, z = spec["reach"]
                out[arm] = {**spec, "reach": (x + shift.x, y + shift.y, z)}
        return out

    def _turned(self, pose):
        """pose["turn"] (deg) spins the whole body about the vertical axis through the hips: the hips yaw and every
        hand and foot target swings round with them, so a pose keyed facing forward can be shown at any angle (spins)."""
        deg = pose.get("turn", 0.0)
        if not deg:
            return pose
        rz = Matrix.Rotation(math.radians(deg), 3, 'Z')
        hx, hy, _ = pose.get("hips", (0, 0, 0))
        pivot = self.rest["Hips"].translation + Vector((hx, hy, 0.0))
        pivot.z = 0.0

        def point(p):
            return tuple(pivot + rz @ (Vector(p) - pivot))

        def direction(d):
            return tuple(rz @ Vector(d))

        out = dict(pose)
        for arm in ("arm_L", "arm_R"):
            spec = pose.get(arm)
            if not spec:
                continue
            spec = dict(spec)
            if "reach" in spec:
                spec["reach"] = point(spec["reach"])
            for k in ("elbow", "hand", "knuckles", "upper", "lower"):
                if k in spec:
                    spec[k] = direction(spec[k])
            out[arm] = spec
        for leg, side in (("leg_L", "Left"), ("leg_R", "Right")):
            spec = dict(pose.get(leg, {}))
            rest = self.rest[f"{side}Foot"].translation
            spec["ankle"] = tuple(Vector(point(rest + Vector(spec.get("ankle", (0, 0, 0))))) - rest)
            spec["pole"] = direction(spec.get("pole", (0, -1, 0)))
            rest_dir = self.rest[f"{side}Toes"].translation - rest
            fx, fy = spec.get("foot", (rest_dir.x, rest_dir.y))
            spec["foot"] = direction((fx, fy, 0.0))[:2]
            out[leg] = spec
        return out

    def _solve(self, pose):
        posed = {}
        turn = _rot((0, 0, pose.get("turn", 0.0)))
        pose = self._turned(pose)
        for n in SPINE:
            m = self._inherit(n, posed)
            if n == "Hips":
                m.translation = m.translation + Vector(pose.get("hips", (0, 0, 0)))
                m = self._with_rot(m, turn @ _rot(pose.get("hips_rot", (0, 0, 0))) @ m.to_3x3())
            else:
                m = self._with_rot(m, _rot(pose.get(POSE_KEY[n], (0, 0, 0))) @ m.to_3x3())
            posed[n] = m
        for s in ("Left", "Right"):
            spec = pose.get("arm_L" if s == "Left" else "arm_R", {})
            m = self._inherit(f"{s}Shoulder", posed)
            m = self._with_rot(m, _rot(spec.get("shrug", (0, 0, 0))) @ m.to_3x3())
            posed[f"{s}Shoulder"] = m
            self._raise_collar(s, posed, spec)
            claw = _claw_weight(pose, s[0])
            limit = FIST_BEND + OPEN_BEND * max(0.0, 1.0 - max(pose.get(f"fist_{s[0]}", 1.0), 0.0) / FIRM_FROM)
            if "reach" in spec:  # two-bone IK: put the wrist on a point, elbow toward the pole
                spec = dict(spec)
                up = self._inherit(f"{s}UpperArm", posed)
                sh = up.translation
                r_el = self.rest[f"{s}LowerArm"].translation
                l1 = (r_el - self.rest[f"{s}UpperArm"].translation).length
                l2 = (self.rest[f"{s}Hand"].translation - r_el).length
                pole = Vector(spec.get("elbow", (0, 0.3, -1))).normalized()
                # the knuckles go where a hand bent to `hand` would put them: what the wrist does not bend, the arm makes up
                fist = (1.0 - claw) * (self.rest[f"{s}MiddleProximal"].translation - self.rest[f"{s}Hand"].translation).length
                want, goal = Vector(spec["hand"]).normalized() if "hand" in spec else None, Vector(spec["reach"])
                bent = self._knuckle_line(s, want, spec.get("knuckles")) if want is not None else None
                for _ in range(1 if want is None or fist <= 0.0 else 6):
                    d_vec = goal - sh
                    d = min(_give(d_vec.length, l1 + l2) if spec.get("give") else d_vec.length, (l1 + l2) * 0.9995)
                    u = d_vec.normalized()
                    v = (pole - u * pole.dot(u)).normalized()
                    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
                    h = math.sqrt(max(l1 * l1 - x * x, 0.0))
                    elbow = sh + u * x + v * h
                    wrist = sh + u * d
                    if want is not None:
                        goal = Vector(spec["reach"]) + (bent - _within((wrist - elbow).normalized(), want, limit)) * fist
                spec["upper"] = tuple(elbow - sh)
                spec["lower"] = tuple(wrist - elbow)
            posed[f"{s}UpperArm"] = self._inherit(f"{s}UpperArm", posed)
            if spec.get("upper") is not None:
                m = posed[f"{s}UpperArm"]
                posed[f"{s}UpperArm"] = self._with_rot(m, _aim(m.to_3x3(), spec["upper"], spec.get("spin", 0.0)))
            lower, hd = spec.get("lower"), spec.get("hand", spec.get("lower"))
            lo, hand = self._inherit(f"{s}LowerArm", posed), None
            for lim, share in ((limit, 1.0), (None, claw)):  # a claw eases from the fist's wrist to a free one
                if share <= 0.0:
                    continue
                m = lo
                if lower is not None:
                    tw = spec.get("twist", 0.0)
                    if lim is not None and "roll" in spec:  # worked out for the whole clip, see _rolls
                        tw = spec["roll"]
                    elif spec.get("knuckles") is not None:  # the forearm rolls (the wrist cannot); solve it from the knuckle line
                        tw = self._forearm_roll(s, posed, spec, Vector(spec["knuckles"]), lim)
                    m = self._with_rot(lo, _aim(lo.to_3x3(), lower, tw))
                trial = {**posed, f"{s}LowerArm": m}
                h = self._inherit(f"{s}Hand", trial)
                if hd is not None:
                    tw = spec.get("twist", 0.0) if spec.get("knuckles") is None else 0.0
                    r = self._hand(s, trial, {**spec, "lower": lower or m.to_3x3().col[1]}, hd, lim)
                    h = self._with_rot(h, Quaternion(r.col[1], math.radians(tw)).to_matrix() @ r)
                if hand is not None and share < 1.0:
                    m = self._with_rot(m, forearm.to_quaternion().slerp(m.to_quaternion(), share).to_matrix())
                    h = self._with_rot(self._inherit(f"{s}Hand", {**posed, f"{s}LowerArm": m}),
                                       hand.to_quaternion().slerp(h.to_quaternion(), share).to_matrix())
                forearm, hand = m, h
            posed[f"{s}LowerArm"], posed[f"{s}Hand"] = forearm, hand
        for s in ("Left", "Right"):
            spec = pose.get("leg_L" if s == "Left" else "leg_R", {})
            up = self._inherit(f"{s}UpperLeg", posed)
            hip = up.translation
            rest_knee = self.rest[f"{s}LowerLeg"].translation
            rest_ankle = self.rest[f"{s}Foot"].translation
            l1 = (rest_knee - self.rest[f"{s}UpperLeg"].translation).length
            l2 = (rest_ankle - rest_knee).length
            ankle = rest_ankle + Vector(spec.get("ankle", (0, 0, 0)))
            d_vec = ankle - hip
            d = min(d_vec.length, (l1 + l2) * 0.9995)
            u = d_vec.normalized()
            pole = Vector(spec.get("pole", (0, -1, 0))).normalized()
            v = (pole - u * pole.dot(u)).normalized()
            x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
            h = math.sqrt(max(l1 * l1 - x * x, 0.0))
            knee = hip + u * x + v * h
            ankle = hip + u * d
            posed[f"{s}UpperLeg"] = self._with_rot(up, _aim(up.to_3x3(), knee - hip))
            lo = self._inherit(f"{s}LowerLeg", posed)
            posed[f"{s}LowerLeg"] = self._with_rot(lo, _aim(lo.to_3x3(), ankle - knee))
            ft = self._inherit(f"{s}Foot", posed)
            rest_dir = self.rest[f"{s}Toes"].translation - rest_ankle
            pitch = math.atan2(rest_dir.z, rest_dir.xy.length) + math.radians(spec.get("pitch", 0.0))
            hx, hy = spec.get("foot", (rest_dir.x, rest_dir.y))
            hv = Vector((hx, hy)).normalized()
            fdir = Vector((hv.x * math.cos(pitch), hv.y * math.cos(pitch), math.sin(pitch)))
            foot_rot = _aim(ft.to_3x3(), fdir)
            # On the floor the sole stays flat however far the shin leans; as the foot lifts it follows the shin again.
            flat = 1.0 - min(max(spec.get("ankle", (0, 0, 0))[2] / 0.10, 0.0), 1.0)
            if flat > 0:
                yaw = math.atan2(hv.y, hv.x) - math.atan2(rest_dir.y, rest_dir.x)
                side = Vector((-hv.y, hv.x, 0.0))
                level = (Quaternion(side, -math.radians(spec.get("pitch", 0.0))) @ Quaternion((0, 0, 1), yaw)
                         @ self.rest[f"{s}Foot"].to_quaternion())
                foot_rot = foot_rot.to_quaternion().slerp(level, flat).to_matrix()
            posed[f"{s}Foot"] = self._with_rot(ft, foot_rot)
            if spec.get("toe", 0.0) > 0:
                toes = self._inherit(f"{s}Toes", posed)
                yaw = math.atan2(hv.y, hv.x) - math.atan2(rest_dir.y, rest_dir.x)
                down = Quaternion((0, 0, 1), yaw) @ self.rest[f"{s}Toes"].to_quaternion()
                posed[f"{s}Toes"] = self._with_rot(toes, toes.to_quaternion().slerp(down, spec["toe"]).to_matrix())
        for b in self.bones:  # toes, physics chains: follow their parents
            if b.name not in posed:
                stack, cur = [], b
                while cur is not None and cur.name not in posed:
                    stack.append(cur.name); cur = cur.parent
                for n in reversed(stack):
                    posed[n] = self._inherit(n, posed)
        return posed

    @staticmethod
    def _curl(name, pose):
        """Rotation of a finger bone from rest: part of the way to the fist, or the claw's own curl."""
        parts = _finger_parts(name)
        if parts is None:
            return Quaternion()
        side, finger, seg = parts
        amount = pose.get(f"fist_{side[0]}", 1.0)

        def turned(table):
            w, x, y, z = table[finger + seg]
            return Quaternion((w, x, y, z) if side == "Right" else (w, x, -y, -z))

        firm = min(max((amount - FIRM_FROM) / (1.0 - FIRM_FROM), 0.0), 1.0)
        fist = Quaternion().slerp(turned(LOOSE), amount).slerp(turned(FIST), firm * firm * (3.0 - 2.0 * firm))
        claw = pose.get(f"claw_{side[0]}")
        if claw is None:
            return fist
        curl = (CURL[seg] * amount * THUMB_SCALE if finger == "Thumb"
                else claw[("Proximal", "Intermediate", "Distal").index(seg)])
        plain = Euler((curl, 0.0, Poser._spread(name, pose)), 'XYZ').to_quaternion()
        return fist.slerp(plain, _claw_weight(pose, side[0]))

    @staticmethod
    def _spread(name, pose):
        parts = _finger_parts(name)
        if parts is None or parts[2] != "Proximal":
            return 0.0
        side, finger, _ = parts
        fan = {"Index": -1.0, "Middle": -0.35, "Ring": 0.35, "Little": 1.0}.get(finger, 0.0)
        return math.radians(pose.get("spread_L" if side == "Left" else "spread_R", 0.0)) * fan

    def write(self, clip):
        """Key a whole clip. With clip["planted"] the frames between keys are solved too, from the balanced key
        poses, so a standing foot stays on its spot instead of dipping while the hips slide over it."""
        keys = clip["keys"]
        if clip.get("planted"):
            keys = dense([(f, self.balanced(p)) for f, p in keys], step=1)
        else:
            keys = [(f, self.balanced(p)) for f, p in keys]
        for frame, pose in self._rolls(keys):
            self.apply(pose, frame)

    def apply(self, pose, frame):
        """Write the pose into the rig's current action as keys on `frame`."""
        posed = self.solve(pose)
        for b in self.bones:
            if b.name.startswith("Phys_"):
                continue  # spring bones are simulated in Unity
            pb = self.rig.pose.bones[b.name]
            inherited = self._inherit(b.name, posed)
            loc, rot, _ = (inherited.inverted() @ posed[b.name]).decompose()
            rot = rot @ self._curl(b.name, pose)
            pb.rotation_mode = 'QUATERNION'
            if self.rig.animation_data.action == self.keyed.get("action"):
                rot.make_compatible(self.keyed.get(b.name, rot))  # the same turn has two signs: a switch between keys spins the bone
            self.keyed[b.name] = rot
            pb.rotation_quaternion = rot
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if b.name == "Hips":
                pb.location = loc
                pb.keyframe_insert("location", frame=frame)
        self.keyed["action"] = self.rig.animation_data.action


def _finger_parts(name):
    for side in ("Left", "Right"):
        if not name.startswith(side):
            continue
        rest = name[len(side):]
        for f in FINGERS:
            for seg in CURL:
                if rest == f + seg:
                    return side, f, seg
    return None


def _claw_weight(pose, side):
    """How far a hand has opened from the fist into its claw: 1 for a keyed claw, less on the way in and out."""
    return pose.get("claw_mix_" + side, 1.0) if pose.get("claw_" + side) is not None else 0.0


def blend(a, b, t):
    """Linear mix of two pose dicts, for in-betweens and offsets."""
    out = {}
    for k in set(a) | set(b):
        va, vb = a.get(k), b.get(k)
        if va is None:
            out[k] = vb
        elif vb is None:
            out[k] = va
        elif isinstance(va, dict):
            out[k] = blend(va, vb, t)
        elif isinstance(va, (tuple, list)):
            out[k] = tuple(x + (y - x) * t for x, y in zip(va, vb))
        else:
            out[k] = va + (vb - va) * t
    for side in "LR":  # ease a claw in from the fist, and out again
        wa, wb = _claw_weight(a, side), _claw_weight(b, side)
        if wa or wb:
            out["claw_mix_" + side] = wa + (wb - wa) * t
    return out


def dense(keys, step=3):
    """Fill the gaps between keys with eased pose-space in-betweens. Bone rotations blended by Blender swing a
    forearm through the chest on long moves; blending the controls instead moves the fists along straight lines
    in space, through the via points the keys set."""
    out = []
    for (fa, a), (fb, b) in zip(keys, keys[1:]):
        out.append((fa, a))
        for f in range(fa + step, fb - 1, step):
            t = (f - fa) / (fb - fa)
            out.append((f, blend(a, b, t * t * (3 - 2 * t))))
    out.append(keys[-1])
    return out


def merged(base, **over):
    """Copy of base with some controls replaced (dicts are merged one level deep)."""
    out = dict(base)
    for k, v in over.items():
        if isinstance(v, dict) and isinstance(base.get(k), dict):
            b = dict(base[k])
            if ("upper" in v or "lower" in v) and "reach" not in v:  # aimed arm replaces an IK arm
                b.pop("reach", None); b.pop("elbow", None); b.pop("knuckles", None)
            if "twist" in v and "knuckles" not in v:  # an explicit twist replaces a solved roll
                b.pop("knuckles", None)
            if "reach" in v:  # IK arm replaces aimed segments
                b.pop("upper", None); b.pop("lower", None)
            out[k] = {**b, **v}
        else:
            out[k] = v
    return out
