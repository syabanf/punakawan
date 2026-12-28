"""The body and the cloths under every figure of the wayang; utama.py and golek.py put the sculptures on them.

The body comes from human.py, the keris and the belt from the library soldier. The other garments are cut from the skin
along smooth lines, draped with a cloth simulation and edged with a trim. Each garment is its own mesh on the shared
skeleton; Wardrobe.cs decides which ones Petruk wears.
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
import actors
import human
import akiklib as ak
import library as lib
import wayang
from rig import BONES, HIP_H, make_armature

CLOTH = os.path.join(ak.HERE, "textures")
SKIN = (.70, .475, .34)  # colour of the lit skin
GOLD = (.83, .58, .22, 1)
# Which library meshes make up which piece.
PIECES = dict(
    Sabuk=("Object_70.", "Object_79.", "Object_80.", "Object_81."),
    Keris=("Object_60.", "Object_61.", "Object_62.", "Object_63.", "Object_64.", "Object_65."))
BUDGET = dict(Keris=2200, Sabuk=1400)


def image(file, contrast=None):
    """A scanned cloth; with a contrast it turns into light and shade only, so the game can dye it."""
    img = bpy.data.images.load(os.path.join(CLOTH, file), check_existing=True)
    if contrast is None:
        return img
    img = img.copy()
    px = np.empty(len(img.pixels), np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    grey = px[:, :3].mean(1)
    px[:, :3] = np.clip(.8 + (grey - grey.mean()) / grey.std() * contrast, .2, 1)[:, None]
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img


def material(name, colour=(1, 1, 1, 1), map=None, normal=None, metallic=0, rough=.85):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = colour
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = rough
    if map:
        node = nodes.new("ShaderNodeTexImage")
        node.image = map
        links.new(node.outputs["Color"], shader.inputs["Base Color"])
    if normal:
        node, bump = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
        node.image = normal
        links.new(node.outputs["Color"], bump.inputs["Color"])
        links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return m


def lereng():
    """Woven stripes on the slant, the ground pattern of the long kain."""
    n = 512
    y, x = np.mgrid[0:n, 0:n] / n
    slant = (x * 4 + y * 4) % 1
    beads = np.hypot((x * 16 + y * 16) % 1 - .5, (x * 16 - y * 16) % 1 - .5) < .28
    light = np.where(slant < .12, .95, np.where((slant > .3) & (slant < .82) & beads, .95, .42))
    weave = .93 + .07 * np.sin(x * n * np.pi / 2) * np.sin(y * n * np.pi / 2)
    px = np.ones((n, n, 4), np.float32)
    px[..., :3] = (light * weave)[..., None]
    img = bpy.data.images.new("lereng", n, n)
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img


def kawung():
    """Gold kawung on midnight blue: four seeds around every crossing, a pattern that once only the court could wear."""
    n = 512
    y, x = np.mgrid[0:n, 0:n] / n * 3
    a, b = (x + y) / 2 ** .5 * 2 ** .5 % 1 - .5, (x - y) / 2 ** .5 * 2 ** .5 % 1 - .5
    seed = np.minimum(np.hypot(a / .40, (abs(b) - .5) / .30), np.hypot((abs(a) - .5) / .30, b / .40))
    line = np.where(abs(seed - .86) < .13, 1., 0) + np.where(seed < .22, .8, 0) + np.where(np.hypot(abs(a) - .5, abs(b) - .5) < .07, .9, 0)
    weave = .92 + .08 * np.sin(x * n / 3 * np.pi / 2) * np.sin(y * n / 3 * np.pi / 2)
    px = np.ones((n, n, 4), np.float32)
    px[..., :3] = (np.array((.13, .13, .21)) + np.clip(line, 0, 1)[..., None] * np.array((.62, .42, .10))) * weave[..., None]
    img = bpy.data.images.new("kawung", n, n)
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img


def weights(o):
    w = np.zeros((len(o.data.vertices), len(BONES)))
    names = [g.name for g in o.vertex_groups]
    for v in o.data.vertices:
        for g in v.groups:
            w[v.index, BONES.index(names[g.group])] = g.weight
    return w


def object_from(name, verts, faces, uv, look):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        layer.data[loop.index].uv = uv[loop.vertex_index]
    mesh.materials.append(look)
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    return o


def box_uv(o, tile):
    layer = o.data.uv_layers[0]
    for p in o.data.polygons:
        n = np.abs(p.normal)
        a, b = ((1, 2), (0, 2), (0, 1))[int(np.argmax(n))]
        for i in p.loop_indices:
            co = o.data.vertices[o.data.loops[i].vertex_index].co
            layer.data[i].uv = (co[a] / tile, co[b] / tile)


def split_at(bm, value):
    """Cuts every edge where value(vertex) changes sign, so that the zero line becomes a line of edges."""
    old = {v: value(v) for v in bm.verts}
    fresh = []
    for e in list(bm.edges):
        a, b = (old[v] for v in e.verts)
        if a * b < 0:
            t = a / (a - b)
            if .02 < t < .98:
                fresh.append(bmesh.utils.edge_split(e, e.verts[0], t)[1])
    bmesh.ops.connect_verts(bm, verts=fresh)
    return old


def garment(body, name, fields, gap, thick, look, trim=None, hem=.02, tile=.3, soften=8, flare=None, drape=None):
    """Cloth cut from the skin where every field(position, weights) is positive, relaxed and lifted off the body.

    Fields measure metres to the edge of the cloth, so the cut is a smooth line; the hem is an even band along it.
    """
    o = body.copy()
    o.data = body.data.copy()
    o.name = o.data.name = name
    bpy.context.scene.collection.objects.link(o)
    names = [BONES.index(g.name) for g in o.vertex_groups]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    layer = bm.verts.layers.deform.active

    def weight(v):
        w = np.zeros(len(BONES))
        for g, amount in v[layer].items():
            w[names[g]] = amount
        return w
    for field in fields:
        value = split_at(bm, lambda v: field(v.co, weight(v)))
        bmesh.ops.delete(bm, geom=[v for v, d in value.items() if v.is_valid and d < -1e-5], context="VERTS")
    for step in range(soften):
        rim = {v: [e.other_vert(v).co for e in v.link_edges if e.is_boundary] for v in bm.verts if v.is_boundary}
        moved = {v: v.co * .5 + (near[0] + near[1]) * .25 for v, near in rim.items() if len(near) == 2}
        bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        for v, at in moved.items():
            v.co = at
    slot = bm.faces.layers.int.new("tepi")
    if trim:
        ends = [e.verts[0].co.lerp(e.verts[1].co, t) for e in bm.edges if e.is_boundary for t in (0, .33, .67)]
        rim = KDTree(len(ends))
        for i, at in enumerate(ends):
            rim.insert(at, i)
        rim.balance()

        def inside(v):
            return rim.find(v.co)[2] - hem
        split_at(bm, inside)
        near = {v: inside(v) for v in bm.verts}
        for f in bm.faces:
            f[slot] = int(sum(near[v] for v in f.verts) < 0)
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * (gap + (flare(v.co) if flare else 0))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    marked = [f[slot] for f in bm.faces]
    bm.to_mesh(o.data)
    bm.free()
    o.data.materials.clear()
    o.data.materials.append(look)
    if trim:
        o.data.materials.append(trim)
    o.data.polygons.foreach_set("material_index", marked)
    box_uv(o, tile)
    if drape:
        fall(o, body, **drape)
    lib.modify(o, "SOLIDIFY", thickness=thick, offset=-1, use_rim_only=True)
    return o


def fall(o, body, pin, frames=32, grow=.04, stiff=8, finer=1, apart=.004):
    """Lets the cloth fall on the body and rest that far from it; pin(position) from 0 to 1 holds it."""
    if finer:
        lib.modify(o, "SUBSURF", levels=finer, subdivision_type="CATMULL_CLARK")
    group = o.vertex_groups.new(name="jepit")
    for v in o.data.vertices:
        group.add([v.index], float(np.clip(pin(v.co), 0, 1)), "REPLACE")
    if "Tabrakan" not in bpy.data.objects:
        still = body.copy()
        still.data = body.data.copy()
        still.name = "Tabrakan"
        still.modifiers.clear()
        bpy.context.scene.collection.objects.link(still)
        w = weights(body)
        limb = sum(w[:, BONES.index(f"{b}.{s}")] for b in ("upperarm", "forearm", "hand") for s in "LR")
        bm = bmesh.new()
        bm.from_mesh(still.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if limb[v.index] > .7], context="VERTS")
        bm.to_mesh(still.data)
        bm.free()
        still.modifiers.new("Collision", "COLLISION")
        SCRAP.append(still)
    bpy.data.objects["Tabrakan"].collision.thickness_outer = apart
    scene = bpy.context.scene
    m = o.modifiers.new("Kain", "CLOTH")
    s = m.settings
    s.quality, s.mass, s.shrink_min = 6, .25, -grow
    s.tension_stiffness = s.compression_stiffness = 20
    s.shear_stiffness, s.bending_stiffness = 10, stiff * .05
    s.vertex_group_mass = "jepit"
    m.collision_settings.collision_quality = 3
    m.collision_settings.distance_min = apart
    m.point_cache.frame_start, m.point_cache.frame_end = 1, frames
    for frame in range(1, frames + 1):
        scene.frame_set(frame)
    draped = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    at = np.empty(len(draped.vertices) * 3)
    draped.vertices.foreach_get("co", at)
    o.modifiers.remove(m)
    o.data.vertices.foreach_set("co", at)
    o.data.update()
    o.vertex_groups.remove(o.vertex_groups["jepit"])
    scene.frame_set(1)


def onto(src, rest):
    """Moves that carry a piece from its own skeleton onto Raka's."""
    move = {b: Matrix.Translation(rest[b][0] - src[b]) for b in ("hips", "spine", "chest", "neck", "head")}
    for side in "LR":
        for bone, below in (("upperarm", "forearm"), ("forearm", "hand"), ("hand", "tip"), ("thigh", "shin"), ("shin", "foot"), ("foot", "toe")):
            head, tail = rest[f"{bone}.{side}"]
            start = src[f"{bone}.{side}"]
            s = src.get(f"{below}.{side}", start + (start - src.get(f"forearm.{side}", start)).normalized() * .1) - start
            d = tail - head
            length = 1 if bone in ("hand", "foot") else d.length / s.length
            turn = s.normalized().rotation_difference(d.normalized()).to_matrix().to_4x4()
            move[f"{bone}.{side}"] = Matrix.Translation(head) @ turn @ Matrix.Scale(length, 4, s.normalized()) @ Matrix.Translation(-start)
    return move


