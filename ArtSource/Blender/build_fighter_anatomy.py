"""Fighter built on the anatomy base body (Sketchfab "Male Muscular Anatomy", Free Standard licence).

Run: blender -b --factory-startup -P build_fighter_anatomy.py -- <variant> <out_dir> <body_fbx> [fbx_dir]
Steps: import + scale body to 175 cm, fit a Unity-Humanoid armature to measured joints (A-pose),
auto-weight the intact body, generate gi jacket/pants by smoothing + inflating body regions and
shrink-wrapping them outside the skin, add lapels/belt/cuffs/hair/headband, transfer weights,
delete skin hidden under the cloth, preview renders, save .blend, export FBX.
Materials are named <variant>_<Kind> so bake_textures.py can add detail and bake atlases.
"""
import bpy, bmesh, sys, os, math, random, traceback
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
VARIANT, OUT, BODY_FBX = argv[0], argv[1], argv[2]
FBX_DIR = argv[3] if len(argv) > 3 else OUT
NAME = VARIANT.capitalize()
os.makedirs(OUT, exist_ok=True)
ERR = os.path.join(OUT, f"{VARIANT}_error.txt")
if os.path.exists(ERR):
    os.remove(ERR)
sys.excepthook = lambda t, v, tb: open(ERR, "w").write("".join(traceback.format_exception(t, v, tb)))
LOG = open(os.path.join(OUT, f"{VARIANT}_log.txt"), "w")
def log(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

STYLE = {
    "kaito": dict(gi=(0.90, 0.89, 0.86), trim=(0.09, 0.13, 0.30), belt=(0.04, 0.04, 0.05),
                  band=(0.09, 0.14, 0.34), hair=(0.05, 0.04, 0.04), skin=(0.70, 0.50, 0.38),
                  glove=(0.09, 0.11, 0.20), headband=True, ponytail=False, spiky=True, sleeve=0.45),
    "ren":   dict(gi=(0.60, 0.07, 0.06), trim=(0.10, 0.09, 0.09), belt=(0.04, 0.04, 0.05),
                  band=(0.10, 0.10, 0.10), hair=(0.32, 0.20, 0.10), skin=(0.80, 0.60, 0.46),
                  glove=(0.06, 0.06, 0.07), headband=False, ponytail=True, spiky=False, sleeve=0.30),
}[VARIANT]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def mat(kind, rgb, rough=0.7):
    m = bpy.data.materials.new(f"{VARIANT}_{kind}")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*rgb, 1)
    return m

M = {k: mat(k.capitalize(), STYLE[k] if k in STYLE else c, r) for k, c, r in [
    ("skin", None, 0.5), ("gi", None, 0.85), ("trim", None, 0.85), ("belt", None, 0.8),
    ("band", None, 0.8), ("hair", None, 0.6), ("glove", None, 0.6)]}

def activate(o, *others):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o,) + others:
        x.select_set(True)
    bpy.context.view_layer.objects.active = o

# ------------------------------------------------------------------ body
bpy.ops.import_scene.fbx(filepath=BODY_FBX)
body = [o for o in bpy.data.objects if o.type == 'MESH'][0]
body.name = f"{NAME}_Mesh"
activate(body)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
zs = [v.co.z for v in body.data.vertices]
zmin, zmax = min(zs), max(zs)
S = 1.75 / (zmax - zmin)
for v in body.data.vertices:
    v.co = Vector((v.co.x * S, v.co.y * S, (v.co.z - zmin) * S))
body.data.update()
# soften the anatomical fibre grooves a little so it reads as skin over muscle
sm = body.modifiers.new("Soft", 'SMOOTH'); sm.factor = 0.5; sm.iterations = 3
bpy.ops.object.modifier_apply(modifier="Soft")
# extra smoothing on face and neck, where the anatomy sculpt shows muscle cut lines
fg = body.vertex_groups.new(name="FaceSmooth")
for v in body.data.vertices:
    c = v.co
    w_ = 0.0
    if c.z > 1.40 and abs(c.x) < 0.13:
        w_ = min(1.0, (c.z - 1.40) / 0.06)
        if c.z > 1.66:
            w_ *= max(0.0, 1 - (c.z - 1.66) / 0.04)
    if w_ > 0:
        fg.add([v.index], w_, 'REPLACE')
fs = body.modifiers.new("FaceSoft", 'SMOOTH'); fs.factor = 0.8; fs.iterations = 10; fs.vertex_group = "FaceSmooth"
bpy.ops.object.modifier_apply(modifier="FaceSoft")
body.vertex_groups.remove(body.vertex_groups["FaceSmooth"])
bpy.ops.object.shade_smooth()
body.data.materials.clear()
for k in ("skin", "glove", "gi", "trim", "belt", "band", "hair"):
    body.data.materials.append(M[k])
MI = {k: i for i, k in enumerate(("skin", "glove", "gi", "trim", "belt", "band", "hair"))}
log("body verts", len(body.data.vertices), "scale", S)

# ------------------------------------------------------------------ joints (measured by analyze_body.py)
J = dict(
    hips=(0, 0.0, 0.87), spine=(0, 0.0, 0.98), chest=(0, 0.0, 1.10), upperchest=(0, 0.0, 1.24),
    neck=(0, -0.005, 1.44), head=(0, -0.02, 1.55), headtop=(0, -0.02, 1.75),
    clav=(0.03, -0.01, 1.40), shoulder=(0.18, 0.02, 1.37), elbow=(0.335, 0.04, 1.13),
    wrist=(0.455, -0.035, 0.90), handtip=(0.472, -0.055, 0.79),
    hip=(0.09, 0.0, 0.87), knee=(0.125, -0.005, 0.47), ankle=(0.172, 0.055, 0.09),
    ball=(0.20, -0.09, 0.025), toe=(0.21, -0.145, 0.015),
)
def P(name, side=1):
    x, y, z = J[name]
    return Vector((x * side, y, z))

# fingers (left side; right mirrors x): name, base joint, tip, proximal/intermediate split along the finger
FINGERS = [
    ("Thumb",  (0.445, -0.072, 0.884), (0.430, -0.121, 0.822), (0.40, 0.72)),
    ("Index",  (0.482, -0.088, 0.815), (0.471, -0.099, 0.748), (0.45, 0.75)),
    ("Middle", (0.482, -0.066, 0.817), (0.468, -0.062, 0.732), (0.45, 0.75)),
    ("Ring",   (0.480, -0.036, 0.812), (0.463, -0.026, 0.745), (0.45, 0.75)),
    ("Little", (0.478, -0.006, 0.805), (0.463, 0.004, 0.768), (0.45, 0.75)),
]

