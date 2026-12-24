r"""Step 20: cuts the palm side of both fighters' fingerless gloves back to the crease of the palm, so the fingers can close.

The gloves are tubes that end at the knuckles all the way round. A curled finger then has to go through the cloth, and from the
thumb side the fist looks like a ring round a stuffed glove. Here the back still covers the knuckles, and the opening runs down
both sides of the hand to the middle of the palm. Points only slide along the glove's own surface, so its fit, its weights and its
texture stay; the palm pad gets shorter with it. The skin to hide under each glove is marked again to match
the new opening, and the bare palm gets the pad below the fingers that a closed fist rests on.
export_unity.py calls open_palms() before it writes the pieces. The .blend files keep the uncut tubes.
"""
import bmesh
import numpy as np
from mathutils import Vector

AROUND = 32                                                   # points round a glove, 0 in the middle of the palm, a quarter round at the index finger
# glove: metres from the wrist to the cuff and to the knuckles, and the body's vertex group for the skin it hides
GLOVES = {"Gloves_Kaito": (-.075, .091, "Under_Gloves"), "Gauntlets_Ren": (-.165, .091, "Under_Gauntlets_Ren")}
# where the opening ends now, by angle round the hand (0 palm, 90 index finger, 180 back, 270 little finger): the web of the thumb
# stays bare, and the back still reaches the knuckles
RIM = ((0, .058), (35, .050), (60, .040), (100, .040), (150, .091), (200, .091), (240, .066), (285, .056), (325, .056), (360, .058))
FIT = (-.055, -.020)                                          # where Ren's gauntlet goes over from its own shape to the fitted one
# The cushion of flesh in a closed fist, section by section from the index finger's side to the little finger's, in metres from the
# wrist: how far to the index finger's side, how far towards the knuckles, how far below the bones; half its length and half its height.
CUSHION = ((.022, .069, .008, .029, .021), (.012, .070, .008, .029, .020), (-.004, .067, .013, .019, .016), (-.033, .063, .012, .016, .013), (-.050, .066, .003, .020, .014), (-.055, .066, .003, .020, .014))
# what a finger gives when it is squeezed into a fist: metres it fills out towards the palm, how much wider it gets,
# and how far it leans to the index finger's side, against its neighbour
FLESH = {"Index": (.007, 1.15, -.001), "Middle": (.006, 1.35, 0), "Ring": (.006, 1.3, .002), "Little": (.005, 1.2, .004)}
DOME = .004                                                   # how round its two ends are
PAD, PAD_AT, PAD_LONG, PAD_SIDE, PAD_WIDE = .011, .064, .020, -.006, .036  # palm pad: height, distance from the wrist, length, middle, half width
TUCK = .004                                                   # how deep the skin sinks under the glove's edge
HOLD = .015                                                   # nothing closer to the wrist moves


def rim(degrees):
    for (a, x), (b, y) in zip(RIM, RIM[1:]):
        if degrees <= b:
            t = (degrees - a) / (b - a)
            return x + (y - x) * t * t * (3 - 2 * t)


def grid(me):
    """The points of a pair of gloves as (hand, round, row from the cuff, outside or inside, axis)."""
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co)
    P = co.reshape(2, AROUND, -1, 3)
    rows = P.shape[2] // 2
    return np.stack([P[:, :, :rows], P[:, :, :rows - 1:-1]], 3)


def slide(P, along, i, at):
    """Column i of both gloves and both faces, read at other distances from the wrist."""
    return np.stack([np.stack([np.stack([np.interp(at, along, P[h, i, :, f, x]) for x in range(3)], -1) for f in range(2)], 1) for h in range(2)])


