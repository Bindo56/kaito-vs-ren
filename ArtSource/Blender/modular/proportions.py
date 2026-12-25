r"""Step 21: arcade proportions for both fighters: bigger heads, hands and feet, thicker arms and legs, a muscular neck and shoulders.

Every mesh is reshaped through its own skin weights: each bone carries the points it moves, thickened round the bone by a profile
that runs along it. Clothes use the same numbers as the body, with their own where they were too wide, so they keep their fit.
The rest skeleton moves with the shape. The .blend files keep the original shape; export_unity.py calls reshape() before it writes
the pieces, after the palms and fists are done, because those are measured on the original hands.
"""
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree


def along(*points):
    """Thickness along a bone, from (share of the length, factor) points."""
    at, factor = zip(*points)
    return lambda t: np.interp(t, at, factor)


def even(factor):
    return along((0, factor), (1, factor))


# bone: (thickness profile, length). No profile means the whole part grows about its joint.
SHAPE = {
    "Head": (None, 1.18), "Hand": (None, 1.6), "Foot": (None, 1.42),
    "Neck": (along((0, 1.24), (1, 1.12)), 1.0), "UpperChest": (along((0, 1.12), (1, 1.2)), 1.0), "Chest": (along((0, 1.03), (1, 1.12)), 1.0),
    "Shoulder": (along((0, 1.1), (1, 1.28)), 1.24), "UpperArm": (along((0, 1.36), (.5, 1.42), (1, 1.32)), 1.0),
    "LowerArm": (along((0, 1.30), (.3, 1.68), (.7, 1.6), (1, 1.5)), 1.0),
    "UpperLeg": (along((0, 1.06), (.5, 1.18), (1, 1.18)), 1.04), "LowerLeg": (along((0, 1.14), (.35, 1.38), (1, 1.32)), 1.06),
}


def torso(waist, hips):
    return {"Spine": (even(waist), 1.0), "Hips": (even(hips), 1.0)}


CLOTHES = {                                                   # where a garment is cut closer than the body grows
    "Jacket_Kaito": {"UpperArm": (along((0, 1.16), (.5, .92), (1, .86)), 1.0), "LowerArm": (even(.86), 1.0), "UpperLeg": (along((0, .98), (1, 1)), 1.04), **torso(.92, .94)},
    "Belt_Kaito": {"UpperLeg": (along((0, .98), (1, 1)), 1.04), **torso(.95, .97)},
    "Trousers_Kaito": {"UpperLeg": (along((0, 1), (1, 1.04)), 1.04), "LowerLeg": (along((0, 1.04), (1, .98)), 1.06), **torso(.90, .92)},
    "Trousers_Ren": {"UpperLeg": (along((0, 1), (1, 1.06)), 1.04), "LowerLeg": (along((0, 1.12), (1, 1.3)), 1.06), **torso(.90, .92)},
    "Coat_Ren": torso(.93, .95),
    "Sash_Ren": torso(.96, .98),
}
SHOULDERED = ("Body", "Jacket_Kaito", "Coat_Ren")             # meshes that reach over the shoulder
JOINT = .035                                                  # how far out the shoulder joint moves, under the deltoid
RESPREAD = 25                                                 # smoothing passes on the weights round that joint
TRAPEZIUS = .043                                              # height of the muscle between neck and shoulder
FITS = (("Wraps_Kaito", ("Body",), .003), ("Trousers_Kaito", ("Body", "Wraps_Kaito"), .007), ("Jacket_Kaito", ("Body",), .009),
        ("Trousers_Ren", ("Body",), .007), ("Wraps_Ren", ("Body", "Trousers_Ren"), .004), ("Coat_Ren", ("Body",), .009))  # garment, what it covers, gap
TAIL_GAP = ((.80, .030), (.92, .009))                        # how far the coat's tails stand off the trousers, by height: room for a bent leg
TAIL_LOOSE = .045                                            # and how far at most: a front tail further off stands up like a board on a raised thigh
TAIL_HOLD, TAIL_SWING = .92, .35                             # how far the coat's tails follow the thighs, and how much of that the hem gives up
COAT_COLLAR = .17, 1.50, .5                                  # Ren's shoulder beside the collar: half width, from this height up, and how much it faces up; the neck does not
HIDES = {"Under_Jacket": "Jacket_Kaito", "Under_Coat_Ren": "Coat_Ren"}


