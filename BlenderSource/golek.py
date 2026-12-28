"""The wayang figures the fog wears: blender -b -P golek.py -- <folder of .blend> <picture folder> <name>...

Heads, busts and bodies come from library sculptures. What a sculpture lacks (legs, hands, a body under a bust) comes from
the figure in hero.py with its wayang cloths, so every figure stands on the shared skeleton and plays the shared clips.
utama.py builds the main character, Petruk, from the same pieces.
The carving that the triangle budget loses is baked into a normal map.
"""
import os
import re
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
import actors
import akiklib as ak
import hero
import library as lib
from rig import BONES, make_armature

# Busts, looking along +x in their file: eyes (forward, up), size and the colour of the skin.
BUSTS = dict(Rahwana=((.28, .12), .56, (.50, .30, .20)), Kala=((.34, .078), .58, (.34, .20, .14)), Hanoman=((.30, .025), .56, (.52, .50, .47)))
# The figures of the game: the sculpture, how much its belly swells, and what it wears.
CLOTHS = ("Cinde", "Dodot", "Kelat")
ARMOUR = ("Dada", "Antakusuma", *CLOTHS)
CAST = dict(
    JurigKabut=("Hanoman", 0, CLOTHS), JurigButa=("Kala", .3, ("Dada", *CLOTHS)), JurigDukun=("Rahwana", 0, ARMOUR), DalemKabut=("Rahwana", 0, (*ARMOUR, "Praba")),
    Hanoman=("Hanoman", 0, (*ARMOUR, "Praba")), GatotKaca=("Gatot", 0, ()))
BUDGET = dict(Bust=9000, Gatot=18000)
BELT, SNUG = 1.03, .2  # height of the belt, and how much narrower it gets on bare skin

# Joints measured on front and side views (x, y, z), after the turn that makes the sculpture face -y.
PETRUK = -65, dict(
    hips=(-.02, .03, -.44), spine=(-.02, .03, -.30), chest=(-.01, .03, -.10), neck=(.0, .05, .12), head=(.02, .05, .19),
    upperarm=((.20, .01, .05), (-.17, .11, .05)), forearm=((.287, .015, -.18), (-.255, .165, -.19)), hand=((.313, -.077, -.41), (-.30, .10, -.41)),
    tip=((.29, -.10, -.50), (-.30, .06, -.50)), thigh=((.09, .03, -.46), (-.11, .03, -.46)), shin=((.09, .03, -.9), (-.11, .03, -.9)),
    foot=((.09, .03, -1.3), (-.11, .03, -1.3)), toe=((.09, -.12, -1.35), (-.11, -.12, -1.35)))
# How far his head is turned to the left and tipped to that side, in degrees.
LOOKS = 70, 14
EYE_LEVEL = .28
# Only his left side stands in a pose that bends straight, so the right one is its mirror image: (z, x) of the line between them.
MIDDLE = np.array(((0, .05), (.4, .05), (.95, -.07), (1.13, -.08), (1.38, -.10), (1.62, -.115), (1.72, -.14), (2, -.14)))
GATOT = dict(
    hips=(0, -.07, 1.13), spine=(0, -.09, 1.24), chest=(0, -.09, 1.38), neck=(0, -.05, 1.62), head=(0, -.09, 1.72),
    upperarm=(.28, -.01, 1.60), forearm=(.575, .10, 1.39), hand=(.775, .04, 1.185), tip=(.79, .0, .98),
    thigh=(.17, -.04, 1.03), shin=(.41, .04, .64), foot=(.49, .365, .275), toe=(.62, .34, .04))


def sides(joints):
    out = {}
    for bone, at in joints.items():
        if bone in ("upperarm", "forearm", "hand", "tip", "thigh", "shin", "foot", "toe") and not isinstance(at[0], tuple):
            at = at, (-at[0], *at[1:])
        if isinstance(at[0], tuple):
            out[f"{bone}.L"], out[f"{bone}.R"] = map(Vector, at)
        else:
            out[bone] = Vector(at)
    return out


def sculpture(folder, name, turn):
    parts = [lib.bake_world(o) for o in lib.load(f"{folder}/{name}.blend", fresh=False)]
    o = lib.join(parts, name)
    o.data.transform(Matrix.Rotation(np.radians(turn), 4, "Z"))
    return o


