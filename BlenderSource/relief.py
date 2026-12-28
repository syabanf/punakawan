"""Lifts goldwork off library sculptures: blender -b -P relief.py -- <folder of .blend> <output folder> <piece>...

Rays from around or in front of a sculpture record colour and depth on a flat sheet. hero.py cuts the ornament out of
that sheet and lays it on Raka's own body, so a carved belt fits him whatever head it was made for.
"""
import os
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# file, kind, where, size of the sheet in texels. A "round" sheet unrolls a cylinder: foot and top of its axis, reach.
# A "flat" one looks along a direction: centre, direction, width, height.
SHEETS = dict(
    Jamang=("Kala", "round", ((-.02, 0, .10), (-.02, 0, .52), .5), (2048, 700)),
    Dada=("Kala", "flat", ((.1, 0, -.36), (-1, 0, -.1), .44, .33), (1024, 768)),
    Pundak=("Kala", "flat", ((.0, .28, -.30), (-.25, -.62, -.74), .34, .34), (768, 768)),
    Praba=("Gunungan", "flat", ((.19, .03, .27), (0, -1, 0), .40, .96), (640, 1536)),
    Sulur=("Petruk", "flat", ((0.143, 0.071, -.215), (-0.993, -0.122, 0), .20, .27), (760, 1024)))


def sculpture(path):
    bpy.ops.wm.open_mainfile(filepath=path)
    points, faces, uvs, image, base = [], [], [], None, 0
    for o in bpy.data.objects:
        if o.type != "MESH" or not o.data.uv_layers or not o.data.materials:
            continue
        mesh = o.data
        mesh.transform(o.matrix_world)
        n, m = len(mesh.vertices), len(mesh.polygons)
        at, index, uv = np.empty(n * 3), np.empty(m * 3, int), np.empty(m * 6)
        mesh.vertices.foreach_get("co", at)
        mesh.loops.foreach_get("vertex_index", index)
        mesh.uv_layers[0].data.foreach_get("uv", uv)
        points.append(at.reshape(-1, 3))
        faces.append(index.reshape(-1, 3) + base)
        uvs.append(uv.reshape(-1, 3, 2))
        base += n
        image = image or next((x.image for x in mesh.materials[0].node_tree.nodes if x.type == "TEX_IMAGE" and "baseColor" in x.image.name), None)
    if not image:
        return np.concatenate(points), np.concatenate(faces), np.concatenate(uvs), np.ones((1, 1, 3), np.float32)
    px = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(px)
    points, faces = np.concatenate(points), np.concatenate(faces)
    return points, faces, np.concatenate(uvs), px.reshape(image.size[1], image.size[0], 4)[..., :3]


def rays(kind, where, wide, tall):
    """Start and direction for every texel, top row last like Blender's images."""
    u, v = np.meshgrid((np.arange(wide) + .5) / wide, (np.arange(tall) + .5) / tall)
    if kind == "round":
        foot, top, reach = np.array(where[0]), np.array(where[1]), where[2]
        axis = (top - foot) / np.linalg.norm(top - foot)
        front = np.array((1, 0, 0)) - axis * axis[0]  # the busts look along +x
        front /= np.linalg.norm(front)
        side = np.cross(axis, front)
        a = (u - .5) * 2 * np.pi
        out = front * np.cos(a)[..., None] + side * np.sin(a)[..., None]
        on = foot + (top - foot) * v[..., None]
        return on + out * reach, -out, reach
    centre, along, w, h = np.array(where[0]), np.array(where[1], float), where[2], where[3]
    along /= np.linalg.norm(along)
    side = np.cross(along, (0, 0, 1))
    side /= np.linalg.norm(side)
    up = np.cross(side, along)
    start = centre - along + side * ((u - .5) * w)[..., None] + up * ((v - .5) * h)[..., None]
    return start, np.broadcast_to(along, start.shape), 1


def lift(source, kind, where, size):
    points, faces, uvs, px = source
    tree = BVHTree.FromPolygons(points.tolist(), faces.tolist(), all_triangles=True)
    start, way, reach = rays(kind, where, *size)
    # How far the surface stands above the axis or the plane through the centre; not a number where nothing was hit.
    height, colour = np.full(start.shape[:2], np.nan, np.float32), np.zeros(start.shape, np.float32)
    for j in range(size[1]):
        for i in range(size[0]):
            at, _, face, far = tree.ray_cast(Vector(start[j, i]), Vector(way[j, i]), reach * 1.4)
            if at is None:
                continue
            a, b, c = points[faces[face]]
            ab, ac, ap = b - a, c - a, np.array(at) - a
            d00, d01, d11, d20, d21 = ab @ ab, ab @ ac, ac @ ac, ap @ ab, ap @ ac
            det = d00 * d11 - d01 * d01 or 1e-12
            s, t = (d11 * d20 - d01 * d21) / det, (d00 * d21 - d01 * d20) / det
            uv = uvs[face][0] * (1 - s - t) + uvs[face][1] * s + uvs[face][2] * t
            colour[j, i] = px[int(uv[1] * px.shape[0]) % px.shape[0], int(uv[0] * px.shape[1]) % px.shape[1]]
            height[j, i] = reach - far
    return height, colour


if __name__ == "__main__":
    folder, out, *names = sys.argv[sys.argv.index("--") + 1:]
    for name in names or SHEETS:
        file, kind, where, size = SHEETS[name]
        height, colour = lift(sculpture(f"{folder}/{file}.blend"), kind, where, size)
        np.savez_compressed(f"{out}/{name}.npz", height=height, colour=(colour * 255).astype(np.uint8))
        flat = bpy.data.images.new(name, *size)
        flat.pixels.foreach_set(np.dstack([colour, np.ones(size[::-1], np.float32)]).ravel())
        flat.filepath_raw, flat.file_format = f"{out}/{name}.jpg", "JPEG"
        flat.save()
        print("LIFTED", name, np.nanmin(height), np.nanmax(height), np.isnan(height).mean())
