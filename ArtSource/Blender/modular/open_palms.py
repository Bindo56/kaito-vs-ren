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
CUSHION = ((.032, .073, .009, .029, .018), (.012, .072, .010, .027, .017), (-.004, .067, .013, .019, .016), (-.033, .063, .012, .016, .013), (-.052, .063, .003, .017, .014), (-.066, .064, .001, .017, .013))
DOME = .005                                                   # how round its two ends are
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


def fist_flesh(body, rig):
    """The flesh a closed hand squeezes up between palm and fingers: a cushion per hand, lying as a speck inside the palm until the
    shape key Fist_L or Fist_R swells it to fill the space the fingers fold round. Unity shows the keys as far as the hand is
    closed (ModularOutfit.ShapeFists). Call it last: cover_skin must not see the cushions."""
    me = body.data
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
                flat = a + along * (q @ along) + across * (q @ across)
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
        for i, place in places[side]:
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
