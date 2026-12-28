"""Processes one downloaded prop, building or weapon: blender -b -P props.py -- <folder of .blend> <name>"""
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import akiklib as ak
import library as lib
import weapons

# source, turn (degrees about up so the front faces -Y), size (metres), axis measured, triangle budget, parts to drop
SPECS = dict(
    Pendopo=("Joglo", 0, 18, 0, 14000, ()),
    Saung1=("Saung1", 0, 6.2, 2, 3000, ()),
    Saung2=("Saung2", 0, 6.8, 2, 3000, ()),
    Leuit=("Leuit1", 0, 3.6, 2, 9000, ()),
    Candi=("Candi", 0, 8.5, 2, 24000, ()),
    Prasasti=("Prasasti", 0, 1.5, 0, 6000, ()),
    Pedati=("Pedati", 0, 3.6, 1, 1600, ()),
    Munding=("Munding", 0, 2.6, 1, 9000, ()),
    Awi=("Awi", 0, 9, 2, 1200, ()),
    Jerami=("Jerami", 0, 4.4, 0, 9000, ("Fire", "Glass_lamp", "Metal_lamp")),
    Peti=("Peti", 0, 1.3, 0, 2736, ()),
    Pohon=("Pohon", 0, 9.5, 2, 15000, ()),
    Beringin=("Beringin", 0, 17, 2, 32000, ()),
    Pisang=("Pisang", 0, 4.2, 2, 5200, ()),
    Kendi=("Kendi", 0, .5, 2, 900, ()),
    Bakul=("Bakul", 0, .6, 0, 2600, ()),
    Bumbung=("Bumbung", 0, .62, 2, 1600, ()),
    Gapura=("Gapura", 0, 7.2, 2, 2900, ()),
    Balai=("Balai", 0, 6.4, 0, 9000, ()),
    Baruga=("Baruga", 0, 14, 1, 16000, ()),
    Lapak1=("Lapak1", -90, 4.6, 0, 6500, ()),
    Lapak2=("Lapak2", 0, 2.7, 2, 2800, ("Ground",)),
    Lapak3=("Lapak3", 0, 2.7, 2, 1300, ("Ground",)),
    Obor=("Obor", 0, 1.7, 2, 1100, ()),
    Kristal=("Kristal", 0, 1.2, 2, 2600, ()),
    Stalagmit1=("Stalagmit1", 0, 3, 2, 1600, ()),
    Stalagmit2=("Stalagmit2", 0, 3, 2, 1800, ()),
    Paron=("Paron", 0, .95, 2, 2000, ()),
    Kayu=("Kayu", 0, 4.05, 0, 3500, ()),
    Akar=("Akar", 0, 4.1, 0, 5000, ()),
    Kubo=("Kubo", 0, 6.4, 2, 984, ()),
    Bale=("Bale", 0, 7.4, 0, 9000, ("Aluminum",)),
    Panggung=("Panggung", 0, 9.4, 2, 0, ("Rope",)),
    Lawang=("Lawang", 0, 12, 2, 2130, ()),
    Arca=("Arca", 0, 2.3, 2, 15000, ()),
    Gaharu=("Gaharu", 0, 24, 2, 9000, ("AgarwoodNut", "Cap_01")),
    Saga=("Saga", 0, 13, 2, 14000, ("Plane",)),
    Parahu=("Parahu", 0, 4.4, 1, 3600, ("Paddle",)),
    Lembang=("Kotok", 0, 2.1, 2, 1400, ()),
    Teratai=("Teratai2", 0, 1.2, 0, 1100, ()),
    Sasak=("Sasak", 0, 16, 0, 9000, ()),
    Tebing1=("coastal_cliff_04", 0, 87, 0, 11000, ()),
    Tebing2=("coastal_cliff_02", 0, 41, 0, 7000, ()),
    Obelisk=("Obelisk", 0, 11, 2, 2200, ()),
    Tihang=("Stack", 0, 30, 2, 9000, ()),
    Karangan1=("coast_rocks_03", 0, 28, 1, 6000, ()),
    Karangan2=("coast_land_rocks_03", 0, 9, 0, 3000, ()),
)

