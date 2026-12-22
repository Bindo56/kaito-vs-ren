"""Clay renders of the opened .blend: turnaround, close-ups and deformation poses.
Run: run.ps1 preview.py -Blend out\Body.blend <out_dir> <prefix>"""
import bpy, sys, os, math
from mathutils import Vector
OUT, TAG = sys.argv[sys.argv.index("--") + 1:][:2]
s = bpy.context.scene
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); rig.hide_render = True
s.render.engine = 'BLENDER_EEVEE'
s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 700, 1000, 100
s.view_settings.view_transform = 'AgX'
w = bpy.data.worlds.new("W"); s.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.17, 0.19, 1)
for loc, e, size, col in (((-3, -4, 4), 260, 2, (1, .95, .88)), ((4, -2, 2), 90, 3, (.8, .88, 1)), ((1.5, 4, 3), 260, 2, (.85, .92, 1))):
    l = bpy.data.lights.new("L", 'AREA'); l.energy = e; l.size = size; l.color = col
    o = bpy.data.objects.new("L", l); s.collection.objects.link(o); o.location = loc
    o.rotation_euler = (Vector((0, 0, 1)) - o.location).to_track_quat('-Z', 'Y').to_euler()
cd = bpy.data.cameras.new("C"); cd.type = 'ORTHO'; c = bpy.data.objects.new("C", cd); s.collection.objects.link(c); s.camera = c
def shot(n, loc, tgt, scale):
    c.location = loc; cd.ortho_scale = scale
    c.rotation_euler = (Vector(tgt) - c.location).to_track_quat('-Z', 'Y').to_euler()
    s.render.filepath = os.path.join(OUT, f"{TAG}_{n}.png"); bpy.ops.render.render(write_still=True)
def pose(d):
    for b in rig.pose.bones: b.matrix_basis.identity()
    for n, e in d.items():
        rig.pose.bones[n].rotation_mode = 'XYZ'; rig.pose.bones[n].rotation_euler = e
    bpy.context.view_layer.update()
if TAG.startswith("hair"):                                    # Kaito's long hair with the clothes on: hairA and hairB
    for o in bpy.data.objects:
        if o.name.endswith("_Ren") or o.name == "Shorts":
            o.hide_render = True
    b = bpy.data.objects["Body"]
    for g in ("Under_Trousers", "Under_Jacket"):
        k = b.modifiers.new("Hide", 'MASK'); k.vertex_group = g; k.invert_vertex_group = True; b.modifiers.move(len(b.modifiers) - 1, 0)
    F = (0, .02, 1.71)
    if TAG == "hairA":
        shot("front", (0, -3, 1.70), F, .62); shot("34", (1.9, -2.4, 1.80), F, .62); shot("side", (3, .02, 1.70), (0, .05, 1.71), .62)
    else:
        shot("temple", (3, -.3, 1.68), (.07, 0, 1.66), .22)
        shot("back", (-1.8, 2.6, 1.85), (0, .04, 1.71), .62); shot("low", (-1.6, -2.6, 1.35), F, .62); shot("body", (2.2, -5.5, 1.2), (0, 0, 1.02), 2.1)
    sys.exit()
def aim(d):
    """swing bones to point along world directions, parents first"""
    for n, to in d:
        b = rig.pose.bones[n]; q = (b.tail - b.head).rotation_difference(Vector(to)); m = b.matrix.copy()
        r = (q.to_matrix() @ m.to_3x3()).to_4x4(); r.translation = m.translation; b.matrix = r; bpy.context.view_layer.update()
