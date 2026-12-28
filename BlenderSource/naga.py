"""The serpent of the southern sea: blender -b -P naga.py -- <folder of .blend> <folder for the picture>

Head and scales come from a carved dragon in the library. The body is one ring of scales; the game strings
many of them along the path the head has flown. Both pieces look along -Y and the ring is one metre long.
"""
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
import akiklib as ak
import library as lib

folder, out = sys.argv[sys.argv.index("--") + 1:]
parts = [lib.bake_world(o) for o in lib.load(f"{folder}/Lunapark.blend")]


def named(start):
    return next(o for o in parts if o.name.startswith(start))


def of(material):
    return [o for o in parts if o.data.materials and o.data.materials[0].name == material]


def points(o):
    co = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


head, tongue, ears, body = (named(n) for n in ("head_low", "tongue_low", "ears_low", "body_low"))
middle = points(head).mean(0)

# The ears give the way across the head, the tongue the way ahead. The ears themselves stay behind.
ear = points(ears)
line = np.linalg.svd(ear - ear.mean(0), full_matrices=False)[2]
sides = [ear[(ear - ear.mean(0)) @ axis > 0].mean(0) - ear[(ear - ear.mean(0)) @ axis < 0].mean(0) for axis in line]
ahead = Vector(points(tongue).mean(0) - ear.mean(0))
across = Vector(min(sides, key=lambda s: abs(Vector(s).normalized().dot(ahead.normalized())))).normalized()
ahead = (ahead - across * ahead.dot(across)).normalized()
up = across.cross(ahead)
if up.z < 0:
    across, up = -across, -up
frame = Matrix((across, -ahead, up)).to_4x4() @ Matrix.Translation(-Vector(middle))


def scale_shape(o):
    """One scale lying flat: tip along +Y, back along +Z, one metre long, its root at the origin."""
    p = points(o)
    c = p.mean(0)
    axes = np.linalg.svd(p - c, full_matrices=False)[2]
    q = (p - c) @ axes.T
    length = np.ptp(q[:, 0])
    front, back = q[q[:, 0] > length * .3], q[q[:, 0] < -length * .3]
    if np.ptp(front[:, 1]) > np.ptp(back[:, 1]):
        q[:, 0] *= -1
        q[:, 1] *= -1
    skin = points(body)
    root = skin[np.argmin(((skin - c) ** 2).sum(1))]
    if (c - root) @ axes[2] < 0:
        q[:, 2] *= -1
        q[:, 1] *= -1
    q = np.stack([q[:, 1], q[:, 0] - q[:, 0].min(), q[:, 2]], -1) / length
    made = o.copy()
    made.data = o.data.copy()
    made.data.vertices.foreach_set("co", q.ravel())
    if np.linalg.det(np.linalg.lstsq(p - c, q - q.mean(0), rcond=None)[0]) < 0:
        made.data.flip_normals()
    bpy.context.scene.collection.objects.link(made)
    return made


def copies(shape, places, name):
    made = []
    for place in places:
        o = shape.copy()
        o.data = shape.data.copy()
        o.data.transform(place)
        made.append(bpy.context.scene.collection.objects.link(o) or o)
    return lib.join(made, name)


near = [o for o in of("M_fur01") if np.linalg.norm(points(o).mean(0) - middle) < .5]
shape = scale_shape(max(of("M_fur01"), key=lambda o: max(o.dimensions)))
lib.modify(shape, "DECIMATE", ratio=70 / lib.triangles(shape), use_collapse_triangulate=True)
plate = scale_shape(max(of("M_fur02"), key=lambda o: max(o.dimensions)))
lib.modify(plate, "DECIMATE", ratio=min(1, 90 / lib.triangles(plate)), use_collapse_triangulate=True)


