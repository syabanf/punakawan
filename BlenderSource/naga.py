"""The serpent of the southern sea: blender -b -P naga.py -- <folder of .blend> <folder for the picture>

Head and body come from a dragon in the library that lies stretched along Y. The body piece is one slice of
its trunk; the game strings many of them along the path the head has flown. Both pieces look along -Y and
the slice stands for one metre.
"""
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Matrix, Vector, kdtree
import akiklib as ak
import library as lib

folder, out = sys.argv[sys.argv.index("--") + 1:]
parts = {o.data.materials[0].name.split(".")[0]: lib.bake_world(o) for o in lib.load(f"{folder}/Timur.blend")}

# Places on the library model, in its own metres.
NECK, MIDDLE, HINGE = -3.95, Vector((0, -4.42, .93)), Vector((0, -4.44, .90))
TRUNK, SLICE, AXIS = -1.0, .47, .90
GAPE = math.radians(24)


def points(o):
    co = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def cut(o, y, keep_front):
    """Drops everything on one side of a plane across the body."""
    with bpy.context.temp_override(object=o, active_object=o):
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.bisect(plane_co=(0, y, 0), plane_no=(0, 1, 0), clear_outer=keep_front, clear_inner=not keep_front)
        bpy.ops.object.mode_set(mode="OBJECT")


def copy(o):
    made = o.copy()
    made.data = o.data.copy()
    bpy.context.scene.collection.objects.link(made)
    return made


def tree(o):
    p = points(o)
    t = kdtree.KDTree(len(p))
    for i, co in enumerate(p):
        t.insert(co, i)
    t.balance()
    return t


def finish_as(name, metallic, roughness, colour=None):
    """The game reads plain numbers, so the metal and roughness pictures give way to one value each."""
    m = parts[name].data.materials[0]
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    values = {"Metallic": metallic, "Roughness": roughness} | ({"Base Color": (*colour, 1)} if colour else {})
    for key, value in values.items():
        for link in list(shader.inputs[key].links):
            m.node_tree.links.remove(link)
        shader.inputs[key].default_value = value


for name in ("Skin", "Ears", "Orbit"):
    finish_as(name, .15, .42)
for name in ("Mane", "Horns", "BackSpikes"):
    finish_as(name, .55, .38)
finish_as("Iris", 0, .3, (1, .32, .02))
finish_as("EyeWhite", 0, .3)
finish_as("Pupil", 0, .2)

trunk = [copy(parts[n]) for n in ("Skin", "BackSpikes")]
for o in trunk:
    cut(o, TRUNK - SLICE * .62, False)
    cut(o, TRUNK + SLICE * .62, True)
    o.data.materials[0] = o.data.materials[0].copy()

skin, spikes, mane = parts["Skin"], parts["BackSpikes"], parts["Mane"]
for o in (skin, spikes):
    cut(o, NECK, True)

# The jaw drops around its hinge. Skin and beard follow whichever lip they are closer to.
lower, upper = tree(parts["MouthLower"]), tree(parts["MouthUpper"])
for name in ("MouthLower", "TeethLower", "Tongue", "Skin", "Mane"):
    o = parts[name]
    for v in o.data.vertices:
        weight = min(1, max(0, (HINGE.y - v.co.y) / .16))
        if name in ("Skin", "Mane"):
            weight *= min(1, max(0, .5 + (upper.find(v.co)[2] - lower.find(v.co)[2]) / .012)) if v.co.z < .93 else 0
        v.co = HINGE + Matrix.Rotation(GAPE * weight, 3, "X") @ (v.co - HINGE)

# Round pupils become the upright slits of a snake.
pupils = points(parts["Pupil"])
for side in (-1, 1):
    eye = pupils[pupils[:, 0] * side > 0].mean(0)
    for v in parts["Pupil"].data.vertices:
        if v.co.x * side > 0:
            v.co.x = eye[0] + (v.co.x - eye[0]) * .32

head = [parts[n] for n in ("Skin", "Mane", "Horns", "BackSpikes", "Ears", "Orbit", "MouthLower", "MouthUpper", "Tongue",
                           "TeethLower", "TeethUpper", "EyeWhite", "Iris", "Pupil")]
lib.reduce_to(head, 20000)
face = lib.join(head, "Kepala")
size = .5 / max(abs(v.co.x) for v in face.data.vertices)
face.data.transform(Matrix.Scale(size, 4) @ Matrix.Translation(-MIDDLE))

lib.reduce_to(trunk, 1100)
ring = lib.join(trunk, "Ruas")
wide = max(abs(v.co.x) for v in ring.data.vertices)
ring.data.transform(Matrix.Diagonal((.45 / wide, 1 / SLICE, 2.9, 1)) @ Matrix.Translation((0, -TRUNK, -AXIS)))
for v in ring.data.vertices:
    # The front edge tucks in under the slice ahead of it, so a bend shows no gap.
    tuck = 1 - .12 * min(1, max(0, (-.38 - v.co.y) / .24))
    v.co.x *= tuck
    v.co.z *= tuck

for o in [b for b in bpy.data.objects if b not in (face, ring)]:
    bpy.data.objects.remove(o)
for o, name in ((face, "NagaKepala"), (ring, "NagaRuas")):
    o.name = o.data.name = name
    lib.finish(o, name)
    ak.export_fbx([o], name)

# The picture strings the pieces together with the sizes that Naga.cs gives them.
face.scale = (1.55,) * 3
string = [face]
for k in range(6):
    o = copy(ring)
    grown = .72 + .28 * min(1, k / 5)
    o.location, o.scale = (0, 1.1 + .88 * k, -.02 * k * k), (grown,) * 3
    string.append(o)
ring.hide_render = True
for tag, way in (("a", (1, -.9, .5)), ("b", (0, -1, .15)), ("c", (1, 0, 0))):
    ak.render_sheet(f"{out}/naga_{tag}.png", string, way, (1100, 700), 1.1)