def open_palms(objects):
    shapes = {name: grid(objects[name].data) for name in GLOVES}
    # Ren's gauntlets pinch in over the hand and the skin comes through: from the wrist on they take the fit of Kaito's gloves
    own, fitted = shapes["Gauntlets_Ren"], shapes["Gloves_Kaito"].copy()
    along, theirs = (np.linspace(*GLOVES[name][:2], shapes[name].shape[2]) for name in ("Gauntlets_Ren", "Gloves_Kaito"))
    share = np.clip((along - FIT[0]) / (FIT[1] - FIT[0]), 0, 1)[None, :, None, None]
    for i in range(AROUND):
        own[:, i] = own[:, i] * (1 - share) + slide(fitted, theirs, i, along) * share
    for name, (cuff, knuckles, _) in GLOVES.items():
        P = shapes[name]
        along = np.linspace(cuff, knuckles, P.shape[2])
        out = P.copy()
        for i in range(AROUND):
            end = rim(360 * i / AROUND)
            out[:, i] = slide(P, along, i, np.where(along > HOLD, HOLD + (along - HOLD) * (end - HOLD) / (knuckles - HOLD), along))
        me = objects[name].data
        me.vertices.foreach_set("co", np.concatenate([out[:, :, :, 0], out[:, :, ::-1, 1]], 2).ravel()); me.update()


def unit(a):
    return a / np.linalg.norm(a)


def hand_frame(rig, side):
    """Wrist, and the directions of the forearm, the knuckles, the index finger's side and the back of the hand."""
    def head(bone):
        return np.array(rig.data.bones[side + bone].head_local)
    wrist = head("Hand")
    hand = unit(np.mean([head(f + "Proximal") for f in ("Index", "Middle", "Ring", "Little")], 0) - wrist)
    across = head("IndexProximal") - head("LittleProximal"); across = unit(across - hand * (across @ hand))
    back = np.cross(hand, across)
    return wrist, unit(wrist - head("LowerArm")), hand, across, back if (back[0] > 0) == (side == "Left") else -back


def pad_palms(body, rig):
    """Raises the pad under the finger roots, which the model lacks, so that curled fingertips rest on the palm."""
    me = body.data
    n = len(me.vertices)
    co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    normal = np.empty(n * 3); me.vertices.foreach_get("normal", normal); normal = normal.reshape(-1, 3)
    for side in ("Left", "Right"):
        wrist, _, hand, across, back = hand_frame(rig, side)
        rel = co - wrist
        along, aside, facing = rel @ hand, rel @ across, -(normal @ back)
        lift = np.exp(-((along - PAD_AT) / PAD_LONG) ** 2) * np.exp(-(np.maximum(np.abs(aside - PAD_SIDE) - PAD_WIDE, 0) / .010) ** 2)
        lift *= np.clip((facing - .1) / .5, 0, 1) * (np.linalg.norm(rel, axis=1) < .13)
        co -= np.outer(lift * PAD, back)
    me.vertices.foreach_set("co", co.ravel()); me.update()


def round_fingers(body):
    """Halves every edge of the fingers and rounds them, so that a curled finger does not show its facets. Before fist_flesh."""
    fingers = {g.index for g in body.vertex_groups if any(f in g.name for f in (*FLESH, "Thumb")) and not g.name.startswith("Under_")}
    bm = bmesh.new(); bm.from_mesh(body.data)
    deform = bm.verts.layers.deform.verify()
    on = {v for v in bm.verts if sum(w for g, w in v[deform].items() if g in fingers) > .5}
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.verts[0] in on and e.verts[1] in on], cuts=1, use_grid_fill=True, smooth=.6)
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(body.data); bm.free(); body.data.update()