# ------------------------------------------------------------------ armature
arm = bpy.data.armatures.new(f"{NAME}_Armature")
rig = bpy.data.objects.new(NAME, arm)
scene.collection.objects.link(rig)
activate(rig)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.edit_bones
def bone(n, h, t, parent=None, connect=False):
    b = eb.new(n); b.head, b.tail = h, t
    if parent:
        b.parent = eb[parent]; b.use_connect = connect
    return b
bone("Hips", P("hips"), P("spine"))
bone("Spine", P("spine"), P("chest"), "Hips", True)
bone("Chest", P("chest"), P("upperchest"), "Spine", True)
bone("UpperChest", P("upperchest"), Vector((0, 0.0, 1.38)), "Chest", True)
bone("Neck", P("neck"), P("head"), "UpperChest")
bone("Head", P("head"), P("headtop"), "Neck", True)
for s, sx in (("Left", 1), ("Right", -1)):
    bone(f"{s}Shoulder", P("clav", sx), P("shoulder", sx), "UpperChest")
    bone(f"{s}UpperArm", P("shoulder", sx), P("elbow", sx), f"{s}Shoulder", True)
    bone(f"{s}LowerArm", P("elbow", sx), P("wrist", sx), f"{s}UpperArm", True)
    bone(f"{s}Hand", P("wrist", sx), P("handtip", sx), f"{s}LowerArm", True)
    bone(f"{s}UpperLeg", P("hip", sx), P("knee", sx), "Hips")
    bone(f"{s}LowerLeg", P("knee", sx), P("ankle", sx), f"{s}UpperLeg", True)
    bone(f"{s}Foot", P("ankle", sx), P("ball", sx), f"{s}LowerLeg", True)
    bone(f"{s}Toes", P("ball", sx), P("toe", sx), f"{s}Foot", True)
    # fingers: knuckle -> tip measured by slicing the hand mesh (fingers hang down, spread along Y)
    for fname, root, tip, split in FINGERS:
        j0 = Vector((root[0] * sx, root[1], root[2])); j3 = Vector((tip[0] * sx, tip[1], tip[2]))
        j1 = j0.lerp(j3, split[0]); j2 = j0.lerp(j3, split[1])
        palm = Vector((-sx, 0.35 if fname == "Thumb" else 0.0, 0))   # local Z faces the palm: +X rotation curls in
        for b_ in (bone(f"{s}{fname}Proximal", j0, j1, f"{s}Hand"),
                   bone(f"{s}{fname}Intermediate", j1, j2, f"{s}{fname}Proximal", True),
                   bone(f"{s}{fname}Distal", j2, j3, f"{s}{fname}Intermediate", True)):
            b_.align_roll(palm)
bpy.ops.object.mode_set(mode='OBJECT')

# auto weights on the intact body
activate(rig, body)
body.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
unweighted = sum(1 for v in body.data.vertices if not v.groups)
log("unweighted verts after auto", unweighted)
if unweighted > len(body.data.vertices) * 0.02:
    # heat weighting partly failed: fall back to envelope-style weights for the missing verts
    activate(rig, body); bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type='ARMATURE_ENVELOPE')
    log("fell back to envelope weights")

# ------------------------------------------------------------------ helpers for cloth
def along(p, a, b):
    """param t of p projected on segment a->b, and distance to the line"""
    ab = b - a
    t = (p - a).dot(ab) / ab.length_squared
    return t, (p - (a + ab * t)).length

def is_arm(co):
    sx = 1 if co.x > 0 else -1
    return abs(co.x) > 0.17 and co.z < 1.40 and along(co, P("shoulder", sx), P("wrist", sx))[1] < 0.075 and abs(co.x) > 0.2

