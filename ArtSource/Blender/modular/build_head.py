"""Step 2: semi-realistic head on the shared body, with teeth, gums and tongue as separate meshes.

Run: run.ps1 build_head.py -Blend out\Body.blend <human_base_meshes_bundle.blend> <out_dir>
Takes the CC0 realistic animation head, scales it to our proportions, reshapes it (jaw, chin, brow,
cheekbones, nose), fits its neck onto our body, swaps it for the old head and writes Head.blend.
"""
import bpy, bmesh, sys, os, math, traceback
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

PACK, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
LOG = open(os.path.join(OUT, "head_log.txt"), "w")
def log(*a):
    LOG.write(" ".join(map(str, a)) + "\n"); LOG.flush()
sys.excepthook = lambda t, v, tb: log("".join(traceback.format_exception(t, v, tb)))

scene = bpy.context.scene
rig = bpy.data.objects["FighterRig"]; body = bpy.data.objects["Body"]
rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
def activate(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
def ramp(x, a, b):
    return np.clip((x - a) / (b - a), 0, 1)
def coords(me):
    a = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", a); return a.reshape(-1, 3)

HEAD = "GEO-head_animation_realistic"
EYES = [f"{HEAD}.{p}.{s}" for p in ("sclera", "iris") for s in "LR"]
with bpy.data.libraries.load(PACK) as (src, dst):
    dst.objects = [HEAD, *EYES, "Jaw - Realistic"]
for o in dst.objects:
    scene.collection.objects.link(o)
bpy.context.view_layer.update()
head_src = bpy.data.objects[HEAD]

# ---------------------------------------------------------------- place: crown at 175 cm, chin at our old chin
S = 0.97
cx = head_src.matrix_world.translation.x
PLACE = Matrix.Translation((0, 0.030, 1.75 - 0.880 * S)) @ Matrix.Scale(S, 4) @ Matrix.Translation((-cx, 0, 0))
def bake(o, name, extra=PLACE):
    """evaluated world-space copy of a pack object, placed on our fighter"""
    for m in o.modifiers:
        if m.type == 'MULTIRES':
            m.levels = m.render_levels = m.total_levels
    dg = bpy.context.evaluated_depsgraph_get(); dg.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); me.name = name
    me.transform(extra @ o.matrix_world)
    for a in ("custom_normal", "sharp_face", "sharp_edge", ".sculpt_mask", ".sculpt_face_set"):
        if a in me.attributes:
            me.attributes.remove(me.attributes[a])
    n = bpy.data.objects.new(name, me); scene.collection.objects.link(n)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return n
head = bake(head_src, "HeadNew")
eyes = [bake(bpy.data.objects[n], n.split("realistic.")[1].replace("sclera", "Eyeball").replace("iris", "Iris")) for n in EYES]

# ---------------------------------------------------------------- reshape into a fighter: (centre, push, radius), mirrored in x
SHAPE = [
    ((0.060, -0.022, 1.553), (0.0070, 0.000, -0.0030), 0.022),     # wide jaw corner
    ((0.040, -0.070, 1.540), (0.0040, -0.001, -0.0010), 0.018),    # jaw line
    ((0.015, -0.108, 1.537), (0.0030, -0.0045, -0.0030), 0.013),   # square chin
    ((0.030, -0.115, 1.661), (0.0000, -0.0055, -0.0015), 0.012),   # brow ridge
    ((0.014, -0.118, 1.657), (0.0000, -0.0030, -0.0030), 0.008),   # lowered inner brow
    ((0.056, -0.072, 1.618), (0.0035, -0.0010, 0.0000), 0.016),    # cheekbone
    ((0.050, -0.075, 1.585), (-0.0035, 0.0015, 0.0000), 0.014),    # hollow under it
    ((0.000, -0.125, 1.634), (0.0000, -0.0040, 0.0000), 0.009),    # nose bridge
    ((0.000, -0.105, 1.715), (0.0000, 0.0040, 0.0000), 0.030),     # forehead slopes back
]
co = coords(head.data); base = co.copy()
for c, d, r in SHAPE:
    for sx in ((1, -1) if c[0] else (1,)):
        w = np.exp(-(((base - np.array((c[0] * sx, c[1], c[2]))) / r) ** 2).sum(1) / 2)[:, None]
        co += w * np.array((d[0] * sx, d[1], d[2]))