# One piece of a set: source, object name, size (metres), axis measured, triangle budget, and for a joined row the span along X
PIECES = dict(
    Karang1=("Karang", "cliff_02_lp_cliff02_0", 8, 2, 5000, None),
    Karang2=("Karang", "cliff_03_lp.001_cliff_03_0", 6, 2, 1804, None),
    Karang3=("Karang", "cliff_lp_cliff_0", 7, 1, 3000, None),
    Menhir1=("Menhir", "Menhir_001_Menhir_001_0", 1.7, 2, 900, None),
    Menhir2=("Menhir", "Menhir_002_Menhir_002_0", 1.5, 2, 900, None),
    Menhir3=("Menhir", "Menhir_003_Menhir_003_0", 1.3, 2, 900, None),
    Rangrang1=("Rangrang", "DeadTree_Pack_BurntWood_0", 5.5, 2, 900, (-4, -2.05)),
    Rangrang2=("Rangrang", "DeadTree_Pack_BurntWood_0", 4, 2, 900, (-1.85, -.55)),
    Rangrang3=("Rangrang", "DeadTree_Pack_BurntWood_0", 4.4, 2, 500, (-.3, .35)),
)


# How far a decimated branch may leave its old surface, as a share of the tree's size.
STRAY = .012
# How the leaf parts are called, the share of leaves that stays, and the triangles left for the wood
FOLIAGE = dict(Pohon=("leaves", .2, 9000), Beringin=("leaves", .3, 10600), Gaharu=("leaf", .2, 3600), Saga=("ash_tree", .13, 3600))


def material_name(o):
    return o.data.materials[0].name if o.data.materials and o.data.materials[0] else ""


def reduce_wood(wood, budget):
    """Decimates branches, then removes triangles that span the air between twigs that were merged."""
    before = []
    for o in wood:
        mesh = bmesh.new()
        mesh.from_mesh(o.data)
        before.append((BVHTree.FromBMesh(mesh), max(o.dimensions)))
        mesh.free()
    lib.reduce_to(wood, budget)
    for o, (surface, size) in zip(wood, before):
        mesh = bmesh.new()
        mesh.from_mesh(o.data)
        stray = [f for f in mesh.faces if surface.find_nearest(f.calc_center_median())[3] > size * STRAY]
        print("STRAY", o.name, len(stray), "of", len(mesh.faces))
        bmesh.ops.delete(mesh, geom=stray, context="FACES")
        mesh.to_mesh(o.data)
        mesh.free()


