"""Akik weapons. Blades point along -Y and the grip sits on the origin."""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import akiklib as ak


def blade(b, outline, look, thick=.016, inset=.62):
    """Faceted stone blade: outline is (forward, up), the ridge follows its middle."""
    n = len(outline)
    cu = [sum(sorted((p[1] for p in outline), key=lambda u: abs(u - q[1]))[:n]) / n for q in outline]
    edge = [(0, -f, u) for f, u in outline]
    ridge = [(-f, c + (u - c) * inset) for (f, u), c in zip(outline, cu)]
    v = edge + [(thick, y, z) for y, z in ridge] + [(-thick, y, z) for y, z in ridge]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces += [(i, j, n + j, n + i), (j, i, 2 * n + i, 2 * n + j)]
    faces += [tuple(range(n, 2 * n)), tuple(reversed(range(2 * n, 3 * n)))]
    b.add(v, faces, look)


def grip(b, back=.10, front=.07, look="wood"):
    b.beam((0, back, -.012), (0, -front, 0), .017, look, 6)
    b.beam((0, back + .03, -.03), (0, back, -.012), .024, "gold", 6)
    b.beam((0, -front, 0), (0, -front - .02, 0), .028, "gold", 6)


def kujang(b):
    grip(b)
    # Hooked beak, two notches along the spine and a swelling belly.
    blade(b, [(.09, -.018), (.20, -.034), (.32, -.058), (.42, -.052), (.52, -.004), (.60, .085), (.565, .075), (.50, .045),
              (.43, .034), (.41, .052), (.375, .036), (.34, .054), (.30, .034), (.20, .022), (.09, .018)], "GemHijau")
    for f in (.25, .31, .37):
        b.box((0, -f, -.012), (.04, .018, .018), "gold")


def golok(b):
    grip(b, .12, .08)
    blade(b, [(.10, -.022), (.30, -.05), (.52, -.085), (.68, -.075), (.80, .01), (.74, .036), (.50, .03), (.10, .022)], "GemMerah", .02)
    b.box((0, -.115, 0), (.05, .03, .08), "gold")


def cincin(b):
    """Ring gauntlet with a short opal blade, worn on each hand."""
    b.box((0, .0, 0), (.075, .05, .085), "gold", .9)
    b.box((0, .06, .0), (.06, .10, .07), "batik", .85)
    blade(b, [(.03, -.02), (.20, -.03), (.44, .0), (.20, .03), (.03, .02)], "GemKalimaya", .014)
    for s in (-1, 1):
        b.beam((s * .03, -.02, 0), (s * .055, -.13, .0), .008, "GemKalimaya", 4)


def toya(b):
    b.beam((0, .80, 0), (0, -.80, 0), .019, "wood", 6)
    for s in (-1, 1):
        for i, look in enumerate(("GemPancawarna", "GemHijau", "GemMerah", "GemKalimaya", "GemPancawarna")):
            y = s * (.54 + i * .07)
            b.beam((0, y, 0), (0, y + s * .052, 0), .03 + .004 * (i % 2), look, 6)
            b.beam((0, y + s * .052, 0), (0, y + s * .07, 0), .034, "gold", 6)
        blade(b, [(-s * .89, -.02), (-s * .98, -.035), (-s * 1.10, 0), (-s * .98, .035), (-s * .89, .02)][::s], "GemPancawarna")


def golok_kabut(b):
    grip(b, look="ink")
    blade(b, [(.09, -.02), (.35, -.05), (.60, -.05), (.72, .02), (.45, .025), (.09, .02)], "GemKabut", .014)


def gada(b):
    b.beam((0, .25, 0), (0, -.55, 0), .03, "wood", 6)
    b.beam((0, -.45, 0), (0, -.62, 0), .07, "iron", 7)
    b.beam((0, -.62, 0), (0, -.85, 0), .12, "GemKabut", 7)
    b.beam((0, -.85, 0), (0, -.95, 0), .06, "iron", 7)


def kujang_kabut(b):
    b.at(scale=1.7)
    grip(b, look="ink")
    blade(b, [(.09, -.018), (.20, -.034), (.32, -.058), (.42, -.052), (.52, -.004), (.60, .085), (.50, .045),
              (.43, .034), (.41, .052), (.375, .036), (.34, .054), (.30, .034), (.20, .022), (.09, .018)], "GemKabut")


def shard(b):
    b.loft([(0, 0, .0, .02, .02), (0, 0, .16, .11, .11), (0, 0, .30, .09, .09), (0, 0, .52, .01, .01)], "GemPancawarna", 6)


WEAPONS = dict(Kujang=kujang, Golok=golok, Cincin=cincin, Toya=toya, GolokKabut=golok_kabut, Gada=gada, KujangKabut=kujang_kabut, Serpihan=shard)

if __name__ == "__main__":
    ak.reset()
    made = []
    for name, fn in WEAPONS.items():
        b = ak.Builder()
        fn(b)
        obj = b.build(name)
        ak.export_fbx([obj], name)
        made.append(obj)
    for i, obj in enumerate(made):
        obj.location.z = -i * .32
    ak.bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ak.HERE, "weapons.blend"))
    if "--" in sys.argv:
        ak.render_sheet(sys.argv[-1] + "/weapons.png", made, (1, -.12, .25), (1100, 1100))
