"""Maps out a fighter model for animation: skeleton, proportions, body volumes, limb thickness and skin weights.
Run: blender -b <Fighter.blend> --factory-startup -P analyze_model.py -- <out_dir>
Writes <out_dir>/<name>_model.json and skeleton-overlay renders (<name>_front.png, <name>_side.png)."""
import json, math, os, sys
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
os.makedirs(OUT, exist_ok=True)
scene = bpy.context.scene
rig = next(o for o in scene.objects if o.type == 'ARMATURE')
meshes = [o for o in scene.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)]
body = max(meshes, key=lambda o: len(o.data.vertices))
NAME = os.path.splitext(os.path.basename(bpy.data.filepath))[0]
R = lambda v: [round(x, 3) for x in v]
bones = rig.data.bones
inv = rig.matrix_world.inverted()

def P(name, tail=False):
    b = bones[name]
    return (b.tail_local if tail else b.head_local).copy()

# ---------------------------------------------------------------- skeleton
skeleton = []
for b in bones:
    roll_axis = b.matrix_local.to_3x3().col[0]  # bone local X in rig space (curl axis for fingers)
    skeleton.append(dict(name=b.name, parent=b.parent.name if b.parent else None, deform=b.use_deform,
                         head=R(b.head_local), tail=R(b.tail_local), length=round(b.length, 3),
                         x_axis=R(roll_axis)))

def dist(a, b): return round((P(a) - P(b)).length, 3)

seg = {}
for s in ("Left", "Right"):
    seg[s] = dict(
        clavicle=dist(f"{s}Shoulder", f"{s}UpperArm"), upper_arm=dist(f"{s}UpperArm", f"{s}LowerArm"),
        forearm=dist(f"{s}LowerArm", f"{s}Hand"),
        hand=round((P(f"{s}Hand") - P(f"{s}MiddleDistal", True)).length, 3) if f"{s}MiddleDistal" in bones else None,
        thigh=dist(f"{s}UpperLeg", f"{s}LowerLeg"), shin=dist(f"{s}LowerLeg", f"{s}Foot"),
        foot=round((P(f"{s}Foot") - P(f"{s}Toes", True)).length, 3),
        ankle_height=round(P(f"{s}Foot").z, 3))

# ---------------------------------------------------------------- mesh, ownership
dg = bpy.context.evaluated_depsgraph_get()
ev = body.evaluated_get(dg); me = ev.to_mesh()
co = [inv @ (ev.matrix_world @ v.co) for v in me.vertices]
names = {g.index: g.name for g in body.vertex_groups}
owner, infl = {}, {}
both_thighs, over4, unweighted = 0, 0, 0
for v in body.data.vertices:
    gs = [(names.get(g.group, ""), g.weight) for g in v.groups if g.weight > 0.001]
    gs = [g for g in gs if g[0] in bones]
    if not gs:
        unweighted += 1; continue
    owner[v.index] = max(gs, key=lambda g: g[1])[0]
    infl[v.index] = len(gs)
    if len(gs) > 4: over4 += 1
    n = {g[0] for g in gs if g[1] > 0.05}
    if "LeftUpperLeg" in n and "RightUpperLeg" in n: both_thighs += 1
height = max(c.z for c in co); floor = min(c.z for c in co)

ARMS = ("UpperArm", "LowerArm", "Hand", "Thumb", "Index", "Middle", "Ring", "Little", "Shoulder")
def is_arm(n): return any(k in n for k in ARMS if k != "Shoulder") or n.endswith("Shoulder") and False

# torso/leg/head cross-sections (arms excluded) every 5 cm
sections = []
for i in range(0, int(height * 20) + 1):
    z = i * 0.05
    pts = [co[k] for k, n in owner.items() if abs(co[k].z - z) < 0.01 and not is_arm(n)]
    if len(pts) < 8: continue
    xs = [p.x for p in pts]; ys = [p.y for p in pts]
    sections.append(dict(z=round(z, 2), width=round(max(xs) - min(xs), 3), depth=round(max(ys) - min(ys), 3),
                         front_y=round(min(ys), 3), back_y=round(max(ys), 3), x=[round(min(xs), 3), round(max(xs), 3)]))