def dup_region(name, keep):
    """duplicate the body faces whose centre passes keep(centre) into a new object"""
    bm = bmesh.new(); bm.from_mesh(body.data)
    bm.faces.ensure_lookup_table()
    dead = [f for f in bm.faces if not keep(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    o.vertex_groups.clear()
    # remember which side of the body each vert started on: below the crotch (z~0.77) the thighs are
    # separate surfaces, but inflating the cloth pushes inner-thigh verts across the midline
    at = me.attributes.new("orig_x", 'FLOAT', 'POINT')
    at.data.foreach_set("value", [v.co.x for v in me.vertices])
    return o

V_BOTTOM, V_SLOPE = 1.16, 0.40

def jacket_keep(c):
    sx = 1 if c.x > 0 else -1
    if c.z > 1.47 or c.z < 0.89:          # hem tucked just under the belt so raised thighs never punch through it
        return False
    if abs(c.x) > 0.2 and c.z < 1.30:   # arm region: keep down to the sleeve end
        t, d = along(c, P("elbow", sx), P("wrist", sx))
        tu, du = along(c, P("shoulder", sx), P("elbow", sx))
        if d < 0.08 and t > STYLE["sleeve"]:
            return False
        if du > 0.10 and d > 0.10:
            return False
    if abs(c.x) > 0.40:
        return False
    if c.y < 0.02 and c.z > V_BOTTOM and abs(c.x) < (c.z - V_BOTTOM) * V_SLOPE + 0.02:
        return False                      # V-neck opening
    if c.z > 1.42 and abs(c.x) < 0.09:
        return False                      # collar
    return True

def pants_keep(c):
    return 0.12 < c.z < 0.99 and abs(c.x) < 0.30 and not (abs(c.x) > 0.30)

HEMS = []
def hem_tubes(o, matkey, radius=0.010):
    """turn the open boundary loops of a cloth piece into smoothed tubes (hems, collar, cuffs)"""
    bm = bmesh.new(); bm.from_mesh(o.data)
    edges = [e for e in bm.edges if e.is_boundary]
    vmap, verts, ed = {}, [], []
    for e in edges:
        idx = []
        for v in e.verts:
            if v.index not in vmap:
                vmap[v.index] = len(verts); verts.append(v.co.copy())
            idx.append(vmap[v.index])
        ed.append(tuple(idx))
    bm.free()
    if not ed:
        return
    me = bpy.data.meshes.new("hem"); me.from_pydata(verts, ed, [])
    t = bpy.data.objects.new("Hem", me); scene.collection.objects.link(t)
    activate(t)
    sm_ = t.modifiers.new("S", 'SMOOTH'); sm_.factor = 0.9; sm_.iterations = 8
    bpy.ops.object.modifier_apply(modifier="S")
    bpy.ops.object.convert(target='CURVE')
    t.data.bevel_depth = radius; t.data.bevel_resolution = 2; t.data.fill_mode = 'FULL'
    bpy.ops.object.convert(target='MESH')
    HEMS.append((t, matkey))

def clothify(o, inflate, smooth_iter, matkey, fold=0.004, hem=None):
    activate(o)
    s = o.modifiers.new("S", 'SMOOTH'); s.factor = 1.0; s.iterations = smooth_iter
    bpy.ops.object.modifier_apply(modifier="S")
    d = o.modifiers.new("D", 'DISPLACE'); d.strength = inflate; d.mid_level = 0.0
    bpy.ops.object.modifier_apply(modifier="D")
    w = o.modifiers.new("W", 'SHRINKWRAP'); w.target = body
    w.wrap_method = 'NEAREST_SURFACEPOINT'; w.wrap_mode = 'OUTSIDE_SURFACE'; w.offset = 0.010
    bpy.ops.object.modifier_apply(modifier="W")
    # bridge over the muscle grooves (cloth hangs, it doesn't vacuum-pack the anatomy), then push back
    # anything that sank inside the body
    s = o.modifiers.new("S2", 'SMOOTH'); s.factor = 1.0; s.iterations = 18
    bpy.ops.object.modifier_apply(modifier="S2")
    w = o.modifiers.new("W2", 'SHRINKWRAP'); w.target = body
    w.wrap_method = 'NEAREST_SURFACEPOINT'; w.wrap_mode = 'OUTSIDE_SURFACE'; w.offset = 0.008
    bpy.ops.object.modifier_apply(modifier="W2")
    s = o.modifiers.new("S4", 'SMOOTH'); s.factor = 0.5; s.iterations = 3
    bpy.ops.object.modifier_apply(modifier="S4")
    # folds: soft overall drape + bunched compression rings at elbows, knees, belt, armpits
    # + long vertical drape folds down the trouser legs and jacket skirt
    bunch = [(P("elbow", 1), 0.10), (P("elbow", -1), 0.10), (P("knee", 1), 0.12), (P("knee", -1), 0.12),
             (P("shoulder", 1), 0.09), (P("shoulder", -1), 0.09), (P("ankle", 1), 0.10), (P("ankle", -1), 0.10)]
    for v in o.data.vertices:
        co = v.co
        n = noise.noise(Vector((co.x * 8, co.y * 8, co.z * 20))) * 0.6 + noise.noise(co * 28) * 0.4
        off = fold * 0.5 * n                                   # light random wobble only
        w = math.exp(-((co.z - 0.965) / 0.07) ** 2)          # belt gathers
        for j, r in bunch:
            w = max(w, math.exp(-((co - j).length / r) ** 2))
        ridge = math.sin(co.z * 120 + noise.noise(co * 9) * 5.0 + co.x * 30)
        off += 0.010 * w * (0.5 + 0.5 * ridge) ** 2
        if co.z < 0.80 or (0.80 < co.z < 0.95):                  # vertical drape below the knee / skirt
            ang = math.atan2(co.y, co.x - (0.11 if co.x > 0 else -0.11))
            drape = math.sin(ang * 7 + noise.noise(co * 4) * 3.0)
            off += 0.005 * max(0.0, drape) * min(1.0, (0.85 - co.z) / 0.3 + 0.3)
        v.co = co + v.normal * off
    s = o.modifiers.new("S3", 'SMOOTH'); s.factor = 0.5; s.iterations = 3      # soften spikes, keep the folds
    bpy.ops.object.modifier_apply(modifier="S3")
    bpy.ops.object.shade_smooth()
    if hem:
        hem_tubes(o, hem)
        activate(o)
    sol = o.modifiers.new("T", 'SOLIDIFY'); sol.thickness = 0.006; sol.offset = 1
    bpy.ops.object.modifier_apply(modifier="T")
    o.data.materials.clear(); o.data.materials.append(M[matkey])
    return o

pants = clothify(dup_region("Pants", pants_keep), 0.050, 40, "gi", 0.007, hem="trim")
jacket = clothify(dup_region("Jacket", jacket_keep), 0.032, 32, "gi", 0.005, hem="trim")
log("pants", len(pants.data.vertices), "jacket", len(jacket.data.vertices))

PARTS = [pants, jacket]
FIXED = {}   # object -> single bone name

def add(o, matkey, bone_name=None):
    o.data.materials.clear(); o.data.materials.append(M[matkey])
    for p in o.data.polygons:
        p.use_smooth = True
    PARTS.append(o)
    if bone_name:
        FIXED[o.name] = bone_name
    return o

# ---- physics ropes: tapered ribbons with their own bone chains (driven by SpringBoneChain in Unity)
CHAINS = []      # (bone names, parent bone, joint positions)
CHAINW = {}      # object name -> (bone names, per-vertex path parameter list)
def catmull(pts, n):
    out = []
    P_ = [pts[0]] + pts + [pts[-1]]
    for i in range(1, len(P_) - 2):
        p0, p1, p2, p3 = P_[i - 1], P_[i], P_[i + 1], P_[i + 2]
        for k in range(n):
            t = k / n
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return out

def rope(prefix, parent_bone, ctrl, width, thick, matkey, nbones=4, side=Vector((1, 0, 0))):
    ctrl = [Vector(c) for c in ctrl]
    path = catmull(ctrl, 8)
    # arc-length parameter
    L = [0.0]
    for a, b in zip(path, path[1:]):
        L.append(L[-1] + (b - a).length)
    total = L[-1]
    verts, faces, params = [], [], []
    for i, (p_, l) in enumerate(zip(path, L)):
        tan = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        wv = (side - tan * side.dot(tan)).normalized()
        nv = tan.cross(wv).normalized()
        taper = 1.0 - 0.35 * (l / total)
        for dx, dz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            verts.append(p_ + wv * (dx * width * 0.5 * taper) + nv * (dz * thick * 0.5))
            params.append(l / total)
        if i:
            b0, b1 = (i - 1) * 4, i * 4
            for k in range(4):
                faces.append((b0 + k, b0 + (k + 1) % 4, b1 + (k + 1) % 4, b1 + k))
    faces.append((3, 2, 1, 0))
    e = len(path) * 4 - 4
    faces.append((e, e + 1, e + 2, e + 3))
    me = bpy.data.meshes.new(prefix); me.from_pydata(verts, [], faces)
    o = bpy.data.objects.new(prefix, me); scene.collection.objects.link(o)
    activate(o)
    bv = o.modifiers.new("B", 'BEVEL'); bv.width = thick * 0.3; bv.segments = 2
    bpy.ops.object.modifier_apply(modifier="B")
    # recompute params after bevel by nearest path point
    params = []
    for v in o.data.vertices:
        best = min(range(len(path)), key=lambda j: (path[j] - v.co).length_squared)
        params.append(L[best] / total)
    # joints evenly spaced along the path
    joints = []
    for b in range(nbones + 1):
        target = total * b / nbones
        j_ = next(i for i, l in enumerate(L) if l >= target - 1e-6)
        joints.append(path[j_].copy())
    names = [f"Phys_{prefix}_{b + 1}" for b in range(nbones)]
    CHAINS.append((names, parent_bone, joints))
    CHAINW[o.name] = (names, params)
    add(o, matkey)
    return o

for t, mk in HEMS:
    t.data.materials.clear(); t.data.materials.append(M[mk]); PARTS.append(t)

# ------------------------------------------------------------------ belt (lapel crossover strips under the V)
# belt: fit an ellipse to the jacket cross-section at belt height
BELT_Z = 0.965
ring = [v.co for v in jacket.data.vertices if abs(v.co.z - BELT_Z) < 0.012 and abs(v.co.x) < 0.3]
rx = max(abs(c.x) for c in ring) + 0.008
ry_f = -min(c.y for c in ring) + 0.008
ry_b = max(c.y for c in ring) + 0.008
yc = (ry_b - ry_f) / 2
ry = (ry_b + ry_f) / 2
bpy.ops.mesh.primitive_torus_add(major_radius=1.0, minor_radius=0.024 / rx, major_segments=40, minor_segments=8,
                                 location=(0, yc, BELT_Z))
belt = bpy.context.active_object
belt.scale = (rx, ry, rx * 0.9)
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
add(belt, "belt", "Hips")
bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=8, radius=0.03, location=(0, yc - ry - 0.01, BELT_Z))
k = bpy.context.active_object; k.scale = (1.3, 0.7, 0.9); bpy.ops.object.transform_apply(scale=True); add(k, "belt", "Hips")
for sx, nm in ((1, "BeltL"), (-1, "BeltR")):
    y0 = yc - ry - 0.022
    rope(nm, "Hips", [(0.040 * sx, y0, BELT_Z - 0.012), (0.058 * sx, y0 - 0.010, BELT_Z - 0.07),
                      (0.075 * sx, y0 - 0.016, BELT_Z - 0.14), (0.090 * sx, y0 - 0.018, BELT_Z - 0.21)],
         0.040, 0.008, "belt")

# ------------------------------------------------------------------ hair / headband
HEAD_C = Vector((0, -0.02, 1.645))
def scalp_keep(c):
    if c.z < 1.55:
        return False
    if c.z > 1.695:
        return True
    if c.y > 0.005 and c.z > 1.585:
        return True                       # back of the head down to the nape
    if c.y > -0.045 and c.z > 1.655 and abs(c.x) > 0.055:
        return True                       # temples / sideburns
    return False
hair = dup_region("Hair", scalp_keep)
activate(hair)
sm_ = hair.modifiers.new("S", 'SMOOTH'); sm_.factor = 0.8; sm_.iterations = 6
bpy.ops.object.modifier_apply(modifier="S")
sd = hair.modifiers.new("Sub", 'SUBSURF'); sd.levels = 1
bpy.ops.object.modifier_apply(modifier="Sub")
sm_ = hair.modifiers.new("S1", 'SMOOTH'); sm_.factor = 1.0; sm_.iterations = 20
bpy.ops.object.modifier_apply(modifier="S1")
VOL = 0.022 if STYLE["spiky"] else 0.018
for v in hair.data.vertices:
    co = v.co.copy()
    h = max(0.0, min(1.0, (co.z - 1.60) / 0.15))
    tuft = 0.5 + 0.5 * noise.noise(Vector((co.x * 9, co.y * 9, co.z * 7)))
    v.co = co + v.normal * (0.010 + VOL * (h ** 1.3) * (0.7 + 0.6 * tuft))
sm_ = hair.modifiers.new("S1", 'SMOOTH'); sm_.factor = 0.8; sm_.iterations = 8
bpy.ops.object.modifier_apply(modifier="S1")
w = hair.modifiers.new("W", 'SHRINKWRAP'); w.target = body; w.wrap_mode = 'OUTSIDE_SURFACE'; w.offset = 0.008
w.wrap_method = 'NEAREST_SURFACEPOINT'
sm_ = hair.modifiers.new("S2", 'SMOOTH'); sm_.factor = 0.5; sm_.iterations = 2
sol = hair.modifiers.new("T", 'SOLIDIFY'); sol.thickness = 0.008; sol.offset = -1
for mn in ("W", "S2", "T"):
    bpy.ops.object.modifier_apply(modifier=mn)
bpy.ops.object.shade_smooth()
add(hair, "hair", "Head")

def scalp_point(n_):
    """surface point on the head in direction n_ from HEAD_C (ray from outside inwards)"""
    n_ = n_.normalized()
    ok, loc, nor, _ = body.ray_cast(HEAD_C + n_ * 0.3, -n_)
    return (loc, nor) if ok else (HEAD_C + n_ * 0.1, n_)

def lock(root, n_, sweep, length, radius, curl=0.0, lift=1.0):
    """tapered hair lock: curve from root along the scalp normal, bending toward sweep"""
    cd = bpy.data.curves.new("lock", 'CURVE'); cd.dimensions = '3D'
    cd.bevel_depth = radius; cd.bevel_resolution = 2; cd.resolution_u = 6; cd.fill_mode = 'FULL'
    sp = cd.splines.new('NURBS'); sp.points.add(3)
    pts = [root - n_ * 0.006,
           root + n_ * length * 0.35 * lift + sweep * length * 0.15,
           root + n_ * length * 0.45 * lift + sweep * length * 0.6 + Vector((0, 0, curl)),
           root + n_ * length * 0.40 * lift + sweep * length * 1.0 + Vector((0, 0, curl * 1.5))]
    for i, (p_, r_) in enumerate(zip(pts, (1.0, 0.9, 0.55, 0.05))):
        sp.points[i].co = (*p_, 1.0); sp.points[i].radius = r_
    sp.use_endpoint_u = True; sp.order_u = 4
    o = bpy.data.objects.new("Lock", cd); scene.collection.objects.link(o)
    activate(o)
    o.scale = (1, 1, 1)
    bpy.ops.object.convert(target='MESH')
    o = bpy.context.active_object
    # flatten the lock a little across its width so it reads as a clump, not a tube
    add(o, "hair", "Head")
    return o

def spike(base, direction, length, radius):
    lock(base, direction.normalized(), Vector((0, 0.5, 0.3)), length, radius)

random.seed(7 if STYLE["spiky"] else 11)
def fib_dirs(n):
    out = []
    ga = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = 1 - (i + 0.5) / n * 1.6          # upper part of the sphere only
        r = math.sqrt(max(0.0, 1 - z * z))
        out.append(Vector((math.cos(ga * i) * r * 0.9, math.sin(ga * i) * r, z)))
    return out
if STYLE["spiky"]:
    for n_ in fib_dirs(140):
        if n_.y < -0.35 and n_.z < 0.55:
            continue                           # forehead below the headband stays clear
        if n_.z < -0.15:
            continue
        root, nor = scalp_point(n_)
        up = max(0.0, n_.z)
        sweep = Vector((n_.x * 0.25, 0.75, 0.45 * up + 0.05)).normalized()
        L = random.uniform(0.030, 0.048) * (0.45 + 0.7 * up)
        lock(root + nor * 0.006, nor, sweep, L, random.uniform(0.011, 0.015), curl=0.003, lift=0.55)
else:
    for n_ in fib_dirs(130):
        if n_.y < -0.45 and n_.z < 0.5:
            continue
        if n_.z < -0.4:
            continue
        root, nor = scalp_point(n_)
        up = max(0.0, n_.z)
        front = max(0.0, -n_.y)
        sweep = Vector((0.25 + n_.x * 0.3, 0.9 - 1.6 * front, -0.35 - 0.6 * front)).normalized()
        L = random.uniform(0.06, 0.085) * (0.7 + 0.4 * up)
        lock(root + nor * 0.006, nor, sweep, L, random.uniform(0.010, 0.013), curl=-0.006, lift=0.6)
    for k_, (dz, dy, r) in enumerate([(0.04, 0.11, 0.032), (-0.02, 0.135, 0.029), (-0.08, 0.145, 0.024), (-0.13, 0.145, 0.018)]):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=8, radius=r, location=HEAD_C + Vector((0, dy, dz)))
        t = bpy.context.active_object; t.scale = (1, 1, 1.7); bpy.ops.object.transform_apply(scale=True); add(t, "hair", "Head")
