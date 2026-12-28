"""Mesh, material and export helpers shared by the Akik Bandung asset scripts.

Blender axes: Z up, models face -Y, the character's left hand is +X.
Every opaque face samples one swatch of a shared palette texture, so Unity
draws the whole city with a single material.
"""
import math
import os
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "Assets", "Game")
MODELS = os.path.join(ASSETS, "Models")

PALETTE = {
    "cream": "E9D8B4", "plaster": "D9C096", "white": "F3EBDA", "stone": "A89A84",
    "darkstone": "6E6660", "paving": "B7A183", "asphalt": "5A5560", "terracotta": "B5563A",
    "roofdark": "7E3B30", "wood": "7A5236", "woodlight": "B08355", "bamboo": "C9A860",
    "leaf": "5F7F43", "leafdark": "3F5E3E", "leaflight": "8FA651", "straw": "D9B45A",
    "indigo": "2B2F4A", "ink": "1B1D2C", "maroon": "7C2436", "gold": "D79A35",
    "skin": "B97B54", "skindark": "94603F", "hair": "221B1E", "beard": "D8D2C6",
    "teal": "3E7F7C", "mint": "9FC2A6", "peach": "E0A27C", "sky": "7FA3B5",
    "glass": "33415A", "iron": "3A3B45", "fog": "4A4370", "fogdark": "2C2748",
    "foglight": "7E76A8", "bone": "D9D3C0", "red": "B23A33", "angkot": "3F8F5A",
    "batik": "8C4B2B", "yellow": "E3B23C", "mountain": "5D6B86", "mountainlight": "8290A3",
}
# Non-palette material slots; Unity remaps each by name.
SPECIAL = {
    "GemHijau": "2FBF71", "GemMerah": "E2442F", "GemKalimaya": "9FD8F2",
    "GemPancawarna": "E59A2F", "GemKabut": "8A5CF0", "GlowWarm": "FFC46B", "GlowEye": "C9F5EE",
}
NAMES = list(PALETTE)
GRID = 8


def rgb(hexcode):
    return tuple(int(hexcode[i:i + 2], 16) / 255 for i in (0, 2, 4))


