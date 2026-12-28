"""The war dress of the wayang heroes: shoulder plates, bands and wings of carved gold, a black vest with the
star of Gatotkaca, long cloths and sashes. The carving comes from the sheets that relief.py lifted off library sculptures.
"""
import os
import math
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import library as lib
from rig import BONES

SHEETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "textures", "wayang")


def blur(a, r):
    """A box blur along both axes, twice, which is close to round."""
    for axis in (0, 1, 0, 1):
        pad = [(r + 1, r) if i == axis else (0, 0) for i in range(a.ndim)]
        s = np.cumsum(np.pad(a, pad, "edge"), axis, dtype=np.float64)
        n = a.shape[axis]
        a = (np.take(s, np.arange(n) + 2 * r + 1, axis) - np.take(s, np.arange(n), axis)) / (2 * r + 1)
    return a


def within(shape, outline):
    """Which texels lie inside a polygon given in shares of the width and of the height from the top."""
    v, u = np.mgrid[0:shape[0], 0:shape[1]]
    u, v = (u + .5) / shape[1], 1 - (v + .5) / shape[0]
    inside = np.zeros(shape, bool)
    for (x0, y0), (x1, y1) in zip(outline, outline[1:] + outline[:1]):
        if y0 != y1:
            inside ^= ((y0 > v) != (y1 > v)) & (u < (x1 - x0) * (v - y0) / (y1 - y0) + x0)
    return inside


def largest(mask, step=4):
    """The biggest connected patch; loose specks of gold fall away."""
    small = mask[::step, ::step]
    label = np.where(small, np.arange(1, small.size + 1).reshape(small.shape), 0)
    while True:
        old = label
        p = np.pad(label, 1)
        label = np.where(small, np.maximum.reduce([p[1:-1, 1:-1], p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]]), 0)
        if (old == label).all():
            break
    ids, count = np.unique(label[label > 0], return_counts=True)
    keep = np.repeat(np.repeat(label == ids[count.argmax()], step, 0), step, 1)[:mask.shape[0], :mask.shape[1]]
    return mask & (blur(np.pad(keep, ((0, mask.shape[0] - keep.shape[0]), (0, mask.shape[1] - keep.shape[1]))).astype(float), step) > .01)