if STYLE["headband"]:
    bpy.ops.mesh.primitive_torus_add(major_radius=0.1, minor_radius=0.011, major_segments=40, minor_segments=8,
                                     location=HEAD_C + Vector((0, 0.008, 0.045)))
    hb = bpy.context.active_object; hb.scale = (0.95, 1.08, 1.0); hb.rotation_euler = (math.radians(-10), 0, 0)
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    activate(hb)
    w = hb.modifiers.new("W", 'SHRINKWRAP'); w.target = hair; w.wrap_mode = 'OUTSIDE_SURFACE'; w.offset = 0.004
    bpy.ops.object.modifier_apply(modifier="W")
    add(hb, "band", "Head")
    # knot at the back of the headband, then two long tails
    back = HEAD_C + Vector((0, 0.115, 0.04))
    inv = hb.matrix_world.inverted()
    ok_, loc_, nor_, _ = hb.ray_cast(inv @ (back + Vector((0, 0.3, 0))), inv.to_3x3() @ Vector((0, -1, 0)))
    if ok_:
        back = hb.matrix_world @ loc_ + Vector((0, 0.006, 0))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.016, location=back)
    kn = bpy.context.active_object; kn.scale = (1.3, 0.8, 0.9); bpy.ops.object.transform_apply(scale=True); add(kn, "band", "Head")
    for sx, nm in ((1, "BandL"), (-1, "BandR")):
        b0 = back + Vector((0.012 * sx, 0.010, -0.004))
        rope(nm, "Head", [b0, b0 + Vector((0.045 * sx, 0.055, -0.03)), b0 + Vector((0.075 * sx, 0.085, -0.10)),
                          b0 + Vector((0.095 * sx, 0.10, -0.18)), b0 + Vector((0.11 * sx, 0.11, -0.26))],
             0.030, 0.004, "band", nbones=5, side=Vector((1, 0, 0)))

