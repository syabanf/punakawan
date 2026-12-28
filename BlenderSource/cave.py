"""Shapes Gua Akik: blender -b -P cave.py -- <folder for the preview>

The rock is one signed field: a cliff around the mouth with a chain of rooms and tunnels taken out of it. Coordinates here are the
game's own (x east, y up, z north, metres) relative to the mouth, and turn into Blender's only when the mesh is written.
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import akiklib as ak
import library as lib

CELL = .42
# x, z, floor height, radius
WAY = [(14, 0, 0, 3.9), (0, 0, 0, 3.7), (-12, 3, -.4, 3.4), (-24, 12, -1, 3.8), (-36, 17, -1.4, 9.5), (-48, 8, -1.7, 3.8), (-52, -4, -2.1, 3.5), (-44, -26, -2.6, 13.5)]
SPAN = np.array([[-64, -6, -44], [12, 16, 32]], float)
CUT = -2


def noise(p, metres, seed):
    """Smooth value noise on a random lattice."""
    grid = np.random.default_rng(seed).random((32, 32, 32)).astype(np.float32)
    q = p / metres + 100
    i = np.floor(q).astype(int)
    f = q - i
    f = f * f * (3 - 2 * f)
    total = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = np.abs(1 - a - f[..., 0]) * np.abs(1 - b - f[..., 1]) * np.abs(1 - c - f[..., 2])
                total = total + w * grid[(i[..., 0] + a) % 32, (i[..., 1] + b) % 32, (i[..., 2] + c) % 32]
    return total - .5


def hollow(p):
    """Below zero in the open air of the cave."""
    best = np.full(p.shape[:-1], 1e3, np.float32)
    floor = np.zeros_like(best)
    for (x0, z0, f0, r0), (x1, z1, f1, r1) in zip(WAY, WAY[1:]):
        way = np.array([x1 - x0, z1 - z0], float)
        t = np.clip(((p[..., 0] - x0) * way[0] + (p[..., 2] - z0) * way[1]) / (way @ way), 0, 1)
        # Rooms stay round: the tunnel narrows early on its way out of them.
        shape = np.where(r0 > r1, t ** .35, t ** 2.6) if abs(r0 - r1) > 3 else t
        r = r0 + (r1 - r0) * shape
        ground = f0 + (f1 - f0) * t
        flat = np.hypot(p[..., 0] - x0 - t * way[0], p[..., 2] - z0 - t * way[1])
        # Rooms are lower than they are wide.
        high = 1.3 * r ** .82
        d = (np.hypot(flat / r, np.maximum(p[..., 1] - ground, 0) / high) - 1) * np.minimum(r, high)
        near = d < best
        best = np.where(near, d, best)
        floor = np.where(near, ground, floor)
    rough = noise(p, 4.2, 1) * 2.6 + noise(p, 1.5, 2) * .9
    # The ground stays walkable: gentle swells only.
    ground = floor + noise(p * [1, 0, 1], 5, 3) * .55
    return np.maximum(best + rough, ground - p[..., 1])


def cliff(p):
    """Below zero inside the rock around the mouth."""
    q = (p - [-7, 0, 0]) / [11, 12.5, 17]
    lump = (np.sqrt((q ** 2).sum(-1)) - 1) * 11
    return lump + noise(p, 7, 5) * 6 + noise(p, 2.2, 6) * 1.6


def surface(field, corner):
    """Surface nets: one vertex per cell the surface crosses, one quad per crossed grid edge. Faces look toward positive values."""
    inside = field < 0
    n = np.array(field.shape)
    crossing = np.zeros(n - 1, bool)
    total, count = np.zeros((*(n - 1), 3), np.float32), np.zeros(n - 1, np.float32)
    offsets = [(a, b, c) for a in (0, 1) for b in (0, 1) for c in (0, 1)]

    def at(array, o):
        return array[o[0]:n[0] - 1 + o[0], o[1]:n[1] - 1 + o[1], o[2]:n[2] - 1 + o[2]]
    for o in offsets:
        for axis in range(3):
            if o[axis]:
                continue
            e = list(o)
            e[axis] = 1
            u, v = at(field, o), at(field, e)
            cross = (u < 0) != (v < 0)
            t = np.where(cross, u / np.where(cross, u - v, 1), 0)
            where = np.zeros((*cross.shape, 3), np.float32)
            where[...] = o
            where[..., axis] += t
            total += where * cross[..., None]
            count += cross
            crossing |= cross
    index = np.full(crossing.shape, -1)
    index[crossing] = np.arange(crossing.sum())
    cells = np.argwhere(crossing)
    verts = (cells + total[crossing] / count[crossing][:, None]) * CELL + corner
    faces = []
    for axis in range(3):
        b, c = (axis + 1) % 3, (axis + 2) % 3
        low, high = [slice(1, -1)] * 3, [slice(1, -1)] * 3
        low[axis], high[axis] = slice(0, -1), slice(1, None)
        u, v = inside[tuple(low)], inside[tuple(high)]
        for flip in (False, True):
            spots = np.argwhere(v & ~u if flip else u & ~v)
            if not len(spots):
                continue
            base = spots.copy()
            base[:, b] += 1
            base[:, c] += 1
            ring = []
            for db, dc in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
                k = base.copy()
                k[:, b] += db
                k[:, c] += dc
                ring.append(index[k[:, 0], k[:, 1], k[:, 2]])
            quads = np.stack(ring[::-1] if flip else ring, 1)
            faces.append(quads[(quads >= 0).all(1)])
    return verts, np.concatenate(faces)


def mesh(name, verts, faces):
    # Game axes to Blender axes. The swap mirrors the winding, and the faces must be seen from the air.
    me = bpy.data.meshes.new(name)
    me.from_pydata((verts[:, [0, 2, 1]] * [-1, -1, 1]).tolist(), [], faces[:, ::-1].tolist())
    me.validate()
    me.materials.append(bpy.data.materials.get("Cadas") or bpy.data.materials.new("Cadas"))
    me.uv_layers.new(name="UVMap")
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def build(sheet):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    axes = [np.arange(SPAN[0, i], SPAN[1, i], CELL) for i in range(3)]
    p = np.stack(np.meshgrid(*axes, indexing="ij"), -1).astype(np.float32)
    air = hollow(p)
    rock = cliff(p)
    solid = np.maximum(rock, -air)
    # Inside the hill only the hollow shows; out here the cliff does.
    # The hill's outer face is a dome that the terrain climbs over; the passage walls inside it belong to the cave.
    verts, faces = surface(solid, SPAN[0])
    middle = verts[faces].mean(1)
    i, j, k = np.rint((middle - SPAN[0]) / CELL).astype(int).T
    keep = (middle[:, 1] > -3.6) & ((middle[:, 0] >= CUT) | (air[i, j, k] > .6))
    made = [part("MulutGua", verts, faces[keep], 5200)]
    verts, faces = surface(-air, SPAN[0])
    middle = verts[faces].mean(1)
    # Six pieces, so that each stays within the number of lights one object can take.
    inner = middle[:, 0] < CUT
    zones = np.array([(-14, 4), (-36, 26), (-36, 10), (-51, 2), (-52, -26), (-34, -26)], float)
    nearest = np.argmin(((middle[:, None, [0, 2]] - zones) ** 2).sum(-1), 1)
    for i in range(len(zones)):
        made.append(part(f"Gua{i}", verts, faces[inner & (nearest == i)], (2400, 2600, 2600, 2000, 3400, 3400)[i]))
    ak.export_fbx(made[:1], "MulutGua")
    ak.export_fbx(made[1:], "Gua")
    for o in made:
        lo, hi = lib.bounds([o])
        print("DONE", o.name, lib.triangles(o), [round(v, 1) for v in lo], [round(v, 1) for v in hi])
    for o in made[1:]:
        o.hide_render = True
    ak.render_sheet(f"{sheet}/P_MulutGua.png", made[:1], (.5, -.0, .35), (700, 500))
    ak.render_sheet(f"{sheet}/P_MulutGua2.png", made[:1], (-1, .1, .15), (700, 500))
    made[0].hide_render = True
    for o in made[1:]:
        o.hide_render = False
    ak.render_sheet(f"{sheet}/P_Gua.png", made[1:], (0, -.6, 1), (900, 700))


def part(name, verts, faces, budget):
    used, faces = np.unique(faces, return_inverse=True)
    o = mesh(name, verts[used], faces.reshape(-1, 4))
    # The rims stay put, so that neighbouring pieces still meet.
    lib.modify(o, "DECIMATE", ratio=min(1, budget / lib.triangles(o)), use_collapse_triangulate=True)
    for poly in o.data.polygons:
        poly.use_smooth = True
    return o


if __name__ == "__main__":
    build(sys.argv[-1])