def outside(o, tree, gap):
    """Pushes a borrowed piece out of the body where it would sink in."""
    for v in o.data.vertices:
        at, normal, _, far = tree.find_nearest(v.co)
        depth = (v.co - at).dot(normal)
        if far < .06 and depth < gap:
            v.co += normal * (gap - depth)


def bind(o, rule):
    """Weights from a rule that maps a position to bones."""
    o.vertex_groups.clear()
    groups = {b: o.vertex_groups.new(name=b) for b in BONES}
    for v in o.data.vertices:
        for bone, amount in rule(v.co).items():
            if amount > 0:
                groups[bone].add([v.index], float(amount), "REPLACE")


def merge(objects, name):
    return lib.join(objects, name)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def places(o, size):
    """The position on the head that each texel of the skin shows; not a number elsewhere."""
    mesh = o.data
    mesh.calc_loop_triangles()
    co, uv = actors.coords(o), np.empty(len(mesh.loops) * 2)
    mesh.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2) * size
    out = np.full((size, size, 3), np.nan, np.float32)
    for tri in mesh.loop_triangles:
        p, q = co[list(tri.vertices)], uv[list(tri.loops)]
        d = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
        if p[:, 2].min() < co[:, 2].max() - .36 or abs(d) < 1e-9:
            continue
        lo, hi = np.clip(np.floor(q.min(0)).astype(int), 0, size - 1), np.clip(np.ceil(q.max(0)).astype(int) + 1, 1, size)
        x, y = np.meshgrid(np.arange(lo[0], hi[0]) + .5 - q[2, 0], np.arange(lo[1], hi[1]) + .5 - q[2, 1])
        a = ((q[1, 1] - q[2, 1]) * x + (q[2, 0] - q[1, 0]) * y) / d
        b = ((q[2, 1] - q[0, 1]) * x + (q[0, 0] - q[2, 0]) * y) / d
        here = (a > -.02) & (b > -.02) & (a + b < 1.02)
        out[lo[1]:hi[1], lo[0]:hi[0]][here] = (np.stack([a, b, 1 - a - b], -1) @ p)[here]
    return out


