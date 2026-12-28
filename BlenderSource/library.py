"""Shared helpers for turning downloaded library models into game assets.

Every asset ends up as Models/<name>.fbx plus Editor/Materials/<name>.json, which
tells the Unity importer how to build each material.
"""
import json
import os
import re
import sys
import bmesh
import bpy
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import akiklib as ak

GAME = os.path.join(ak.HERE, "..", "Assets", "Game")
TEXTURES = os.path.join(GAME, "Textures", "Library")
MANIFESTS = os.path.join(GAME, "Editor", "Materials")


def load(path, fresh=True):
    """The meshes of a library file, in a new scene unless told to add them to this one."""
    if fresh:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(path) as (src, dst):
        dst.objects = src.objects
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    return [o for o in dst.objects if o.type == "MESH" and "Icosphere" not in o.name and len(o.data.polygons)]


def bounds(objects):
    pts = [o.matrix_world @ Vector(c) for o in objects for c in o.bound_box]
    return (Vector(min(p[i] for p in pts) for i in range(3)), Vector(max(p[i] for p in pts) for i in range(3)))


def bake_world(o):
    """Gives the object its own mesh with the world transform and no parent."""
    mesh = o.data.copy()
    mesh.transform(o.matrix_world)
    if o.matrix_world.determinant() < 0:
        mesh.flip_normals()
    clone = bpy.data.objects.new(o.name, mesh)
    clone.shape_key_clear()
    bpy.context.scene.collection.objects.link(clone)
    for g in o.vertex_groups:
        clone.vertex_groups.new(name=g.name)
    return clone


def modify(o, kind, **settings):
    m = o.modifiers.new("m", kind)
    for k, v in settings.items():
        setattr(m, k, v)
    bpy.context.view_layer.objects.active = o
    with bpy.context.temp_override(object=o, active_object=o):
        bpy.ops.object.modifier_apply(modifier=m.name)


def triangles(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def weld(o):
    """Closes seams between split vertices, which would otherwise open into cracks when decimated."""
    # Dense sculpts have open cracks wider than a rounding error.
    lo, hi = bounds([o])
    gap = max(hi - lo) * (3e-4 if len(o.data.polygons) > 500000 else 1e-6)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=gap)
    bm.to_mesh(o.data)
    bm.free()


def reduce_to(objects, budget):
    """Shares a triangle budget between objects, leaving the already light ones alone."""
    total = sum(map(triangles, objects))
    if total <= budget:
        return
    light = [o for o in objects if triangles(o) < 300]
    heavy = [o for o in objects if o not in light]
    ratio = max(.01, (budget - sum(map(triangles, light))) / max(1, sum(map(triangles, heavy))))
    for o in heavy:
        weld(o)
        modify(o, "DECIMATE", ratio=ratio, use_collapse_triangulate=True)


def join(objects, name):
    keep = [o for o in objects if len(o.data.polygons)]
    for o in keep:
        if o.data.uv_layers:
            o.data.uv_layers[0].name = "UVMap"
            for extra in list(o.data.uv_layers)[1:]:
                o.data.uv_layers.remove(extra)
    with bpy.context.temp_override(active_object=keep[0], object=keep[0], selected_objects=keep, selected_editable_objects=keep):
        bpy.ops.object.join()
    keep[0].name = keep[0].data.name = name
    return keep[0]


def look_key(m):
    """Materials that share a texture and colour count as one."""
    shader = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m and m.node_tree else None
    if not shader or m.name.startswith(("Gem", "Glow", "Palette")):
        return m.name if m else "Blank"
    base, alpha = shader.inputs["Base Color"], shader.inputs["Alpha"]
    node = upstream(base, "TEX_IMAGE")
    return (node.image.name if node and node.image else tuple(round(v, 2) for v in base.default_value),
            bool(alpha.links) or round(alpha.default_value, 1))


def merge_materials(o, name):
    """Folds slots that look the same together and prefixes material names with the asset."""
    first, remap = {}, {}
    for i, slot in enumerate(o.material_slots):
        remap[i] = first.setdefault(look_key(slot.material), i)
    index = np.empty(len(o.data.polygons), np.int32)
    o.data.polygons.foreach_get("material_index", index)
    used = sorted({remap[i] for i in index.tolist()})
    materials = [o.material_slots[i].material or bpy.data.materials.new("Blank") for i in used]
    index = np.array([used.index(remap[i]) for i in index.tolist()], np.int32)
    o.data.materials.clear()
    for m in materials:
        if not m.name.startswith(("Gem", "Glow", "Palette", name + "__")):
            m.name = f"{name}__{re.sub(r'[^A-Za-z0-9_]', '_', m.name)}"
        o.data.materials.append(m)
    o.data.polygons.foreach_set("material_index", index)


def upstream(socket, kind):
    """First node of a kind feeding a socket."""
    todo, seen = [l.from_node for l in socket.links], set()
    while todo:
        n = todo.pop(0)
        if n in seen:
            continue
        seen.add(n)
        if n.type == kind:
            return n
        todo += [l.from_node for i in n.inputs for l in i.links]
    return None