class Sheet:
    """One lifted sheet with its outline, its textures and its material."""

    def __init__(self, h, name, keep=None, drop=(), lit=.0, texel=.0003, soft=3, tone=2.1):
        data = np.load(os.path.join(SHEETS, name + ".npz"))
        height, colour = data["height"].astype(float), data["colour"] / 255
        hit = ~np.isnan(height)
        mask = hit & (colour.max(-1) > lit)
        if keep:
            mask &= within(mask.shape, keep)
        for outline in drop:
            mask &= ~within(mask.shape, outline)
        self.edge = blur(largest(blur(mask.astype(float), soft) > .5).astype(float), 2) - .5
        gold = self.edge > 0
        known = blur(hit.astype(float), 6)
        height = np.where(hit, height, blur(np.where(hit, height, 0), 6) / np.maximum(known, 1e-6))
        share = np.maximum(blur(gold.astype(float), 24), 1e-3)
        flat = np.where(gold, height, 0)
        # Texels outside the ornament take the height and the colour around them, so nothing bleeds in at its rim.
        self.height = np.where(gold, height, blur(flat, 24) / share)
        self.base = blur(flat, 24) / share
        around = blur(np.where(gold[..., None], colour, 0), 24) / share[..., None]
        colour = np.where(gold[..., None], colour, around)
        if name == "Praba":  # sawn from one board: carve it round
            self.height = blur(gold.astype(float), 7) * .012 + blur(gold.astype(float), 2) * .003
            colour = np.array((.40, .25, .085)) * (.35 + .65 * np.clip(blur(gold.astype(float), 5) * 1.5 - .5, 0, 1))[..., None]
        carved = blur(self.height - blur(self.height, 20), 1)
        dx, dy = (np.clip(np.gradient(carved, axis=i) / texel * .7, -1.1, 1.1) for i in (1, 0))
        normal = np.dstack([-dx, -dy, np.ones_like(dx)])
        normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
        self.look = h.material("Wayang" + name, map=self.image(name, np.clip(colour * tone, 0, 1)), normal=self.image(name + "_n", normal * .5 + .5), metallic=.75, rough=.36)
        self.name = name

    @staticmethod
    def image(name, px):
        img = bpy.data.images.new("wayang_" + name, px.shape[1], px.shape[0])
        img.pixels.foreach_set(np.dstack([px, np.ones(px.shape[:2])]).astype(np.float32).ravel())
        img.pack()
        return img

    @staticmethod
    def at(sheet, u, v):
        rows, cols = sheet.shape
        y, x = np.clip(v * rows - .5, 0, rows - 1.001), np.clip(u * cols - .5, 0, cols - 1.001)
        i, k = y.astype(int), x.astype(int)
        y, x = y - i, x - k
        return (sheet[i, k] * (1 - x) + sheet[i, k + 1] * x) * (1 - y) + (sheet[i + 1, k] * (1 - x) + sheet[i + 1, k + 1] * x) * y

    def middle(self, place):
        """Where the ornament would sit if place() put it into the world."""
        rows, cols = np.nonzero(self.edge > 0)
        u, v = (cols[::97] + .5) / self.edge.shape[1], (rows[::97] + .5) / self.edge.shape[0]
        return np.median(place(u, v, self.at(self.height, u, v), self.at(self.base, u, v)), 0)

    def cut(self, h, name, cells, place, budget, behind, box=(0, 0, 1, 1), thick=.003):
        """A mesh of the ornament: place(u, v, height, base) puts the points of a grid in the world, facing away from behind."""
        wide, tall = cells
        u, v = np.meshgrid(np.linspace(box[0], box[2], wide + 1), np.linspace(box[1], box[3], tall + 1))
        u, v = u.ravel(), v.ravel()
        points = place(u, v, self.at(self.height, u, v), self.at(self.base, u, v))
        edge = self.at(self.edge, u, v)
        k = np.arange(tall * (wide + 1)).reshape(tall, wide + 1)[:, :-1].ravel()
        faces = np.stack([k, k + 1, k + wide + 2, k + wide + 1], -1)
        rise = self.at(self.height, u, v)[faces]
        faces = faces[(edge[faces] > 0).any(1) & (np.ptp(rise, axis=1) < .05)]  # no walls down to what lies behind
        o = h.object_from(name, points, faces.tolist(), list(zip(u, v)), self.look)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.verts.ensure_lookup_table()
        value = h.split_at(bm, lambda x: edge[x.index])
        bmesh.ops.delete(bm, geom=[x for x, d in value.items() if x.is_valid and d < -1e-5], context="VERTS")
        bm.normal_update()
        if sum(f.normal.dot(f.calc_center_median() - Vector(behind)) for f in bm.faces) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(o.data)
        bm.free()
        if lib.triangles(o) > budget:
            h.lib.modify(o, "DECIMATE", ratio=budget / lib.triangles(o), use_collapse_triangulate=True)
            # Slivers that the reduction flattened lose their texture coordinates.
            bm = bmesh.new()
            bm.from_mesh(o.data)
            layer = bm.loops.layers.uv.active
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if any(math.isnan(x) for loop in f.loops for x in loop[layer].uv)], context="FACES")
            bm.to_mesh(o.data)
            bm.free()
        lib.modify(o, "SOLIDIFY", thickness=thick, offset=-1, use_rim_only=True)
        return o


def across(u, v, wide, tall):
    return (u - .5) * wide, (v - .5) * tall


def turned(p):
    """The busts look along +x, Raka along -y."""
    return np.stack([p[..., 1], -p[..., 0], p[..., 2]], -1)