def thin_leaves(o, keep, seed=3):
    """Keeps a share of the leaf cards and enlarges them so the crown stays full."""
    me = o.data
    n = len(me.vertices)
    label = np.arange(n)
    edges = np.empty(len(me.edges) * 2, np.int64)
    me.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    while True:
        low = np.minimum(label[a], label[b])
        before = label.copy()
        np.minimum.at(label, a, low)
        np.minimum.at(label, b, low)
        label = label[label]
        if (label == before).all():
            break
    _, card = np.unique(label, return_inverse=True)
    count = card.max() + 1
    if count < 200:
        return False
    co = np.empty(n * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    size = np.bincount(card)
    centre = np.stack([np.bincount(card, co[:, i]) for i in range(3)], 1) / size[:, None]
    co = centre[card] + (co - centre[card]) * min(2.2, keep ** -.5)
    me.vertices.foreach_set("co", co.ravel())
    drop = np.random.default_rng(seed).random(count) > keep
    group = o.vertex_groups.new(name="drop")
    group.add(np.nonzero(drop[card])[0].tolist(), 1, "REPLACE")
    lib.modify(o, "MASK", vertex_group="drop", invert_vertex_group=True)
    return True


def islands(bm):
    """Groups of connected vertices."""
    seen = set()
    for start in bm.verts:
        if start in seen:
            continue
        seen.add(start)
        group = [start]
        for v in group:
            for e in v.link_edges:
                other = e.other_vert(v)
                if other not in seen:
                    seen.add(other)
                    group.append(other)
        yield group


def trunk(wood):
    """One welded piece of wood without the twigs that leaves hide."""
    o = lib.join(wood, "Wood")
    lib.weld(o)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    twigs = []
    for group in islands(bm):
        lo, hi = (Vector(f(v.co[i] for v in group) for i in range(3)) for f in (min, max))
        if (hi - lo).length < 1.6:
            twigs += group
    bmesh.ops.delete(bm, geom=twigs, context="VERTS")
    bm.to_mesh(o.data)
    bm.free()
    return o


def beams(o):
    """Turns every sculpted log into a straight beam of the same length and thickness."""
    lib.weld(o)
    source = bmesh.new()
    source.from_mesh(o.data)
    made = bmesh.new()
    uv = made.loops.layers.uv.new("UVMap")
    for group in islands(source):
        co = np.array([v.co for v in group])
        middle = co.mean(0)
        _, _, axes = np.linalg.svd(co - middle, full_matrices=False)
        along = (co - middle) @ axes.T
        lo, hi = along.min(0), along.max(0)
        slot = group[0].link_faces[0].material_index if group[0].link_faces else 0
        corners = [made.verts.new(middle + np.array([(lo, hi)[(k >> i) & 1][i] for i in range(3)]) @ axes) for k in range(8)]
        for a, b, c, d in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            f = made.faces.new([corners[i] for i in (a, b, c, d)])
            f.material_index = slot
            sides = [(corners[i].co - Vector(middle)) for i in (a, b, c, d)]
            for loop, at in zip(f.loops, sides):
                at = np.array(at) @ axes.T
                loop[uv].uv = (at[0] / 1.5 + middle[2], (at[1] + at[2]) / 1.5 + middle[0])
    bmesh.ops.recalc_face_normals(made, faces=made.faces)
    made.to_mesh(o.data)
    source.free()
    made.free()
    return o


def rails(o):
    """Lashes rails around the legs of the watch tower, a hand's reach apart, on the three sides without the ladder."""
    rng = np.random.default_rng(8)
    west, east, south, north = -2.42, 1.16, -1.66, 1.61
    bm = bmesh.new()
    bm.from_mesh(o.data)
    slot = next(i for i, m in enumerate(o.data.materials) if m.name == "Lemn-Simplu")
    for z in np.arange(.36, 4.6, .42):
        for a, b in (((west, south), (west, north)), ((west, south), (east, south)), ((west, north), (east, north))):
            a, b = Vector((*a, z + rng.uniform(-.03, .03))), Vector((*b, z + rng.uniform(-.03, .03)))
            way = (b - a).normalized()
            across = way.cross(Vector((0, 0, 1))).normalized() * .035
            up = Vector((0, 0, .045))
            ends = [[bm.verts.new(at + across * i + up * j) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                    for at in (a - way * rng.uniform(.1, .28), b + way * rng.uniform(.1, .28))]
            faces = [ends[0][::-1], ends[1]] + [[ends[0][k], ends[0][(k + 1) % 4], ends[1][(k + 1) % 4], ends[1][k]] for k in range(4)]
            for f in faces:
                bm.faces.new(f).material_index = slot
    bm.to_mesh(o.data)
    bm.free()


def place(o, turn, size, axis):
    o.data.transform(Matrix.Rotation(math.radians(turn), 4, "Z"))
    bpy.context.view_layer.update()
    lo, hi = lib.bounds([o])
    s = size / (hi - lo)[axis]
    o.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))))
    bpy.context.view_layer.update()