# ---------------------------------------------------------------- close the muscle cuts in the throat and collarbone hollows
bc = coords(body.data)
e = np.array([ed.vertices[:] for ed in body.data.edges])
a, b = np.concatenate((e[:, 0], e[:, 1])), np.concatenate((e[:, 1], e[:, 0]))
deg = np.bincount(a, minlength=len(bc))[:, None]
soft = (ramp(bc[:, 2], 1.345, 1.40) * ramp(np.abs(bc[:, 0]), 0.19, 0.13))[:, None]
for _ in range(40):
    d = np.stack([np.bincount(a, bc[b, k], len(bc)) for k in range(3)], 1) / deg - bc
    body.data.vertices.foreach_set("co", bc.ravel()); body.data.update()
    n = np.empty(len(bc) * 3); body.data.vertex_normals.foreach_get("vector", n); n = n.reshape(-1, 3)
    out = (d * n).sum(1, keepdims=True)
    bc = bc + soft * ((d - out * n) * 0.4 + out * n * np.where(out > 0, 0.8, 0.12))
body.data.vertices.foreach_set("co", bc.ravel()); body.data.update()

# ---------------------------------------------------------------- neck: slide the lower neck onto our body's surface
SLOPE = 0.15                                                 # the cut runs from under the chin up to the nape
def cutz(y):
    return 1.488 + SLOPE * y
bm = bmesh.new(); bm.from_mesh(body.data)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > cutz(f.calc_center_median().y) + 0.022
                           or f.calc_center_median().z < 1.36], context='FACES')
neck_bvh = BVHTree.FromBMesh(bm); bm.free()
fit = ramp(co[:, 2] - cutz(co[:, 1]), 0.040, 0.006)
fit = fit * fit * (3 - 2 * fit)
for i in np.nonzero(fit > 0)[0]:
    p = neck_bvh.find_nearest(Vector(co[i]))[0]
    if p:
        co[i] = co[i] * (1 - fit[i]) + np.array(p) * fit[i]
head.data.vertices.foreach_set("co", co.ravel()); head.data.update()

# ---------------------------------------------------------------- weights from the old head and neck
names = [g.name for g in body.vertex_groups]
kd = KDTree(len(body.data.vertices))
for v in body.data.vertices:
    kd.insert(v.co, v.index)
kd.balance()
old = [{names[g.group]: g.weight for g in v.groups} for v in body.data.vertices]
for n in names:
    head.vertex_groups.new(name=n)
hw = ramp(co[:, 2] - 0.35 * (co[:, 1] + 0.02), 1.495, 1.545)
for i in range(len(co)):
    acc = {}
    near = kd.find_n(Vector(co[i]), 4)
    tot = sum(1 / (d + 1e-4) for _, _, d in near)
    for _, j, d in near:
        for n, w in old[j].items():
            acc[n] = acc.get(n, 0) + w * (1 / (d + 1e-4)) / tot * (1 - hw[i])
    acc["Head"] = acc.get("Head", 0) + hw[i]
    top = sorted(acc.items(), key=lambda t: -t[1])[:4]; s = sum(w for _, w in top)
    for n, w in top:
        if w / s > 0.01:
            head.vertex_groups[n].add([i], w / s, 'REPLACE')

# ---------------------------------------------------------------- swap heads and stitch the neck
nrm = Vector((0, -SLOPE, 1)).normalized()
def cut(o, dz, keep_above):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=(0, 0, 1.488 + dz),
                           plane_no=nrm, clear_inner=keep_above, clear_outer=not keep_above, dist=1e-5)
    bm.to_mesh(o.data); bm.free()