def flat(where, u, v, depth):
    """Points of a sheet that was taken along a direction, in the space of the sculpture."""
    centre, along, wide, tall = np.array(where[0]), np.array(where[1], float), where[2], where[3]
    along /= np.linalg.norm(along)
    side = np.cross(along, (0, 0, 1))
    side /= np.linalg.norm(side)
    up = np.cross(side, along)
    x, y = across(u, v, wide, tall)
    return centre + side * x[:, None] + up * y[:, None] - along * depth[:, None]


def laid(cloth, skin, points, relief, gap):
    """Moves points along y onto the front of the body, or of the cloth on it, and stacks the relief on that."""
    y = []
    for p in points:
        hits = [tree.ray_cast(Vector((p[0], -.7, p[2])), Vector((0, 1, 0)), 1)[0] for tree in (cloth, skin)]
        y.append(min([hit.y for hit in hits if hit], default=np.nan))
    y = np.array(y)
    y = np.where(np.isnan(y), np.nanmax(y), y)
    out = points.copy()
    out[:, 1] = y - gap - relief
    return out


def hoop(h, name, look, strip, tree, foot, axis, wide, gap, repeat, rule, waist=False, around=40, bulge=.004):
    """A gold band around a limb or the waist: rays towards the axis find the skin, the strip of carving runs around it."""
    axis = Vector(axis).normalized()
    ahead = Vector((0, -1, 0))
    front = (ahead - axis * ahead.dot(axis)).normalized()
    side = axis.cross(front)
    rows = 4
    verts, uv, faces = [], [], []
    for k in range(around + 1):
        a = 2 * np.pi * k / around
        d = front * np.cos(a) + side * np.sin(a)
        far = []
        for i in range(rows + 1):
            start = Vector(foot) + axis * wide * (i / rows - .5)
            # A limb is felt from its bone outwards, or the ray would stop at the other leg; the waist from outside its folds.
            hit = tree.ray_cast(start + d * .4, -d, .4)[0] if waist else tree.ray_cast(start, d, .12)[0]
            far.append((hit - start).length if hit else .04)
        for i in range(rows + 1):
            t = i / rows
            verts.append(Vector(foot) + axis * wide * (t - .5) + d * (max(far) + gap + bulge * np.sin(np.pi * t)))
            uv.append((k / around * repeat, strip[0] + (strip[1] - strip[0]) * t))
    for k in range(around):
        for i in range(rows):
            j = k * (rows + 1) + i
            faces.append((j, j + rows + 1, j + rows + 2, j + 1))
    o = h.object_from(name, verts, faces, uv, look)
    lib.modify(o, "SOLIDIFY", thickness=.004, offset=1, use_rim=True)
    h.bind(o, rule)
    return o


def ribbon(h, name, look, trim, path, wide, rule, rows=26, wave=.012, tile=.3):
    """A long cloth along a path(t) with a gold end; its width lies across x."""
    verts, uv, faces, across_ = [], [], [], 6
    for i in range(rows + 1):
        t = i / rows
        x, y, z, turn = path(t)
        for k in range(across_ + 1):
            s = k / across_ - .5
            half = wide * (.55 + .45 * min(1, t * 4))
            verts.append((x + s * half * np.cos(turn), y + s * half * np.sin(turn) + wave * np.sin(s * 9 + t * 5) * (.3 + t), z))
            uv.append((s * wide / tile, t * 4))
    for i in range(rows):
        for k in range(across_):
            j = i * (across_ + 1) + k
            faces.append((j, j + 1, j + across_ + 2, j + across_ + 1))
    o = h.object_from(name, verts, faces, uv, look)
    o.data.materials.append(trim)
    for p in o.data.polygons:
        i, k = divmod(p.index, across_)
        p.material_index = int(i >= rows - 2 or k in (0, across_ - 1))
    lib.modify(o, "SOLIDIFY", thickness=.004, offset=0, use_rim_only=True)
    h.bind(o, rule)
    return o