def stubble(body, eyes, size):
    """How much hair grows on each texel of the face: brows, a day of beard, and the scalp under the hair."""
    left, right = human.two_eyes(eyes)
    # Millimetres from the point between the eyes, on a head whose eyes are 59.4 mm apart.
    at = (places(body, size) - np.array((left + right) / 2)) * 59.4 / (left - right).length
    x, y, z = abs(at[..., 0]), at[..., 1], at[..., 2]
    droop = np.clip((x - 10) / 16, 0, 1) ** 2
    lip = smooth(33, 26, x) * smooth(-49, -53, z + 5 * droop) * smooth(-69, -64, z + 9 * droop)
    chin = smooth(21, 13, x) * smooth(-88, -94, z) * smooth(-126, -112, z) * smooth(35, 5, y)
    jaw = smooth(-46, -72, z - .45 * np.clip(y, 0, 90)) * smooth(75, 55, y) * smooth(-150, -125, z) * smooth(10, 30, x + np.clip(-z - 80, 0, 30))
    arc = 12.5 + 3.5 * np.sin(np.clip((x - 10) / 40, 0, 1) * np.pi * .8)
    wide = 5 - 2.6 * np.clip((x - 22) / 26, 0, 1)
    brow = smooth(8, 12, x) * smooth(54, 44, x) * smooth(wide, wide - 2.2, abs(z - arc))
    scalp = np.maximum(smooth(74, 84, z), smooth(52, 64, y) * smooth(-20, 0, z))
    grain = np.random.default_rng(4).random((size, size))
    strands = sum(np.roll(grain, k, 0) for k in (-1, 0, 1, 2)) / 4
    return np.nan_to_num(np.maximum.reduce([lip * .2, chin * .22, jaw * .14, brow * .72, scalp * .93])) * (.55 + .9 * strands)