def coordinates(me):
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def move(me, change):
    """Runs change(points) over the mesh and over each of its shape keys."""
    if me.shape_keys:
        for key in me.shape_keys.key_blocks:
            co = np.empty(len(me.vertices) * 3); key.data.foreach_get("co", co)
            key.data.foreach_set("co", change(co.reshape(-1, 3)).ravel())
        co = np.empty(len(me.vertices) * 3); me.shape_keys.reference_key.data.foreach_get("co", co)
        me.vertices.foreach_set("co", co)
    else:
        me.vertices.foreach_set("co", change(coordinates(me)).ravel())
    me.update()


def edit_bones(rig):
    bpy.ops.object.select_all(action='DESELECT'); rig.hide_set(False)
    bpy.context.view_layer.objects.active = rig; rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    return rig.data.edit_bones


def reseat_shoulders(rig):
    """Moves the shoulder joint out under the deltoid and spreads the weights round it, so a raised arm does not dent the shoulder."""
    bones = edit_bones(rig)
    for side, out in (("Left", 1), ("Right", -1)):
        collar, arm = bones[side + "Shoulder"], bones[side + "UpperArm"]
        rolls = collar.roll, arm.roll
        arm.use_connect = False
        joint = arm.head + Vector((out * JOINT, 0, -.15 * JOINT))
        collar.tail = joint; arm.head = joint
        collar.roll, arm.roll = rolls
    bpy.ops.object.mode_set(mode='OBJECT')
    for name in SHOULDERED:
        respread(bpy.data.objects[name], [np.array(rig.data.bones[s + "UpperArm"].head_local) for s in ("Left", "Right")], rig.data.bones)


def respread(o, joints, bones):
    me = o.data; n = len(me.vertices); co = coordinates(me)
    groups = [g for g in o.vertex_groups if g.name in bones]
    column = {g.index: i for i, g in enumerate(groups)}
    weights = np.zeros((n, len(groups)))
    for v in me.vertices:
        for g in v.groups:
            if g.group in column: weights[v.index, column[g.group]] = g.weight
    edges = np.array([e.vertices[:] for e in me.edges])
    a, b = np.concatenate((edges[:, 0], edges[:, 1])), np.concatenate((edges[:, 1], edges[:, 0]))
    count = np.maximum(np.bincount(a, minlength=n), 1)[:, None]
    near = np.max([np.clip((.17 - np.linalg.norm(co - j, axis=1)) / .06, 0, 1) for j in joints], 0)
    share = .7 * near[:, None]
    for _ in range(RESPREAD):
        mean = np.stack([np.bincount(a, weights[b, k], n) for k in range(len(groups))], 1) / count
        weights = weights * (1 - share) + mean * share
    for i in np.nonzero(near > 0)[0]:
        top = np.argsort(weights[i])[-4:]                      # Unity keeps four bones per point
        kept = {k: weights[i, k] / weights[i, top].sum() for k in top}
        for k, g in enumerate(groups):
            if kept.get(k, 0) > .004: g.add([int(i)], float(kept[k]), 'REPLACE')
            elif weights[i, k] > 0: g.remove([int(i)])


def bone_key(name):
    name = name.replace("Left", "").replace("Right", "")
    if name.startswith(("Thumb", "Index", "Middle", "Ring", "Little")): return "Hand"
    return "Foot" if name == "Toes" else name


