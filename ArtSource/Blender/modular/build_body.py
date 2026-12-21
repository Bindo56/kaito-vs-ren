"""Step 1: the bare shared body, skinned to the existing fighter skeleton, plus fitted shorts.

Run: run.ps1 build_body.py -Blend ..\out\Kaito.blend <anatomy_fbx> <out_dir>
The skeleton comes from the opened .blend untouched. The anatomy mesh is softened so it reads as skin
over muscle, remeshed, reduced to a game mesh, auto-weighted, and saved with the shorts as Body.blend.
"""
import bpy, bmesh, sys, os, math, traceback
import numpy as np
from mathutils import Vector

TARGET_TRIS = 50000
FBX, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "body_log.txt"), "w")
def log(*a):
    LOG.write(" ".join(map(str, a)) + "\n"); LOG.flush()
sys.excepthook = lambda t, v, tb: log("".join(traceback.format_exception(t, v, tb)))

scene = bpy.context.scene
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
for o in list(bpy.data.objects):
    if o is not rig:
        bpy.data.objects.remove(o)
bpy.data.orphans_purge(do_recursive=True)
rig.name = "FighterRig"
rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
for b in rig.pose.bones:
    b.matrix_basis.identity()

def activate(o, *others):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o,) + others:
        x.select_set(True)
    bpy.context.view_layer.objects.active = o

# ---------------------------------------------------------------- import, scale to 175 cm
bpy.ops.import_scene.fbx(filepath=FBX)
body = [o for o in bpy.context.selected_objects if o.type == 'MESH'][0]
body.name = body.data.name = "Body"
activate(body)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

def coords(me):
    a = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", a); return a.reshape(-1, 3)
def set_coords(me, a):
    me.vertices.foreach_set("co", a.ravel()); me.update()
def ramp(x, a, b):
    return np.clip((x - a) / (b - a), 0, 1)

co = coords(body.data)
co[:, 2] -= co[:, 2].min(); co *= 1.75 / co[:, 2].max()
set_coords(body.data, co)

# ---------------------------------------------------------------- soft skin over the muscle
def soften(me, iters, convex, strength):
    """Laplacian that fills grooves at full strength but only lightly shaves ridges, so the muscle
    volumes stay while the cut lines between them close up like they do under skin."""
    co = coords(me)
    e = np.empty(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
    a, b = np.concatenate((e[:, 0], e[:, 1])), np.concatenate((e[:, 1], e[:, 0]))
    deg = np.bincount(a, minlength=len(co))[:, None]
    for _ in range(iters):
        avg = np.stack([np.bincount(a, co[b, k], len(co)) for k in range(3)], 1) / deg
        set_coords(me, co)
        n = np.empty(len(co) * 3); me.vertex_normals.foreach_get("vector", n); n = n.reshape(-1, 3)
        d = avg - co
        out = (d * n).sum(1, keepdims=True)
        co = co + (d - out * n) * 0.3 * strength + out * n * np.where(out > 0, 0.8, convex) * strength
    set_coords(me, co)

co = coords(body.data)
x, z = np.abs(co[:, 0]), co[:, 2]
hand = ramp(x, 0.40, 0.45) * ramp(z, 0.96, 0.90)
foot = ramp(z, 0.12, 0.07)
head = ramp(z, 1.50, 1.54)
s = np.ones(len(co))
s *= 1 - 0.85 * hand
s *= 1 - 0.75 * foot
s *= 1 - 0.80 * head
soften(body.data, 20, 0.15, s[:, None])

# ---------------------------------------------------------------- game mesh
log("source", len(body.data.vertices), len(body.data.polygons))
activate(body)
# voxel pass first: it removes the slivers and self-touching triangles that make heat weighting
# give up on the source mesh
body.data.remesh_voxel_size = 0.0028; body.data.use_remesh_preserve_volume = True
bpy.ops.object.voxel_remesh()
bm = bmesh.new(); bm.from_mesh(body.data)
log("voxel", len(bm.verts), "non-manifold edges", sum(not e.is_manifold for e in bm.edges))
bm.free()
sm = body.modifiers.new('S', 'SMOOTH'); sm.factor = 0.5; sm.iterations = 2      # voxel stair-steps
bpy.ops.object.modifier_apply(modifier='S')
# the dense version is the bake source for the normal map; the game mesh is a decimated copy
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "BodyHigh.blend"), copy=True)
d = body.modifiers.new('D', 'DECIMATE'); d.ratio = TARGET_TRIS / (2 * len(body.data.polygons))
bpy.ops.object.modifier_apply(modifier='D')
log("game mesh", len(body.data.vertices), "tris", len(body.data.polygons))
bpy.ops.object.shade_smooth()

# ---------------------------------------------------------------- weights on the existing skeleton
phys = [b for b in rig.data.bones if b.name.startswith("Phys_")]
for b in phys:
    b.use_deform = False
