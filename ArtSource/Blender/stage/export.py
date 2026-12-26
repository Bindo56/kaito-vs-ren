"""
Writes the ink street into the Unity project: one FBX for each part, the drawn pictures packed on 1024 pages, and the paper texture.

    python3 export.py
"""

import math, random, zlib
import numpy as np
import extras, people  # noqa: F401  they add to the parts of the street
from street import CHUNKS, MATS
from ink_kit import HERE, hexc
from PIL import Image, ImageDraw
import bpy, os

OUT = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Art/Stages/InkStreet"))
PAGE, PAD, CELL = 1024, 4, 16
REPEATS = ("pt_", "worn")  # these fill walls and floors, so they keep a texture of their own


def shrunk(name, im):
    """Pictures at the size they are seen at: half of what they were drawn at, the boards and the tram a little more."""
    w, h = im.size
    share = 0.46 if name.startswith("sg_") else 0.5
    if name.startswith(("sg_嵐", "sg_炎")):
        share = 0.62
    return im.resize((max(8, round(w * share)), max(8, round(h * share))), Image.LANCZOS)


def pack(pictures):
    """Shelves of pictures, tall ones first. Returns the pages, and for each name its page and rectangle in pixels."""
    pages, spots, shelves = [], {}, []
    for name, im in sorted(pictures.items(), key=lambda p: (-p[1].size[1], p[0])):
        w, h = im.size[0] + 2 * PAD, im.size[1] + 2 * PAD
        shelf = next((s for s in shelves if s[2] + w <= PAGE and h <= s[3]), None)
        if shelf is None:
            below = {s[0]: s[1] + s[3] for s in shelves}
            page = next((p for p in range(len(pages)) if below.get(p, 0) + h <= PAGE), None)
            if page is None:
                page = len(pages)
                pages.append(Image.new("RGB", (PAGE, PAGE), "#f4f0e6"))
            shelf = [page, below.get(page, 0), 0, h]
            shelves.append(shelf)
        x, y = shelf[2] + PAD, shelf[1] + PAD
        # the rim is repeated outwards, so that the small mip levels do not mix neighbours
        for dx, dy in ((-PAD, 0), (PAD, 0), (0, -PAD), (0, PAD), (0, 0)):
            pages[shelf[0]].paste(im, (x + dx, y + dy))
        spots[name] = (shelf[0], x, y, im.size[0], im.size[1])
        shelf[2] += w
    return pages, spots


def paper_texture():
    """R paper grain, G ink wash, B how hard the pen presses. It tiles."""
    rng = np.random.default_rng(3)
    n = 512
    fx, fy = np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n)
    f = np.hypot(fx, fy)

    def noise(low, high):
        band = np.fft.fft2(rng.normal(size=(n, n))) * (f >= low) * (f <= high) / np.maximum(f, 1) ** 0.6
        a = np.real(np.fft.ifft2(band))
        return np.clip(0.5 + a / a.std() * 0.18, 0, 1)

    rgb = np.dstack([noise(30, 220), noise(1, 14), noise(4, 30)])
    return Image.fromarray((rgb * 255).astype(np.uint8))