# ------------------------------------------------------------------ lips: sculpt upper/lower lip volume + mouth line, own material
MOUTH_Z = 1.561                      # measured: flat band between chin (1.534) and nose tip (1.592)
def lip_profile(dx, dz):
    """forward push (m) for a point dx across / dz up from the mouth line, and whether it is lip"""
    # almond outline: widest on the mouth line, narrowing toward the top/bottom of each lip
    half = 0.024 * (1.0 - 0.12 * (dz > 0)) * (1.0 - 0.45 * min(1.0, abs(dz) / 0.012) ** 2)
    if abs(dx) > half:
        return 0.0, False
    across = 1.0 - (dx / half) ** 2                  # fades out to the corners
    if dz >= 0:                                      # upper lip: cupid's bow dip in the middle
        top = 0.0105 - 0.002 * math.exp(-(dx / 0.006) ** 2)
        if dz > top:
            return 0.0, False
        t = dz / top
        return 0.0032 * across * math.sin(math.pi * min(1.0, t * 1.1)) - 0.0012 * math.exp(-(dz / 0.0012) ** 2), True
    bot = 0.012
    if -dz > bot:
        return 0.0, False
    t = -dz / bot
    return 0.0048 * across * math.sin(math.pi * t) - 0.0012 * math.exp(-(dz / 0.0012) ** 2), True

lip_rgb = tuple(c * f for c, f in zip(M["skin"].diffuse_color[:3], (0.86, 0.62, 0.60)))
M["lip"] = mat("Lip", lip_rgb, 0.45); body.data.materials.append(M["lip"]); MI["lip"] = len(body.data.materials) - 1
# the face mesh is coarse around the mouth (~5 mm faces): subdivide that patch so the lips can be shaped
import bmesh
bm = bmesh.new(); bm.from_mesh(body.data)
zone = [f for f in bm.faces if f.calc_center_median().y < -0.09 and abs(f.calc_center_median().x) < 0.04
        and abs(f.calc_center_median().z - MOUTH_Z) < 0.025]