def squeezed(body, rig):
    """Where the points of the fingers are in a fist, in the bind pose: thicker on the inside, and wide enough to touch."""
    me = body.data
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    names = [g.name for g in body.vertex_groups]
    share = {}
    for v in me.vertices:
        for g in v.groups:
            share.setdefault(names[g.group], []).append((v.index, g.weight))
    out = {"Left": {}, "Right": {}}
    for side in out:
        _, _, _, across, back = hand_frame(rig, side)
        for finger, (fill, wide, lean) in FLESH.items():
            bones = [rig.data.bones[side + finger + b] for b in ("Proximal", "Intermediate", "Distal")]
            root, tip = np.array(bones[0].head_local), np.array(bones[2].tail_local)
            length, axis = np.linalg.norm(tip - root), unit(tip - root)
            palm = unit(-back + axis * (back @ axis))
            aside = np.cross(axis, palm)
            mine = {}
            for b in bones:
                for i, w in share.get(b.name, ()):
                    mine[i] = mine.get(i, 0) + w
            index = np.array(sorted(mine)); w = np.array([mine[i] for i in index])
            rel = co[index] - root
            t, x, y = rel @ axis / length, rel @ aside, rel @ palm
            bins = np.clip((t * 12).astype(int), 0, 12)
            for b in np.unique(bins):                            # about the middle of the finger there, not about the bone
                at = bins == b
                x[at] -= (x[at].max() + x[at].min()) / 2; y[at] -= (y[at].max() + y[at].min()) / 2
            def ramp(a, b):
                u = np.clip((t - a) / (b - a), 0, 1)
                return u * u * (3 - 2 * u) * w
            inner = np.clip(y / .007, 0, 1)
            move = np.outer(fill * inner * ramp(.05, .3), palm) + np.outer((x * (wide - 1) + lean * np.sign(aside @ across)) * ramp(-.15, .15), aside)
            for i, m in zip(index, move):
                out[side][int(i)] = co[i] + m
    return out