def skin(body, eyes, photo):
    """Tans the photographed skin, paints brows and stubble and bakes the shade between muscles into it."""
    scene = bpy.context.scene
    img = bpy.data.images.load(photo)
    size = img.size[0]
    shade = bpy.data.images.new("Kulit", size, size)
    m = material("Kulit", map=shade, rough=.6)
    body.data.materials.clear()
    body.data.materials.append(m)
    m.node_tree.nodes.active = next(n for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    if not scene.world:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = .12
    others = [o for o in bpy.data.objects if o is not body and o.type == "MESH"]
    for o in others:
        o.hide_render = True
    for o in bpy.data.objects:
        o.select_set(o is body)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.bake(type="AO", margin=8)
    for o in others:
        o.hide_render = False
    ao, px = (np.empty(size * size * 4, np.float32) for _ in range(2))
    shade.pixels.foreach_get(ao)
    img.pixels.foreach_get(px)
    ao, px = np.clip(ao.reshape(-1, 4)[:, :1], 0, 1) ** .8, px.reshape(-1, 4)
    lit = np.array(PHOTO)
    tone = (px[:, :3] / lit) ** 1.15 * np.array(SKIN)
    # The photograph is soft; its own fine grain is brought out, in the colour and as relief.
    light = px[:, :3].mean(1).reshape(size, size)
    grain = light - blur(light, 5)
    tone *= 1 + np.clip(grain, -.12, .12).reshape(-1, 1) * 1.6
    warm = tone * np.array([.62, .42, .36])
    hair = np.clip(stubble(body, eyes, size), 0, .95).reshape(-1, 1)
    px[:, :3] = np.clip((warm * (1 - ao) + tone * ao) * (1 - hair) + np.array(HAIR) * hair, 0, 1)
    px[:, 3] = 1
    shade.pixels.foreach_set(px.ravel())
    shade.pack()
    pores = blur(np.random.default_rng(7).random((size, size)), 1.1)
    pores = np.minimum((pores - pores.mean()) / pores.std() + .9, 0)
    creases = blur(light, 1) - blur(light, 9)
    m.node_tree.nodes.active = None
    relief(m, .55 * pores + 38 * np.clip(creases, -.08, .05) + 1.5 * hair.reshape(size, size) * (hair.reshape(size, size) < .5))


def blur(field, sigma):
    """Gaussian blur of a square picture that repeats at its edges."""
    n = len(field)
    fx, fy = np.fft.rfftfreq(n), np.fft.fftfreq(n)[:, None]
    return np.fft.irfft2(np.fft.rfft2(field) * np.exp(-2 * (np.pi * sigma) ** 2 * (fx * fx + fy * fy)), (n, n)).astype(np.float32)


def relief(m, height):
    """Gives the material a normal map made from a height in texels."""
    n = len(height)
    slope = np.stack([np.roll(height, -1, k) - np.roll(height, 1, k) for k in (1, 0)], -1) * -.5 * .32
    normal = np.dstack([slope, np.ones((n, n))])
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    img = bpy.data.images.new("KulitRelief", n, n)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.dstack([normal * .5 + .5, np.ones((n, n))]).astype(np.float32).ravel())
    img.pack()
    nodes, links = m.node_tree.nodes, m.node_tree.links
    node, bump = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
    node.image = img
    links.new(node.outputs["Color"], bump.inputs["Color"])
    links.new(bump.outputs["Normal"], next(n for n in nodes if n.type == "BSDF_PRINCIPLED").inputs["Normal"])