def shave(o, share):
    """Cuts away the lowest share of the height: the sheet of painted sea around a scanned rock."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    level = share * max(v.co.z for v in bm.verts)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, level), plane_no=(0, 0, 1), clear_inner=True)
    bmesh.ops.translate(bm, verts=bm.verts[:], vec=(0, 0, -level))
    bm.to_mesh(o.data)
    bm.free()


def prop(folder, name):
    source, turn, size, axis, budget, drop = SPECS[name]
    parts = [lib.bake_world(o) for o in lib.load(f"{folder}/{source}.blend")]
    keep = []
    for o in parts:
        label = material_name(o) + "|" + o.name
        exact = [d for d in drop if (material_name(o).split(".")[0] == d if d[0].islower() or d == "Material" else d in label)]
        if not exact:
            keep.append(o)
    if name in FOLIAGE:
        mark, share, wood_budget = FOLIAGE[name]
        wood = [o for o in keep if mark not in (o.name + material_name(o)).lower()]
        leaves = [o for o in keep if o not in wood]
        for o in leaves:
            thin_leaves(o, share)
        if name in ("Gaharu", "Saga"):
            wood = [trunk(wood)]
            for o in leaves:
                lib.modify(o, "DECIMATE", ratio=.35, use_collapse_triangulate=True)
            keep = wood + leaves
        reduce_wood(wood, wood_budget)
        print("LEAVES", sum(map(lib.triangles, leaves)))
    elif name == "Panggung":
        keep = [lib.join(keep, name)]
    else:
        if name == "Arca":
            keep = [lib.join(keep, name)]
        lib.reduce_to(keep, budget)
    o = lib.join(keep, name)
    place(o, turn, size, axis)
    if name == "Panggung":
        rails(o)
        beams(o)
    if name == "Pendopo":
        k = size / 13
        paint(o, "Jati", "6E4526", lambda p: p.center.z < 4.6 * k)
        paint(o, "Batu", "8D8579", lambda p: p.center.z < .75 * k)
        paint(o, "Ijuk", "4A3C30", lambda p: p.center.z >= 4.6 * k or (p.center.z > 3.4 * k and p.normal.z > .2))
    if name == "Tihang":
        shave(o, .13)
    if name == "Gapura":
        open_gate(o)
    if name == "Lawang":
        sink_stairs(o)
        open_gate(o, .5)
    if name in ("Prasasti", "Awi"):
        lib.dye(o.data.materials[0], "8F887A" if name == "Prasasti" else "6B8240")
    lib.finish(o, name)
    ak.export_fbx([o], name)
    # Lamps and helpers that came with the file would get in the way of the pictures.
    for extra in [b for b in bpy.data.objects if b.type != "MESH"]:
        bpy.data.objects.remove(extra)
    return o


def piece(folder, name):
    source, part, size, axis, budget, span = PIECES[name]
    o = next(lib.bake_world(o) for o in lib.load(f"{folder}/{source}.blend") if o.name == part)
    o.name = name
    if span:
        lib.weld(o)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        others = [v for group in islands(bm) if not span[0] < sum(v.co.x for v in group) / len(group) < span[1] for v in group]
        bmesh.ops.delete(bm, geom=others, context="VERTS")
        bm.to_mesh(o.data)
        bm.free()
    lib.reduce_to([o], budget)
    place(o, 0, size, axis)
    if source == "Menhir":
        # The set has glowing runes. These stones carry none, and take the projected stone of the game.
        o.data.materials.clear()
        o.data.materials.append(bpy.data.materials.new("Cadas"))
        print("DONE", name, lib.triangles(o))
    else:
        lib.finish(o, name)
    ak.export_fbx([o], name)
    return o


def rod(folder, name):
    """The bare bamboo of a fishing rod: the butt at the origin, the tip along -Y. The reel and its rings belong to a later age."""
    o = lib.join([lib.bake_world(p) for p in lib.load(f"{folder}/{name}.blend") if p.name.startswith("Rod")], name)
    lo, hi = lib.bounds([o])
    o.data.transform(Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, lo.y, (lo.z + hi.z) / 2))))
    lib.finish(o, name)
    ak.export_fbx([o], name)
    return o


def sink_stairs(o):
    """The gate stands on a terrace with stairs. The terrace goes down to street level, and what lies below is cut off."""
    across = [p for p in o.data.polygons if abs(p.normal.z) > .9 and abs(p.center.x) < 1.5 and .2 < p.center.z < 5 and p.area > .5]
    street = max(p.center.z for p in across)
    print("STREET", street)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], plane_co=(0, 0, street - .5), plane_no=(0, 0, -1), clear_outer=True)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, -street - .06))
    bm.to_mesh(o.data)
    bm.free()


def open_gate(o, apart=1.15):
    """Takes out the stairs and moves the halves apart, so that people and carts pass on level ground."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    across = [f for f in bm.faces if min(v.co.x for v in f.verts) < -.05 and max(v.co.x for v in f.verts) > .05]
    bmesh.ops.delete(bm, geom=across, context="FACES")
    for v in bm.verts:
        v.co.x += apart if v.co.x > 0 else -apart
    bm.to_mesh(o.data)
    bm.free()


