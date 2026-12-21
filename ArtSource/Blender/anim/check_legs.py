"""Finds legs passing through each other and feet leaving or sinking into the floor: for every clip and frame it
skins the mesh, measures how deep one leg goes inside the other, and how high the lowest point of each foot is.
Run: blender -b <Fighter.blend> --factory-startup -P check_legs.py -- <report.txt> [module ...] [--step N] [--clip Name]"""
import importlib, os, sys
import bpy
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from pose_lib import Poser  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
REPORT = argv[0]
STEP = int(argv[argv.index("--step") + 1]) if "--step" in argv else 1
ONLY = argv[argv.index("--clip") + 1] if "--clip" in argv else None
MODULES = [a for a in argv[1:] if not a.startswith("--") and not a.isdigit() and a != ONLY] or \
    ["clips_basic", "clips_core", "clips_normals", "clips_air", "clips_kaito", "clips_ren"]

scene = bpy.context.scene
rig = next(o for o in scene.objects if o.type == 'ARMATURE')
body = max((o for o in scene.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)),
           key=lambda o: len(o.data.vertices))
rig.animation_data_create()
poser = Poser(rig)
names = {g.index: g.name for g in body.vertex_groups}


def side_verts(side, bones):
    """Vertices owned by the side's bones and not shared with the other leg (the crotch is weighted to both)."""
    other = "Right" if side == "Left" else "Left"
    found = set()
    for v in body.data.vertices:
        w = {names.get(g.group, ""): g.weight for g in v.groups if g.weight > 0.02}
        if w and max(w, key=w.get) in {side + b for b in bones} and not any(n.startswith(other) for n in w):
            found.add(v.index)
    return found


leg = {s: side_verts(s, ("UpperLeg", "LowerLeg", "Foot", "Toes")) for s in ("Left", "Right")}
foot = {s: side_verts(s, ("Foot", "Toes")) for s in ("Left", "Right")}
faces = {s: [p.index for p in body.data.polygons if all(i in leg[s] for i in p.vertices)] for s in leg}
# The leg surface is open at the top of the thigh; past that edge "inside" means nothing, so skip the faces there.
# Vertices are welded by position first, otherwise every UV seam and panel edge would count as an opening.
spots = {}
weld = [spots.setdefault(tuple(round(c, 4) for c in v.co), v.index) for v in body.data.vertices]
rim = {}
for s, fs in faces.items():
    polys = [[weld[i] for i in body.data.polygons[f].vertices] for f in fs]
    used = {}
    for poly in polys:
        for a, b in zip(poly, poly[1:] + poly[:1]):
            key = (min(a, b), max(a, b))
            used[key] = used.get(key, 0) + 1
    hip_z = rig.data.bones[f"{s}UpperLeg"].head_local.z
    knee_z = rig.data.bones[f"{s}LowerLeg"].head_local.z
    top = hip_z + (knee_z - hip_z) * 0.35
    edge = {v for k, n in used.items() if n == 1 for v in k if body.data.vertices[v].co.z > top}
    rim[s] = {k for k, poly in enumerate(polys) if edge & set(poly)}
    print("faces", s, len(fs), "rim", len(rim[s]))
floor = min((body.matrix_world @ v.co).z for v in body.data.vertices)

out = open(REPORT, "w")
dg = bpy.context.evaluated_depsgraph_get()
for mod in MODULES:
    for name, clip in importlib.import_module(mod).CLIPS.items():
        if ONLY and name != ONLY:
            continue
        act = bpy.data.actions.new(name)
        rig.animation_data.action = act
        poser.write(clip)
        if len(act.slots):
            rig.animation_data.action_slot = act.slots[0]
        parts = []
        for f in range(0, clip["frames"] + 1, STEP):
            scene.frame_set(f)
            dg.update()
            ev = body.evaluated_get(dg)
            me = ev.to_mesh()
            co = [ev.matrix_world @ v.co for v in me.vertices]
            count, deep = 0, 0.0
            for a, b in (("Left", "Right"), ("Right", "Left")):
                bvh = BVHTree.FromPolygons(co, [tuple(me.polygons[i].vertices) for i in faces[b]])
                for i in leg[a]:
                    loc, normal, face, dist = bvh.find_nearest(co[i], 0.12)
                    if loc is not None and face not in rim[b]:
                        d = (co[i] - loc).dot(normal)
                        # inside only if the nearest surface really faces away from the point
                        if d < -0.005 and -d > 0.8 * dist:
                            count += 1
                            deep = max(deep, -d)
            low = {s: (min(co[i].z for i in foot[s]) - floor) * 100 for s in foot}
            ev.to_mesh_clear()
            text = f"f{f}[L{low['Left']:+.0f} R{low['Right']:+.0f}]"
            parts.append(text + (f"!{count}v/{deep * 100:.1f}cm" if count else ""))
        out.write(f"{mod}.{name}: {' '.join(parts)}\n")
        out.flush()
out.write("DONE\n")
out.close()