cut(body, -0.003, False); cut(head, 0.003, True)
head.data.materials.clear(); head.data.materials.append(body.data.materials[0])
bpy.ops.object.select_all(action='DESELECT'); head.select_set(True); body.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
bm = bmesh.new(); bm.from_mesh(body.data)
seam = [e for e in bm.edges if e.is_boundary and all(abs(v.co.z - cutz(v.co.y)) < 0.006 for v in e.verts)]
r = bmesh.ops.bridge_loops(bm, edges=seam)
log("neck seam edges", len(seam), "bridge faces", len(r["faces"]))
bmesh.ops.triangulate(bm, faces=[f for f in r["faces"] if len(f.verts) > 4])
band = [v for v in bm.verts if abs(v.co.z - cutz(v.co.y)) < 0.016]
for _ in range(14):
    bmesh.ops.smooth_vert(bm, verts=band, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
# the throat folds where the old jaw used to overhang: relax it, in shrinking rings so it fades out
for k in range(5):
    m = 0.008 * k
    ring = [v for v in bm.verts if v.co.y < -0.015 and abs(v.co.x) < 0.062 - m and 1.415 + m < v.co.z < 1.515 - m * 0.6]
    for _ in range(25):
        bmesh.ops.smooth_vert(bm, verts=ring, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
dl = bm.verts.layers.deform.active
for _ in range(6):                                            # and blend the weights across it
    new = {}
    for v in band:
        acc = {}
        for q in [v] + [e.other_vert(v) for e in v.link_edges]:
            for k, w in q[dl].items():
                acc[k] = acc.get(k, 0) + w
        top = sorted(acc.items(), key=lambda t: -t[1])[:4]; s = sum(w for _, w in top)
        new[v] = {k: w / s for k, w in top if w / s > 0.01}
    for v, d in new.items():
        v[dl].clear()
        for k, w in d.items():
            v[dl][k] = w
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for f in bm.faces:
    f.smooth = True
log("open edges left", sum(e.is_boundary for e in bm.edges), "verts", len(bm.verts),
    "tris", sum(len(f.verts) - 2 for f in bm.faces))
bm.to_mesh(body.data); bm.free()

# ---------------------------------------------------------------- mouth: gums, teeth, tongue
def mat(name, rgb, rough):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*rgb, 1)
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Roughness"].default_value = rough
    return m
jaw = bpy.data.objects["Jaw - Realistic"]
JS = 0.88
lo = [min((jaw.matrix_world @ v.co)[k] for v in jaw.data.vertices) for k in range(3)]
hi = [max((jaw.matrix_world @ v.co)[k] for v in jaw.data.vertices) for k in range(3)]
mouth = bake(jaw, "Mouth", Matrix.Translation((0, -0.104 - lo[1] * JS, 1.5755)) @ Matrix.Scale(JS, 4)
             @ Matrix.Translation((-(lo[0] + hi[0]) / 2, 0, -(lo[2] + hi[2]) / 2)))
bm = bmesh.new(); bm.from_mesh(mouth.data)
seen, islands = set(), []
for v in bm.verts:
    if v in seen:
        continue
    stack, isl = [v], []
    seen.add(v)
    while stack:
        q = stack.pop(); isl.append(q)
        for e in q.link_edges:
            o_ = e.other_vert(q)
            if o_ not in seen:
                seen.add(o_); stack.append(o_)
    islands.append(isl)
def width(isl):
    return max(v.co.x for v in isl) - min(v.co.x for v in isl)
gum_verts = {v for isl in islands if width(isl) > 0.03 for v in isl}
log("mouth islands", len(islands), "gum islands", sum(width(i) > 0.03 for i in islands))
def part(name, keep_gums, material):
    b2 = bm.copy(); b2.verts.ensure_lookup_table(); bm.verts.index_update()
    ids = {v.index for v in gum_verts}
    bmesh.ops.delete(b2, geom=[v for v in b2.verts if (v.index in ids) != keep_gums], context='VERTS')
    me = bpy.data.meshes.new(name); b2.to_mesh(me); b2.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); me.materials.append(material)
    return o
bm.verts.index_update()
gums = part("Gums", True, mat("Gums", (0.42, 0.13, 0.12), 0.35))
teeth = part("Teeth", False, mat("Teeth", (0.78, 0.73, 0.62), 0.25))
bm.free(); bpy.data.objects.remove(mouth)

bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=14, radius=1, location=(0, 0, 0), rotation=(math.pi / 2, 0, 0))
tongue = bpy.context.active_object; tongue.name = tongue.data.name = "Tongue"
bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
for v in tongue.data.vertices:
    x, y, z = v.co
    taper = 1 - 0.35 * max(0.0, -y) ** 2
    groove = 0.0018 * math.exp(-(x / 0.18) ** 2) * (z > 0)
    v.co = (x * 0.0175 * taper, -0.058 + y * 0.034, 1.5655 + z * 0.0075 - groove - 0.004 * max(0.0, y) ** 2)
tongue.data.polygons.foreach_set("use_smooth", [True] * len(tongue.data.polygons))
tongue.data.materials.append(mat("Tongue", (0.48, 0.17, 0.16), 0.35))

for o, m in zip(eyes, [mat("Sclera", (0.80, 0.77, 0.73), 0.15)] * 2 + [mat("IrisPlaceholder", (0.05, 0.05, 0.05), 0.2)] * 2):
    o.data.materials.clear(); o.data.materials.append(m)
for o in (gums, teeth, tongue, *eyes):                        # rigid on the head bone
    g = o.vertex_groups.new(name="Head"); g.add(range(len(o.data.vertices)), 1.0, 'REPLACE')
    o.parent = rig; md = o.modifiers.new("Armature", 'ARMATURE'); md.object = rig
for o in (gums, teeth, tongue):
    log(o.name, "verts", len(o.data.vertices), "tris", sum(len(p.vertices) - 2 for p in o.data.polygons))

for o in dst.objects:
    bpy.data.objects.remove(o)
bpy.data.orphans_purge(do_recursive=True)
log("objects", [o.name for o in bpy.data.objects])
log("rest pose unchanged", all(rest[b.name] == b.matrix_local for b in rig.data.bones), "max influences",
    max(len(v.groups) for v in body.data.vertices), "unweighted", sum(not v.groups for v in body.data.vertices))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Head.blend"))
log("DONE")
