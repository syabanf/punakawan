"""The body under the figures: the CC0 MakeHuman base mesh on the shared skeleton.

The base mesh is shaped by morph targets, its fingers are closed around a grip,
and eyes, brows and lashes follow the face through the fitting tables that ship with them.
"""
import gzip
import json
import bpy
import numpy as np
from mathutils import Matrix, Vector
import actors
from rig import BONES

# Morph targets and how strongly each one pulls.
SHAPE = {
    "macrodetails/asian-male-young": .72, "macrodetails/african-male-young": .16, "macrodetails/caucasian-male-young": .12,
    "macrodetails/universal-male-young-maxmuscle-averageweight": 1,
    "macrodetails/proportions/male-young-maxmuscle-averageweight-idealproportions": .9,
    "torso/torso-muscle-pectoral-incr": .6, "torso/torso-muscle-dorsi-incr": .5, "torso/torso-vshape-incr": .35,
    "chin/chin-jaw-drop-incr": .57, "chin/chin-width-incr": .46, "chin/chin-height-incr": .24, "chin/chin-prominent-incr": .3, "chin/chin-bones-incr": .35,
    "head/head-square": .57, "head/head-fat-decr": .32, "head/head-age-incr": .12, "forehead/forehead-nubian-incr": .39, "eyebrows/eyebrows-angle-up": .25, "eyebrows/eyebrows-trans-down": .6,
    "nose/nose-hump-incr": .31, "nose/nose-width1-decr": .2, "mouth/mouth-angles-up": .14, "mouth/mouth-scale-vert-decr": .4, "mouth/mouth-scale-horiz-incr": .24,
    "mouth/mouth-upperlip-volume-decr": .32, "mouth/mouth-lowerlip-volume-decr": .3, "neck/neck-scale-horiz-incr": .3,
    **{f"{part}/{side}-{name}": amount for side in "lr" for part, name, amount in (
        ("cheek", "cheek-bones-incr", .59), ("cheek", "cheek-volume-decr", .67), ("eyes", "eye-scale-incr", .2), ("eyes", "eye-eyefold-up", .3),
        ("eyes", "eye-height2-decr", .28), ("eyes", "eye-corner2-up", .24),
        ("arms", "upperarm-muscle-incr", .5), ("arms", "upperarm-shoulder-muscle-incr", .5), ("arms", "lowerarm-muscle-incr", .4),
        ("legs", "upperleg-muscle-incr", .3), ("legs", "lowerleg-muscle-incr", .4))},
}
# Expressions the game blends in on top of the clips.
FACES = dict(
    Kedip={f"eye-{side}-closure": 1.0 for side in ("left", "right")},
    Geram={"mouth-open": .22, "mouth-retraction": .5, "nose-compression": .7, "mouth-elevation": .3, **{f"eyebrows-{side}-down": 1.1 for side in ("left", "right")}})
# Shared bone per bone of the MakeHuman game rig; fingers follow the hand.
OWNER = dict(Root="hips", pelvis="hips", spine_01="spine", spine_02="spine", spine_03="chest", neck_01="neck", head="head")
for _side, _s in (("l", "L"), ("r", "R")):
    OWNER[f"clavicle_{_side}"] = "chest"
    for _theirs, _ours in dict(upperarm="upperarm", lowerarm="forearm", hand="hand", thigh="thigh", calf="shin", foot="foot", ball="foot").items():
        OWNER[f"{_theirs}_{_side}"] = f"{_ours}.{_s}"
JOINT = dict(hips="joint-pelvis", spine="joint-spine-4", chest="joint-spine-2", neck="joint-neck", head="joint-head")
for _side, _s in (("l", "L"), ("r", "R")):
    for _bone, _cube in dict(upperarm="shoulder", forearm="elbow", hand="hand", tip="hand-3", thigh="upper-leg", shin="knee", foot="ankle", toe="foot-1").items():
        JOINT[f"{_bone}.{_s}"] = f"joint-{_side}-{_cube}"
CURL = dict(index=(38, 48, 30), middle=(44, 52, 32), ring=(48, 54, 32), pinky=(50, 54, 32), thumb=(8, 22, 26))