def around(angle, along, wide, long, thick, lift=.40, lean=.16):
    """A scale on the ring: angle from the crest, the tip towards the tail."""
    return (Matrix.Rotation(angle, 4, "Y") @ Matrix.Translation((0, along, lift)) @ Matrix.Rotation(lean, 4, "X")
            @ Matrix.Diagonal((wide, long, thick, 1)))


ROWS, COUNT = 3, 9
rows = [around(math.radians(-112 + 224 * (k + .5 * (r % 2)) / (COUNT - 1)), r / ROWS - .5, .56, .62, .9) for r in range(ROWS) for k in range(COUNT - r % 2)]
belly = [around(math.pi, r / 2 - .5, 1.5, .78, .5, .36, .08) for r in range(2)]
crest = [Matrix.Translation((0, -.3, .40)) @ Matrix.Rotation(math.radians(42), 4, "X") @ Matrix.Rotation(math.pi / 2, 4, "Y") @ Matrix.Diagonal((.55, .75, .8, 1))]
ring = lib.join([copies(shape, rows, "Sisik"), copies(plate, belly + crest, "Perut")], "Ruas")
core = bmesh.new()
bmesh.ops.create_cone(core, segments=12, radius1=.40, radius2=.40, depth=1.3, matrix=Matrix.Rotation(math.pi / 2, 4, "X"))
sheet = core.loops.layers.uv.new("UVMap")
for face in core.faces:
    for loop in face.loops:
        loop[sheet].uv = (.5, .5)
tube = bpy.data.objects.new("Inti", bpy.data.meshes.new("Inti"))
core.to_mesh(tube.data)
bpy.context.scene.collection.objects.link(tube)
tube.data.materials.append(plate.data.materials[0])
ring = lib.join([ring, tube], "Ruas")

lib.reduce_to([head], 9000)
near = [o for o in near if (frame @ Vector(points(o).mean(0))).y > -.05]
for o in near:
    lib.modify(o, "DECIMATE", ratio=.5, use_collapse_triangulate=True)
face = lib.join([head, tongue] + near, "Kepala")
face.data.transform(frame)
size = .5 / max(abs(v.co.x) for v in face.data.vertices)
face.data.transform(Matrix.Scale(size, 4))
# Seven gold points stand around the brow like the crown of a wayang serpent.
top = max(v.co.z for v in face.data.vertices)
points_ = [Matrix.Translation((.34 * math.sin(a), .30 - .22 * math.cos(a), top * .80 - .1 * abs(math.sin(a)))) @ Matrix.Rotation(-a * .55, 4, "Y") @ Matrix.Rotation(math.radians(62), 4, "X")
           @ Matrix.Diagonal((.42, .85 - .3 * abs(math.sin(a)), .8, 1)) for a in np.radians(np.linspace(-80, 80, 7))]
mahkota = copies(plate, points_, "Makuta")
gold = bpy.data.materials.new("Makuta")
gold.use_nodes = True
shader = next(n for n in gold.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
shader.inputs["Base Color"].default_value = (.62, .33, .07, 1)
shader.inputs["Metallic"].default_value, shader.inputs["Roughness"].default_value = .8, .32
mahkota.data.materials.clear()
mahkota.data.materials.append(gold)
face = lib.join([face, mahkota], "Kepala")

for o in [b for b in bpy.data.objects if b not in (face, ring)]:
    bpy.data.objects.remove(o)
for o, name in ((face, "NagaKepala"), (ring, "NagaRuas")):
    o.name = o.data.name = name
    lib.finish(o, name)
    ak.export_fbx([o], name)
string = [face]
for k in range(5):
    o = ring.copy()
    o.location = (0, .75 + k, -.02 * k * k)
    bpy.context.scene.collection.objects.link(o)
    string.append(o)
ring.hide_render = True
for tag, way in (("a", (1, -.9, .5)), ("b", (0, -1, .15)), ("c", (1, 0, 0))):
    ak.render_sheet(f"{out}/naga_{tag}.png", string, way, (900, 700), 1.1)