def trim(o, gone):
    """Deletes the vertices for which gone(positions) holds."""
    drop = gone(actors.coords(o))
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v, d in zip(bm.verts, drop) if d], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()


def cut(o, edges):
    """Deletes the marked edges with the faces on them."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[e for e, gone in zip(bm.edges, edges) if gone], context="EDGES_FACES")
    bm.to_mesh(o.data)
    bm.free()


def loose(o, least):
    """Drops scraps of fewer than so many faces."""
    from props import islands
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for group in list(islands(bm)) if len(group) < least for v in group], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()


def light(o, budget, size=2048):
    """A light copy of a dense sculpture whose lost carving lives on in a normal map."""
    low = o.copy()
    low.data = o.data.copy()
    bpy.context.scene.collection.objects.link(low)
    lib.weld(low)
    loose(low, 400)
    lib.modify(low, "DECIMATE", ratio=budget / lib.triangles(low), use_collapse_triangulate=True)
    for thing in (o, low):
        thing.data.polygons.foreach_set("use_smooth", np.ones(len(thing.data.polygons), bool))
    look = low.data.materials[0].copy()
    low.data.materials.clear()
    low.data.materials.append(look)
    low.data.polygons.foreach_set("material_index", np.zeros(len(low.data.polygons), np.int32))
    image = bpy.data.images.new(o.name + "_relief", size, size)
    image.colorspace_settings.name = "Non-Color"
    nodes = look.node_tree.nodes
    node = nodes.new("ShaderNodeTexImage")
    node.image = image
    nodes.active = node
    for n in nodes:
        n.select = n == node
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    span = max(o.dimensions)
    with bpy.context.temp_override(active_object=low, object=low, selected_objects=[o, low], selected_editable_objects=[o, low]):
        bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True, cage_extrusion=span * .012, max_ray_distance=span * .03, margin=6)
    # An unsaved picture can be dropped from memory by later edits.
    image.pack()
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    bump = nodes.new("ShaderNodeNormalMap")
    look.node_tree.links.new(node.outputs["Color"], bump.inputs["Color"])
    look.node_tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    for socket in ("Metallic", "Roughness"):
        for link in list(shader.inputs[socket].links):
            look.node_tree.links.remove(link)
    shader.inputs["Metallic"].default_value, shader.inputs["Roughness"].default_value = 0, .6
    look.name = "Golek" + o.name
    bpy.data.objects.remove(o)
    return low


def colours(o):
    """The colour of the texture at every vertex."""
    shader = next(n for n in o.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    image = lib.upstream(shader.inputs["Base Color"], "TEX_IMAGE").image
    px = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(image.size[1], image.size[0], 4)[..., :3]
    uv, index = np.empty(len(o.data.loops) * 2), np.empty(len(o.data.loops), int)
    o.data.uv_layers[0].data.foreach_get("uv", uv)
    o.data.loops.foreach_get("vertex_index", index)
    uv = uv.reshape(-1, 2) % 1
    out = np.zeros((len(o.data.vertices), 3))
    out[index] = px[(uv[:, 1] * px.shape[0]).astype(int) % px.shape[0], (uv[:, 0] * px.shape[1]).astype(int) % px.shape[1]]
    return out


def spread(o, field, times):
    """Averages a value per vertex over the neighbours along the edges."""
    a, b = np.array([e.vertices for e in o.data.edges]).T
    degree = np.bincount(np.r_[a, b], minlength=len(field)) + 1
    for _ in range(times):
        field = (field + np.bincount(a, field[b], len(field)) + np.bincount(b, field[a], len(field))) / degree
    return field


def reach(o, joints, rest):
    """Bends a sculpture from its own pose into the rest pose, bone by bone."""
    move = {}
    for bone, tail in dict(hips="spine", spine="chest", chest="neck", neck="head").items():
        move[bone] = (joints[bone], joints[tail])
    move["head"] = (joints["head"], joints["head"] + (joints["head"] - joints["neck"]) * 2)
    for s in "LR":
        for bone, tail in (("upperarm", "forearm"), ("forearm", "hand"), ("hand", "tip"), ("thigh", "shin"), ("shin", "foot"), ("foot", "toe")):
            move[f"{bone}.{s}"] = (joints[f"{bone}.{s}"], joints[f"{tail}.{s}"])
    for bone, (head, tail) in move.items():
        to, end = rest[bone]
        way, goal = tail - head, end - to
        if bone in ("neck", "head"):  # the neck keeps its own lean, or the chin would dip
            goal = Vector((0, 0, goal.length))
            way = Vector((0, 0, way.length))
        turn = way.rotation_difference(goal).to_matrix().to_4x4()
        long = 1 if bone.split(".")[0] in ("hand", "head", "foot") else goal.length / way.length
        move[bone] = Matrix.Translation(to) @ turn @ Matrix.Scale(long, 4, way.normalized()) @ Matrix.Translation(-head)
    actors.conform(o, move)


def grown(o, joints, rest):
    """Brings a sculpture to the size of the skeleton before it is bent: the same length from hips to neck."""
    s = (rest["neck"][0] - rest["hips"][0]).length / (joints["neck"] - joints["hips"]).length
    o.data.transform(Matrix.Scale(s, 4))
    return {k: v * s for k, v in joints.items()}


def mend(o):
    """The left jaw, earlobe and side of the neck grew together with the collar, so they are taken from the right side in a mirror."""
    middle, dark = -.003, colours(o).min(1) < .16
    jaw = lambda co, more: co.x > .055 - more and -.04 - more < co.y < .09 + more and .16 - more < co.z < .222 + more
    under = lambda co, more: co.x > .022 - more and -.05 - more < co.y < .1 + more and .125 - more < co.z < .162 + more
    inside = lambda co, more: jaw(co, more) or under(co, more)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    deform = bm.verts.layers.deform.active
    head = o.vertex_groups["head"].index
    turned = lambda v: v[deform].get(head, 0) > .04
    mirrored = lambda co: Vector((2 * middle - co.x, co.y, co.z))
    good = [f for f in bm.faces if all(inside(mirrored(v.co), .004) and turned(v) for v in f.verts)]
    collar = lambda v: dark[v.index] and v.co.x > .02 and .12 < v.co.z < .175 and abs(v.co.y) < .11 and turned(v)
    bm.verts.ensure_lookup_table()
    bad = [f for f in bm.faces if all(inside(v.co, 0) and turned(v) for v in f.verts) or any(map(collar, f.verts))]
    copy = bmesh.ops.duplicate(bm, geom=good)["geom"]
    for v in copy:
        if isinstance(v, bmesh.types.BMVert):
            v.co = mirrored(v.co)
    bmesh.ops.reverse_faces(bm, faces=[f for f in copy if isinstance(f, bmesh.types.BMFace)])
    bmesh.ops.delete(bm, geom=bad, context="FACES")
    bm.to_mesh(o.data)
    bm.free()
    if "custom_normal" in o.data.attributes:
        o.data.attributes.remove(o.data.attributes["custom_normal"])


def straighten(o, neck):
    """Turns the head to the front. The sculpture looks over its left shoulder with its head tipped; the neck takes up the turn."""
    co, axis = actors.coords(o), np.array(neck)
    tone, z = spread(o, colours(o).min(1), 40), co[:, 2]
    x, y = co[:, 0] - axis[0], co[:, 1] - axis[1]
    turned, tipped = np.radians(LOOKS)
    out, near = x * np.sin(turned) - y * np.cos(turned), np.hypot(x, y) < .2
    skin = near * hero.smooth(.14, .2, tone)
    share = skin * hero.smooth(.05, .14, z) + (1 - skin) * np.where(near | (out > 0), hero.smooth(.19, .21, z), hero.smooth(.1, .26, z))
    share = spread(o, share, 60)
    # The chin hangs as low as the throat, so it is told apart by how far it sticks out, and turns with the skull in one piece.
    chin = np.maximum(hero.smooth(.095, .115, out) * hero.smooth(.145, .155, z), hero.smooth(.12, .16, tone) * hero.smooth(.03, .06, out) * hero.smooth(.125, .14, z))
    share = np.maximum(share, chin * (abs(x * np.cos(turned) + y * np.sin(turned)) < .12))
    a = -turned * share
    x, y = x * np.cos(a) - y * np.sin(a), x * np.sin(a) + y * np.cos(a)
    a, z = tipped * share, z - EYE_LEVEL
    was = co.copy()
    co[:, 0], co[:, 1], co[:, 2] = axis[0] + x * np.cos(a) - z * np.sin(a), axis[1] + y, EYE_LEVEL + x * np.sin(a) + z * np.cos(a)
    o.data.vertices.foreach_set("co", co.ravel())
    # The chin rested on the collar and shares a few faces with it, which the turn has drawn out.
    a, b = np.array([e.vertices for e in o.data.edges]).T
    torn = np.linalg.norm(co[a] - co[b], axis=1) > 3 * np.linalg.norm(was[a] - was[b], axis=1) + .004
    actors.assign(o, ["hips", "head"], np.stack([1 - share, share], 1))
    cut(o, torn)
    mend(o)


def petruk(folder, rest, budget):
    turn, joints = PETRUK
    o = sculpture(folder, "Petruk", turn)
    trim(o, lambda co: (co[:, 2] < -.325) & (abs(co[:, 0]) < .2) | (co[:, 2] < -.425))
    lib.weld(o)
    lib.modify(o, "DECIMATE", ratio=min(1, 200000 / lib.triangles(o)), use_collapse_triangulate=True)
    joints = sides(joints)
    straighten(o, joints["neck"])
    o = light(o, budget)
    share = hero.weights(o)[:, of("head")[0]]
    joints = grown(o, joints, rest)
    bones, w = actors.weights_from_distance(o, joints)
    share = share[:, None]
    head = [bones.index("neck"), bones.index("head")]
    w[:, head] = 0
    w = w / np.maximum(w.sum(1, keepdims=True), 1e-6) * (1 - share)
    w[:, head[0]] = share[:, 0] * (1 - share[:, 0])
    w[:, head[1]] = share[:, 0] ** 2
    actors.assign(o, bones, w)
    reach(o, joints, rest)
    # The turned face comes to stand a little beside the neck.
    co = actors.coords(o)
    co[:, 0] += .022 * share[:, 0]
    o.data.vertices.foreach_set("co", co.ravel())
    return o


def gatot(folder, rest):
    o = sculpture(folder, "Gatot", 0)
    trim(o, lambda co: co[:, 1] > .235 + .3 * (co[:, 2] < .55))  # the sashes that stream behind him
    o = light(o, BUDGET["Gatot"])
    co = actors.coords(o)
    co[:, 0] -= np.interp(co[:, 2], *MIDDLE.T)
    plate = hero.smooth(1.46, 1.54, co[:, 2]) * hero.smooth(.17, .24, co[:, 0]) * (co[:, 0] < .56)
    root = np.array((.26, 0, 1.56))
    co = root + (co - root) * (1 - .22 * plate[:, None])
    o.data.vertices.foreach_set("co", co.ravel())
    lib.modify(o, "MIRROR", use_axis=(True, False, False), use_bisect_axis=(True, False, False), use_bisect_flip_axis=(False, False, False), merge_threshold=.004)
    joints = sides(GATOT)
    bones, w = actors.weights_from_distance(o, joints)
    co = actors.coords(o)
    flap = (abs(co[:, 0]) < .15) & (co[:, 2] < .97) & (co[:, 1] < .1)
    w[flap] = 0
    w[flap, bones.index("hips")] = 1
    for side, sign in (("L", 1), ("R", -1)):
        plate = (co[:, 0] * sign > .18) & (co[:, 0] * sign < .52) & (co[:, 2] > 1.50)
        w[plate] = 0
        w[plate, bones.index("chest")] = .8
        w[plate, bones.index(f"upperarm.{side}")] = .2
    actors.assign(o, bones, w)
    # Every clip lowers the head a little, and his already hangs: the face comes up before that.
    up = np.radians(-24) * hero.smooth(1.64, 1.80, co[:, 2]) * hero.smooth(.17, .14, abs(co[:, 0]))
    y, z = co[:, 1] + .03, co[:, 2] - 1.70
    co[:, 1], co[:, 2] = y * np.cos(up) - z * np.sin(up) - .03, y * np.sin(up) + z * np.cos(up) + 1.70
    # The shoulder plates sit lower and wider, and their blades lie flat against them, clear of the face.
    off = hero.smooth(.17, .27, abs(co[:, 0])) * hero.smooth(1.46, 1.56, co[:, 2])
    co[:, 0] += np.sign(co[:, 0]) * .07 * off
    co[:, 2] -= .08 * off
    blade = (abs(co[:, 0]) > .17) & (co[:, 2] > 1.38) & (co[:, 1] < -.04)
    co[blade, 1] = -.04 + (co[blade, 1] + .04) * .25
    o.data.vertices.foreach_set("co", co.ravel())
    size = grown(o, joints, rest)
    reach(o, size, rest)
    return o


def bust(folder, name, eyes, body, cover):
    (ahead, up), size, _ = BUSTS[name]
    o = sculpture(folder, name, -90)
    o = light(o, BUDGET["Bust"])
    co = actors.coords(o)
    s = co[:, 2] - .35 * (co[:, 1] + .05)
    share = hero.smooth(-.27, -.15, s)[:, None]
    co = (co - np.array((0, -ahead, up))) * size + np.array(eyes)
    # The shoulders of the bust take the width and the depth of the body under them.
    skin, foot = actors.coords(body), co[share[:, 0] < .3]
    under = skin[(abs(skin[:, 2] - np.median(foot[:, 2])) < .03) & (abs(skin[:, 0]) < .21)]
    fitted = co.copy()
    for axis, room in ((0, .035), (1, .022)):
        (a, b), (c, d) = ((np.percentile(p[:, axis], 1), np.percentile(p[:, axis], 99)) for p in (foot, under))
        fitted[:, axis] = c - room + (co[:, axis] - a) * (d - c + 2 * room) / (b - a)
    co = co * share + fitted * (1 - share)
    o.data.vertices.foreach_set("co", co.ravel())
    o.data.update()
    if cover:
        hero.outside(o, BVHTree.FromObject(cover, bpy.context.evaluated_depsgraph_get()), .010)
    near = KDTree(len(body.data.vertices))
    for v in body.data.vertices:
        near.insert(v.co, v.index)
    near.balance()
    whole = hero.weights(body)
    whole[:, [i for i, b in enumerate(BONES) if b not in ("chest", "neck", "upperarm.L", "upperarm.R")]] = 0
    w = np.array([np.mean([whole[i] for _, i, _ in near.find_n(at, 6)], 0) for at in co])
    w[:, BONES.index("chest")] += .35
    w = w / w.sum(1, keepdims=True) * (1 - share)
    w[:, BONES.index("head")] += share[:, 0]
    actors.assign(o, BONES, w)
    return o


def tinted(made, colour):
    """Raka's skin in the colour of the sculpture."""
    look = made["Badan"].data.materials[0]
    copy = look.copy()
    shader = next(n for n in copy.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    node = lib.upstream(shader.inputs["Base Color"], "TEX_IMAGE")
    image = node.image.copy()
    image.scale(1024, 1024)
    px = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    grey = px[:, :3].mean(1)
    grey = (grey / np.median(grey[grey > .1]))[:, None]
    px[:, :3] = np.clip(np.array(colour) * (.25 + .75 * grey), 0, 1)
    image.pixels.foreach_set(px.ravel())
    image.pack()
    node.image = image
    copy.name = "KulitGolek"
    return copy


def part(o, keep=None):
    c = o.copy()
    c.data = o.data.copy()
    c.modifiers.clear()
    c.parent = None
    c.shape_key_clear()
    bpy.context.scene.collection.objects.link(c)
    if keep is not None:
        w = hero.weights(c)
        drop = ~keep(w, actors.coords(c))
        trim(c, lambda _: drop)
    return c


def of(*bones):
    return [i for i, b in enumerate(BONES) if b.split(".")[0] in bones]


def build(folder, name, made, rest):
    source, swell, worn = CAST[name]
    if source == "Gatot":
        return [gatot(folder, rest)]
    tone = tinted(made, BUSTS[source][2])
    pieces = [part(made["Badan"], lambda w, co: w[:, of("head", "neck")].sum(1) < .5)]
    if "Antakusuma" not in worn:
        pieces += [part(made[n]) for n in ("Dada", "Batang") if n not in worn]
    cloths = [part(made[n]) for n in worn]
    if "Antakusuma" not in worn:
        # The belt was wound over the vest; on bare skin it sits closer.
        skin = np.concatenate([actors.coords(o) for o in pieces])
        ring = skin[(abs(skin[:, 2] - BELT) < .03) & (abs(skin[:, 0]) < .2)]
        middle = (ring[:, :2].min(0) + ring[:, :2].max(0)) / 2
        for o in cloths[worn.index("Cinde"):worn.index("Kelat")]:
            co = actors.coords(o)
            co[:, :2] += (middle - co[:, :2]) * SNUG * hero.smooth(BELT - .23, BELT - .06, co[:, 2])[:, None]
            o.data.vertices.foreach_set("co", co.ravel())
    pieces += cloths
    for o in pieces:
        for i, m in enumerate(o.data.materials):
            if m.name.split(".")[0] in ("Kulit", "Raka__Kulit"):
                o.data.materials[i] = tone
        if swell:
            co, w = actors.coords(o), hero.weights(o)
            belly = w[:, of("hips", "spine", "chest")].sum(1) * hero.smooth(1.5, 1.25, co[:, 2]) * hero.smooth(.7, 1, co[:, 2])
            co[:, :2] *= 1 + swell * belly[:, None]
            o.data.vertices.foreach_set("co", co.ravel())
        if lib.triangles(o) > 2500:
            lib.modify(o, "DECIMATE", ratio=.3, use_collapse_triangulate=True)
    eyes = actors.coords(made["Mata"]).mean(0)
    return [*pieces, bust(folder, source, eyes, whole_skin(made), made["Antakusuma"] if "Antakusuma" in worn else None)]


def whole_skin(made):
    return lib.join([part(made[n]) for n in ("Badan", "Dada", "Batang")], "Seluruh")


def finish(name, pieces):
    """One mesh. Raka's cloths keep the names of his materials, so that the game does not load their pictures twice."""
    fresh = []
    for o in pieces:
        for m in o.data.materials:
            base = re.sub(r"[^A-Za-z0-9_]", "_", m.name.split("__")[-1].split(".")[0])
            m.name = f"{name if 'Golek' in base and base != 'GolekRompi' else 'Raka'}__{base}"
            if m.name.startswith(name) and m not in fresh:
                fresh.append(m)
    o = lib.join(pieces, name)
    stand = bpy.data.objects.new("Bahan", bpy.data.meshes.new("Bahan"))
    for m in fresh:
        stand.data.materials.append(m)
    lib.describe(name, stand, 1024, True)
    bpy.data.objects.remove(stand)
    print("DONE", name, lib.triangles(o), [m.name for m in o.data.materials])
    return o


if __name__ == "__main__":
    at = sys.argv.index("--") + 1
    folder, sheet, names = sys.argv[at], sys.argv[at + 1], sys.argv[at + 2:]
    for name in names or CAST:
        raka, made = hero.build(folder)
        skeleton = [(b.name, b.head_local.copy(), b.tail_local.copy(), b.parent and b.parent.name) for b in raka.data.bones]
        o = finish(name, build(folder, name, made, {b: (head, tail) for b, head, tail, _ in skeleton}))
        bpy.data.objects.remove(raka)
        rig = make_armature("Rig", skeleton)
        o.parent = rig
        o.modifiers.new("Armature", "ARMATURE").object = rig
        for other in list(bpy.data.objects):
            if other not in (rig, o):
                bpy.data.objects.remove(other)
        for a in list(bpy.data.actions):
            bpy.data.actions.remove(a)
        views = []
        for i, turn in enumerate((0, 70, 180)):
            c = part(o)
            c.data.transform(Matrix.Translation((i * 1.15, 0, 0)) @ Matrix.Rotation(np.radians(turn), 4, "Z"))
            views.append(c)
        o.hide_render = True
        os.makedirs(sheet, exist_ok=True)
        ak.render_sheet(f"{sheet}/{name}.png", views, (0, -1, .06), (1500, 1000), .94)
        for v in views:
            bpy.data.objects.remove(v)
        o.hide_render = False
        bpy.context.scene.render.fps = 30
        ak.export_fbx([rig, o], name)
        print("EXPORTED", name)