def base_colour(material):
    return next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"]


def linear(colour):
    return [c ** 2.2 for c in ak.rgb(colour)]


def dye(material, colour):
    """Bleaches the texture to its own light and shade, then dyes it. Materials without a texture turn flat."""
    if material.get("dyed"):
        return
    material["dyed"] = True
    socket = base_colour(material)
    node = upstream(socket, "TEX_IMAGE")
    if not node:
        for link in list(socket.links):
            material.node_tree.links.remove(link)
        socket.default_value = (*linear(colour), 1)
        return
    image = node.image = node.image.copy()
    px = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    grey = px[:, :3].mean(1)
    shade = np.clip(.85 + (grey - np.median(grey)) * 1.4, .25, 1.15)
    px[:, :3] = shade[:, None] * ak.rgb(colour)[:3]
    image.pixels.foreach_set(np.clip(px, 0, 1).ravel())


def cut_out_black(image):
    """Leaf textures that ship on a black background get their alpha from brightness."""
    px = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    px[:, 3] = np.clip((px[:, :3].max(1) - .06) * 12, 0, 1)
    cut = bpy.data.images.new(image.name + "_cut", *image.size, alpha=True)
    cut.pixels.foreach_set(px.ravel())
    cut.pack()
    return cut


def write_texture(asset, tag, image, limit, alpha):
    os.makedirs(TEXTURES, exist_ok=True)
    name = f"{asset}_{tag}.{'png' if alpha else 'jpg'}"
    copy = image.copy()
    scale = min(1, limit / max(1, *copy.size))
    if scale < 1:
        copy.scale(max(1, int(copy.size[0] * scale)), max(1, int(copy.size[1] * scale)))
    copy.filepath_raw = os.path.join(TEXTURES, name)
    copy.file_format = "PNG" if alpha else "JPEG"
    copy.save(quality=90)
    bpy.data.images.remove(copy)
    return name


def describe(asset, o, limit, normals):
    """Writes textures and the manifest describing this asset's materials."""
    done, out = {}, []

    def texture(node, tag, alpha=False):
        key = (node.image.name, tag == "n", alpha)
        if key not in done:
            done[key] = write_texture(asset, f"{len(done):02d}{tag}", node.image, limit, alpha)
        return done[key]

    for m in o.data.materials:
        if m.name.startswith(("Gem", "Glow", "Palette")):
            continue
        entry = dict(name=m.name, color=[1, 1, 1, 1], map="", normal="", metallic=0, smoothness=.2, mode="opaque")
        out.append(entry)
        nodes = m.node_tree.nodes if m.node_tree else []
        shader = next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)
        if not shader:
            flat = next((n for n in nodes if n.type in ("EMISSION", "BACKGROUND")), None)
            if flat:
                node = upstream(flat.inputs[0], "TEX_IMAGE")
                if node:
                    entry["map"] = texture(node, "c")
            continue
        base, alpha = shader.inputs["Base Color"], shader.inputs["Alpha"]
        cut = bool(alpha.links) and upstream(alpha, "TEX_IMAGE") is not None
        node = upstream(base, "TEX_IMAGE")
        if m.name == "Pohon__Material_001" and node and not cut:
            node.image = cut_out_black(node.image)
            m.node_tree.links.new(node.outputs["Alpha"], alpha)
            cut = True
        if node and node.image:
            entry["map"] = texture(node, "c", cut)
            mix = upstream(base, "MIX")
            if mix:
                tint = next((i.default_value for i in mix.inputs if i.type == "RGBA" and not i.links), None)
                if tint:
                    entry["color"] = [round(v, 3) for v in tint]
        else:
            entry["color"] = [round(v, 3) for v in base.default_value]
        if cut:
            entry["mode"] = "cutout"
        elif not alpha.links and alpha.default_value < .95:
            entry["mode"], entry["color"][3] = "glass", round(max(.25, alpha.default_value), 3)
        if not shader.inputs["Metallic"].links:
            entry["metallic"] = round(min(.8, shader.inputs["Metallic"].default_value), 3)
        if not shader.inputs["Roughness"].links:
            entry["smoothness"] = round(min(.7, 1 - shader.inputs["Roughness"].default_value), 3)
        if normals:
            bump = upstream(shader.inputs["Normal"], "TEX_IMAGE")
            if bump and bump.image:
                entry["normal"] = texture(bump, "n")
    os.makedirs(MANIFESTS, exist_ok=True)
    with open(os.path.join(MANIFESTS, asset + ".json"), "w") as f:
        json.dump(dict(materials=out), f, indent=1)


def finish(o, name, limit=1024, normals=True):
    merge_materials(o, name)
    describe(name, o, limit, normals)
    lo, hi = bounds([o])
    print(f"DONE {name} tris={triangles(o)} mats={len(o.data.materials)} size={[round(v, 2) for v in hi - lo]}")