def leather(h, rest, around=.92):
    """The vest as one unrolled sheet: black leather, open over a dark kawung cloth, edged with a gold band, with the gold
    scrolls that relief.py lifted off Petruk's vest at the front hem, the chest and the back."""
    wide, tall = 2048, 1024
    low, high = trunk_span(rest)
    y, x = np.mgrid[0:tall, 0:wide]
    t, s = (y + .5) / tall * (high - low), ((x + .5) / wide - .5) * around
    side, behind = abs(s), around / 2 - abs(s)

    data = np.load(os.path.join(SHEETS, "Sulur.npz"))
    height, colour = data["height"].astype(float), data["colour"] / 255
    outline = [(.12, .10), (.38, .09), (.54, .32), (.58, .53), (.97, .54), (.97, .65), (.66, .72), (.42, .79), (.33, .81), (.285, .795), (.215, .55), (.135, .28)]
    gold = (colour.max(-1) > .3) & (colour[..., 0] - colour[..., 2] > .15) & within(height.shape, outline)
    gold = np.clip(blur(gold.astype(float), 1) * 2 - .5, 0, 1)
    height = np.nan_to_num(height, nan=np.nanmin(height))
    carved = np.clip(height - blur(height, 26), -.004, .006) * .93
    step = .20 * .93 / height.shape[1]

    share, rise, paint = np.zeros((tall, wide)), np.zeros((tall, wide)), np.zeros((tall, wide, 3))

    def scroll(across, up, size, where):
        """Stamps the scrolls: across from the edge they lean on, up from their foot."""
        v = np.clip(.175 + up / (size * step * height.shape[0]), 0, 1)
        u = .10 + (1 - v) * .184 + across / (size * step * height.shape[1])
        fits = where & (up > 0) & (v < .93) & (u > 0) & (u < 1)
        at = (u[fits], v[fits])
        g = Sheet.at(gold, *at)
        share[fits], rise[fits] = g, g * (Sheet.at(carved, *at) * size + .0022)
        paint[fits] = np.stack([Sheet.at(colour[..., c], *at) for c in range(3)], -1)
    opening = .046 + .040 * (1 - smooth(.07, .30, t)) + .012 * smooth(.30, .48, t)
    band = .015
    scroll(side - opening - band - .004, t - .104, 1.12, side < around / 4)
    scroll(side - opening - band - .004, .455 - t, .58, (side < around / 4) & (t > .30))
    scroll(behind - .012, t - .104, 1.12, behind < around / 4)

    # The band: a rounded cord on each edge and a row of beads between them.
    d = (side - opening) / band
    on = (d > 0) & (d < 1)
    bead = np.hypot((d - .5) * band, (t / .0105 % 1 - .5) * .0105)
    profile = np.maximum(np.sqrt(np.clip(1 - ((abs(d - .5) - .39) / .11) ** 2, 0, 1)) * .0016, np.sqrt(np.clip(1 - (bead / .0042) ** 2, 0, 1)) * .0022)
    share[on], rise[on] = 1, .0012 + profile[on]
    paint[on] = np.array((.80, .56, .24)) * (.45 + .55 * np.clip(profile[on] / .0016, 0, 1))[:, None]

    inner = d <= 0
    kawung = h.kawung()
    cloth = np.empty(len(kawung.pixels), np.float32)
    kawung.pixels.foreach_get(cloth)
    cloth = cloth.reshape(kawung.size[1], kawung.size[0], 4)[..., :3]
    cloth = cloth[(t / .15 * len(cloth)).astype(int) % len(cloth), (s / .15 * len(cloth)).astype(int) % len(cloth)] * .8
    shade = 1 - .6 * np.clip(blur(share, 7) * 1.6, 0, 1)[..., None]
    hide = np.array((.115, .105, .11)) * shade
    share3 = share[..., None]
    look = np.where(inner[..., None], cloth * shade, hide) * (1 - share3) + np.clip(paint * 1.12, 0, 1) * share3

    rise = blur(rise, 1)
    dx, dy = np.gradient(rise, around / wide, axis=1), np.gradient(rise, (high - low) / tall, axis=0)
    grain = h.image("fabric_leather_02_nor_gl.jpg")
    px = np.empty(len(grain.pixels), np.float32)
    grain.pixels.foreach_get(px)
    n = grain.size[0]
    px = px.reshape(grain.size[1], n, 4)[(t / .16 * grain.size[1]).astype(int) % grain.size[1], (s / .16 * n).astype(int) % n, :2] * 2 - 1
    px = px * .7 * (1 - share3) * (1 - inner[..., None])
    normal = np.dstack([px[..., 0] - np.clip(dx, -1.4, 1.4), px[..., 1] - np.clip(dy, -1.4, 1.4), np.ones_like(dx)])
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    return h.material("GolekRompi", map=Sheet.image("Rompi", look), normal=Sheet.image("Rompi_n", normal * .5 + .5), rough=.42)


