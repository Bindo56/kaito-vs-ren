r"""Step 14: exports the modular fighter to Unity, one FBX per piece, all on the same skeleton.

Run: run.ps1 export_unity.py -Blend out\Accessories_Ren.blend <unity Assets/_Project/Art/Characters/Modular folder> [piece,piece...]
With piece names it writes only those FBX files and leaves the textures, the manifest and every other piece alone.
Writes Body.fbx (skeleton, skin, eyeballs, mouth; Humanoid in Unity), one FBX per piece (skinned, no avatar), the textures,
and manifest.json (pieces, their materials and texture files, which body areas each piece hides).
Every mesh keeps UV1_Skin (uv0) and UV2_Gradient (uv1). The body also gets UV3_Hide (uv2): u holds a bit per piece that
covers that skin (Kaito: 1 trousers, 2 jacket, 4 gloves, 8 wraps; Ren: 16 trousers, 32 coat, 64 gauntlets, 128 wraps, 256 arm band), so the fighter shader can clip it while the piece is worn.
Phys_* bones (belt and headband tails) only go into the piece that owns them; Unity grafts them onto the body skeleton.
"""
import bpy, sys, os, json, shutil
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from open_palms import open_palms, pad_palms, tuck_skin, cover_skin, round_fingers, fist_flesh
from proportions import reshape
from face_shapes import face_shapes

A = sys.argv[sys.argv.index("--") + 1:]; DST = A[0]; ONLY = A[1].split(",") if len(A) > 1 else None; os.makedirs(os.path.join(DST, "Textures"), exist_ok=True)
log = logger(os.path.join(HERE, "out", "export_log.txt"))
rig = bpy.data.objects["FighterRig"]; body = bpy.data.objects["Body"]
open_palms(bpy.data.objects); pad_palms(body, rig); cover_skin(body, rig); tuck_skin(body, rig); round_fingers(body); fist_flesh(body, rig)
reshape(rig)                                                 # last: the steps above measure the original hands
face_shapes(bpy.data.objects, log)                           # measured on the finished head
HIDE = {"Under_Trousers": 1, "Under_Jacket": 2, "Under_Gloves": 4, "Under_Wraps": 8,
        "Under_Trousers_Ren": 16, "Under_Coat_Ren": 32, "Under_Gauntlets_Ren": 64, "Under_Wraps_Ren": 128, "Under_ArmBand_Ren": 256}
PIECES = {                                                    # file: (objects, slot, body bits it hides, slots it hides, owned Phys prefix)
    "Body": (["Body", "Eyeballs", "Cornea", "Teeth", "Gums", "Tongue"], "body", 0, [], None),
    "Shorts": (["Shorts"], "underwear", 0, [], None),
    "Face_Kaito": (["Iris_Kaito", "Brows_Kaito"], "face", 0, [], None),
    "Face_Ren": (["Iris_Ren", "Brows_Ren"], "face", 0, [], None),
    "Hair_Kaito": (["Hair_Kaito"], "hair", 0, [], None),
    "Hair_Ren": (["Hair_Ren"], "hair", 0, [], None),
    "Trousers_Kaito": (["Trousers_Kaito"], "legs", 1, ["underwear"], None),
    "Jacket_Kaito": (["Jacket_Kaito"], "torso", 2, [], None),
    "Belt_Kaito": (["Belt_Kaito"], "belt", 0, [], "Phys_Belt"),
    "Gloves_Kaito": (["Gloves_Kaito"], "hands", 4, [], None),
    "Headband_Kaito": (["Headband_Kaito"], "headwear", 0, [], "Phys_Band"),
    "Wraps_Kaito": (["Wraps_Kaito"], "feet", 8, [], None),
    "Trousers_Ren": (["Trousers_Ren"], "legs", 16, ["underwear"], None),
    "Coat_Ren": (["Coat_Ren"], "torso", 32, [], "Phys_Coat"),
    "Sash_Ren": (["Sash_Ren"], "belt", 0, [], "Phys_Sash"),
    "Gauntlets_Ren": (["Gauntlets_Ren"], "hands", 64, [], None),
    "Wraps_Ren": (["Wraps_Ren"], "feet", 128, [], None),
    "ArmBand_Ren": (["ArmBand_Ren"], "arms", 256, [], None),
    "HairCord_Ren": (["HairCord_Ren"], "headwear", 0, [], "Phys_Cord"),
}

# ---------------------------------------------------------------- hide bits on the body
me = body.data; bits = np.zeros(len(me.vertices)); gi = {g.index: g.name for g in body.vertex_groups}
for v in me.vertices:
    for g in v.groups:
        if gi[g.group] in HIDE and g.weight > .5:
            bits[v.index] += HIDE[gi[g.group]]
lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv)
if "UV3_Hide" in me.uv_layers: me.uv_layers.remove(me.uv_layers["UV3_Hide"])
l3 = me.uv_layers.new(name="UV3_Hide", do_init=False); l3.data.foreach_set("uv", np.stack([bits[lv], np.zeros(len(lv))], 1).astype(np.float32).ravel())
log("body uv layers", [l.name for l in me.uv_layers], "points hidden by", {k: int((bits.astype(int) & b > 0).sum()) for k, b in HIDE.items()})

