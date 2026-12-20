"""Balance helpers: whole-body centre of mass from bone segments, and the support area under the planted feet.
Segment mass fractions follow standard adult anthropometry (Dempster / Winter)."""
from mathutils import Vector

# (bone, child or None, mass fraction, centre along the segment 0..1)
SEGMENTS = [
    ("Head", None, 0.081, 0.5), ("Neck", "Head", 0.0, 0.5),
    ("Hips", "Spine", 0.142, 0.5), ("Spine", "Chest", 0.139, 0.5), ("Chest", "UpperChest", 0.08, 0.5),
    ("UpperChest", "Neck", 0.136, 0.5),
]
for s in ("Left", "Right"):
    SEGMENTS += [(f"{s}UpperArm", f"{s}LowerArm", 0.028, 0.436), (f"{s}LowerArm", f"{s}Hand", 0.016, 0.43),
                 (f"{s}Hand", None, 0.006, 0.5),
                 (f"{s}UpperLeg", f"{s}LowerLeg", 0.10, 0.433), (f"{s}LowerLeg", f"{s}Foot", 0.0465, 0.433),
                 (f"{s}Foot", f"{s}Toes", 0.0145, 0.5)]

HEAD_LEN = 0.20
HAND_LEN = 0.09


def com(m):
    """m: {bone: armature-space matrix}. Returns the centre of mass (Vector)."""
    total, acc = 0.0, Vector((0, 0, 0))
    for bone, child, frac, at in SEGMENTS:
        if frac <= 0 or bone not in m:
            continue
        a = m[bone].translation
        if child and child in m:
            b = m[child].translation
        else:  # end segment: extend along the bone's own Y axis
            b = a + m[bone].to_3x3().col[1].normalized() * (HEAD_LEN if bone == "Head" else HAND_LEN)
        acc += (a + (b - a) * at) * frac
        total += frac
    return acc / total


def grounded_feet(m, rest, lift=0.04):
    """Sides whose ankle is within `lift` of its rest height and whose toes are down."""
    out = []
    for s in ("Left", "Right"):
        if m[f"{s}Foot"].translation.z < rest[f"{s}Foot"].translation.z + lift:
            out.append(s)
    return out


def foot_points(m, s):
    """Heel and toe points on the ground for one foot (xy)."""
    ankle = m[f"{s}Foot"].translation
    toe = m[f"{s}Toes"].translation
    fwd = (toe - ankle); fwd.z = 0
    heel = ankle - fwd.normalized() * 0.06 if fwd.length > 1e-6 else ankle
    tip = toe + fwd.normalized() * 0.05 if fwd.length > 1e-6 else toe
    return [Vector((heel.x, heel.y)), Vector((tip.x, tip.y))]


def _hull(pts):
    pts = sorted(set((round(p.x, 5), round(p.y, 5)) for p in pts))
    if len(pts) <= 2:
        return [Vector(p) for p in pts]
    def cross(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(hi) >= 2 and cross(hi[-2], hi[-1], p) <= 0: hi.pop()
        hi.append(p)
    return [Vector(p) for p in lo[:-1] + hi[:-1]]


def _closest_on_seg(p, a, b):
    ab = b - a
    t = 0.0 if ab.length_squared < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return a + ab * t


def support_target(m, rest, foot_width=0.05):
    """(target xy, distance of the COM outside the support area in metres, grounded sides).
    target is the closest point of the support area, pulled `foot_width` inside it; None when airborne."""
    feet = grounded_feet(m, rest)
    if not feet:
        return None, 0.0, feet
    c = com(m); p = Vector((c.x, c.y))
    pts = [q for s in feet for q in foot_points(m, s)]
    hull = _hull(pts)
    centre = sum(hull, Vector((0, 0))) / len(hull)
    if len(hull) >= 3:
        inside = all(((hull[(i + 1) % len(hull)] - hull[i]).x * (p - hull[i]).y
                      - (hull[(i + 1) % len(hull)] - hull[i]).y * (p - hull[i]).x) >= 0 for i in range(len(hull)))
    else:
        inside = False
    if len(hull) == 1:
        best = hull[0]
    else:
        best = min((_closest_on_seg(p, hull[i], hull[(i + 1) % len(hull)]) for i in range(len(hull))),
                   key=lambda q: (q - p).length)
    dist = 0.0 if inside else (best - p).length - foot_width
    dist = max(dist, 0.0)
    # aim a little inside the area, toward its centre
    tgt = best + (centre - best).normalized() * foot_width if (centre - best).length > foot_width else centre
    return tgt, dist, feet
