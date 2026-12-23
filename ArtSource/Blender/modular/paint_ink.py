r"""Step 22: tattoos on the arms and designs on the gloves. Waves for Kaito, taken from his trouser pattern; flames for Ren.

Run with a Python that has bpy, numpy and Pillow: python paint_ink.py out/Accessories_Ren.blend
Reads T_Skin_Color, T_Gloves_Kaito_Color and T_Gauntlets_Ren_Color and writes, at 1024, T_Skin_Kaito_Color and T_Skin_Ren_Color
(one skin per fighter) and T_Gloves_Kaito_Waves and T_Gauntlets_Ren_Flames, which export_unity.py sends to Unity in place of the
plain gloves. The tattoo is drawn as a sleeve unrolled round the arm from shoulder to wrist, then looked up through the shape of the body.
"""
import os
import sys
import bpy
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__)); TEX = os.path.join(HERE, "textures"); PATTERNS = os.path.join(HERE, "..", "..", "Concept", "Outfits")
SIZE, WORK = 1024, 2048
WIDE, LONG = 1800, 2400                                       # the unrolled sleeve: once round, and shoulder to wrist
NAVY, SEA = (20, 34, 84), (44, 92, 150)
CHAR, EMBER = (34, 17, 18), (150, 30, 20)


def load(folder, name, mode="RGB"):
    return Image.open(os.path.join(folder, name)).convert(mode)


def flame_field(w, h, count, base, height, seed, lean=1.0):
    """Tongue height, place across the tongue, and height above the base, for a row of flames that lean and curl as they rise."""
    x = np.arange(w)[None, :] / w * count
    up = (base - np.arange(h))[:, None].astype(np.float32); u = up / height
    x = x + .30 * np.sin(u * 5.2) * np.clip(u * 1.6, 0, 1) + lean * .55 * np.clip(u, 0, 1.3) ** 1.5
    tongue = np.floor(x)
    tall = np.random.default_rng(seed).uniform(.5, 1, 64); tall[::2] = tall[::2] * .3 + .7; tall[1::2] *= .72
    return tall[tongue.astype(int) % count] * height, x - tongue, up


def flames(field, scale, width):
    tall, across, up = field
    q = np.clip(up / (tall * scale), 0, 1)
    return ((np.abs(across - .5) < .5 * width * (1 - q) ** .62) | (up < tall * .05 * scale)) & (up > 0) & (q < 1)


def sleeve(who):
    """Colour and strength of the ink on the unrolled arm."""
    rgb = np.zeros((LONG, WIDE, 3), np.float32); ink = np.zeros((LONG, WIDE), np.float32)
    if who == "Kaito":
        p = np.asarray(load(PATTERNS, "Pattern_Waves.png", "RGBA").crop((0, 0, 888, 720)).resize((WIDE, 1460), Image.LANCZOS), np.float32)
        top = int(.37 * LONG) - 434; end = min(LONG, top + 1460)
        rgb[top:end] = p[:end - top, :, :3]
        ink[top:end] = (p[..., 3] / 255 * np.clip((205 - p[..., :3].mean(-1)) / 60, 0, 1))[:end - top]  # white lines stay bare skin
        sea = rgb[..., 2] > 140
        rgb = np.where(sea[..., None], SEA, NAVY).astype(np.float32); ink *= np.where(sea, .78, .92)
    else:
        rgb[:] = CHAR
        for base, height, seed in ((.86, 820, 5), (.49, 1130, 11)):  # forearm, then upper arm
            field = flame_field(WIDE, LONG, 7, int(base * LONG), height, seed)
            outer, gap, core = (flames(field, s, w) for s, w in ((1, .97), (.74, .62), (.60, .40)))
            ink = np.where(core, .84, np.where(gap, 0, np.where(outer, .90, ink)))
            rgb[outer & ~core] = CHAR; rgb[core] = EMBER
    soft = Image.fromarray((ink * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.3))
    return rgb, np.asarray(soft, np.float32) / 255


def arm_place(points, bones, side):
    """Where points lie on the sleeve: 0 at the shoulder to 2 at the wrist, and the angle round the arm."""
    place = np.zeros(len(points)); angle = np.zeros(len(points)); best = np.full(len(points), 9.0)
    for k, name in enumerate(("UpperArm", "LowerArm")):
        head = np.array(bones[side + name].head_local); axis = np.array(bones[side + name].tail_local) - head
        size = np.linalg.norm(axis); axis /= size
        rel = points - head; t = rel @ axis / size
        front = np.array([0, -1.0, 0]); front -= axis * (front @ axis); front /= np.linalg.norm(front)
        out = np.cross(axis, front) * (1 if side == "Left" else -1)
        off = np.abs(t - np.clip(t, 0, 1)); nearer = off < best - 1e-9
        place[nearer] = (k + np.clip(t, 0 if k else -.5, 1))[nearer]
        angle[nearer] = np.arctan2(rel @ out, rel @ front)[nearer]; best[nearer] = off[nearer]
    return place, angle