def paint(o, name, color, chosen):
    """Gives the chosen faces a flat colour."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*(c ** 2.2 for c in ak.rgb(color)), 1)
    shader.inputs["Roughness"].default_value = .8
    o.data.materials.append(m)
    slot = len(o.data.materials) - 1
    for p in o.data.polygons:
        if chosen(p):
            p.material_index = slot


def palms(folder):
    parts = sorted((lib.bake_world(o) for o in lib.load(f"{folder}/Palem.blend")), key=lambda o: o.name)
    made = []
    for i, o in enumerate(parts[:3], 1):
        o.name = f"Palem{i}"
        place(o, 0, (8, 10, 12)[i - 1], 2)
        lib.finish(o, o.name)
        ak.export_fbx([o], f"Palem{i}")
        made.append(o)
    card("KartuPalem", [made[2]], 2)
    return made[2]


def leaf_material(name, prefix):
    """Poly Haven plants keep colour and opacity in separate images; the game wants one."""
    colour, alpha = (bpy.data.images[f"{prefix}_{k}.png"] for k in ("diff", "alpha"))
    px, a = (np.empty(len(i.pixels), np.float32) for i in (colour, alpha))
    colour.pixels.foreach_get(px)
    alpha.pixels.foreach_get(a)
    px[3::4] = a[0::4]
    image = bpy.data.images.new(name, *colour.size, alpha=True)
    image.pixels.foreach_set(px)
    # Unpacked, a generated image goes black when it is resized for export.
    image.pack()
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    node = m.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    m.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    m.node_tree.links.new(node.outputs["Alpha"], shader.inputs["Alpha"])
    shader.inputs["Roughness"].default_value = .8
    return m


def clump(folder, name):
    """Semak and Pakis are waist-high thickets about 1.5 m across that hide a crouching person; Jukut is a small tuft."""
    source, prefix, pick, count, height, spread = dict(
        Semak=("Rumput", "grass_medium_01", ("tall_a", "tall_b", "tall_c"), 12, 1.3, .6),
        Jukut=("Rumput", "grass_medium_01", ("tall_a", "tall_b", "tall_c"), 11, .5, .34),
        Pakis=("Paku", "fern_02", ("fern_02_b", "fern_02_c"), 2, 1.15, .25))[name]
    kinds = [lib.bake_world(o) for o in lib.load(f"{folder}/{source}.blend") if any(k in o.name for k in pick)]
    look = leaf_material(name, prefix)
    for o in kinds:
        place(o, 0, height, 2)
        o.data.materials.clear()
        o.data.materials.append(look)
    rng = np.random.default_rng(4)
    parts = []
    for i in range(count):
        o = kinds[i % len(kinds)].copy()
        o.data = o.data.copy()
        bpy.context.scene.collection.objects.link(o)
        angle, far = rng.random() * 6.28, spread * rng.random() ** .5
        size = rng.uniform(.75, 1)
        o.data.transform(Matrix.Translation((np.cos(angle) * far, np.sin(angle) * far, 0)) @ Matrix.Rotation(rng.random() * 6.28, 4, "Z")
                         @ Matrix.Diagonal((size * .8, size * .8, size, 1)))
        parts.append(o)
    o = lib.join(parts, name)
    lib.finish(o, name)
    ak.export_fbx([o], name)
    return o


def stones(folder):
    """Three mossy boulders, each a metre across."""
    made = []
    rocks = {o.name[-6:]: lib.bake_world(o) for o in lib.load(f"{folder}/Batu.blend")}
    for i, key in enumerate(("rock01", "rock04", "rock05"), 1):
        o = rocks[key]
        lib.reduce_to([o], 900)
        o.name = f"Batu{i}"
        place(o, 0, 1, 0)
        lib.finish(o, o.name)
        ak.export_fbx([o], o.name)
        made.append(o)
    return made[0]


def hen(folder):
    """Eight frames of the walk as separate meshes; the game flips through them."""
    source = lib.load(f"{folder}/Hayam.blend")[0]
    frames = []
    for i in range(8):
        # The calm walk starts at frame 140 and repeats every 25.
        bpy.context.scene.frame_set(140 + int(i * 25 / 8), subframe=i * 25 / 8 % 1)
        posed = source.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = bpy.data.meshes.new_from_object(posed)
        mesh.transform(posed.matrix_world)
        o = bpy.data.objects.new(f"Hayam{i}", mesh)
        bpy.context.scene.collection.objects.link(o)
        frames.append(o)
    lib.finish(frames[0], "Hayam", 512)
    for o in frames[1:]:
        o.data.materials.clear()
        o.data.materials.append(frames[0].data.materials[0])
    ak.export_fbx(frames, "Hayam")
    return frames[0]


def scaffold():
    """Bamboo andang against a wall: a marked climbing route."""
    ak.make_material("Palette")
    b = ak.Builder()
    for x in (-1.5, 1.5):
        for y in (-.5, .5):
            b.box((x, y, 3.6), (.12, .12, 7.2), "bamboo")
    for z in (2.3, 4.6, 6.9):
        b.box((0, 0, z), (3.3, 1.3, .1), "woodlight")
        b.beam((-1.6, -.55, z - 2.2), (1.6, -.55, z - .1), .04, "bamboo", 5)
    o = b.build("Andang")
    ak.export_fbx([o], "Andang")
    print("DONE Andang", lib.triangles(o))
    return o


def fence():
    """Three metres of split bamboo: posts, two rails and uneven pickets."""
    rng = np.random.default_rng(6)
    ak.make_material("Palette")
    b = ak.Builder()
    for x in (-1.5, 0, 1.5):
        b.beam((x, 0, -.3), (x, 0, 1.15), .07, "bamboo", 6)
    for z in (.4, .85):
        b.beam((-1.55, .05, z), (1.55, .05, z + .02), .05, "woodlight", 6)
    for i in range(17):
        x = -1.42 + i * .178
        b.beam((x, .09, .02), (x + rng.uniform(-.03, .03), .09, rng.uniform(.92, 1.12)), .045, "bamboo" if i % 3 else "woodlight", 5)
    o = b.build("Pagar")
    ak.export_fbx([o], "Pagar")
    print("DONE Pagar", lib.triangles(o))
    return o


def card(name, objects, planes, limit=512):
    """Photographs a plant from the front and hangs the picture on crossed planes: far trees and dense grass cost a few triangles."""
    scene = bpy.context.scene
    for o in bpy.data.objects:
        o.hide_render = o not in objects
    ak.render_sheet(f"{bpy.app.tempdir}/frame.png", objects, (0, -1, 0), (64, 64), 1)
    bpy.data.objects["Sun"].hide_render = True
    lo, hi = lib.bounds(objects)
    size = hi - lo
    scene.render.film_transparent = True
    background = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs[0].default_value = (1, 1, 1, 1)
    background.inputs[1].default_value = 1
    big = max(size.x, size.z)
    scene.render.resolution_x, scene.render.resolution_y = (max(64, int(limit * v / big) // 4 * 4) for v in (size.x, size.z))
    scene.camera.data.ortho_scale = big
    scene.camera.location = ((lo.x + hi.x) / 2, lo.y - 5, (lo.z + hi.z) / 2)
    path = f"{bpy.app.tempdir}/{name}.png"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    picture = bpy.data.images.load(path)
    m = bpy.data.materials.new("Kartu")
    m.use_nodes = True
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    node = m.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = picture
    m.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    m.node_tree.links.new(node.outputs["Alpha"], shader.inputs["Alpha"])
    verts, faces, uv = [], [], []
    for i in range(planes):
        a = math.pi * i / planes
        for s, z in ((-.5, 0), (.5, 0), (.5, 1), (-.5, 1)):
            verts.append((math.cos(a) * s * size.x, math.sin(a) * s * size.x, z * size.z))
            uv.append((s + .5, z))
        faces.append(tuple(range(i * 4, i * 4 + 4)))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        layer.data[loop.index].uv = uv[loop.vertex_index]
    mesh.materials.append(m)
    o = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(o)
    lib.finish(o, name, limit)
    ak.export_fbx([o], name)
    scene.render.film_transparent = False
    return o


def unstring(mesh):
    """Drops the modelled string: the game draws one that bends with the pull."""
    bm = bmesh.new()
    bm.from_mesh(mesh)
    todo, islands = set(bm.verts), []
    while todo:
        front = [todo.pop()]
        island = set(front)
        while front:
            for e in front.pop().link_edges:
                for v in e.verts:
                    if v in todo:
                        todo.remove(v)
                        island.add(v)
                        front.append(v)
        islands.append(island)
    tall = max(max(v.co.z for v in i) - min(v.co.z for v in i) for i in islands)
    for island in islands:
        across = [max(v.co[k] for v in island) - min(v.co[k] for v in island) for k in range(3)]
        if across[2] > .7 * tall and max(across[:2]) < .1 * tall:
            bmesh.ops.delete(bm, geom=list(island), context="VERTS")
    bm.to_mesh(mesh)
    bm.free()


def archery(folder, name):
    """The bow stands upright with its belly to the archer; the arrow points along -Y with its nock at the origin."""
    part = next(o for o in lib.load(f"{folder}/{name}.blend") if name == "Panah" or o.name == "Object_41.001")
    posed = part.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = bpy.data.meshes.new_from_object(posed)
    mesh.transform(posed.matrix_world)
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    co = np.array([v.co for v in mesh.vertices])
    middle = co.mean(0)
    axis = np.linalg.svd(co - middle, full_matrices=False)[2][0]
    if name == "Busur":
        long, size = Vector((0, 0, 1)), 1.4
    else:
        # The feathers are the wide end.
        t = (co - middle) @ axis
        wide = np.linalg.norm(co - middle - t[:, None] * axis, axis=1)
        axis = axis * (1 if wide[t < 0].max() > wide[t > 0].max() else -1)
        long, size = Vector((0, -1, 0)), .8
    mesh.transform(Vector(axis).rotation_difference(long).to_matrix().to_4x4() @ Matrix.Translation(-Vector(middle)))
    co = np.array([v.co for v in mesh.vertices])
    lo, hi = co.min(0), co.max(0)
    if name == "Busur":
        unstring(mesh)
        co = np.array([v.co for v in mesh.vertices])

        # Tips bend toward the archer, who stands at +Y.
        tips = co[abs(co[:, 2]) > .47 * (hi[2] - lo[2])].mean(0)[:2]
        grip = co[np.argsort(abs(co[:, 2] - (lo[2] + hi[2]) / 2))[:24]]
        grip = grip[np.argmax(np.linalg.norm(grip[:, :2] - tips, axis=1)), :2]
        bend = np.arctan2(*(tips - grip)[::-1])
        mesh.transform(Matrix.Scale(size / (hi[2] - lo[2]), 4) @ Matrix.Rotation(np.pi / 2 - bend, 4, "Z") @ Matrix.Translation((-grip[0], -grip[1], -(lo[2] + hi[2]) / 2)))
    else:
        mesh.transform(Matrix.Scale(size / (hi[1] - lo[1]), 4) @ Matrix.Translation((-(lo[0] + hi[0]) / 2, -hi[1], -(lo[2] + hi[2]) / 2)))
    lib.finish(o, name)
    ak.export_fbx([o], name)
    print("SPAN", name, [[round(v, 3) for v in b] for b in lib.bounds([o])])
    return o


def weapon(folder, name):
    """Aligns a real weapon to the grip convention (blade along -Y, edge plane YZ) and sets its stone."""
    parts = {material_name(o).removesuffix(".001") if name != "Cincin" else material_name(o): lib.bake_world(o)
             for o in lib.load(f"{folder}/{name}.blend")}
    for g in ("GemHijau", "GemMerah", "GemKalimaya", "GemPancawarna"):
        ak.make_material(g)
    stones = ak.Builder()
    flip = Matrix.Rotation(math.radians(90), 4, "Y") @ Matrix.Rotation(math.radians(180), 4, "X")
    if name == "Kujang":
        keep = [parts[k] for k in ("mata_pisau", "gagang", "singa")]
        grip, scale = parts["gagang"], .95
        replace(parts["mata_pisau"], "GemHijau")
        turn = flip
    elif name == "Golok":
        keep = list(parts.values())
        grip, scale = parts["gagang"], 1.05
        replace(parts["tajam_atas"], "GemMerah")
        turn = flip @ Matrix.Rotation(math.radians(56), 4, "Z")
    elif name == "Cincin":
        keep = list(parts.values())
        grip = parts["Material.001"]
        replace(parts["Material.002"], "GemKalimaya")
        scale, turn = .8, Matrix.Rotation(math.radians(90), 4, "X")
        weapons.blade(stones, [(.06, -.02), (.20, -.03), (.46, .0), (.20, .03), (.06, .02)], "GemKalimaya", .014)
    else:
        keep = list(parts.values())
        grip = max(keep, key=lib.triangles)
        scale, turn = .95, Matrix.Rotation(math.radians(90), 4, "X")
        for s in (-1, 1):
            for i, look in enumerate(("GemPancawarna", "GemHijau", "GemMerah", "GemKalimaya", "GemPancawarna")):
                y = s * (.54 + i * .07)
                stones.beam((0, y, 0), (0, y + s * .052, 0), .034 + .004 * (i % 2), look, 6)
            weapons.blade(stones, [(-s * .89, -.02), (-s * .98, -.035), (-s * 1.10, 0), (-s * .98, .035), (-s * .89, .02)][::s], "GemPancawarna")
    lib.reduce_to(keep, 6000)
    for o in keep:
        o.data.transform(turn)
    bpy.context.view_layer.update()
    lo, hi = lib.bounds([grip])
    centre = (lo + hi) / 2
    if name == "Cincin":
        centre = Vector((centre.x, hi.y - .05, centre.z))
    for o in keep:
        o.data.transform(Matrix.Scale(scale, 4) @ Matrix.Translation(-centre))
    if stones.verts:
        keep.append(stones.build("stones"))
    o = lib.join(keep, name)
    lib.finish(o, name)
    ak.export_fbx([o], name)
    lo, hi = lib.bounds([o])
    print("SPAN", name, [round(v, 2) for v in lo], [round(v, 2) for v in hi])
    return o


def replace(o, gem_name):
    o.data.materials.clear()
    o.data.materials.append(bpy.data.materials[gem_name])


if __name__ == "__main__":
    folder, name, sheet = sys.argv[-3:]
    if name in ("Kujang", "Golok", "Cincin", "Toya"):
        made = weapon(folder, name)
    elif name == "Palem":
        made = palms(folder)
    elif name == "Batu":
        made = stones(folder)
    elif name == "Hayam":
        made = hen(folder)
    elif name == "Pagar":
        made = fence()
    elif name == "Andang":
        made = scaffold()
    elif name in ("Semak", "Jukut", "Pakis"):
        made = clump(folder, name)
        if name == "Jukut":
            card("KartuJukut", [made], 3)
    elif name in ("Busur", "Panah"):
        made = archery(folder, name)
    elif name == "Joran":
        made = rod(folder, name)
    elif name in PIECES:
        made = piece(folder, name)
    else:
        made = prop(folder, name)
        if name in ("Pohon", "Beringin", "Awi", "Pisang", "Gaharu", "Saga", "Lembang"):
            card("Kartu" + name, [made], 2, 1024 if name in ("Beringin", "Saga", "Gaharu") else 512)
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o)
        else:
            o.hide_render = o is not made
    direction = (1, -.25, .25) if name in ("Kujang", "Golok", "Cincin", "Toya", "Busur", "Panah") else (.8, -1.4, .6)
    ak.render_sheet(f"{sheet}/P_{name}.png", [made], direction, (420, 420))