def smooth(a, b, x):
    x = np.clip((x - a) / (b - a), 0, 1)
    return x * x * (3 - 2 * x)


def trunk_span(rest):
    return rest["spine"][0].z - .10, rest["neck"][0].z + .04


def unroll(vest, rest):
    """Texture coordinates of a sheet wound around the trunk: the front in the middle, the seam down the back."""
    (low, high), middle = trunk_span(rest), rest["chest"][0].y
    mesh = vest.data
    layer = mesh.uv_layers[0].data
    for p in mesh.polygons:
        first = None
        for i in p.loop_indices:
            co = mesh.vertices[mesh.loops[i].vertex_index].co
            u = np.arctan2(co.x, middle - co.y) / (2 * np.pi) + .5
            first = u if first is None else first
            layer[i].uv = (u + round(first - u), (co.z - low) / (high - low))


def dress(h, made, rest, whole):
    """Adds the pieces to made; h is hero.py."""
    from relief import SHEETS as TAKEN
    body = BVHTree.FromObject(whole, bpy.context.evaluated_depsgraph_get())
    trim, brocade, batik = (bpy.data.materials[n] for n in ("KainTepi", "KainSutra", "KainLereng"))
    neck, shoulder, waist = rest["neck"][0], rest["upperarm.L"][0].z, rest["spine"][0].z
    index = {b: i for i, b in enumerate(BONES)}
    armed = [index[f"{b}.{s}"] for b in ("upperarm", "forearm", "hand") for s in "LR"]

    arch = [(.385, 1.01), (.393, .92), (.415, .85), (.44, .795), (.468, .762), (.483, .755), (.490, .845), (.5, .93), (.51, .845), (.517, .755), (.532, .762), (.56, .795), (.585, .85), (.607, .92), (.615, 1.01)]
    ears = [[(m(.283), 1.01), (m(.289), .92), (m(.31), .872), (m(.33), .885), (m(.342), .95), (m(.345), 1.01)] for m in (lambda x: x, lambda x: 1 - x)]
    jamang = Sheet(h, "Jamang", drop=[arch, *ears], lit=.115, texel=.0006)
    pita = band(h, jamang)

    dark = leather(h, rest)
    vest = h.garment(whole, "Antakusuma", [lambda c, w: c.z - waist + .03, lambda c, w: (.5 - w[armed].sum()) * .12,
                                           lambda c, w: min(neck.z + .005 - c.z, np.hypot(c.x, c.y - neck.y - .02) - .082 if c.z > neck.z - .08 else .1)],
                     .011, .004, dark, trim, .016, tile=.22, soften=6)
    made["Antakusuma"] = vest
    unroll(vest, rest)

    # Shoulder plates.
    pundak = Sheet(h, "Pundak", keep=[(.47, .25), (.56, .25), (.60, .36), (.75, .38), (.88, .47), (.93, .60), (.90, .75), (.80, .84), (.66, .86), (.50, .80), (.41, .70), (.40, .55), (.47, .42), (.54, .33)], lit=.10, texel=.00045)
    plate = TAKEN["Pundak"][2]

    def loose(u, v, height, base):
        return turned(flat(plate, u, v, height)) * .66
    heart = pundak.middle(loose)
    plates = []
    for sign, side in ((1, "L"), (-1, "R")):
        joint = rest[f"upperarm.{side}"][0]

        def on_shoulder(u, v, height, base):
            p = loose(u, v, height, base) - heart
            p[:, 0] *= sign
            return p + np.array((joint.x + sign * .012, joint.y - .005, joint.z + .062))
        o = pundak.cut(h, "Pundak", (90, 90), on_shoulder, 3000, joint)
        h.outside(o, body, .016)
        h.bind(o, lambda co, s=side: {"chest": .45, f"upperarm.{s}": .55})
        plates.append(o)

    # Bands: upper arm, wrist, ankle and shin.
    for side in "LR":
        for bone, share, wide, gap in (("upperarm", .52, .040, .007), ("forearm", .80, .050, .007), ("forearm", .22, .030, .007), ("shin", .90, .040, .007), ("shin", .26, .045, .010)):
            head, tail = rest[f"{bone}.{side}"]
            plates.append(hoop(h, "Kelat", pita, (0, 1), body, head.lerp(tail, share), tail - head, wide, gap, 3 if bone == "shin" else 2, lambda co, b=f"{bone}.{side}": {b: 1}))
    made["Kelat"] = h.merge(plates, "Kelat")

    # Belt with the head of Kala, trousers, the wrapped dodot and the cloths that hang from the belt.
    made["Cinde"] = h.garment(whole, "Cinde", [lambda c, w: waist - .01 - c.z, lambda c, w: c.z - rest["shin.L"][0].z + .12, lambda c, w: (.5 - w[armed].sum()) * .12],
                              .009, .004, brocade, trim, .03, tile=.2, soften=6)
    dodot = h.kain(whole, rest, batik, trim, rest["shin.L"][0].z + .14, slant=.05)
    under = BVHTree.FromObject(dodot, bpy.context.evaluated_depsgraph_get())
    hips = lambda co: dict(hips=1)
    belts = [hoop(h, "Sabuk", pita, (0, 1), under, (0, rest["spine"][0].y, waist + z), (0, 0, 1), wide, .004, 5, hips, waist=True, around=64, bulge=.006) for z, wide in ((.012, .036), (-.055, .050))]
    kala = Sheet(h, "Dada", keep=[(.22, .47), (.30, .44), (.42, .44), (.5, .37), (.58, .44), (.70, .44), (.80, .47), (.80, .80), (.72, .98), (.28, .98), (.20, .80)], lit=.07, texel=.00043)
    face, front = TAKEN["Dada"][2], under.ray_cast(Vector((0, -.7, waist - .03)), Vector((0, 1, 0)))[0]

    def mask(u, v, height, base):
        return turned(flat(face, u, v, height)) * .55
    nose = kala.middle(mask)

    def on_belt(u, v, height, base):
        return mask(u, v, height, base) - nose + np.array((0, front.y - .022, waist - .035))
    badong = kala.cut(h, "Badong", (90, 70), on_belt, 3200, rest["hips"][0], box=(.18, 0, .82, .65))
    h.bind(badong, hips)

    low = rest["thigh.L"][0].z

    def swing(side):
        def rule(co):
            t = float(np.clip((low + .06 - co.z) / .2, 0, .85))
            return {"hips": 1 - t, f"thigh.{side}": t} if side else {"hips": 1 - t, "thigh.L": t / 2, "thigh.R": t / 2}
        return rule

    def hang(x, long, out, away):
        def path(t):
            z = waist - .06 - long * t
            hit = under.ray_cast(Vector((x, -.7 if away < 0 else .7, z)), Vector((0, -away, 0)))[0]
            path.y = (min if away < 0 else max)(hit.y + away * .018, path.y) if hit else path.y
            return x + out * t, path.y, z, 0
        path.y = 0
        return path
    cloths = [ribbon(h, "Uncal", brocade, trim, hang(0, .56, 0, -1), .15, swing(None), tile=.25)]
    for x in (-1, 1):
        cloths.append(ribbon(h, "Uncal", batik, trim, hang(x * .115, .66, x * .05, -1), .085, swing("L" if x > 0 else "R"), tile=.25))
        cloths.append(ribbon(h, "Uncal", brocade, trim, hang(x * .10, .74, x * .06, 1), .10, swing("L" if x > 0 else "R"), tile=.25))
    made["Dodot"] = h.merge([dodot, *belts, badong, *cloths], "Dodot")

    # Praba: a pair of wings on the back, half a gunungan each. The game hangs a cape of simulated cloth under them.
    praba = Sheet(h, "Praba", drop=[[(0, .81), (1, .81), (1, 1.01), (0, 1.01)]], texel=.0006, soft=2)
    back = body.ray_cast(Vector((0, .7, shoulder - .10)), Vector((0, -1, 0)))[0]
    wings = []
    for sign in (1, -1):
        def on_back(u, v, height, base):
            along, rise = (v - .2) * .96 * .80, (1 - u) * .40 * .85
            tilt = np.radians(52)
            x = .035 + along * np.cos(tilt) - rise * np.sin(tilt) * .55
            z = along * np.sin(tilt) + rise * np.cos(tilt)
            y = back.y + .055 + .20 * np.maximum(x, 0) ** 1.6 + height
            return np.stack([x * sign, y, shoulder - .20 + z], -1)
        o = praba.cut(h, "Praba", (64, 150), on_back, 4200, neck, box=(0, .19, 1, 1), thick=.006)
        wings.append(o)
    hub = Sheet.cut(pundak, h, "Praba", (40, 40), lambda u, v, height, base: np.stack([(u - .67) * .30, back.y + .075 + height * .35 - base * .35, shoulder - .12 + (v - .42) * .30], -1), 900, neck, box=(.38, .1, .95, .85))
    wings.append(hub)
    for o in wings:
        h.bind(o, lambda co: dict(chest=1))
    made["Praba"] = h.merge(wings, "Praba")