def skin(who, body, rig):
    me = body.data; bones = rig.data.bones; rgb, strength = sleeve(who)
    picture = np.asarray(load(TEX, "T_Skin_Color.png").resize((WORK, WORK), Image.LANCZOS), np.float32)
    co = np.array([v.co[:] for v in me.vertices])
    uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers["UV1_Skin"].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    arm = {g.index for g in body.vertex_groups if g.name.endswith(("UpperArm", "LowerArm"))}
    on_arm = np.array([sum(g.weight for g in v.groups if g.group in arm) for v in me.vertices])
    ink = np.zeros((WORK, WORK), np.float32); colour = np.zeros((WORK, WORK, 3), np.float32)
    me.calc_loop_triangles()
    for t in me.loop_triangles:
        v = list(t.vertices)
        if on_arm[v].max() < .12: continue
        p = uv[list(t.loops)] * WORK; p[:, 1] = WORK - p[:, 1]
        x0, y0 = np.maximum(np.floor(p.min(0) - 1).astype(int), 0); x1, y1 = np.minimum(np.ceil(p.max(0) + 1).astype(int), WORK - 1)
        a, b = p[1] - p[0], p[2] - p[0]; area = a[0] * b[1] - a[1] * b[0]
        if abs(area) < 1e-9 or x1 <= x0 or y1 <= y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        rx, ry = X + .5 - p[0][0], Y + .5 - p[0][1]
        s, u = (rx * b[1] - ry * b[0]) / area, (a[0] * ry - a[1] * rx) / area
        inside = (s > -.35) & (u > -.35) & (s + u < 1.35)     # a little over the edge, so seams stay closed
        if not inside.any(): continue
        s, u = s[inside], u[inside]
        points = co[v[0]] + s[:, None] * (co[v[1]] - co[v[0]]) + u[:, None] * (co[v[2]] - co[v[0]])
        weight = on_arm[v[0]] + s * (on_arm[v[1]] - on_arm[v[0]]) + u * (on_arm[v[2]] - on_arm[v[0]])
        place, angle = arm_place(points, bones, "Left" if co[v[0]][0] > 0 else "Right")
        ix = ((angle / (2 * np.pi) + .5) * WIDE).astype(int) % WIDE; iy = (place * LONG / 2).astype(int)
        known = (iy >= 0) & (iy < LONG); iy = np.clip(iy, 0, LONG - 1)
        ink[Y[inside], X[inside]] = strength[iy, ix] * np.clip((weight - .5) / .12, 0, 1) * known
        colour[Y[inside], X[inside]] = rgb[iy, ix]
    a = ink[..., None]
    return Image.fromarray((picture * (1 - a) + (colour * .93 + picture * .07) * a).clip(0, 255).astype(np.uint8))


def recolour(picture, dark, light):
    """The two-tone pattern in the glove's own blues; white lines stay white."""
    p = np.asarray(picture).copy(); solid = p[..., 3] > 0
    navy, blue = solid & (p[..., 2] < 120), solid & (p[..., 2] >= 120) & (p[..., 0] < 120)
    p[navy, :3] = dark; p[blue, :3] = light
    return Image.fromarray(p)


def waves_on_gloves():
    im = load(TEX, "T_Gloves_Kaito_Color.png").resize((WORK, WORK), Image.LANCZOS)
    row = recolour(load(PATTERNS, "Pattern_Waves.png", "RGBA").crop((0, 190, 1776, 470)), (44, 98, 176), (126, 186, 236)).resize((900, 142), Image.LANCZOS)
    crest = np.asarray(load(PATTERNS, "Pattern_Crest_Wave.png", "RGBA")).copy(); wave = crest[..., 0] < 100
    crest[wave, :3] = (226, 236, 246); crest[~wave, :3] = (60, 120, 200)
    crest = Image.fromarray(crest).resize((250, 250), Image.LANCZOS)
    for x0, x1, middle, turn in ((60, 912, 570, 20), (1009, 1860, 1350, -20)):  # left hand, right hand mirrored
        r, c = (row, crest) if turn > 0 else (row.transpose(Image.FLIP_LEFT_RIGHT), crest.transpose(Image.FLIP_LEFT_RIGHT))
        r = r.crop((0, 0, x1 - x0, 142)); im.paste(r, (x0, 1752), r)
        c = c.rotate(turn, resample=Image.BICUBIC)
        ImageDraw.Draw(im).ellipse([middle - 128, 1515, middle + 128, 1771], fill=(27, 40, 84)); im.paste(c, (middle - 125, 1518), c)
    return im


def flames_on_gloves():
    im = load(TEX, "T_Gauntlets_Ren_Color.png").resize((WORK, WORK), Image.LANCZOS); h = 480
    for x0, x1, lean in ((250, 960, 1), (1012, 1720, -1)):
        field = flame_field(x1 - x0, h, 8, h - 6, 430, 4, lean)
        for scale, width, rgb in ((1, .98, (196, 38, 22)), (.76, .70, (238, 112, 28)), (.52, .44, (250, 196, 70))):
            im.paste(rgb, (x0, 1636 - h), Image.fromarray((flames(field, scale, width) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1)))
    return im


if __name__ == "__main__":
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(sys.argv[1]))
    body, rig = bpy.data.objects["Body"], bpy.data.objects["FighterRig"]
    for name, im in (("T_Skin_Kaito_Color", skin("Kaito", body, rig)), ("T_Skin_Ren_Color", skin("Ren", body, rig)),
                     ("T_Gloves_Kaito_Waves", waves_on_gloves()), ("T_Gauntlets_Ren_Flames", flames_on_gloves())):
        im.resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(TEX, name + ".png"))
