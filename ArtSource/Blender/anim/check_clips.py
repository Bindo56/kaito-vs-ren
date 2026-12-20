"""Finds where arms sink into the body in the clips: for every clip and frame it skins the mesh and measures how
deep hand and forearm vertices go inside the torso surface.
Run: blender -b <Fighter.blend> --factory-startup -P check_clips.py -- <report.txt> [module ...] [--step N]"""
import importlib, os, sys
import bpy
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from pose_lib import Poser  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
REPORT = argv[0]
STEP = int(argv[argv.index("--step") + 1]) if "--step" in argv else 1
MODULES = [a for a in argv[1:] if not a.startswith("--") and not a.isdigit()] or \
    ["clips_basic", "clips_core", "clips_normals", "clips_air"]

TORSO = {"Hips", "Spine", "Chest", "UpperChest", "Neck", "LeftShoulder", "RightShoulder"}
ARM = {f"{s}{b}" for s in ("Left", "Right") for b in ("LowerArm", "Hand")} | \
      {f"{s}{f}{seg}" for s in ("Left", "Right") for f in ("Thumb", "Index", "Middle", "Ring", "Little")
       for seg in ("Proximal", "Intermediate", "Distal")}

scene = bpy.context.scene
rig = next(o for o in scene.objects if o.type == 'ARMATURE')
body = max((o for o in scene.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)),
           key=lambda o: len(o.data.vertices))
rig.animation_data_create()
poser = Poser(rig)

# classify vertices by their strongest bone
names = {g.index: g.name for g in body.vertex_groups}
owner = {}
for v in body.data.vertices:
    if v.groups:
        g = max(v.groups, key=lambda g: g.weight)
        owner[v.index] = names.get(g.group, "")
torso_v = {i for i, n in owner.items() if n in TORSO}
arm_v = [i for i, n in owner.items() if n in ARM]
torso_faces = [p.index for p in body.data.polygons if all(i in torso_v for i in p.vertices)]
print("verts torso", len(torso_v), "arm", len(arm_v), "torso faces", len(torso_faces))

out = open(REPORT, "w")
dg = bpy.context.evaluated_depsgraph_get()
for mod in MODULES:
    clips = importlib.import_module(mod).CLIPS
    for name, clip in clips.items():
        act = bpy.data.actions.new(name)
        rig.animation_data.action = act
        for frame, pose in clip["keys"]:
            poser.apply(pose, frame)
        if len(act.slots):
            rig.animation_data.action_slot = act.slots[0]
        worst = []
        for f in range(0, clip["frames"] + 1, STEP):
            scene.frame_set(f)
            dg.update()
            ev = body.evaluated_get(dg)
            me = ev.to_mesh()
            co = [ev.matrix_world @ v.co for v in me.vertices]
            tris = [tuple(me.polygons[i].vertices) for i in torso_faces]
            bvh = BVHTree.FromPolygons(co, tris)
            deep, count, who = 0.0, 0, ""
            for i in arm_v:
                hit = bvh.find_nearest(co[i])
                if hit[0] is None:
                    continue
                d = (co[i] - hit[0]).dot(hit[1])
                if d < -0.005 and hit[3] < 0.12:
                    count += 1
                    if -d > deep:
                        deep, who = -d, owner[i]
            ev.to_mesh_clear()
            if count:
                worst.append((f, count, deep, who))
        line = f"{mod}.{name}: " + ("ok" if not worst else
               " ".join(f"f{f}:{c}v/{d*100:.1f}cm({w})" for f, c, d, w in worst))
        print(line); out.write(line + "\n"); out.flush()
out.close()
print("DONE")