def fist_flesh(body, rig):
    """The flesh a closed hand squeezes up between palm and fingers: a cushion per hand, lying as a speck inside the palm until the
    shape key Fist_L or Fist_R swells it to fill the space the fingers fold round. Unity shows the keys as far as the hand is
    closed (ModularOutfit.ShapeFists). Call it last: cover_skin must not see the cushions."""
    me = body.data
    fingers = squeezed(body, rig)
    names = {g.name: g.index for g in body.vertex_groups}
    small, full = {}, {}
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    deform = bm.verts.layers.deform.verify()
    layers = list(bm.loops.layers.uv.values())
    for side in ("Left", "Right"):
        wrist, _, _, _, back = hand_frame(rig, side)
        head = lambda bone: np.array(rig.data.bones[side + bone].head_local)
        along = unit(head("MiddleProximal") - wrist)
        across = head("IndexProximal") - head("LittleProximal"); across = unit(across - along * (across @ along))
        down = np.cross(along, across); down = down if down @ back < 0 else -down
        # the patch of palm it takes its colour from
        spot = wrist + along * .05 + across * -.01 + down * .012
        patch = min((f for f in bm.faces if f.normal.dot(Vector(down)) > .5 and (np.array(f.calc_center_median()) - spot) @ (np.array(f.calc_center_median()) - spot) < 4e-4),
                    key=lambda f: np.linalg.norm(np.array(f.calc_center_median()) - spot))
        a, b, c = [np.array(l.vert.co) for l in patch.loops][:3]
        frame = np.linalg.pinv(np.stack([b - a, c - a], 1))
        maps = []
        for uv in layers:
            ua, ub, uc = [np.array(l[uv].uv) for l in patch.loops][:3]
            maps.append((uv, ua, np.stack([ub - ua, uc - ua], 1) @ frame))
        rows = []
        steps = np.linspace(0, 1, 15)
        for t in steps:
            k = CUSHION[0][0] + (CUSHION[-1][0] - CUSHION[0][0]) * t
            f, p, hf, hp = (np.interp(-k, [-r[0] for r in CUSHION], [r[n] for r in CUSHION]) for n in (1, 2, 3, 4))
            end = min(t, 1 - t) * abs(CUSHION[-1][0] - CUSHION[0][0]) / DOME
            round_ = np.sqrt(max(0, 1 - (1 - min(end, 1)) ** 2))
            row = []
            for i in range(24):
                q = 2 * np.pi * i / 24
                place = wrist + across * k + along * (f + hf * round_ * np.cos(q)) + down * (p + hp * round_ * np.sin(q))
                row.append(place)
                if round_ == 0:
                    break
            rows.append(row)
        middle = wrist + along * .06 - across * .012
        centre = np.mean([np.mean(r, 0) for r in rows], 0)
        points = []
        for row in rows:
            points.append([])
            for place in row:
                v = bm.verts.new(middle + (place - centre) * .02)
                v[deform][names[side + "Hand"]] = 1.0
                points[-1].append(v); small[v] = place
        faces = []
        for r, s in zip(points, points[1:]):
            for i in range(24):
                j = (i + 1) % 24
                faces.append((r[0], s[j], s[i]) if len(r) == 1 else (r[i], r[j], s[0]) if len(s) == 1 else (r[i], r[j], s[j], s[i]))
        made = [bm.faces.new(f) for f in faces]
        for f in made:
            f.smooth = True; f.material_index = patch.material_index
            for l in f.loops:
                q = small[l.vert] - centre
                flat = a + along * (q @ along) + across * (q @ across + q @ down)  # leaning, or the two ends would fold over
                for uv, origin, turn in maps:
                    l[uv].uv = origin + turn @ (flat - a)
        # outward faces
        f = made[len(made) // 2]; f.normal_update()
        real = np.cross(small[f.verts[1]] - small[f.verts[0]], small[f.verts[2]] - small[f.verts[0]])
        if real @ (small[f.verts[0]] - centre - across * ((small[f.verts[0]] - centre) @ across)) < 0:
            for f in made:
                f.normal_flip()
        full[side] = [(v, small[v]) for row in points for v in row]
    bm.verts.index_update()
    places = {side: [(v.index, place) for v, place in full[side]] for side in full}
    bm.to_mesh(me); bm.free(); me.update()
    body.shape_key_add(name="Basis", from_mix=False)
    for side in places:
        key = body.shape_key_add(name="Fist_" + side[0], from_mix=False)
        for i, place in [*fingers[side].items(), *places[side]]:
            key.data[i].co = place


def tuck_skin(body, rig):
    """Sinks the edge of the hand a little where the glove ends on the little finger's side: a curling little finger pulls the
    skin there up through the cloth."""
    me = body.data
    n = len(me.vertices)
    co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    for side in ("Left", "Right"):
        wrist, _, hand, across, back = hand_frame(rig, side)
        for i in np.nonzero(np.linalg.norm(co - wrist, axis=1) < .12)[0]:
            rel = co[i] - wrist
            along, x, y = rel @ hand, rel @ across, -(rel @ back)
            angle = np.degrees(np.arctan2(x, y)) % 360
            if along < .02 or not 160 < angle < 335:
                continue
            fade = min(1, (angle - 160) / 20, (335 - angle) / 25)
            depth = TUCK * fade * np.exp(-((along - rim(angle) + .006) / .014) ** 2)
            co[i] -= (across * x - back * y) / np.hypot(x, y) * depth
    me.vertices.foreach_set("co", co.ravel()); me.update()


def cover_skin(body, rig):
    """Marks the skin each glove hides: well inside the cloth, clear of the thumb, and none of the bare palm."""
    me = body.data
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    names = [g.name for g in body.vertex_groups]
    skin = [max(((g.weight, names[g.group]) for g in v.groups if not names[g.group].startswith("Under_")), default=(0, ""))[1] for v in me.vertices]
    for cuff, knuckles, group in GLOVES.values():
        covered = []
        for side in ("Left", "Right"):
            wrist, fore, hand, across, back = hand_frame(rig, side)
            thumb = np.array(rig.data.bones[side + "ThumbProximal"].head_local)
            for i, bone in enumerate(skin):
                if bone not in (side + "Hand", side + "LowerArm") or np.linalg.norm(co[i] - thumb) <= .038:
                    continue
                rel = co[i] - wrist
                along = rel @ hand if rel @ hand > 0 else rel @ fore
                angle = np.degrees(np.arctan2(rel @ across, -(rel @ back))) % 360
                inside = .004 if 190 < angle < 330 else .020
                if cuff + .014 < along < min(rim(angle) - inside, knuckles - .032):
                    covered.append(i)
        g = body.vertex_groups[group]; g.remove(range(len(co))); g.add(covered, 1, 'REPLACE')