edges = list({e for f in zone for e in f.edges})
bmesh.ops.subdivide_edges(bm, edges=edges, cuts=3, use_grid_fill=True, smooth=0.0)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
bm.to_mesh(body.data); bm.free(); body.data.update()
n_lip = 0
for v in body.data.vertices:
    c = v.co
    if c.y > -0.095 or abs(c.z - MOUTH_Z) > 0.016 or v.normal.y > -0.3:
        continue
    push, _ = lip_profile(c.x, c.z - MOUTH_Z)
    if push:
        v.co = c + Vector((0, -push, 0)); n_lip += 1
for p_ in body.data.polygons:
    c = p_.center
    if c.y < -0.095 and abs(c.z - MOUTH_Z) < 0.016 and lip_profile(c.x, c.z - MOUTH_Z)[1]:
        p_.material_index = MI["lip"]
body.data.update()
log("lip verts moved", n_lip)

# ------------------------------------------------------------------ eyes: sclera + iris on the sculpted eyeballs
M["sclera"] = mat("Sclera", (0.82, 0.80, 0.76), 0.25); body.data.materials.append(M["sclera"]); MI["sclera"] = len(body.data.materials) - 1
M["eye"] = mat("Eye", (0.07, 0.05, 0.04), 0.2); body.data.materials.append(M["eye"]); MI["eye"] = len(body.data.materials) - 1
for sx in (1, -1):
    ok, loc, nor, _ = body.ray_cast(Vector((0.033 * sx, -1.0, 1.627)), Vector((0, 1, 0)))
    log("eye hit", ok, loc)
    if not ok:
        continue
    for p in body.data.polygons:
        dd = (p.center - loc).length
        if dd < 0.0078:
            p.material_index = MI["eye"]
        elif dd < 0.0135:
            p.material_index = MI["sclera"]

# ------------------------------------------------------------------ gloves (material on the hand faces)
for p in body.data.polygons:
    c = p.center
    sx = 1 if c.x > 0 else -1
    if abs(c.x) > 0.38 and c.z < 0.97:
        t, d = along(c, P("wrist", sx), P("handtip", sx))
        if -0.25 < t < 0.55 and d < 0.07:
            p.material_index = MI["glove"]

# ------------------------------------------------------------------ physics chain bones
activate(rig)
bpy.ops.object.mode_set(mode='EDIT')
for names, parent_bone, joints in CHAINS:
    prev = parent_bone
    for i, n_ in enumerate(names):
        b = rig.data.edit_bones.new(n_)
        b.head, b.tail = joints[i], joints[i + 1]
        b.parent = rig.data.edit_bones[prev]
        b.use_connect = i > 0
        prev = n_
bpy.ops.object.mode_set(mode='OBJECT')
log("physics chains", [c[0][0] for c in CHAINS])

# ------------------------------------------------------------------ weights for parts, then hide skin under the cloth
for o in PARTS:
    activate(o)
    if o.name in CHAINW:
        names, params = CHAINW[o.name]
        nb = len(names)
        groups = [o.vertex_groups.new(name=n_) for n_ in names]
        for vi, t in enumerate(params):
            x = t * nb - 0.5                     # bone centres at 0.5, 1.5, ...
            b0 = max(0, min(nb - 1, int(math.floor(x))))
            f = max(0.0, min(1.0, x - b0))
            if x < 0:
                groups[0].add([vi], 1.0, 'REPLACE')
            elif b0 >= nb - 1:
                groups[nb - 1].add([vi], 1.0, 'REPLACE')
            else:
                groups[b0].add([vi], 1.0 - f, 'REPLACE')
                groups[b0 + 1].add([vi], f, 'REPLACE')
        continue
    if o.name in FIXED:
        vg = o.vertex_groups.new(name=FIXED[o.name])
        vg.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
        continue
    dt = o.modifiers.new("DT", 'DATA_TRANSFER')
    dt.object = body; dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
    dt.vert_mapping = 'POLYINTERP_NEAREST'
    dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
    bpy.ops.object.datalayout_transfer(modifier="DT")
    bpy.ops.object.modifier_apply(modifier="DT")

# ------------------------------------------------------------------ cloth weight cleanup + leg split
# The muscular thighs touch down to z~0.63, so the inflated trouser legs overlapped and crossed the
# midline: verts there got random left/right leg weights and stretched across when the legs moved.
CROTCH_Z, BELT_TOP, BELT_LOW = 0.80, 0.95, 0.90
CUT_Z = 0.78          # inner-leg seam is cut below this; 0.755-0.84 stays one piece (the gusset)
LEG_BONES = ("UpperLeg", "LowerLeg", "Foot", "Toes")

