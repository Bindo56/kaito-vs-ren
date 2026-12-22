"""Posing helpers for the shared fighter rig (Unity-Humanoid bone names, A-pose rest, faces -Y, +X = left).

A pose is a dict of armature-space controls, so a key reads like a description of the body:
  hips      : (dx, dy, dz) metres from rest, and hips_rot (rx, ry, rz) degrees about armature axes
  spine/chest/upperchest/neck/head : (rx, ry, rz) degrees, added on top of the parent's rotation
                                     (+rx leans forward, -rz turns the left shoulder toward the opponent)
  arm_L / arm_R : dict(upper=dir, lower=dir, hand=dir, twist=deg, shrug=(rx,ry,rz))  aim directions, armature space,
                  or reach=(x,y,z) wrist point in armature space + elbow=pole dir (two-bone IK; hand/twist still apply)
                  knuckles=dir: index-to-little knuckle line; the forearm roll is solved to match it (replaces twist)
  leg_L / leg_R : dict(ankle=(dx,dy,dz) from rest ankle, pole=dir, foot=(hx,hy) heading, pitch=deg)  two-bone IK
  fist_L / fist_R : 0 = open hand (rest), 1 = closed fist (default 1). Finger bones curl about their local X.
  claw_L / claw_R : (proximal, intermediate, distal) curl in radians for the four fingers, replacing fist (thumb
                    keeps the fist curl); spread_L / spread_R : degrees the fingers fan apart at the knuckles.
Every control is optional; missing bones keep the rotation they inherit from their parent.
"""
import math
from mathutils import Matrix, Quaternion, Vector, Euler

SPINE = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "Head"]
FINGERS = ("Thumb", "Index", "Middle", "Ring", "Little")
# full-fist curl per segment, radians about the bone's local X (the rig rolls finger bones so +X curls to the palm)
CURL = {"Proximal": 1.2, "Intermediate": 1.4, "Distal": 1.0}
THUMB_SCALE = 0.6
POSE_KEY = {"Spine": "spine", "Chest": "chest", "UpperChest": "upperchest", "Neck": "neck", "Head": "head"}


def _rot(deg):
    return Euler([math.radians(a) for a in deg], 'XYZ').to_matrix()


def _aim(r_inherited, target, twist=0.0):
    """Rotate r_inherited (3x3, bone Y = length axis) so its Y axis points at target, then twist about it."""
    t = Vector(target).normalized()
    y = r_inherited.col[1].normalized()
    r = y.rotation_difference(t).to_matrix() @ r_inherited
    if twist:
        r = Quaternion(t, math.radians(twist)).to_matrix() @ r
    return r


class Poser:
    def __init__(self, rig):
        self.rig = rig
        self.bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.copy() for b in self.bones}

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

    def _forearm_roll(self, s, posed, spec, knuckles):
        """Forearm roll (deg, within the anatomical +-120) that turns the index-to-little knuckle line toward `knuckles`."""
        rest_h = self.rest[f"{s}Hand"]
        line = rest_h.to_3x3().inverted() @ (self.rest[f"{s}IndexProximal"].translation
                                             - self.rest[f"{s}LittleProximal"].translation)
        target = knuckles.normalized()
        lo0 = self._inherit(f"{s}LowerArm", posed)
        hd = spec.get("hand", spec.get("lower"))
        best = (-2.0, 0.0)
        for tw in range(-120, 121, 2):
            lo = self._with_rot(lo0, _aim(lo0.to_3x3(), spec["lower"], tw))
            trial = dict(posed); trial[f"{s}LowerArm"] = lo
            h = self._inherit(f"{s}Hand", trial)
            h = self._with_rot(h, _aim(h.to_3x3(), hd, 0.0))
            score = (h.to_3x3() @ line).normalized().dot(target)
            if score > best[0]:
                best = (score, tw)
        return best[1]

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
            if "reach" in spec:  # two-bone IK: put the wrist on a point, elbow toward the pole
                spec = dict(spec)
                up = self._inherit(f"{s}UpperArm", posed)
                sh = up.translation
                r_el = self.rest[f"{s}LowerArm"].translation
                l1 = (r_el - self.rest[f"{s}UpperArm"].translation).length
                l2 = (self.rest[f"{s}Hand"].translation - r_el).length
                d_vec = Vector(spec["reach"]) - sh
                d = min(d_vec.length, (l1 + l2) * 0.9995)
                u = d_vec.normalized()
                pole = Vector(spec.get("elbow", (0, 0.3, -1))).normalized()
                v = (pole - u * pole.dot(u)).normalized()
                x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
                h = math.sqrt(max(l1 * l1 - x * x, 0.0))
                elbow = sh + u * x + v * h
                wrist = sh + u * d
                spec["upper"] = tuple(elbow - sh)
                spec["lower"] = tuple(wrist - elbow)
            knuckles = spec.get("knuckles")
            for part, bone in (("upper", "UpperArm"), ("lower", "LowerArm"), ("hand", "Hand")):
                m = self._inherit(f"{s}{bone}", posed)
                d = spec.get(part)
                if d is None and part == "hand":
                    d = spec.get("lower")
                if d is not None:
                    if knuckles is not None:  # the forearm rolls (wrist cannot); solve the roll from the knuckle line
                        tw = self._forearm_roll(s, posed, spec, Vector(knuckles)) if part == "lower" else 0.0
                    else:
                        tw = spec.get("twist", 0.0) if part != "upper" else 0.0
                    m = self._with_rot(m, _aim(m.to_3x3(), d, tw))
                posed[f"{s}{bone}"] = m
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
        parts = _finger_parts(name)
        if parts is None:
            return 0.0
        side, finger, seg = parts
        amount = pose.get("fist_L" if side == "Left" else "fist_R", 1.0)
        claw = pose.get("claw_L" if side == "Left" else "claw_R")
        if claw is not None and finger != "Thumb":
            return claw[("Proximal", "Intermediate", "Distal").index(seg)]
        return CURL[seg] * amount * (THUMB_SCALE if finger == "Thumb" else 1.0)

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
        for frame, pose in keys:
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
            curl = self._curl(b.name, pose)
            spread = self._spread(b.name, pose)
            if curl or spread:
                rot = rot @ Euler((curl, 0.0, spread), 'XYZ').to_quaternion()
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = rot
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if b.name == "Hips":
                pb.location = loc
                pb.keyframe_insert("location", frame=frame)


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


def blend(a, b, t):
    """Linear mix of two pose dicts, for in-betweens and offsets."""
    out = {}
    for k in set(a) | set(b):
        va, vb = a.get(k), b.get(k)
        if k.startswith(("claw_", "spread_")) and (va is None) != (vb is None):  # ease a claw in from the fist curl
            side = k[-1]
            def eq(p):
                if k.startswith("spread_"):
                    return 0.0
                f = p.get("fist_" + side, 1.0)
                return (CURL["Proximal"] * f, CURL["Intermediate"] * f, CURL["Distal"] * f)
            va = eq(a) if va is None else va
            vb = eq(b) if vb is None else vb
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