# ---------------------------------------------------------------- materials and textures
for on, tex in (("Iris_Kaito", "T_Iris_Blue"), ("Iris_Ren", "T_Iris_Red")):  # each fighter's lens gets its own material for Unity
    im = bpy.data.images.load(os.path.join(TEX, tex + ".png")); m = material("M_" + on, (1, 1, 1), .2, im); o = bpy.data.objects[on]; o.data = o.data.copy(); o.data.materials.clear(); o.data.materials.append(m)
bpy.data.objects["Brows_Kaito"].data.materials[0].name = "Brows_Kaito"
def tex_into(sock, seen=None):
    """first image found upstream of a socket"""
    seen = seen or set()
    for l in sock.links:
        n = l.from_node
        if n in seen: continue
        seen.add(n)
        if n.type == 'TEX_IMAGE' and n.image: return n.image
        for i in n.inputs:
            r = tex_into(i, seen)
            if r: return r
    return None
def copy(im):
    if im is None: return None
    if ONLY: return os.path.basename(im.filepath)
    src = bpy.path.abspath(im.filepath); name = os.path.basename(src)
    if os.path.exists(src): shutil.copyfile(os.path.join(TEX, INKED[name]) if name in INKED else src, os.path.join(DST, "Textures", name))
    else: log("missing image", im.name, src); return None
    return name
INKED = {"T_Gloves_Kaito_Color.png": "T_Gloves_Kaito_Waves.png", "T_Gauntlets_Ren_Color.png": "T_Gauntlets_Ren_Flames.png",  # paint_ink.py
         "T_Skin_Normal.png": "T_Skin_Normal_Depth.png", "T_Skin_Mask.png": "T_Skin_Mask_Depth.png"}  # paint_depth.py
mats = {}
for name, (objs, *_rest) in PIECES.items():
    for on in objs:
        for m in bpy.data.objects[on].data.materials:
            if m is None or m.name in mats: continue
            p = m.node_tree.nodes.get("Principled BSDF") if m.use_nodes else None
            if p is None: mats[m.name] = {"color": None}; continue
            base = tex_into(p.inputs["Base Color"]); nrm = tex_into(p.inputs["Normal"]); rough = tex_into(p.inputs["Roughness"]); alpha = tex_into(p.inputs["Alpha"])
            tint = [1.0, 1.0, 1.0] if base is not None else list(p.inputs["Base Color"].default_value)[:3]
            for n in m.node_tree.nodes:                       # hair and brows: texture multiplied by a colour
                if n.type == 'MIX' and n.data_type == 'RGBA': tint = list(n.inputs["B"].default_value)[:3]
            mats[m.name] = {"color": copy(base), "normal": copy(nrm), "mask": copy(rough) if rough is not None and rough != base else None,
                            "alphaClip": alpha is not None or p.inputs["Alpha"].default_value < .99, "tint": tint, "smoothness": 1 - p.inputs["Roughness"].default_value,
                            "transparent": p.inputs["Alpha"].default_value < .99 and alpha is None, "alpha": p.inputs["Alpha"].default_value}
if not ONLY:
    for who in ("Kaito", "Ren"): shutil.copyfile(os.path.join(TEX, f"T_Skin_{who}_Depth.png"), os.path.join(DST, "Textures", f"T_Skin_{who}_Color.png"))  # tattooed skins with depth
    for kind in ("Normal", "Mask"): shutil.copyfile(os.path.join(TEX, f"T_Skin_Kaito_{kind}_Depth.png"), os.path.join(DST, "Textures", f"T_Skin_Kaito_{kind}.png"))  # his face is drawn, Ren's is not
log("materials", json.dumps(mats, indent=1))

# ---------------------------------------------------------------- one FBX per piece
# The fighter is modelled facing -Y; Unity's Humanoid wants the T-pose facing +Z, which is Blender +Y here.
# Turning the rig (every piece is parented to it) half round puts the front where the clips expect it.
import math
assert all(bpy.data.objects[o].parent == rig for objs, *_ in PIECES.values() for o in objs), "every exported mesh must be parented to FighterRig"
rig.rotation_euler = (0, 0, math.pi); bpy.context.view_layer.update()
deform = {b.name: b.use_deform for b in rig.data.bones}
for name, (objs, slot, hide, hides, phys) in PIECES.items():
    if ONLY and name not in ONLY: continue
    for b in rig.data.bones:
        b.use_deform = deform[b.name] and (not b.name.startswith("Phys_") or (phys is not None and b.name.startswith(phys)))
    activate(rig, *[bpy.data.objects[o] for o in objs])
    bpy.ops.export_scene.fbx(filepath=os.path.join(DST, f"{name}.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        add_leaf_bones=False, use_armature_deform_only=True, mesh_smooth_type='FACE', bake_anim=False, path_mode='STRIP')
    tris = sum(2 * len(bpy.data.objects[o].data.polygons) if all(len(p.vertices) == 4 for p in bpy.data.objects[o].data.polygons) else sum(len(p.vertices) - 2 for p in bpy.data.objects[o].data.polygons) for o in objs)
    log("exported", name, objs, "triangles", tris)
for b in rig.data.bones:
    b.use_deform = deform[b.name]
man = {"pieces": [{"name": n, "objects": o, "slot": s, "hideBits": h, "hidesSlots": hp, "phys": ph,
        "materials": sorted({m.name for x in o for m in bpy.data.objects[x].data.materials if m})} for n, (o, s, h, hp, ph) in PIECES.items()], "materials": [dict(name=k, **v) for k, v in mats.items()]}
if not ONLY: json.dump(man, open(os.path.join(DST, "manifest.json"), "w"), indent=1)
log("DONE")