# limb and body thickness: distance of owned verts from the bone segment
def seg_dist(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * t - p).length
thick = {}
for b in bones:
    if not b.use_deform or b.name.startswith("Phys_"): continue
    ds = sorted(seg_dist(co[k], b.head_local, b.tail_local) for k, n in owner.items() if n == b.name)
    if len(ds) < 10: continue
    thick[b.name] = dict(verts=len(ds), median=round(ds[len(ds) // 2], 3), p90=round(ds[int(len(ds) * 0.9)], 3),
                         max=round(ds[-1], 3))
ev.to_mesh_clear()

# rest pose angles
def angle_from_horizontal(a, b):
    d = P(b) - P(a); return round(math.degrees(math.atan2(d.z, math.hypot(d.x, d.y))), 1)
data = dict(
    name=NAME, rig=rig.name, body_mesh=body.name,
    meshes=[dict(name=o.name, verts=len(o.data.vertices), faces=len(o.data.polygons),
                 materials=[m.name for m in o.data.materials if m]) for o in meshes],
    bone_count=len(bones), deform_bones=sum(b.use_deform for b in bones),
    phys_chains=sorted({b.name.rsplit("_", 1)[0] for b in bones if b.name.startswith("Phys_")}),
    height=round(height - floor, 3), floor=round(floor, 3),
    landmarks=dict(hips=R(P("Hips")), chest=R(P("Chest")), upper_chest=R(P("UpperChest")), neck=R(P("Neck")),
                   head=R(P("Head")), head_top=round(height, 3),
                   shoulder_width=dist("LeftUpperArm", "RightUpperArm"), hip_width=dist("LeftUpperLeg", "RightUpperLeg"),
                   arm_reach_from_shoulder=round(seg["Left"]["upper_arm"] + seg["Left"]["forearm"], 3),
                   leg_length=round(seg["Left"]["thigh"] + seg["Left"]["shin"], 3),
                   rest_arm_angle_deg=angle_from_horizontal("LeftUpperArm", "LeftLowerArm"),
                   front_facing="-Y", left_side="+X"),
    segments=seg, sections=sections, thickness=thick,
    weights=dict(unweighted=unweighted, over_4_influences=over4, max_influences=max(infl.values()),
                 verts_on_both_thighs=both_thighs),
    skeleton=skeleton)
json.dump(data, open(os.path.join(OUT, f"{NAME}_model.json"), "w"), indent=1)

# ---------------------------------------------------------------- skeleton overlay renders
for o in scene.objects:
    if o.type == 'CAMERA': o.hide_render = True
mat = bpy.data.materials.new("BoneViz"); mat.diffuse_color = (1.0, 0.45, 0.05, 1)
jmat = bpy.data.materials.new("JointViz"); jmat.diffuse_color = (0.1, 0.8, 1.0, 1)
for b in bones:
    if b.name.startswith("Phys_"): continue
    h, t = rig.matrix_world @ b.head_local, rig.matrix_world @ b.tail_local
    d = t - h
    bpy.ops.mesh.primitive_cylinder_add(radius=0.006, depth=d.length, location=(h + t) / 2)
    c = bpy.context.active_object; c.rotation_mode = 'QUATERNION'
    c.rotation_quaternion = d.to_track_quat('Z', 'Y'); c.data.materials.append(mat)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.012, location=h, segments=12, ring_count=6)
    bpy.context.active_object.data.materials.append(jmat)
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading
sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'; sh.show_xray = True; sh.xray_alpha = 0.35
scene.render.resolution_x, scene.render.resolution_y = 900, 1200
for o in meshes:
    o.data.materials.append(None) if False else None
tgt = bpy.data.objects.new("T", None); scene.collection.objects.link(tgt); tgt.location = (0, 0, height / 2)
for view, loc in (("front", (0, -6, height / 2)), ("side", (6, 0, height / 2))):
    cd = bpy.data.cameras.new(view); cd.type = 'ORTHO'; cd.ortho_scale = height * 1.12
    cam = bpy.data.objects.new(view, cd); scene.collection.objects.link(cam); cam.location = loc
    tc = cam.constraints.new('TRACK_TO'); tc.target = tgt; tc.track_axis = 'TRACK_NEGATIVE_Z'; tc.up_axis = 'UP_Y'
    scene.camera = cam
    scene.render.filepath = os.path.join(OUT, f"{NAME}_{view}.png")
    bpy.ops.render.render(write_still=True)
print("DONE", NAME)