def swatch_uv(name):
    i = NAMES.index(name)
    return ((i % GRID + .5) / GRID, (i // GRID + .5) / GRID)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in ["Palette", *SPECIAL]:
        make_material(name)


def palette_image():
    size = 64
    image = bpy.data.images.new("AkikPalette", size, size)
    cell = size // GRID
    pixels = []
    for y in range(size):
        for x in range(size):
            i = (y // cell) * GRID + x // cell
            pixels += [*rgb(PALETTE[NAMES[i]] if i < len(NAMES) else "FF00FF"), 1]
    image.pixels = pixels
    path = os.path.join(ASSETS, "Textures", "AkikPalette.png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    return image


def make_material(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    if name == "Palette":
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = palette_image()
        tex.interpolation = "Closest"
        mat.node_tree.links.new(tex.outputs[0], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = .85
    else:
        color = (*[c ** 2.2 for c in rgb(SPECIAL[name])], 1)
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Emission Color"].default_value = color
        bsdf.inputs["Emission Strength"].default_value = .6
        bsdf.inputs["Roughness"].default_value = .1
    return mat


class Builder:
    """Collects flat-shaded primitives, then bakes them into one mesh object."""

    def __init__(self):
        self.verts, self.faces, self.looks, self.weights = [], [], [], []
        self.matrix = Matrix()
        self.bone = None

    def at(self, x=0, y=0, z=0, yaw=0, pitch=0, roll=0, scale=1):
        """Sets the transform (degrees) applied to the primitives that follow."""
        r = math.radians
        self.matrix = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(r(yaw), 4, "Z")
                       @ Matrix.Rotation(r(pitch), 4, "X") @ Matrix.Rotation(r(roll), 4, "Y")
                       @ Matrix.Scale(scale, 4))
        return self

    def add(self, verts, faces, look, weight=None):
        base = len(self.verts)
        for v in verts:
            v = Vector(v)
            self.verts.append(self.matrix @ v)
            w = weight(v) if callable(weight) else weight or self.bone
            self.weights.append({w: 1.0} if isinstance(w, str) else w)
        for i, f in enumerate(faces):
            self.faces.append([base + j for j in f])
            self.looks.append(look[i] if isinstance(look, list) else look)

    def box(self, c, s, look, taper=1.0, tapery=None):
        x, y, z = c
        a, b, h = s[0] / 2, s[1] / 2, s[2] / 2
        tx, ty = taper, taper if tapery is None else tapery
        v = [(x - a, y - b, z - h), (x + a, y - b, z - h), (x + a, y + b, z - h), (x - a, y + b, z - h),
             (x - a * tx, y - b * ty, z + h), (x + a * tx, y - b * ty, z + h),
             (x + a * tx, y + b * ty, z + h), (x - a * tx, y + b * ty, z + h)]
        self.add(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], look)

    def loft(self, rings, look, n=8, caps=True, phase=.5):
        """Rings are (x, y, z, rx, ry[, bone]); look may list one colour per segment."""
        verts, weights = [], []
        for ring in rings:
            x, y, z, rx, ry = ring[:5]
            for i in range(n):
                a = 2 * math.pi * (i + phase) / n
                verts.append((x + rx * math.cos(a), y + ry * math.sin(a), z))
                weights.append(ring[5] if len(ring) > 5 else self.bone)
        faces, looks = [], []
        for s in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append((s * n + i, s * n + j, (s + 1) * n + j, (s + 1) * n + i))
                looks.append(look[s] if isinstance(look, list) else look)
        if caps:
            top = (len(rings) - 1) * n
            faces += [tuple(reversed(range(n))), tuple(range(top, top + n))]
            looks += [looks[0], looks[-1]]
        if rings[0][2] > rings[-1][2]:
            faces = [tuple(reversed(f)) for f in faces]
        self._add_weighted(verts, faces, looks, weights)

    def shell(self, rings, a0, a1, look, n=8, thick=.012):
        """Open cloth surface sweeping angles a0..a1 (degrees, 270 is the front)."""
        verts, weights, m = [], [], n + 1
        for inner in (0, thick):
            for ring in rings:
                x, y, z, rx, ry = ring[:5]
                for i in range(m):
                    a = math.radians(a0 + (a1 - a0) * i / n)
                    verts.append((x + (rx - inner) * math.cos(a), y + (ry - inner) * math.sin(a), z))
                    weights.append(ring[5] if len(ring) > 5 else self.bone)
        faces, looks, off = [], [], len(rings) * m
        down = rings[0][2] > rings[-1][2]
        for s in range(len(rings) - 1):
            c = look[s] if isinstance(look, list) else look
            for i in range(n):
                f = (s * m + i, s * m + i + 1, (s + 1) * m + i + 1, (s + 1) * m + i)
                outer, inside = (tuple(reversed(f)), f) if down else (f, tuple(reversed(f)))
                faces += [outer, tuple(off + k for k in inside)]
                looks += [c, c]
        self._add_weighted(verts, faces, looks, weights)

    def _add_weighted(self, verts, faces, looks, weights):
        base = len(self.verts)
        self.add(verts, faces, looks, self.bone or "root")
        for i, w in enumerate(weights):
            w = w(Vector(verts[i])) if callable(w) else w
            self.weights[base + i] = {w: 1.0} if isinstance(w, str) else w

    def cyl(self, c, r, h, look, n=8, top=None):
        x, y, z = c
        t = r if top is None else top
        self.loft([(x, y, z, r, r), (x, y, z + h, t, t)], look, n)

    def ball(self, c, r, look, n=8, squash=1.0):
        x, y, z = c
        k = [(-.95, .3), (-.6, .8), (0, 1), (.6, .8), (.95, .3)]
        self.loft([(x, y, z + r * squash * h, r * w, r * w) for h, w in k], look, n)

    def gable(self, c, s, look, side, over=.4):
        """Gable roof with its ridge along X; c is the centre of the eaves."""
        x, y, z = c
        a, b, h = s[0] / 2, s[1] / 2, s[2]
        self.add([(x - a, y - b, z), (x + a, y - b, z), (x + a, y + b, z), (x - a, y + b, z),
                  (x - a, y, z + h), (x + a, y, z + h)],
                 [(1, 2, 5), (3, 0, 4), (3, 2, 1, 0)], side)
        t, e = .16, over
        drop = h * e / b
        for sy in (-1, 1):
            p = [(x - a - e, y + sy * (b + e), z - drop), (x + a + e, y + sy * (b + e), z - drop),
                 (x + a + e, y, z + h), (x - a - e, y, z + h)]
            q = [(u, v, w + t) for u, v, w in p]
            f = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
            self.add(p + q, f if sy < 0 else [tuple(reversed(k)) for k in f], look)

    def hip(self, c, s, look, ridge=.5, over=.5):
        x, y, z = c
        a, b, h = s[0] / 2 + over, s[1] / 2 + over, s[2]
        r = max(0, s[0] / 2 * ridge)
        v = [(x - a, y - b, z), (x + a, y - b, z), (x + a, y + b, z), (x - a, y + b, z),
             (x - r, y, z + h), (x + r, y, z + h)]
        self.add(v, [(0, 1, 5, 4), (1, 2, 5), (2, 3, 4, 5), (3, 0, 4), (3, 2, 1, 0)], look)

    def prism(self, outline, y0, y1, look):
        """Extrudes an XZ outline (counter-clockwise from the front) between y0 and y1."""
        n = len(outline)
        v = [(x, y0, z) for x, z in outline] + [(x, y1, z) for x, z in outline]
        f = [tuple(range(n)), tuple(reversed(range(n, 2 * n)))]
        f += [((i + 1) % n, i, n + i, n + (i + 1) % n) for i in range(n)]
        self.add(v, f, look)

    def beam(self, a, b, r, look, n=5):
        a, b = Vector(a), Vector(b)
        rot = (b - a).to_track_quat("Z", "Y")
        ring = [Vector((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), 0)) for i in range(n)]
        v = [a + rot @ p for p in ring] + [b + rot @ p for p in ring]
        f = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        f += [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
        self.add(v, f, look)

    def build(self, name, armature=None):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        slots = []
        for look in self.looks:
            slot = look if look in SPECIAL else "Palette"
            if slot not in slots:
                slots.append(slot)
        for s in slots:
            mesh.materials.append(bpy.data.materials[s])
        uv = mesh.uv_layers.new(name="UVMap")
        for poly, look in zip(mesh.polygons, self.looks):
            special = look in SPECIAL
            poly.material_index = slots.index(look if special else "Palette")
            coord = (.5, .5) if special else swatch_uv(look)
            for li in poly.loop_indices:
                uv.data[li].uv = coord
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        if armature:
            groups = {}
            for i, w in enumerate(self.weights):
                for bone, amount in w.items():
                    if bone not in groups:
                        groups[bone] = obj.vertex_groups.new(name=bone)
                    groups[bone].add([i], amount, "REPLACE")
            obj.parent = armature
            obj.modifiers.new("Armature", "ARMATURE").object = armature
        return obj


def export_fbx(objects, filename, anim=False):
    os.makedirs(MODELS, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(MODELS, filename + ".fbx"), use_selection=True,
        apply_scale_options="FBX_SCALE_ALL", object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
        bake_anim=anim, bake_anim_use_all_actions=anim, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)


def render_sheet(path, objects, direction=(1, -2, .8), size=(1200, 700), margin=1.15):
    """Renders the objects with Eevee from one direction, framed to fit."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.film_transparent = False
    if not scene.world:
        scene.world = bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    background = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs[0].default_value = (.45, .5, .62, 1)
    scene.view_settings.view_transform = "Standard"
    if "Sun" not in bpy.data.objects:
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        sun.data.energy = 3
        sun.rotation_euler = (math.radians(50), 0, math.radians(35))
        scene.collection.objects.link(sun)
        cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
        cam.data.type = "ORTHO"
        cam.data.clip_end = 5000
        scene.collection.objects.link(cam)
        scene.camera = cam
    cam = scene.camera
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objects for c in o.bound_box]
    d = Vector(direction).normalized()
    cam.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    inv = cam.rotation_euler.to_matrix().inverted()
    local = [inv @ p for p in pts]
    lo = Vector([min(p[i] for p in local) for i in range(3)])
    hi = Vector([max(p[i] for p in local) for i in range(3)])
    mid = cam.rotation_euler.to_matrix() @ ((lo + hi) / 2)
    cam.location = mid + d * ((hi.z - lo.z) / 2 + 50)
    aspect = size[0] / size[1]
    cam.data.ortho_scale = max(hi.x - lo.x, (hi.y - lo.y) * aspect) * margin
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