HAIR = (.075, .055, .045)
PHOTO = (.85, .69, .55)  # the same spot of skin in the photograph


def build(folder):
    soldier = actors.rig_parts("Raka", folder)  # opens a new scene, so it comes first
    made, joints = human.figure(folder)
    floor = actors.coords(made["Badan"])[:, 2].min()
    joints["hips"] = (joints["thigh.L"] + joints["thigh.R"]) / 2
    fit = Matrix.Scale(HIP_H / (joints["hips"].z - floor), 4) @ Matrix.Translation(-Vector((joints["hips"].x, joints["hips"].y, floor)))
    skeleton, move = actors.fit({k: fit @ v for k, v in joints.items()})
    for o in made.values():
        o.data.transform(fit)
        actors.conform(o, move)
    faces = {name: actors.coords(made[name]) for name in made if "." in name}
    for name in faces:
        bpy.data.objects.remove(made.pop(name))
    rest = {b: (h, t) for b, h, t, _ in skeleton}
    borrow(soldier, made, rest)
    dress(made, rest)
    skin(made["Badan"], made["Mata"], f"{folder}/mh/assets/skins/middleage_asian_male/middleage_lightskinned_male_diffuse2.png")
    for name, co in faces.items():
        part, face = name.split(".")
        o = made[part]
        if not o.data.shape_keys:
            o.shape_key_add(name="Basis")
        o.shape_key_add(name=face).data.foreach_set("co", co.ravel())
    round_off(made["Badan"])
    rig = make_armature("Rig", skeleton)
    for o in list(made.values()):
        for p in o.data.polygons:
            p.use_smooth = True
    part_skin(made, rest)
    for o in made.values():
        o.parent = rig
        o.modifiers.new("Armature", "ARMATURE").object = rig
    return rig, made