def split_legs(o, gap=0.004):
    """Cut the inner-thigh junction below the crotch: faces go to the leg their verts follow, the edges
    between left and right faces are split, each side is pushed onto its own side of the midline and the
    opening on each leg is capped flat. Returns the number of edges cut."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    dl = bm.verts.layers.deform.active
    names = {g.index: g.name for g in o.vertex_groups}
    def vside(v):
        l = r = 0.0
        if dl is not None:
            for gi, w in v[dl].items():
                n = names.get(gi, "")
                if n.endswith(LEG_BONES):
                    if n.startswith("Left"): l += w
                    elif n.startswith("Right"): r += w
        if max(l, r) > 0.05:
            return 1 if l >= r else -1
        return 1 if v.co.x >= 0 else -1
    region = [f for f in bm.faces if f.calc_center_median().z < CUT_Z]
    fside = {}
    for f in region:
        sm = sum(vside(v) for v in f.verts)
        fside[f] = (1 if sm > 0 else -1) if sm != 0 else (1 if f.calc_center_median().x >= 0 else -1)
    cut = [e for e in bm.edges if len(e.link_faces) == 2 and all(f in fside for f in e.link_faces)
           and fside[e.link_faces[0]] != fside[e.link_faces[1]]]
    if not cut:
        bm.free(); return 0
    bmesh.ops.split_edges(bm, edges=cut)
    # weights + position: every vert of a side-s face follows leg s
    for f, sd in fside.items():
        if not f.is_valid:
            continue
        donor = next((v for v in f.verts if vside(v) == sd), None)
        for v in f.verts:
            if vside(v) != sd and donor is not None and dl is not None:
                v[dl].clear()
                for gi, w in donor[dl].items():
                    v[dl][gi] = w
            if v.co.z < CUT_Z:
                g = gap * min(1.0, (CUT_Z - v.co.z) / 0.03)
                if v.co.x * sd < g:
                    v.co.x = sd * g
    # the cut follows face edges and zigzags: relax the new rims along the seam before capping
    rimv = {v for e in bm.edges if e.is_boundary for v in e.verts if abs(v.co.x) < gap + 0.003 and v.co.z < CUT_Z + 0.005}
    for _ in range(8):
        new = {}
        for v in rimv:
            nb = [e.other_vert(v) for e in v.link_edges if e.is_boundary and e.other_vert(v) in rimv]
            if len(nb) == 2:
                avg = (nb[0].co + nb[1].co) * 0.5
                new[v] = (v.co.y * 0.4 + avg.y * 0.6, v.co.z * 0.4 + avg.z * 0.6)
        for v, (y, z) in new.items():
            v.co.y, v.co.z = y, z
    # cap the openings left on each leg (boundary loops lying on the midline plane)
    rim = [e for e in bm.edges if e.is_boundary and all(v in rimv for v in e.verts)]
    if rim:
        res = bmesh.ops.holes_fill(bm, edges=rim, sides=0)
        mi = 0
        for f in res.get("faces", []):
            f.smooth = True
    bm.to_mesh(o.data); bm.free(); o.data.update()
    return len(cut)
def smooth_hip_weights(o, zmin=0.55, zmax=0.95, iters=6):
    me = o.data
    nb = [[] for _ in me.vertices]
    for e in me.edges:
        a_, b_ = e.vertices; nb[a_].append(b_); nb[b_].append(a_)
    W = [{g.group: g.weight for g in v.groups} for v in me.vertices]
    act = [i for i, v in enumerate(me.vertices) if zmin < v.co.z < zmax and nb[i]]
    for _ in range(iters):
        NW = {}
        for i in act:
            w = W[i]
            acc = {k: x * 0.5 for k, x in w.items()}
            f = 0.5 / len(nb[i])
            for j in nb[i]:
                for k, x in W[j].items():
                    acc[k] = acc.get(k, 0.0) + x * f
            t = sum(acc.values()) or 1.0
            NW[i] = {k: x / t for k, x in acc.items() if x / t > 0.002}
        for i, w in NW.items():
            W[i] = w
    for i in act:
        v = me.vertices[i]
        for g in list(v.groups):
            o.vertex_groups[g.group].remove([i])
        for k, x in W[i].items():
            o.vertex_groups[k].add([i], x, 'REPLACE')

def cloth_cleanup(o, is_pants):
    ox = o.data.attributes.get("orig_x")
    oxs = [d.value for d in ox.data] if ox is not None else None
    gidx = {g.name: g.index for g in o.vertex_groups}
    if "Hips" not in gidx:
        gidx["Hips"] = o.vertex_groups.new(name="Hips").index
    gname = {i: n for n, i in gidx.items()}
    hips = o.vertex_groups["Hips"]
    moved = 0
    for v in o.data.vertices:
        w = {gname[g.group]: g.weight for g in v.groups if g.group in gname}
        lsum = sum(x for n, x in w.items() if n.startswith("Left") and n.endswith(LEG_BONES))
        rsum = sum(x for n, x in w.items() if n.startswith("Right") and n.endswith(LEG_BONES))
        side = (1 if lsum >= rsum else -1) if max(lsum, rsum) > 0.2 else (1 if v.co.x >= 0 else -1)
        if oxs is not None and abs(oxs[v.index]) > 0.0005 and v.co.z < CROTCH_Z:
            side = 1 if oxs[v.index] > 0 else -1           # topology, not position, decides the leg
            # weights must come from this leg: re-read the source leg's chain if transfer took the other one
            if (side > 0 and lsum < 0.05 and rsum > 0.05) or (side < 0 and rsum < 0.05 and lsum > 0.05):
                src, dst = ("Right", "Left") if side > 0 else ("Left", "Right")
                w = {(dst + n[len(src):] if n.startswith(src) and n.endswith(LEG_BONES) else n): x for n, x in w.items()}
                for n in list(w):
                    if n not in gidx:
                        gidx[n] = o.vertex_groups.new(name=n).index; gname[gidx[n]] = n
        keep = {}
        for n, x in w.items():
            if n.endswith(LEG_BONES):
                if (side > 0) != n.startswith("Left"):
                    continue                                    # never pulled by the other leg
                x *= max(0.0, min(1.0, (BELT_TOP - v.co.z) / (BELT_TOP - BELT_LOW)))   # belt line follows the hips
                if not is_pants:
                    x *= min(1.0, abs(v.co.x) / 0.06)           # jacket skirt: centre front rides the hips
                elif v.co.z > CUT_Z - 0.04:                     # gusset: the centre of the crotch rides the pelvis
                    x *= max(min(1.0, abs(v.co.x) / 0.07), min(1.0, max(0.0, (CUT_Z + 0.01 - v.co.z) / 0.05)))
            keep[n] = x
        tot = sum(keep.values())
        if tot < 1.0:
            keep["Hips"] = keep.get("Hips", 0.0) + (1.0 - tot)
            tot = 1.0
        for g in list(v.groups):
            o.vertex_groups[g.group].remove([v.index])
        for n, x in keep.items():
            if x > 1e-4:
                o.vertex_groups[n].add([v.index], x / tot, 'REPLACE')

    o.data.update()
    if is_pants:
        smooth_hip_weights(o)        # soften the hip crease so a raised thigh folds the cloth instead of tearing it
    return 0

pants_set = {pants.name}
for o in PARTS:
    if o.name in CHAINW or o.name in FIXED or o.type != 'MESH':
        continue
    is_cloth = o is pants or o is jacket or o.name.startswith("Hem")
    if is_cloth:
        n_ = cloth_cleanup(o, o is pants)
        if n_:
            log("trouser inner-leg edges cut", n_)

# body skin: heat weighting bleeds across where the thighs touch; strip opposite-leg weights there too
gname = {g.index: g.name for g in body.vertex_groups}
fixed_skin = 0
for v in body.data.vertices:
    if v.co.z > CROTCH_Z:
        continue
    w = {gname[g.group]: g.weight for g in v.groups}
    lsum = sum(x for n, x in w.items() if n.startswith("Left") and n.endswith(LEG_BONES))
    rsum = sum(x for n, x in w.items() if n.startswith("Right") and n.endswith(LEG_BONES))
    if min(lsum, rsum) < 0.01:
        continue
    side_left = lsum >= rsum
    drop = [n for n in w if n.endswith(LEG_BONES) and n.startswith("Right" if side_left else "Left")]
    tot = sum(x for n, x in w.items() if n not in drop)
    for n in drop:
        body.vertex_groups[n].remove([v.index])
    if tot > 1e-4:
        for n, x in w.items():
            if n not in drop:
                body.vertex_groups[n].add([v.index], x / tot, 'REPLACE')
    else:
        body.vertex_groups["Hips"].add([v.index], 1.0, 'REPLACE')
    fixed_skin += 1
log("skin verts with both legs cleaned", fixed_skin)
smooth_hip_weights(body)          # skin follows the same softened hip crease as the trousers


dg = bpy.context.evaluated_depsgraph_get()
cloth_bvh = [BVHTree.FromObject(o, dg) for o in (jacket, pants)]
bm = bmesh.new(); bm.from_mesh(body.data); bm.faces.ensure_lookup_table()
hidden = []
for f in bm.faces:
    c = f.calc_center_median(); n = f.normal
    covered = False
    for t in cloth_bvh:
        h = t.ray_cast(c + n * 0.001, n, 0.08)
        if h[0] is not None:
            covered = True; break
    if covered and 0.70 < c.z < 0.98 and abs(c.x) < 0.22:
        hidden.append(f); continue        # hip crease: skin under the trousers would poke through in high kicks
    if covered:
        # keep a margin near openings: require the opposite-ish directions to be covered too
        hits = 0
        for dv in (n + Vector((0, 0, 0.6)), n - Vector((0, 0, 0.6))):
            dv = dv.normalized()
            if any(t.ray_cast(c + dv * 0.001, dv, 0.10)[0] is not None for t in cloth_bvh):
                hits += 1
        if hits == 2:
            hidden.append(f)
bmesh.ops.delete(bm, geom=hidden, context='FACES')
bm.to_mesh(body.data); bm.free()
log("skin faces hidden under cloth", len(hidden), "remaining", len(body.data.polygons))

# join parts into the body
activate(body, *PARTS)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
# drop imported custom split normals / sharp flags so everything shades smooth (they caused faceting)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
try:
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
except Exception as ex_:
    log("splitnormals clear", ex_)
bpy.ops.mesh.mark_sharp(clear=True)
bpy.ops.object.mode_set(mode='OBJECT')
if "sharp_face" in body.data.attributes:
    body.data.attributes.remove(body.data.attributes["sharp_face"])
bpy.ops.object.shade_smooth()
# Unity skins with at most 4 bones per vertex: limit and renormalise here so Blender previews match the game
bpy.ops.object.vertex_group_clean(group_select_mode='ALL', limit=0.01)
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
over = sum(1 for v in body.data.vertices if len(v.groups) > 4)
gn_ = {g.index: g.name for g in body.vertex_groups}
both = sum(1 for v in body.data.vertices
           if any(gn_[g.group] == "LeftUpperLeg" and g.weight > 0.01 for g in v.groups)
           and any(gn_[g.group] == "RightUpperLeg" and g.weight > 0.01 for g in v.groups))
log("verts over 4 influences", over, "verts on both thighs", both)
log("final verts", len(body.data.vertices), "faces", len(body.data.polygons))

# ------------------------------------------------------------------ preview renders
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'
scene.display.shading.color_type = 'MATERIAL'
scene.display.shading.show_cavity = True
scene.display.shading.cavity_type = 'BOTH'
scene.display.shading.show_shadows = True
scene.render.resolution_x, scene.render.resolution_y = 800, 1000
cam_d = bpy.data.cameras.new("Cam"); cam_d.type = 'ORTHO'; cam_d.ortho_scale = 2.0
cam = bpy.data.objects.new("Cam", cam_d); scene.collection.objects.link(cam); scene.camera = cam
for vname, loc in {"front": (0, -6, 0.9), "three_quarter": (4.2, -4.2, 0.9), "back": (0, 6, 0.9), "face": (1.2, -3.0, 1.6)}.items():
    cam.location = loc
    tgt = Vector((0, 0, 1.6 if vname == "face" else 0.9))
    cam_d.ortho_scale = 0.55 if vname == "face" else 2.0
    cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(OUT, f"{VARIANT}_{vname}.png")
    bpy.ops.render.render(write_still=True)
# deformation test
activate(rig); bpy.ops.object.mode_set(mode='POSE')
pb = rig.pose.bones
for n_, e in {"LeftUpperArm": (0, 0, -0.9), "LeftLowerArm": (0, 0, -1.2), "RightUpperArm": (0.6, 0, 0.3),
              "LeftUpperLeg": (-0.7, 0, 0), "LeftLowerLeg": (1.0, 0, 0), "Spine": (0.15, 0, 0.2)}.items():
    pb[n_].rotation_mode = 'XYZ'; pb[n_].rotation_euler = e
bpy.ops.object.mode_set(mode='OBJECT')
cam_d.ortho_scale = 2.0
cam.location = (4.2, -4.2, 0.9)
cam.rotation_euler = (Vector((0, 0, 0.9)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(OUT, f"{VARIANT}_posetest.png")
bpy.ops.render.render(write_still=True)
# finger test: curl the right hand into a fist, close-up
for b in pb:
    b.rotation_euler = (0, 0, 0)
for fname, *_ in FINGERS:
    for seg, ang in (("Proximal", 1.2), ("Intermediate", 1.4), ("Distal", 1.0)):
        n_ = f"Right{fname}{seg}"
        pb[n_].rotation_mode = 'XYZ'
        pb[n_].rotation_euler = (ang * (0.6 if fname == "Thumb" else 1.0), 0, 0)
cam_d.ortho_scale = 0.32
cam.location = Vector((-0.46, -1.5, 0.82))
cam.rotation_euler = (Vector((-0.46, 0, 0.82)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(OUT, f"{VARIANT}_fist.png")
bpy.ops.render.render(write_still=True)
cam.location = Vector((-1.5, -0.06, 0.82))
cam.rotation_euler = (Vector((-0.46, -0.06, 0.82)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(OUT, f"{VARIANT}_fist_side.png")
bpy.ops.render.render(write_still=True)
for b in pb:
    b.rotation_euler = (0, 0, 0)
bpy.data.objects.remove(cam)

# ------------------------------------------------------------------ save + export
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"{NAME}.blend"))
os.makedirs(FBX_DIR, exist_ok=True)
activate(rig, body)
bpy.ops.export_scene.fbx(
    filepath=os.path.join(FBX_DIR, f"{NAME}.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    add_leaf_bones=False, use_armature_deform_only=True, mesh_smooth_type='FACE', bake_anim=False, path_mode='STRIP')
log("DONE")