if TAG.startswith(("jacket", "belt", "gloves", "band")):                                  # jacketA: standing, jacketB: fight poses, jacketC and jacketD: close-ups while moving
    for o in bpy.data.objects:
        if o.name.endswith("_Ren") or o.name == "Shorts":
            o.hide_render = True
    b = bpy.data.objects["Body"]
    for g in ("Under_Trousers", "Under_Jacket", "Under_Gloves", "Under_Wraps"):
        if g in b.vertex_groups:
            k = b.modifiers.new("Hide", 'MASK'); k.vertex_group = g; k.invert_vertex_group = True; b.modifiers.move(len(b.modifiers) - 1, 0)
    LEG = {"LeftUpperLeg": (-1.6, 0, 0), "LeftLowerLeg": (1.9, 0, 0), "RightUpperLeg": (-1.4, 0, 0), "RightLowerLeg": (1.9, 0, 0)}
    guard = [("LeftUpperArm", (.35, -.45, -.8)), ("LeftLowerArm", (-.2, -.7, .75)), ("RightUpperArm", (-.45, -.2, -.85)), ("RightLowerArm", (.3, -.7, .7))]
    punch = [("LeftUpperArm", (.12, -1, -.05)), ("LeftLowerArm", (-.05, -1, .02)), ("RightUpperArm", (-.5, .35, -.8)), ("RightLowerArm", (.25, -.9, .3))]
    upper = [("LeftUpperArm", (.25, -.35, .9)), ("LeftLowerArm", (-.1, -.2, 1)), ("RightUpperArm", (-.45, -.1, -.85)), ("RightLowerArm", (.3, -.7, .7))]
    def fist(extra={}):
        d = {}
        for a in ("Left", "Right"):
            for f in ("Index", "Middle", "Ring", "Little"):
                for k in ("Proximal", "Intermediate", "Distal"):
                    d[a + f + k] = (1.3, 0, 0)
            d[a + "ThumbIntermediate"] = (.6, 0, 0); d[a + "ThumbDistal"] = (.6, 0, 0)
        pose({**d, **extra})
    if TAG == "bandA":
        F = (0, .02, 1.66)
        shot("front", (0, -3, 1.68), F, .55); shot("34", (1.9, -2.4, 1.78), F, .55); shot("back", (-1.8, 2.6, 1.75), (0, .05, 1.6), .6)
        shot("side", (3, .02, 1.68), (0, .05, 1.62), .6); shot("feet", (1.6, -4, .7), (0, -.02, .14), .62); shot("ankle", (3, -1.2, .4), (.18, 0, .13), .3)
    elif TAG == "bandB":
        pose({"Head": (.3, .6, 0), "Neck": (.2, .2, 0)}); shot("turn", (1.6, -2.6, 1.7), (0, .02, 1.6), .6)
        pose({"LeftUpperLeg": (-1.9, 0, 0)}); aim(guard); shot("kick", (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose({"LeftUpperLeg": (-1.6, 0, 0), "LeftLowerLeg": (1.9, 0, 0), "RightUpperLeg": (-1.4, 0, 0), "RightLowerLeg": (1.9, 0, 0)}); shot("crouchf", (2.5, -3, .6), (0, 0, .2), .8)
        pose({"LeftFoot": (.7, 0, 0), "RightFoot": (-.5, 0, 0)}); shot("point", (3, -1.5, .4), (.1, 0, .13), .55)
        pose({"Chest": (.4, 0, 0), "Head": (.5, 0, 0)}); shot("bow", (3, 2, 1.8), (0, .05, 1.5), .7); pose({}); shot("full", (2.2, -5.5, 1.2), (0, 0, .92), 2.1)
    elif TAG == "glovesA":
        shot("front", (0, -6, .9), (0, 0, .92), 1.9); shot("back", (2.5, -.4, .9), (.46, -.05, .85), .32); shot("thumb", (1.0, -2.6, .95), (.45, -.07, .85), .32)
        shot("cuff", (2.5, 1.5, 1.05), (.44, 0, .9), .32); pose({"LeftUpperArm": (0, 0, -1.2)}); shot("palm", (-.4, -2.5, 1.9), (.62, -.05, 1.2), .45)
        shot("rback", (-2.5, -.4, .9), (-.46, -.05, .85), .32)
    elif TAG == "glovesB":
        fist(); aim(guard); shot("guard", (3, -4.5, 1.5), (0, -.1, 1.2), 1.0); shot("fistc", (1.5, -3, 1.6), (.12, -.3, 1.25), .45)
        fist(); aim(punch); shot("punch", (2.5, -4, 1.5), (.1, -.4, 1.3), 1.0); shot("punchc", (1.5, -2, 1.7), (.15, -.65, 1.30), .35)
        fist(); shot("fistdown", (2.5, -1.5, .9), (.46, -.05, .85), .35); pose({"LeftHand": (.9, 0, 0)}); shot("bend", (2.5, -1.5, .9), (.46, -.05, .87), .35)
    elif TAG == "beltA":
        shot("front", (0, -6, .9), (0, 0, .92), 1.9); shot("34", (4, -4.5, 1.1), (0, 0, .92), 1.9); shot("back", (-2.5, 6, 1.1), (0, 0, .92), 1.9)
        shot("knot", (1.2, -4, 1.2), (0, -.1, .88), .5); shot("side", (4, -.6, 1.0), (0, 0, .88), .6); shot("top", (1.5, -3, 2.4), (0, 0, .96), .6)
    elif TAG == "beltB":
        pose({"LeftUpperLeg": (-.5, 0, 0), "LeftLowerLeg": (.5, 0, 0), "RightUpperLeg": (.35, 0, 0), "RightLowerLeg": (.3, 0, 0), "Chest": (0, -.3, 0)}); aim(punch); shot("punch", (4, -4.5, 1.3), (0, -.15, .95), 2.0)
        pose({"LeftUpperLeg": (-1.9, 0, 0)}); aim(guard); shot("kick", (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose(LEG); aim(guard); shot("crouch", (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose({"LeftUpperLeg": (-1.9, 0, 0)}); shot("k1", (1.2, -4, 2.2), (.03, 0, .95), .85); pose(LEG); shot("c1", (2.5, -4, 1.6), (0, 0, .95), .85)
        pose({"Spine": (.5, 0, 0), "Chest": (.3, 0, 0)}); shot("bow", (4, -2, 1.2), (0, -.1, .95), 1.2)
    elif TAG == "jacketA":
        shot("front", (0, -6, .9), (0, 0, .92), 1.9)
        shot("34", (4, -4.5, 1.1), (0, 0, .92), 1.9)
        shot("back", (-2.5, 6, 1.1), (0, 0, .92), 1.9)
        shot("chest", (1.2, -4, 1.5), (.02, 0, 1.24), .85)
    elif TAG == "jacketB":
        pose({"LeftUpperLeg": (-.5, 0, 0), "LeftLowerLeg": (.5, 0, 0), "RightUpperLeg": (.35, 0, 0), "RightLowerLeg": (.3, 0, 0), "Chest": (0, -.3, 0)}); aim(punch); shot("punch", (4, -4.5, 1.3), (0, -.15, .95), 2.0)
        pose({"LeftUpperLeg": (-1.9, 0, 0)}); aim(guard); shot("kick", (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose(LEG); aim(guard); shot("crouch", (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose({"LeftUpperLeg": (-.3, 0, 0)}); aim(upper); shot("upper", (2, -5.5, 1.1), (0, 0, 1.08), 2.2)
    elif TAG == "jacketC":
        shot("neck", (-1.8, -3, 2.3), (0, 0, 1.45), .55); shot("nape", (1.5, 4, 2.2), (0, 0, 1.30), .75); shot("collar", (3, 2.4, 2.6), (.03, .03, 1.48), .34)
        pose({}); aim(punch); shot("arm", (3.5, -2, 1.9), (.12, -.1, 1.33), .75)
        pose({}); aim(upper); shot("pit", (3.0, -4, 1.0), (.1, 0, 1.3), .8)
    else:
        pose({"LeftUpperLeg": (-1.9, 0, 0)}); shot("k1", (1.2, -4, 2.2), (.03, 0, .95), .85); shot("k2", (3, 3, 1.4), (.03, 0, .95), .85)
        pose(LEG); shot("c1", (2.5, -4, 1.6), (0, 0, .95), .85)
        pose({"RightUpperLeg": (-1.9, 0, 0)}); shot("k3", (-3.5, -3, 1.6), (0, 0, .95), .85)
    sys.exit()
if TAG.startswith("ren"):                                     # Ren's outfit: renA standing, renB fight poses
    names = {o.name for o in bpy.data.objects}
    for o in bpy.data.objects:
        if o.name.endswith("_Kaito") or (o.name == "Shorts" and "Trousers_Ren" in names):
            o.hide_render = True
    b = bpy.data.objects["Body"]
    for g in [g.name for g in b.vertex_groups if g.name.startswith("Under_") and g.name.endswith("_Ren")]:
        k = b.modifiers.new("Hide", 'MASK'); k.vertex_group = g; k.invert_vertex_group = True; b.modifiers.move(len(b.modifiers) - 1, 0)
    if TAG == "renC":                                         # close-ups of the small pieces
        hl = Vector(rig.matrix_world @ rig.data.bones["LeftHand"].head_local) if (rig := bpy.data.objects.get("FighterRig")) else Vector((.6, 0, .9))
        shot("handback", hl + Vector((1.5, .4, .3)), hl, .38); shot("handfront", hl + Vector((.2, -1.6, .1)), hl, .38)
        shot("headback", (0, 4, 1.75), (0, 0, 1.60), .45); shot("arm", (-2.5, -3, 1.3), (-.25, 0, 1.25), .5)
        shot("sash", (1.5, -3.5, .95), (.08, 0, .85), .6); shot("shin", (1.5, -3.5, .3), (.1, 0, .22), .55)
    elif TAG == "renA":
        shot("front", (0, -6, .9), (0, 0, .92), 1.95); shot("34", (4, -4.5, 1.1), (0, 0, .92), 1.95)
        shot("back", (-2.5, 6, 1.1), (0, 0, .92), 1.95); shot("side", (6, 0, 1.0), (0, 0, .92), 1.95)
        shot("legs", (2.0, -4, .6), (.05, 0, .45), .8); shot("torso", (1.2, -4, 1.5), (0, 0, 1.25), .8)
    else:
        P = {"crouch": {"LeftUpperLeg": (-1.6, 0, 0), "LeftLowerLeg": (1.9, 0, 0), "RightUpperLeg": (-1.4, 0, 0), "RightLowerLeg": (1.9, 0, 0)},
             "kick": {"LeftUpperLeg": (-1.9, 0, 0)}, "knee": {"LeftUpperLeg": (-1.7, 0, 0), "LeftLowerLeg": (2.0, 0, 0)},
             "step": {"LeftUpperLeg": (-.7, 0, 0), "LeftLowerLeg": (.5, 0, 0), "RightUpperLeg": (.45, 0, 0), "RightLowerLeg": (.35, 0, 0)}}
        for n, d in P.items():
            pose(d); shot(n, (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose(P["crouch"]); shot("crouchback", (-3, 4.5, 1.4), (0, 0, .8), 1.7)
        pose({"LeftUpperArm": (0, 0, -1.2), "RightUpperArm": (0, 0, 1.2), "Spine": (.3, 0, 0), "Chest": (.2, 0, .3)}); shot("twist", (3, -5, 1.4), (0, 0, 1.1), 2.0)
    sys.exit()
if TAG.startswith("skin"):                                    # textured body: one half of the shots per run (skinA, skinB)
    for o in bpy.data.objects:
        if o.name.endswith("_Ren"):
            o.hide_render = True
    if TAG == "skinA":
        shot("front", (0, -6, .9), (0, 0, .88), 1.9)
        shot("34", (4, -4.5, 1.1), (0, 0, .88), 1.9)
        shot("back", (-2.5, 6, 1.1), (0, 0, .88), 1.9)
        shot("chest", (1.2, -3, 1.4), (0, 0, 1.22), .62)
    else:
        shot("face", (1.0, -3, 1.66), (0, -.02, 1.63), .33)
        shot("neck", (-2.4, -2.2, 1.6), (0, 0, 1.52), .42)
        shot("nape", (1.8, 2.6, 1.8), (0, .02, 1.5), .45)
        shot("hand", (1.6, -2.5, .85), (.46, -.05, .84), .32)
    sys.exit()
if TAG.startswith("trousers"):                                # trousersA: standing, trousersB: fight poses
    for o in bpy.data.objects:
        if o.name.endswith("_Ren") or o.name == "Shorts":
            o.hide_render = True
    b = bpy.data.objects["Body"]; k = b.modifiers.new("Hide", 'MASK'); k.vertex_group = "Under_Trousers"; k.invert_vertex_group = True
    b.modifiers.move(len(b.modifiers) - 1, 0)
    if TAG == "trousersC":                                    # close-ups of the waist and hem while bent
        for n, d, loc, at in (("w1", {"LeftUpperLeg": (-1.9, 0, 0)}, (1.2, -4, 2.6), (.03, 0, .95)), ("w2", {"LeftUpperLeg": (-1.9, 0, 0)}, (2, 4, 1.8), (.03, 0, .95)),
                              ("w3", {"LeftUpperLeg": (-1.6, 0, 0), "LeftLowerLeg": (1.9, 0, 0), "RightUpperLeg": (-1.4, 0, 0), "RightLowerLeg": (1.9, 0, 0)}, (-.6, -4, 2.8), (0, -.1, .95)),
                              ("h1", {"LeftUpperLeg": (-1.7, 0, 0), "LeftLowerLeg": (2.0, 0, 0)}, (4, 1.5, .5), (.15, -.2, .75))):
            pose(d); shot(n, loc, at, .75)
        sys.exit()
    if TAG == "trousersA":
        shot("front", (0, -6, .9), (0, 0, .92), 1.9)
        shot("34", (4, -4.5, 1.1), (0, 0, .92), 1.9)
        shot("back", (-2.5, 6, 1.1), (0, 0, .92), 1.9)
        shot("hem", (1.6, -4, .7), (.05, 0, .34), .62)
    else:
        P = {"crouch": {"LeftUpperLeg": (-1.6, 0, 0), "LeftLowerLeg": (1.9, 0, 0), "RightUpperLeg": (-1.4, 0, 0), "RightLowerLeg": (1.9, 0, 0)},
             "kick": {"LeftUpperLeg": (-1.9, 0, 0)}, "knee": {"LeftUpperLeg": (-1.7, 0, 0), "LeftLowerLeg": (2.0, 0, 0)}}
        for n, d in P.items():
            pose(d); shot(n, (4, -4.5, 1.1), (0, 0, .95), 2.0)
        pose({"LeftUpperLeg": (-.7, 0, 0), "LeftLowerLeg": (.5, 0, 0), "RightUpperLeg": (.45, 0, 0), "RightLowerLeg": (.35, 0, 0)}); shot("step", (5, -3, 1), (0, 0, .85), 1.9)
    sys.exit()
if TAG in ("kaito", "ren"):                                   # one fighter's face parts and hair
    for o in bpy.data.objects:
        if o.name.lower().endswith("_ren" if TAG == "kaito" else "_kaito"):
            o.hide_render = True
    F = (0, -.01, 1.64)
    shot("front", (0, -3, 1.64), F, .36)
    shot("34", (1.9, -2.4, 1.72), F, .36)
    shot("side", (3, -.01, 1.64), (0, .03, 1.62), .36)
    shot("back", (-1.8, 2.6, 1.85), (0, .02, 1.61), .40)
    shot("eyes", (.35, -3, 1.66), (.0, -.1, 1.642), .10)
    shot("top", (.9, -2, 3.2), F, .36)
    sys.exit()
if TAG.startswith("head"):
    F = (0, -.03, 1.63)
    shot("front", (0, -3, 1.63), F, .34)
    shot("34", (1.9, -2.4, 1.68), F, .34)
    shot("side", (3, -.03, 1.63), F, .34)
    shot("neck", (-2.2, 2.4, 1.75), (0, 0, 1.55), .5)
    pose({"Head": (0.35, 0.5, 0), "Neck": (0.2, 0.2, 0)})
    shot("turn", (1.2, -2.6, 1.6), (0, -.03, 1.55), .5)
    pose({})
    skin = bpy.data.objects["Body"]; skin.hide_render = True
    shot("mouth", (1.2, -2.6, 1.72), (0, -.06, 1.60), .16)
    skin.hide_render = False
    sys.exit()
shot("front", (0, -6, .9), (0, 0, .88), 1.9)
shot("34", (4, -4.5, 1.1), (0, 0, .88), 1.9)
shot("back", (0, 6, .9), (0, 0, .88), 1.9)
shot("face", (1.2, -3, 1.62), (0, 0, 1.6), .42)
shot("hand", (1.6, -2.5, .85), (.46, -.05, .84), .32)
pose({"LeftUpperLeg": (-1.6, 0, 0), "LeftLowerLeg": (1.9, 0, 0), "RightUpperLeg": (-1.4, 0, 0), "RightLowerLeg": (1.9, 0, 0)})
shot("crouch", (4, -4.5, 1.1), (0, 0, .9), 1.7)
pose({"LeftUpperLeg": (-1.9, 0, 0), "LeftUpperArm": (0, 0, -.9), "LeftLowerArm": (0, 0, -1.2)})
shot("kick", (4, -4.5, 1.1), (0, 0, 1), 2.1)