class Warp:
    """Where each bone carries the points of the original shape."""

    def __init__(self, rig):
        self.bones = rig.data.bones
        self.head = {b.name: np.array(b.head_local) for b in self.bones}
        self.tail = {b.name: np.array(b.tail_local) for b in self.bones}
        self.new_head, self.new_tail = {}, {}
        for b in self.bones:                                  # parents come first
            if b.parent is None:
                self.new_head[b.name] = self.head[b.name].copy()
            else:
                p, profile, length = self.shape(b.parent, SHAPE)
                offset = self.head[b.name] - self.head[p.name]
                if profile is None or bone_key(p.name) == "Shoulder":
                    self.new_head[b.name] = self.new_head[p.name] + offset * length
                else:                                         # a joint moves along its parent, not outward
                    axis = self.tail[p.name] - self.head[p.name]; axis = axis / np.linalg.norm(axis)
                    self.new_head[b.name] = self.new_head[p.name] + offset + axis * (offset @ axis) * (length - 1)
            self.new_tail[b.name] = self.new_head[b.name] + (self.tail[b.name] - self.head[b.name]) * self.shape(b, SHAPE)[2]
        self.lift = np.array([0, 0, self.head["LeftFoot"][2] * SHAPE["Foot"][1] - self.new_head["LeftFoot"][2]])  # soles stay on the ground

    @staticmethod
    def shape(b, table):
        while b.name.startswith("Phys_") and b.parent: b = b.parent
        profile, length = table.get(bone_key(b.name), (even(1), 1.0))
        return b, profile, length

    def carry(self, name, points, table):
        b, profile, length = self.shape(self.bones[name], table)
        rel = points - self.head[b.name]
        if profile is None: return self.new_head[b.name] + rel * length
        axis = self.tail[b.name] - self.head[b.name]; size = np.linalg.norm(axis); axis = axis / size
        t = rel @ axis; on = np.outer(t, axis)
        return self.new_head[b.name] + on * length + (rel - on) * np.asarray(profile(t / size))[:, None]

    def mesh(self, o):
        table = {**SHAPE, **CLOTHES.get(o.name, {})}
        carried = {}
        for v in o.data.vertices:
            for g in v.groups:
                name = o.vertex_groups[g.group].name
                if name in self.head and g.weight > 0: carried.setdefault(name, []).append((v.index, g.weight))

        def change(co):
            out = np.zeros_like(co); total = np.zeros(len(co))
            for name, points in carried.items():
                i = np.array([p[0] for p in points]); w = np.array([p[1] for p in points])
                out[i] += self.carry(name, co[i], table) * w[:, None]; total[i] += w
            held = total > 1e-6
            out[held] /= total[held, None]; out[~held] = co[~held]
            return out + self.lift
        move(o.data, change)

    def skeleton(self, rig):
        bones = edit_bones(rig)
        rolls = {b.name: b.roll for b in bones}
        for b in bones: b.use_connect = False
        for b in bones: b.head = self.new_head[b.name] + self.lift; b.tail = self.new_tail[b.name] + self.lift
        for b in bones: b.roll = rolls[b.name]
        bpy.ops.object.mode_set(mode='OBJECT')


def shoulder_muscle(co):
    """The trapezius from the neck to the shoulder, a groove, then the cap of the deltoid. Skin and cloth move through the same field."""
    def bell(v, centre, width): return np.exp(-((v - centre) / width) ** 2)
    x, y, z = np.abs(co[:, 0]), co[:, 1], co[:, 2]
    top = np.clip((z - 1.44) / .08, 0, 1); top = top * top * (3 - 2 * top)
    trapezius = TRAPEZIUS * bell(x, .125, np.where(x < .125, .13, .062)) * np.exp(-np.abs((y - .045) / .085) ** 2.6) * top * np.clip((1.75 - z) / .13, 0, 1)
    groove = -.007 * bell(x, .222, .022) * bell(y, .04, .08) * top
    deltoid = .014 * bell(x, .285, .04) * bell(y, .04, .09) * np.clip((z - 1.40) / .08, 0, 1)
    back = .014 * bell(x, .075, .05) * bell(z, 1.47, .10) * np.clip((y - .08) / .05, 0, 1)
    return co + np.stack((np.sign(co[:, 0]) * (trapezius * .12 + deltoid * .5), trapezius * .22 + back, trapezius * .95 + groove + deltoid * .8), 1)