def borrow(soldier, made, rest):
    """Pieces of the library soldier, refitted to Raka."""
    parts, joints, owner = soldier
    tree = BVHTree.FromObject(made["Badan"], bpy.context.evaluated_depsgraph_get())
    floor = np.percentile(np.concatenate([actors.coords(o)[:, 2] for o in parts if o.name.startswith(("Object_67.", "Object_68.", "Object_7."))]), .1)
    joints["hips"] = (joints["thigh.L"] + joints["thigh.R"]) / 2
    fit = Matrix.Scale(HIP_H / (joints["hips"].z - floor), 4) @ Matrix.Translation(-Vector((joints["hips"].x, joints["hips"].y, floor)))
    move = onto({k: fit @ v for k, v in joints.items()}, rest)
    picked = {piece: [o for o in parts if o.name.startswith(names)] for piece, names in PIECES.items()}
    for piece, chosen in picked.items():
        for o in chosen:
            o.data.transform(fit)
        o = merge(chosen, piece)
        own = {g.index: owner[g.name] for g in o.vertex_groups if g.name in owner}
        actors.assign(o, *actors.weights_from_source(o, own))
        lib.reduce_to([o], BUDGET[piece])
        actors.conform(o, move)
        if piece == "Sabuk":
            outside(o, tree, .024)
        else:
            o.data.transform(Matrix.Translation((0, .03, 0)))
        made[piece] = o