def band(h, sheet):
    """The band at the back of the crown, straightened into a strip that repeats."""
    rows, cols = sheet.edge.shape
    take = np.r_[int(cols * .83):cols, 0:int(cols * .17)]
    wide, tall = 512, 96
    maps = []
    for img in (sheet.look.node_tree.nodes, ):
        for node in (n for n in img if n.type == "TEX_IMAGE"):
            px = np.empty(rows * cols * 4, np.float32)
            node.image.pixels.foreach_get(px)
            maps.append(px.reshape(rows, cols, 4)[..., :3])
    strips = [np.zeros((tall, wide, 3)) for _ in maps]
    middle = []
    for c in take:
        on = np.nonzero(sheet.edge[:int(rows * .3), c] > 0)[0]
        middle.append((on.min(), on.max()) if len(on) else (np.nan, np.nan))
    middle = np.array(middle, float)
    fit = [np.polyval(np.polyfit(np.nonzero(~np.isnan(m))[0], m[~np.isnan(m)], 2), np.arange(len(take))) for m in middle.T]
    for i in range(wide):
        k = int(i / wide * len(take))
        at = np.clip(np.linspace(fit[0][k] + 2, fit[1][k] - 2, tall).astype(int), 0, rows - 1)
        for strip, px in zip(strips, maps):
            strip[:, i] = px[at, take[k]]
    colour, normal = (s if s[..., 2].mean() < .6 else None for s in strips), None
    colour = next(c for c in colour if c is not None)
    normal = next(s for s in strips if s[..., 2].mean() >= .6)
    return h.material("WayangPita", map=Sheet.image("Pita", colour), normal=Sheet.image("Pita_n", normal), metallic=.75, rough=.36)