def read_obj(path):
    """Positions, texture coordinates and, per group, faces as (vertex, uv) pairs."""
    verts, uv, groups, group = [], [], {}, "all"
    with open(path) as f:
        for line in f:
            p = line.split()
            if not p:
                continue
            if p[0] == "v":
                verts.append([float(x) for x in p[1:4]])
            elif p[0] == "vt":
                uv.append([float(x) for x in p[1:3]])
            elif p[0] in "go":
                group = p[1] if len(p) > 1 else "all"
            elif p[0] == "f":
                groups.setdefault(group, []).append([tuple(int(x or 1) - 1 for x in c.split("/")[:2]) for c in p[1:]])
    return np.array(verts), uv, groups


def upright(co):
    """Decimetres with Y up, facing +Z, into metres with Z up, facing -Y."""
    return np.stack([co[:, 0], -co[:, 2], co[:, 1]], 1) * .1


def mesh_object(name, verts, uv, faces):
    used = sorted({v for f in faces for v, _ in f})
    index = {v: i for i, v in enumerate(used)}
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts[used].tolist(), [], [[index[v] for v, _ in f] for f in faces])
    layer = mesh.uv_layers.new(name="UVMap")
    flat = [uv[t] for f in faces for _, t in f]
    layer.data.foreach_set("uv", np.array(flat).ravel())
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    return o, used


def fitted(path, base):
    """Vertex positions of an accessory: each one hangs on three points of the body."""
    scale, rows, reading = np.ones(3), [], False
    with open(path) as f:
        for line in f:
            p = line.split()
            if not p or p[0] == "#":
                continue
            if p[0] in ("x_scale", "y_scale", "z_scale"):
                axis = "xyz".index(p[0][0])
                scale[axis] = abs(base[int(p[1]), axis] - base[int(p[2]), axis]) / float(p[3])
            elif p[0] == "verts":
                reading = True
            elif reading and p[0].lstrip("-").isdigit():
                rows.append([float(x) for x in p[:9]] if len(p) >= 9 else [float(p[0])] * 3 + [1, 0, 0, 0, 0, 0])
            elif p[0] == "delete_verts":
                break
    rows = np.array(rows)
    corner = rows[:, :3].astype(int)
    at = (base[corner] * rows[:, 3:6, None]).sum(1) + rows[:, 6:9] * scale
    return at, corner, rows[:, 3:6]


def accessory(name, folder, stem, base, weight):
    """A brow, lash or eye mesh with weights borrowed from the skin it hangs on."""
    at, corner, share = fitted(f"{folder}/{stem}.mhclo", base)
    _, uv, groups = read_obj(f"{folder}/{stem}.obj")
    faces = [f for g in groups.values() for f in g]
    at = upright(at)
    o, used = mesh_object(name, at, uv, faces)
    actors.assign(o, BONES, (weight[corner] * np.abs(share)[:, :, None]).sum(1)[used] + 1e-9)
    return o


def close_fingers(co, joints, weights):
    """Rotates every finger bone towards the palm, joint after joint."""
    for side in "lr":
        def at(finger, joint):
            return Vector(joints[f"joint-{side}-finger-{finger}-{joint}"])
        wrist = Vector(joints[f"joint-{side}-hand"])
        across = at(5, 1) - at(2, 1)
        along = at(3, 1) - wrist
        palm = across.cross(along).normalized() * (1 if side == "l" else -1)
        for number, finger in enumerate(("thumb", "index", "middle", "ring", "pinky"), 1):
            points = [at(number, j) for j in (1, 2, 3, 4)]
            turn = Matrix.Identity(4)
            for j, angle in enumerate(CURL[finger]):
                d = (points[j + 1] - points[j]).normalized()
                towards = palm if finger != "thumb" else (across.normalized() + palm * .8).normalized()
                own = Matrix.Translation(points[j]) @ Matrix.Rotation(np.radians(angle), 4, d.cross(towards).normalized()) @ Matrix.Translation(-points[j])
                turn = turn @ own
                for i, w in weights[f"{finger}_0{j + 1}_{side}"]:
                    yield i, w, turn


def pull(verts, path, amount):
    """Moves the vertices along a morph target."""
    with gzip.open(path, "rt") as f:
        for line in f:
            if line[0] not in "#\n":
                i, *d = line.split()
                verts[int(i)] += np.array([float(x) for x in d]) * amount