activate(rig, body)
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
for b in phys:
    b.use_deform = True
log("unweighted", sum(1 for v in body.data.vertices if not v.groups))

LEG = ("UpperLeg", "LowerLeg", "Foot", "Toes")
names = [g.name for g in body.vertex_groups]
W = np.zeros((len(body.data.vertices), len(names)))
for v in body.data.vertices:
    for g in v.groups:
        W[v.index, g.group] = g.weight
co = coords(body.data)
left = np.array([n.startswith("Left") for n in names]); right = np.array([n.startswith("Right") for n in names])
leg = np.array([n.endswith(LEG) for n in names])
hips = names.index("Hips")
# below the crotch no vertex may follow the other leg; the crotch centre rides the pelvis
low = co[:, 2] < 0.80
W[np.ix_(low & (co[:, 0] > 0), right & leg)] = 0
W[np.ix_(low & (co[:, 0] <= 0), left & leg)] = 0
W[W.sum(1) < 1e-4, hips] = 1
W /= W.sum(1, keepdims=True)
# soften the hip crease and the shoulder
e = np.array([ed.vertices[:] for ed in body.data.edges])
a, b = np.concatenate((e[:, 0], e[:, 1])), np.concatenate((e[:, 1], e[:, 0]))
deg = np.bincount(a, minlength=len(co))[:, None]
x, z = np.abs(co[:, 0]), co[:, 2]
finger = ramp(x, 0.40, 0.44) * ramp(z, 0.92, 0.88)
zone = np.maximum(ramp(z, 0.60, 0.72) * ramp(z, 1.02, 0.94) * (x < 0.28),
                  ramp(x, 0.10, 0.15) * ramp(x, 0.30, 0.24) * ramp(z, 1.18, 1.24))
zone = np.maximum(zone, 0.5 * (1 - finger))[:, None]       # light blend everywhere but the fingers
for _ in range(10):
    avg = np.stack([np.bincount(a, W[b, k], len(co)) for k in range(W.shape[1])], 1) / deg
    W = W * (1 - 0.6 * zone) + avg * 0.6 * zone
# Unity skins with four bones per vertex
cut = np.sort(W, 1)[:, -4][:, None]
W[(W < cut) | (W < 0.01)] = 0
W /= W.sum(1, keepdims=True)
for g in body.vertex_groups:
    g.remove(range(len(co)))
for k, g in enumerate(body.vertex_groups):
    for i in np.nonzero(W[:, k])[0]:
        g.add([int(i)], float(W[i, k]), 'REPLACE')
log("max influences", int((W > 0).sum(1).max()))

# ---------------------------------------------------------------- fitted shorts (base layer)
def make_mat(name, rgb, rough):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*rgb, 1)
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Roughness"].default_value = rough
    return m
body.data.materials.clear(); body.data.materials.append(make_mat("Skin", (0.62, 0.40, 0.29), 0.5))

shorts = body.copy(); shorts.data = body.data.copy()
shorts.name = shorts.data.name = "Shorts"; scene.collection.objects.link(shorts)
bm = bmesh.new(); bm.from_mesh(shorts.data)
def cut_plane(zc, up):
    g = list(bm.verts) + list(bm.edges) + list(bm.faces)
    bmesh.ops.bisect_plane(bm, geom=g, plane_co=(0, 0, zc), plane_no=(0, 0, 1), clear_outer=up, clear_inner=not up)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if abs(f.calc_center_median().x) > 0.31], context='FACES')
cut_plane(0.955, True); cut_plane(0.655, False)
for zc in (0.922, 0.928, 0.672, 0.678):        # clean edge loops where the waistband and hems step out
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=(0, 0, zc), plane_no=(0, 0, 1))
bm.normal_update()
for v in bm.verts:
    side = 1 if v.co.x > 0 else -1
    band = 0.002 * (v.co.z > 0.9275) + 0.0015 * (v.co.z < 0.6725)      # waistband and leg hems stand proud
    v.co += v.normal * (0.004 + band)
    if v.co.z < 0.76 and v.co.x * side < 0.0015:
        v.co.x = side * 0.0015
bm.to_mesh(shorts.data); bm.free()
shorts.data.materials.clear(); shorts.data.materials.append(make_mat("Shorts", (0.045, 0.05, 0.06), 0.8))
activate(shorts)
so = shorts.modifiers.new("Thick", 'SOLIDIFY'); so.thickness = 0.003; so.offset = 0
bpy.ops.object.modifier_move_to_index(modifier="Thick", index=0)
bpy.ops.object.modifier_apply(modifier="Thick")
log("shorts", len(shorts.data.vertices), len(shorts.data.polygons))
same = rest.keys() == {b.name for b in rig.data.bones} and all(rest[b.name] == b.matrix_local for b in rig.data.bones)
log("bones", len(rest), "rest pose unchanged", same)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Body.blend"))
log("DONE")
