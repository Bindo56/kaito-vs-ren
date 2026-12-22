"""Renders chosen frames of clips from the side, for quick contact sheets while posing.
Run: blender -b <Fighter.blend> --factory-startup -P preview_frames.py -- <out_dir> <module> <Clip:frame> [...]
A clip without :frame renders its key frames. Camera "front" is used for names ending in @front, and "game" (the
fighting-game view: from the fighter's right, facing screen right like player 1) for names ending in @game."""
import importlib, os, sys
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from pose_lib import Poser  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
OUT, MODULE, SHOTS = argv[0], argv[1], argv[2:]
os.makedirs(OUT, exist_ok=True)
clips = importlib.import_module(MODULE).CLIPS
scene = bpy.context.scene
rig = next(o for o in scene.objects if o.type == 'ARMATURE')
rig.animation_data_create()
poser = Poser(rig)
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'
scene.render.resolution_x, scene.render.resolution_y = 300, 400
target = bpy.data.objects.new("PreviewTarget", None); scene.collection.objects.link(target)
target.location = (0, 0, 0.95)
cams = {}
for name, loc in (("side", (4.0, -0.3, 1.0)), ("front", (1.6, -3.2, 1.05)), ("game", (-4.0, 0.0, 1.25))):
    cd = bpy.data.cameras.new(name); cd.type = 'ORTHO'; cd.ortho_scale = 2.4
    cam = bpy.data.objects.new(name, cd); scene.collection.objects.link(cam); cam.location = loc
    c = cam.constraints.new('TRACK_TO'); c.target = target; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
    cams[name] = cam
done = set()
for shot in SHOTS:
    cam = "front" if shot.endswith("@front") else "game" if shot.endswith("@game") else "side"
    shot = shot.replace("@front", "").replace("@game", "")
    name, _, fr = shot.partition(":")
    clip = clips[name]
    if name not in done:
        act = bpy.data.actions.new(name); rig.animation_data.action = act
        poser.write(clip)
        if len(act.slots):
            rig.animation_data.action_slot = act.slots[0]
        done = {name}
    frames = [int(fr)] if fr else sorted({k for k, _ in clip["keys"]})
    scene.camera = cams[cam]
    for f in frames:
        scene.frame_set(f)
        scene.render.filepath = os.path.join(OUT, f"{len(os.listdir(OUT)):03d}_{name}_{f:03d}_{cam}.png")
        bpy.ops.render.render(write_still=True)
open(os.path.join(OUT, "DONE"), "w").close()
