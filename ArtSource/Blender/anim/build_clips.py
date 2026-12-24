"""Builds fighter clips from pose tables and exports one FBX per clip for Unity (Humanoid, retargets to both fighters).
Run: blender -b <Fighter.blend> --factory-startup -P build_clips.py -- <out_dir> <fbx_dir> [module=clips_basic]
With live:Shared, live:Kaito or live:Ren as the module it builds that folder's clips as the game plays them (clips_live.py);
CLIPS=<regex> in the environment picks clips by name; live:Shared:0/2 and live:Shared:1/2 are the two halves, to run side by side.
Writes <out_dir>/Fighter_Anim.blend (actions, open it to tweak keys by hand), preview PNGs and <fbx_dir>/<Clip>.fbx."""
import importlib, math, os, sys
import re
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from pose_lib import Poser  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
OUT, FBX_DIR = argv[0], argv[1]
MODULE = argv[2] if len(argv) > 2 else "clips_basic"
PREVIEW = "--no-preview" not in argv
os.makedirs(OUT, exist_ok=True); os.makedirs(FBX_DIR, exist_ok=True)
if MODULE.startswith("live:"):
    group, _, part = MODULE[5:].partition(":")
    clips = importlib.import_module("clips_live").table(group, *(int(n) for n in (part or "0/1").split("/")))
    only = re.compile(os.environ.get("CLIPS", ""))  # e.g. CLIPS=^623|^Knockdown builds just those
    clips = {name: clip for name, clip in clips.items() if only.search(name)}
else:
    clips = importlib.import_module(MODULE).CLIPS

scene = bpy.context.scene
scene.render.fps = 60
rig = next(o for o in scene.objects if o.type == 'ARMATURE')
rig.animation_data_create()
poser = Poser(rig)
log = open(os.path.join(OUT, "build_log.txt"), "w")

# ---------------------------------------------------------------- preview camera (orthographic, workbench)
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'
scene.display.shading.color_type = 'MATERIAL'
scene.render.resolution_x, scene.render.resolution_y = 540, 720
scene.render.film_transparent = False
target = bpy.data.objects.new("PreviewTarget", None); scene.collection.objects.link(target)
target.location = (0, 0, 0.9)
cams = {}
for name, loc in (("side", (4.0, 0.0, 0.95)), ("front", (1.6, -3.2, 1.05))):
    cd = bpy.data.cameras.new(f"Prev_{name}"); cd.type = 'ORTHO'; cd.ortho_scale = 2.1
    cam = bpy.data.objects.new(f"Prev_{name}", cd); scene.collection.objects.link(cam)
    cam.location = loc
    c = cam.constraints.new('TRACK_TO'); c.target = target; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
    cams[name] = cam
for o in scene.objects:  # hide build-time cameras/lights from older scripts
    if o.type == 'CAMERA' and o.name not in ("Prev_side", "Prev_front"):
        o.hide_render = True

# A second root object keeps the armature from being collapsed into the FBX root on import, so a clip file
# has the same hierarchy as the character model (file root > armature > Hips) and can share its avatar.
anchor = bpy.data.objects.new("ClipAnchor", None)
scene.collection.objects.link(anchor)

for clip_name, clip in clips.items():
    act = bpy.data.actions.new(clip_name)
    act.use_fake_user = True
    rig.animation_data.action = act
    poser.write(clip)
    if len(act.slots):
        rig.animation_data.action_slot = act.slots[0]
    scene.frame_start, scene.frame_end = 0, clip["frames"]
    log.write(f"{clip_name}: {len(clip['keys'])} keys, {clip['frames']} frames\n")

    if PREVIEW:
        # every key frame (so strike poses are always rendered), plus a coarse sweep for the in-betweens
        step = 2 if clip["frames"] <= 20 else 6
        shots = sorted({k for k, _ in clip["keys"]} | set(range(0, clip["frames"] + 1, step)))
        for cam_name, cam in cams.items():
            scene.camera = cam
            for f in shots:
                scene.frame_set(f)
                scene.render.filepath = os.path.join(OUT, "preview", clip_name, cam_name, f"f{f:03d}.png")
                bpy.ops.render.render(write_still=True)

    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True); anchor.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(FBX_DIR, f"{clip_name}.fbx"), use_selection=True, object_types={'ARMATURE', 'EMPTY'},
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        add_leaf_bones=False, use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0, path_mode='STRIP')

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Fighter_Anim.blend"), copy=True)
log.write("DONE\n"); log.close()