def splat_texture():
    """Four splats of paint on one picture, two by two: R the paint, G its lighter middle, both soft at the edge."""
    from PIL import ImageFilter

    size, big = 512, 2048
    r = random.Random(12)
    sheet = Image.new("RGB", (size * 2, size * 2))
    for which in range(4):
        layers = []
        spokes = [(r.uniform(0, 6.28), r.uniform(0.55, 1.0), r.uniform(0.012, 0.03)) for _ in range(15)]
        drops = [(r.uniform(0, 6.28), r.uniform(0.6, 0.96), r.uniform(0.008, 0.035)) for _ in range(26)]
        waves = [r.uniform(0, 6.28) for _ in range(3)]
        for share in (1.0, 0.62):
            im = Image.new("L", (big, big))
            d = ImageDraw.Draw(im)
            mid = big / 2 * (1.0 if share == 1.0 else 1.03)
            outline = []
            for i in range(360):
                a = math.radians(i)
                q = 0.46 * (1 + 0.13 * math.sin(3 * a + waves[0]) + 0.10 * math.sin(5 * a + waves[1]) + 0.07 * math.sin(11 * a + waves[2]))
                outline.append((mid + q * share * big / 2 * math.cos(a), mid + q * share * big / 2 * math.sin(a)))
            d.polygon(outline, fill=255)
            for a, far, thick in spokes if share == 1.0 else spokes[::3]:
                for k in range(60):
                    t = k / 59
                    q = (0.35 + (far - 0.35) * t) * share
                    w = (thick * (1.6 - 1.2 * t) + (0.022 if k == 59 else 0)) * share * big / 2
                    x, y = mid + q * big / 2 * math.cos(a), mid + q * big / 2 * math.sin(a)
                    d.ellipse((x - w, y - w, x + w, y + w), fill=255)
            for a, far, w in drops if share == 1.0 else drops[::4]:
                x, y, w = mid + far * big / 2 * math.cos(a), mid + far * big / 2 * math.sin(a), w * share * big / 2
                d.ellipse((x - w, y - w, x + w, y + w), fill=255)
            layers.append(im.resize((size, size), Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.2)))
        tile = Image.merge("RGB", (layers[0], layers[1], Image.new("L", (size, size))))
        sheet.paste(tile, (which % 2 * size, which // 2 * size))
    return sheet


def identity(paint):
    """Two faces with different numbers get a line between them. 0 is kept for whatever is not the street."""
    name = getattr(paint, "same_as", paint.name)
    return (40 + zlib.crc32(name.encode()) % 200) / 255


def main():
    os.makedirs(OUT + "/Meshes", exist_ok=True)
    os.makedirs(OUT + "/Textures", exist_ok=True)
    used = {p.name: p for chunk in CHUNKS.values() for m in chunk for p in m.mats}
    pictures = {n: shrunk(n, p.picture) for n, p in used.items() if p.picture and not n.startswith(REPEATS)}
    tones = sorted({p.tone for p in used.values() if p.tone})
    for tone in tones:
        pictures["tone " + tone] = Image.new("RGB", (CELL, CELL), tone)
    pages, spots = pack(pictures)
    print(len(pictures), "pictures on", len(pages), "pages")
    for i, page in enumerate(pages):
        page.save(f"{OUT}/Textures/T_Ink_Page{i}.png")
    repeats = sorted(n for n, p in used.items() if n.startswith(REPEATS))
    for n in repeats:
        used[n].picture.save(f"{OUT}/Textures/T_Ink_{n.removeprefix('pt_').capitalize()}.png")
    paper_texture().save(f"{OUT}/Textures/T_Ink_Paper.png")
    splat_texture().save(f"{OUT}/Textures/T_Ink_Splats.png")

    for part, chunk in CHUNKS.items():
        write(part, chunk, spots)


def write(part, chunk, spots):
    points, faces, uv, uv1, uv2, colour, normals, slots, names = [], [], [], [], [], [], [], [], []
    for m in chunk:
        start = len(points)
        points += m.v
        uv1 += getattr(m, "uv1", None) or [(0, 0)] * len(m.v)
        uv2 += getattr(m, "uv2", None) or [(0, 0)] * len(m.v)
        for face, slot in zip(m.f, m.m):
            paint = m.mats[slot]
            i0, k = face[0], len(face)
            faces.append([start + i for i in face])
            a, b, c = (m.v[i] for i in face[:3])
            flat_normal = (b - a).cross(c - a)
            if flat_normal.length < 1e-9 and k == 4:
                flat_normal = (c - a).cross(m.v[face[3]] - a)
            flat_normal.normalize()
            number = identity(paint)
            where = spots.get(paint.name) or spots.get("tone " + (paint.tone or ""))
            name = "Page%d" % where[0] if where else paint.name.removeprefix("pt_").capitalize()
            if name not in names:
                names.append(name)
            slots.append(names.index(name))
            for i in range(i0, i0 + k):
                n = m.nr[i]
                normals.append(n.normalized() if n is not None and n.length > 1e-6 else flat_normal)
                colour.append((*m.c[i], number))
                u, v = m.uv[i]
                if where:
                    _, x, y, w, h = where
                    if paint.tone:
                        u = v = 0.5
                    inset = 0.5
                    u, v = (x + inset + u * (w - 2 * inset)) / PAGE, 1 - (y + inset + (1 - v) * (h - 2 * inset)) / PAGE
                uv.append((u, v))
    # turned half round here, so that Unity's import leaves x to the right and the narrow street running away along +z
    p = np.array([tuple(q) for q in points]) * (-1, -1, 1)
    n = np.array([tuple(q) for q in normals]) * (-1, -1, 1)
    mesh = bpy.data.meshes.new(part)
    mesh.from_pydata(p.tolist(), [], faces)
    for name in names:
        mesh.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name))
    mesh.polygons.foreach_set("material_index", slots)
    for name, data in (("UVMap", uv), ("UV1", uv1), ("UV2", uv2)):
        layer = mesh.uv_layers.new(name=name)
        layer.data.foreach_set("uv", np.array(data, dtype=np.float32).ravel())
    marks = mesh.color_attributes.new("Marks", "BYTE_COLOR", "CORNER")
    marks.data.foreach_set("color_srgb", np.clip(np.array(colour, dtype=np.float32), 0, 1).ravel())
    mesh.normals_split_custom_set(n.tolist())
    ob = bpy.data.objects.new(part, mesh)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/Meshes/Ink_{part}.fbx", use_selection=True, object_types={"MESH"}, mesh_smooth_type="OFF", add_leaf_bones=False,
                             bake_anim=False, axis_forward="-Z", axis_up="Y", bake_space_transform=True, colors_type="SRGB")  # fmt: skip
    print(part, len(faces), "faces", names)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    main()