def round_off(body):
    """Cuts the long edges of shoulders, chest and legs in two along the curve, so no corner shows in the outline."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bm.normal_update()
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > .016], cuts=1, use_grid_fill=True, smooth=.42)
    bm.to_mesh(body.data)
    bm.free()


def part_skin(made, rest):
    """Splits the skin into head and limbs, chest, thighs and trunk, so that clothing can switch off what it covers."""
    body = made["Badan"]
    w = weights(body)
    normals = np.empty(len(body.data.vertices) * 3)
    body.data.vertices.foreach_get("normal", normals)
    normals = normals.reshape(-1, 3)
    share = {k: sum(w[:, BONES.index(b)] for b in bones) for k, bones in dict(
        Dada=("spine", "chest", "upperarm.L", "upperarm.R", "forearm.L", "forearm.R"), Paha=("hips", "thigh.L", "thigh.R")).items()}
    co = actors.coords(body)
    region = np.zeros(len(co), int)
    region[(share["Dada"] > .5) & (co[:, 2] < rest["neck"][0].z - .02)] = 1
    region[(share["Paha"] > .5)] = 2
    # The trunk, well inside the edges of a closed vest.
    armed = sum(w[:, BONES.index(f"{b}.{s}")] for b in ("upperarm", "forearm", "hand") for s in "LR")
    neck = rest["neck"][0]
    trunk = (region == 1) & (armed < .22) & (co[:, 2] < neck.z - .05) & (np.hypot(co[:, 0], co[:, 1] - neck.y - .02) > .115) | (region == 1) & (armed < .22) & (co[:, 2] < neck.z - .13)
    for i, name in enumerate(("Badan", "Dada", "Paha", "Batang")):
        o = body.copy()
        o.data = body.data.copy()
        bpy.context.scene.collection.objects.link(o)
        of_face = [(3 if all(trunk[list(p.vertices)]) else int(np.median(region[list(p.vertices)]))) == i for p in o.data.polygons]
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.delete(bm, geom=[f for f, mine in zip(bm.faces, of_face) if not mine], context="FACES")
        bm.to_mesh(o.data)
        bm.free()
        near = KDTree(len(co))
        for j, at in enumerate(co):
            near.insert(at, j)
        near.balance()
        # The parts keep the shading of the whole body, so no seam shows between them.
        o.data.normals_split_custom_set_from_vertices([tuple(normals[near.find(v.co)[1]]) for v in o.data.vertices])
        o.name = o.data.name = name
        if i:
            o.shape_key_clear()
        made[name] = o
    bpy.data.objects.remove(body)


def dress(made, rest):
    body = made["Badan"]
    linen = material("KainLinen", map=image("rough_linen_diff.jpg", .07), normal=image("rough_linen_nor_gl.jpg"))
    white = material("KainPutih", (.72, .66, .54, 1), normal=image("rough_linen_nor_gl.jpg"))
    brocade = material("KainSutra", map=image("floral_jacquard_diff.jpg", .07), normal=image("floral_jacquard_nor_gl.jpg"), rough=.55)
    batik = material("KainLereng", map=lereng(), normal=image("rough_linen_nor_gl.jpg"))
    trim = material("KainTepi", map=image("floral_jacquard_diff.jpg", .12), normal=image("floral_jacquard_nor_gl.jpg"), rough=.5)
    gold = material("Emas", GOLD, metallic=.8, rough=.32)

    shoulder, waist = rest["upperarm.L"][0].z, rest["spine"][0].z
    index = {b: i for i, b in enumerate(BONES)}

    # The hands hang beside the hips, and their pull must not reach the cloth there: a raised arm would drag it along.
    whole = joined_copy([body])
    co, w = actors.coords(whole), weights(whole)
    armed = [index[f"{b}.{s}"] for b in ("upperarm", "forearm", "hand") for s in "LR"]
    hem = (co[:, 2] < shoulder - .2) & (w[:, armed].sum(1) < .55)
    w[np.ix_(hem, armed)] = 0
    actors.assign(whole, BONES, w)

    def sleeveless(c, w):
        return (.5 - w[armed].sum()) * .12

    def above(z):
        return lambda c, w: c.z - z

    def below(z):
        return lambda c, w: z - c.z

    # Pangsi: loose trousers to the middle of the calf, held by a wound sash.
    calf = rest["shin.L"][0].z - .20
    made["Pangsi"] = garment(whole, "Pangsi", [below(waist + .01), above(calf), sleeveless], .014, .005, linen, trim, .03, soften=8,
                             flare=lambda c: .04 * np.clip((HIP_H + .05 - c.z) / .4, 0, 1) * np.clip((abs(c.x) - .07) / .06, 0, 1), drape=dict(pin=lambda c: (c.z - waist + .05) / .03, grow=.05))

    knee = rest["shin.L"][0].z
    made["Kain"] = kain(whole, rest, batik, gold, knee - .1)
    # Samping: a batik cloth to the middle of the thigh, higher on the right, over the trousers.
    samping = kain(whole, rest, batik, trim, knee + .19, slant=.07)
    made["Samping"] = merge([samping, *belt(whole, rest, brocade, trim, samping)], "Samping")
    # Cawat: a short cloth over knee breeches, with a long end in front.
    made["Cawat"] = kain(whole, rest, linen, trim, knee + .10)
    made["Cawat"].name = "Cawat"
    made["Sabuk"] = merge([made["Sabuk"], *belt(whole, rest, batik, trim, made["Cawat"])], "Sabuk")
    made["Celana"] = garment(whole, "Celana", [below(waist - .02), above(knee - .03), sleeveless], .007, .005, white, soften=8, flare=lambda c: .01 * np.clip((HIP_H - c.z) / .4, 0, 1))

    wayang.dress(sys.modules[__name__], made, rest, whole)
    lib.reduce_to([made["Celana"]], 1800)
    for slot in made["Sabuk"].material_slots:
        if slot.material.name.startswith(("66", "65", "png", "metal")):
            slot.material = gold


def belt(body, rest, look, trim, under):
    """A sash wound around the waist with two ends hanging at the left hip, over the garment under it."""
    top = rest["spine"][0].z + .035
    wound = garment(body, "Beubeur", [lambda c, w: top - c.z, lambda c, w: c.z - top + .095, lambda c, w: (.5 - sum(w[BONES.index(f"{b}.{s}")] for b in ("forearm", "hand") for s in "LR")) * .1],
                    .024, .006, look, soften=8, tile=.25, flare=lambda c: .005 * abs(np.sin((c.z - top) * 95 + c.x * 9)))
    made = [wound]
    tree = BVHTree.FromObject(under, bpy.context.evaluated_depsgraph_get())
    for x, long, tilt in ((.075, .30, .05), (.105, .24, .12)):
        verts, uv, faces = [], [], []
        for i in range(13):
            t = i / 12
            z = top - .05 - long * t
            hit = tree.ray_cast(Vector((x, -.6, z)), Vector((0, 1, 0)))[0]
            for k in range(5):
                s = k / 4 - .5
                verts.append((x + tilt * t * .5 + s * (.05 + .03 * t), (hit.y if hit else -.1) - .012 - .012 * t - .006 * np.cos(s * 12 + t * 2), z))
                uv.append((s * .3, t * long / .25))
        for i in range(12):
            for k in range(4):
                j = i * 5 + k
                faces.append((j, j + 5, j + 6, j + 1))
        o = object_from("Ujung", verts, faces, uv, look)
        o.data.materials.append(trim)
        for p in o.data.polygons:
            p.material_index = int(p.index >= 40)
        low = rest["thigh.L"][0].z

        def swing(co):
            t = float(np.clip((low + .06 - co.z) / .16, 0, .85))
            return {"hips": 1 - t, "thigh.L": t}
        bind(o, swing)
        lib.modify(o, "SOLIDIFY", thickness=.004, offset=0)
        made.append(o)
    return made


def joined_copy(objects):
    copies = []
    for o in objects:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.scene.collection.objects.link(c)
        copies.append(c)
    o = lib.join(copies, "Kepala")
    o.hide_render = True
    bpy.context.view_layer.update()
    SCRAP.append(o)
    return o


SCRAP = []


def ring(body, z, reach=.05):
    """Half width, half depth and centre of the figure at a height, arms left out."""
    co = actors.coords(body)
    near = co[(abs(co[:, 2] - z) < reach) & (abs(co[:, 0]) < .2)]
    lo, hi = np.percentile(near[:, 1], (2, 98))
    return np.percentile(abs(near[:, 0]), 98), (hi - lo) / 2, (hi + lo) / 2


def kain(body, rest, look, edge, low, slant=0):
    """The long batik cloth: wound once around the hips, its end hanging in pleats at the front; slant tilts the hem to one side."""
    top = rest["spine"][0].z
    around, rows = 72, 26
    widest = [0, 0]
    verts, uv, faces = [], [], []
    for i in range(rows):
        t = i / (rows - 1)
        z = top + (low - top) * t
        half, deep, mid = ring(body, z)
        widest = [max(widest[0], half), max(widest[1], deep)]
        for k in range(around + 1):
            a = k / around * 2 * np.pi - np.pi / 2
            front = max(0, -np.sin(a)) ** 6
            pleat = .014 * front * np.cos(a * 26) * t
            fold = 1 + .03 * t * np.sin(a * 7 + 1) + .05 * t
            x = np.cos(a) * (widest[0] + .022 + pleat) * fold
            y = mid + np.sin(a) * (widest[1] + .024 + pleat) * fold
            verts.append((x, y, z + .05 * t * (1 - front) - .03 * t - slant * t * np.cos(a)))
            uv.append((k / around * 3, t * 1.6))
    for i in range(rows - 1):
        for k in range(around):
            j = i * (around + 1) + k
            faces.append((j, j + around + 1, j + around + 2, j + 1))
    o = object_from("Kain", verts, faces, uv, look)
    hip = rest["thigh.L"][0].z

    def rule(co):
        # Cloth swings with the nearer thigh and shares the middle, so a stride pulls it taut.
        t = float(np.clip((hip + .02 - co.z) / .2, 0, 1))
        left = float(np.clip(.5 + co.x / .16, 0, 1))
        shin = float(np.clip((rest["shin.L"][0].z + .06 - co.z) / .16, 0, 1)) * .55
        out = dict(hips=1 - t * .9)
        for side, share in (("L", left), ("R", 1 - left)):
            out[f"thigh.{side}"] = t * .9 * share * (1 - shin)
            out[f"shin.{side}"] = t * .9 * share * shin
        return out
    bind(o, rule)
    fall(o, body, pin=lambda c: (c.z - top + .05) / .03, grow=.03, finer=0)
    lib.modify(o, "SOLIDIFY", thickness=.006, offset=-1, use_rim_only=True)
    armed = [BONES.index(f"{b}.{s}") for b in ("forearm", "hand") for s in "LR"]
    buckle = garment(body, "Pending", [lambda c, w: .02 - abs(c.z - top + .01), lambda c, w: (.5 - w[armed].sum()) * .1], .030, .006, edge, soften=6)
    return lib.join([o, buckle], "Kain")