def surface(objects):
    points, faces = [], []
    for o in objects:
        first = len(points)
        points += [v.co.copy() for v in o.data.vertices]
        faces += [[i + first for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(points, faces)


def fit(garment, covers, gap):
    """Pushes a garment outside what it covers. Both faces of the cloth move together, so the lining never comes through."""
    under = surface(covers); points = garment.data.vertices
    room = gap if callable(gap) else lambda height: gap
    tree = KDTree(len(points))
    for v in points: tree.insert(v.co, v.index)
    tree.balance()
    near = [[i for _, i, _ in tree.find_range(v.co, .016)][:60] for v in points]
    for _ in range(3):
        push = np.zeros((len(points), 3))
        for v in points:
            place, normal, _, _ = under.find_nearest(v.co, .06)
            if place is None: continue
            out = (v.co - place).dot(normal); least = room(v.co.z)
            if out < least: push[v.index] = np.array(normal) * (least - out)
        size = np.linalg.norm(push, axis=1)
        if size.max() < 1e-4: break
        push = np.array([push[i[int(size[i].argmax())]] for i in near])
        push = np.array([push[i].mean(0) for i in near])
        for v in points: v.co += Vector(push[v.index])
    garment.data.update()


def draw_in(garment, cover, most, top):
    """Brings cloth that stands off further than this closer to what it covers, below a height and fully 10 cm under it."""
    under = surface([cover]); points = garment.data.vertices
    tree = KDTree(len(points))
    for v in points: tree.insert(v.co, v.index)
    tree.balance()
    near = [[i for _, i, _ in tree.find_range(v.co, .05)] for v in points]
    pull = np.zeros((len(points), 3))
    for v in points:
        place, _, _, off = under.find_nearest(v.co)
        if off > most: pull[v.index] = np.array(place - v.co) / off * (off - most) * np.clip((top - v.co.z) / .10, 0, 1)
    for _ in range(2): pull = np.array([pull[i].mean(0) for i in near])
    for v in points: v.co += Vector(pull[v.index])
    garment.data.update()


def hide_covered(body, group, garment, reach=.045, clear=.028, collar=None):
    """Adds the skin that lies under a garment, away from its openings, to the skin hidden while it is worn. The shoulder beside
    a stand collar (half width, height, how much the skin faces up) is hidden right up to it: it rises into the cloth."""
    cloth = surface([garment]); points = body.data.vertices
    covered = {v.index for v in points if cloth.ray_cast(v.co - v.normal * .004, v.normal, reach)[0] is not None}
    bare = [v for v in points if v.index not in covered]
    tree = KDTree(len(bare))
    for i, v in enumerate(bare): tree.insert(v.co, i)
    tree.balance()
    def beside(v): return collar and abs(v.co.x) < collar[0] and v.co.z > collar[1] and v.normal.z > collar[2]
    skin = body.vertex_groups[group]
    skin.add([i for i in covered if beside(points[i]) or tree.find(points[i].co)[2] > clear], 1, 'REPLACE')
    if not collar: return
    level = {v.index for v in points if beside(v) and v.normal.z > .9}
    def outside(co): near, normal, _, _ = cloth.find_nearest(co); return (co - near).dot(normal) < 0
    out = {i for i in level if outside(points[i].co)}                         # level skin that already stands out of the cloth
    skin.add(list(out | {i for e in body.data.edges if out & set(e.vertices) for i in e.vertices if i in level}), 1, 'REPLACE')


def hide_sleeves(body, group, rig, upto=.72):
    """The upper arm inside the jacket's short sleeve, down to a hand's width from the hem. A folded arm bulges through the cloth."""
    sleeve = body.vertex_groups[group]
    for side in ("Left", "Right"):
        arm, own = rig.data.bones[side + "UpperArm"], body.vertex_groups[side + "UpperArm"].index
        along = arm.tail_local - arm.head_local
        for v in body.data.vertices:
            held = sum(g.weight for g in v.groups if g.group == own)
            if held > .5 and -.2 < (v.co - arm.head_local).dot(along) / along.length_squared < upto: sleeve.add([v.index], 1, 'REPLACE')


def anchor_loose(o, bone="Head"):
    """Ties points that hang on no bone (the pupils) to one."""
    loose = [v.index for v in o.data.vertices if sum(g.weight for g in v.groups) < .01]
    if loose: o.vertex_groups[bone].add(loose, 1, 'REPLACE')


def hang_tails(coat, trousers, bones):
    """The coat's tails follow the thighs under them, so a raised leg carries the cloth and does not come through it. The hem
    keeps part of its own weight, which Unity's rope physics swings."""
    under = KDTree(len(trousers.data.vertices))
    for v in trousers.data.vertices: under.insert(v.co, v.index)
    under.balance()
    named = {g.index: g.name for g in trousers.vertex_groups}
    for v in coat.data.vertices:
        share = TAIL_HOLD * np.clip((.93 - v.co.z) / .06, 0, 1) * (1 - TAIL_SWING * np.clip((.72 - v.co.z) / .25, 0, 1))
        if share <= 0: continue
        weights = {}
        for g in v.groups:
            name = coat.vertex_groups[g.group].name
            if name in bones: weights[name] = g.weight * (1 - share)
        sides = {side: sum(w for n, w in weights.items() if n.startswith(("Phys_CoatF" + side[0], "Phys_CoatB" + side[0], side))) for side in ("Left", "Right")}
        own = max(sides, key=sides.get) + "UpperLeg"          # a tail belongs to one leg, also where its corner hangs by the other
        found = under.find_n(v.co, 8)
        for _, i, d in found:
            leg = {}
            for g in trousers.data.vertices[i].groups:         # the shin bends away under the hem: only the thigh lifts it
                name = own if named[g.group].endswith(("Leg", "Foot")) else named[g.group]
                if name in bones: leg[name] = leg.get(name, 0) + g.weight
            for name, w in leg.items(): weights[name] = weights.get(name, 0) + share * w / sum(leg.values()) / len(found)
        top = sorted(weights, key=weights.get)[-4:]; total = sum(weights[n] for n in top)
        for g in list(v.groups):
            group = coat.vertex_groups[g.group]
            if group.name in bones: group.remove([v.index])
        for name in top: coat.vertex_groups[name].add([v.index], weights[name] / total, 'REPLACE')


def tie_tails(rig):
    """The coat's tails swing from the thighs, not from the hips: at rest the hem then lies over a raised or a bent knee, and the
    rope physics only adds the sway. Call it after the reshape, which measures the tails with the hips."""
    bones = edit_bones(rig)
    for side in ("Left", "Right"):
        for tail in "FB": bones["Phys_Coat" + tail + side[0] + "1"].parent = bones[side + "UpperLeg"]
    bpy.ops.object.mode_set(mode='OBJECT')


def reshape(rig):
    objects = bpy.data.objects
    for name in ("Iris_Kaito", "Iris_Ren"): anchor_loose(objects[name])
    hang_tails(objects["Coat_Ren"], objects["Trousers_Ren"], rig.data.bones)
    reseat_shoulders(rig)
    warp = Warp(rig)
    worn = {o.data: o for o in objects if o.type == 'MESH' and o.vertex_groups}  # both fighters' irises share one mesh: reshape it once
    for o in worn.values(): warp.mesh(o)
    for name in SHOULDERED: move(objects[name].data, shoulder_muscle)
    warp.skeleton(rig)
    tie_tails(rig)
    for name, covers, gap in FITS: fit(objects[name], [objects[c] for c in covers], gap)
    draw_in(objects["Coat_Ren"], objects["Trousers_Ren"], TAIL_LOOSE, .90)
    heights, gaps = zip(*TAIL_GAP)
    fit(objects["Coat_Ren"], [objects["Trousers_Ren"]], lambda z: np.interp(z, heights, gaps) if z < heights[-1] else -1)
    for group, name in HIDES.items(): hide_covered(objects["Body"], group, objects[name], collar=COAT_COLLAR if name == "Coat_Ren" else None)
    hide_sleeves(objects["Body"], "Under_Jacket", rig)