def figure(folder):
    """Returns the pieces of the body, joints in source space and nothing of the 'helper' geometry.

    Pieces called 'Badan.Kedip' and the like are the same mesh wearing an expression."""
    data, assets = f"{folder}/mh/data", f"{folder}/mh/assets"
    raw, uv, groups = read_obj(f"{data}/3dobjs/base.obj")
    for target, amount in SHAPE.items():
        pull(raw, f"{data}/targets/{target}.target.gz", amount)
    co = upright(raw)
    cubes = {g: co[sorted({v for f in faces for v, _ in f})].mean(0) for g, faces in groups.items() if g.startswith("joint-")}
    with open(f"{data}/rigs/standard/weights.game_engine.json") as f:
        table = json.load(f)["weights"]
    weight = np.zeros((len(co), len(BONES)))
    for theirs, rows in table.items():
        ours = OWNER.get(theirs) or f"hand.{theirs[-1].upper()}"
        for i, w in rows:
            weight[i, BONES.index(ours)] += w
    bent = np.zeros_like(co)
    total = np.zeros(len(co))
    for i, w, turn in close_fingers(co, cubes, table):
        bent[i] += w * np.array(turn @ Vector(co[i]))
        total[i] += w
    co = bent + co * (1 - np.minimum(total, 1))[:, None]

    body, used = mesh_object("Badan", co, uv, groups["body"])
    actors.assign(body, BONES, weight[used])
    made = dict(Badan=body)
    for face, targets in FACES.items():
        worn = raw.copy()
        for target, amount in targets.items():
            pull(worn, f"{data}/targets/expression/units/asian/{target}.target.gz", amount)
        made[f"Badan.{face}"], _ = mesh_object(f"Badan.{face}", co + upright(worn - raw), uv, groups["body"])
        actors.assign(made[f"Badan.{face}"], BONES, weight[used])
        for part, stem in (("Alis", "eyebrows/eyebrow001"), ("Bulu", "eyelashes/eyelashes01")):
            made[f"{part}.{face}"] = accessory(f"{part}.{face}", f"{assets}/{stem}", stem.split("/")[1], worn, weight)
    made["Mata"] = accessory("Mata", f"{assets}/eyes/low-poly", "low-poly", raw, weight)
    made["Alis"] = accessory("Alis", f"{assets}/eyebrows/eyebrow001", "eyebrow001", raw, weight)
    made["Bulu"] = accessory("Bulu", f"{assets}/eyelashes/eyelashes01", "eyelashes01", raw, weight)
    look(made["Mata"], "Bola", f"{assets}/eyes/materials/brown_eye.png", rough=.12)
    look(made["Alis"], "Alis", f"{assets}/eyebrows/eyebrow001/eyebrow001.png", cut=True, tint=(.22, .17, .15))
    look(made["Bulu"], "Bulu", f"{assets}/eyelashes/eyelashes01/eyelashes01.png", cut=True, tint=(.3, .25, .25))
    return made, {bone: Vector(cubes[cube]) for bone, cube in JOINT.items()}


def two_eyes(o):
    """Centres of the left and the right eyeball."""
    co = actors.coords(o)
    away = co - co.mean(0)
    side = away @ np.linalg.svd(away, full_matrices=False)[2][0]
    a, b = Vector(co[side > 0].mean(0)), Vector(co[side < 0].mean(0))
    return (a, b) if a.x > b.x else (b, a)


def look(o, name, path, cut=False, tint=None, rough=.8):
    """One textured material; hair and lashes cut out by the picture's alpha."""
    picture = bpy.data.images.load(path)
    if tint:
        px = np.empty(len(picture.pixels), np.float32)
        picture.pixels.foreach_get(px)
        px = px.reshape(-1, 4)
        # One colour under the cut-out edge, or its bright background would show as specks.
        solid = px[:, 3] > .5
        px[:, :3] = np.where(solid[:, None], px[:, :3].mean(1, keepdims=True), px[solid, :3].mean()) * tint
        picture.pixels.foreach_set(px.ravel())
        picture.pack()
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = rough
    node = m.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = picture
    m.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    if cut:
        m.node_tree.links.new(node.outputs["Alpha"], shader.inputs["Alpha"])
    o.data.materials.clear()
    o.data.materials.append(m)
    return m
