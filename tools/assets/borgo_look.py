"""Everything of the map "Borgo" that nobody walks on: doors and windows, lanterns, laundry, flowers, the gates and the streets behind them,
the hills of the surroundings and the traces of time."""
import math

import numpy as np

import fischerdorf as harbour
import map_edges as edges
import map_kit as kit
import stones
import wadi_parts as parts
from borgo_parts import BEAM, BROWN, CREAM, GREEN, HONEY, IRON, OCHRE, OLIVE, PALE, ROSE, STONE, STRIPES, TERRACOTTA, far_home, pitched
from map_finish import Weather, countryside, fractal, landscape, mix, tuft
from map_plan import Walk
from map_kit import CONCRETE, METAL, WOOD, around, ground, mesh, random, shade
from map_scenery import GRASS, ROOF, RUBBLE, SETTS, STUCCO, cloth, cypress, gabled, leaf_cards, tree
from plants import own_numbers
from wadi_parts import Fronts, arch_ring, awning, door, lantern, lay_face, panel

LOW, MIDDLE, HIGH = 0.0, 1.6, 3.2
TINTS = (OCHRE, HONEY, CREAM, PALE, ROSE, TERRACOTTA)
WOODS = (GREEN, BROWN, OLIVE)


class Sharp(kit.Face):
    """Wall whose parts have no rounded edges. On windows nobody sees the difference, and there are hundreds of them."""

    def box(self, a0, y0, a1, y1, out0, out1, material, tint=(255, 255, 255), bevel=0.0, step=None):
        if out0 >= 0 and out1 - out0 < 0.05:
            self.flat(a0, y0, a1, y1, out1, material, tint)  # bars between the panes
        else:
            super().box(a0, y0, a1, y1, out0, out1, material, tint, 0, step)


def window(face, *args):
    sharp = Sharp.__new__(Sharp)
    sharp.__dict__.update(face.__dict__)
    parts.window(sharp, *args)


# ---------- Fronts ----------

def floor(plan, face, a):
    """Height of the street in front of a wall, steps included."""
    x, _, z = face.point(a, 0, 0.35)
    tops = [high[1] for low, high, kind in plan.boxes if kind in ("ground", "stairs") and low[0] <= x <= high[0] and low[2] <= z <= high[2]]
    return max(tops) if tops else 0.0


def fronts(plan, town):
    free, walk = Fronts(plan), Walk(plan)
    places = np.array(walk.nodes)[sorted(walk.flood(walk.nearest(*plan.spawns[0]["position"])))]

    def within_reach(face, a, level):
        """Whether somebody can jump up to there, from a stair, a gallery or something low."""
        x, _, z = face.point(a, 0)
        return ((np.hypot(places[:, 0] - x, places[:, 2] - z) < 2.4) & (places[:, 1] > level - 3.25) & (places[:, 1] < level + 1.5)).any()

    def gallery(face, a, sill):
        """Floor of a gallery that would lie across a window in the wall or right below it, or None."""
        x, _, z = face.point(a, 0, 0.5)
        beside = np.hypot(places[:, 0] - x, places[:, 2] - z) < 0.8
        found = places[beside & (places[:, 1] > sill - 0.6) & (places[:, 1] < sill + 1.3), 1]
        return found.max() if len(found) else None

    walls = [(low, high, shutters, material) for low, high, shutters, material, _ in town.houses]
    walls += [(np.array((16.0, 0, 2.0)), np.array((33.6, 7.9, 14.0)), GREEN, STUCCO), (np.array((14.0, 1.6, -17.0)), np.array((15.0, 7.4, 1.0)), GREEN, STUCCO)]

    def sign(x, z, side, letter, up=2.0):
        for low, high, _, _ in walls:
            face = lay_face(low, high, side)
            place = (x, z) if face.axis == 0 else (z, x)
            if abs(face.plane - place[0]) < 0.05 and face.start + 0.4 < place[1] < face.end - 0.4:
                y = floor(plan, face, place[1]) + up
                free.take(face, place[1], y - 0.45, 0.9, 0.9)
                face.box(place[1] - 0.4, y - 0.4, place[1] + 0.4, y + 0.4, -0.02, 0.05, "base:tiles", (252, 246, 232), 0.012)
                face.mark(letter, place[1], y, 0.62, 0.62, (158, 60, 42), 0.98, 0.056)
                return
        print(f"   no wall for the sign {letter} at {x}, {z}")

    for args in ((-26, 21, "-x", "a"), (-1, 8, "+z", "a"), (1.6, 8, "+z", "b"), (27, 20.6, "+x", "b"), (-5, -3, "+x", "a"), (10, -3, "+z", "b"), (-5, -24, "-z", "a"), (12, -24, "-z", "b")):
        sign(*args)
    for number, (low, high, shutters, material) in enumerate(walls):
        rng = own_numbers((low[0] + high[0]) / 2, (low[2] + high[2]) / 2, 31)
        for face in around(low, high):
            length = face.end - face.start
            if length < 1.3:
                continue
            foot(plan, free, face, material)
            eaves(plan, free, face, material)
            count, had = max(1, round(length / 2.85)), False
            for i in range(count):
                a = face.start + (i + 0.5) * length / count + rng.uniform(-0.12, 0.12)
                y, luck = floor(plan, face, a), rng.random()
                if not had and luck < 0.38 and free.free(face, a, y + 0.02, 1.85, 2.6, 0.7):
                    tint = (BROWN, GREEN, (92, 58, 40), OLIVE)[int(rng.integers(0, 4))]
                    door(face, a, y, 1.15, 2.25, tint, STONE, studs=number % 4 == 0)
                    free.take(face, a, y, 1.8, 2.6)
                    had = True
                    if rng.random() < 0.6 and not within_reach(face, a + 1.2, y + 3.3) and free.free(face, a + 1.2, y + 2.95, 0.3, 0.7, 0.6):
                        lantern(face, a + 1.2, y + 3.4)
                        free.take(face, a + 1.2, y + 2.8, 0.4, 0.7)
                elif free.free(face, a, y + 1.02, 1.95, 1.45, 0.4):
                    state = "barred" if rng.random() < 0.5 else str(rng.choice(("open", "shut")))
                    # Beside the table on the loggia the wall stays plain. The parapet would hide half of a window there.
                    if not (face.axis == 0 and abs(face.plane + 14) < 0.1 and -21.4 < a < -18.5):
                        window(face, a, y + 1.12, 0.85, 1.2, shutters, state != "barred", state)
                    free.take(face, a, y + 1.0, 1.9, 1.45)
                for level in (y + 3.3, y + 5.7):
                    stand = gallery(face, a, level + 0.1)
                    if stand is not None:
                        # The walls of the loggia stay plain, along the other galleries windows sit at their usual height.
                        if stand > 5:
                            continue
                        level = stand + 1.02
                    if face.top - level > 1.5 and free.free(face, a, level, 1.95, 1.45, 0.5):
                        near = within_reach(face, a, level)
                        window(face, a, level + 0.1, 0.82, 1.25, shutters, False, ("shut", "barred")[i % 2] if near else None)
                        free.take(face, a, level, 1.9, 1.45)
                        if not near and rng.random() < 0.3:
                            window_box(face, a, level + 0.02, rng)
                    elif face.top - level > 0.8 and rng.random() < 0.3 and free.free(face, a, level, 0.7, 0.66, 0.3):
                        parts.niche_window(face, a, level + 0.05, 0.42)
                        free.take(face, a, level, 0.7, 0.66)
    return free


def window_box(face, a, y, rng):
    """Box with geraniums below a window, out of reach."""
    face.box(a - 0.42, y - 0.2, a + 0.42, y - 0.02, 0.0, 0.2, ROOF, (236, 200, 180), 0.012)
    count = 34
    places = np.array([face.point(a + rng.uniform(-0.42, 0.42), y + rng.uniform(-0.06, 0.16), rng.uniform(0.06, 0.24)) for _ in range(count)])
    facing = np.tile(face.normal * 1.2 + (0, 0.9, 0), (count, 1))
    green = np.arange(count) % 2 == 0
    leaf_cards(places[green], facing[green], 0.2, (108, 140, 76), rng.uniform(0.75, 1.05, green.sum()))
    leaf_cards(places[~green], facing[~green], 0.17, ((214, 52, 48), (228, 92, 122), (236, 226, 214))[int(rng.integers(0, 3))], rng.uniform(0.85, 1.1, (~green).sum()))


def foot(plan, free, face, material):
    """Course of field stones along the lowest part of plastered walls."""
    if material != STUCCO:
        return
    count = max(1, round((face.end - face.start) / 1.2))
    cuts = np.linspace(face.start, face.end, count + 1)
    for a, b in zip(cuts, cuts[1:]):
        ends = (a + 0.05, (a + b) / 2, b - 0.05)
        heights = [floor(plan, face, p) for p in ends]
        y = min(heights)
        if max(heights) - y > 0.45 or free.solid([face.point(p, max(heights) + 0.3, 0.08) for p in ends]).any() or not free.solid([face.point(p, max(heights) + 0.6, -0.05) for p in ends]).all():
            continue
        face.box(a, y - 0.02, b, max(heights) + 0.52, -0.02, 0.022, RUBBLE, shade(STONE, 0.94), 0, 1.6)


def eaves(plan, free, face, material):
    """Moulding below the roof and a gutter of copper with a pipe."""
    size = plan.size
    if abs(face.plane) > (size[0] if face.axis == 0 else size[1]) - 0.1:
        return
    count = max(1, round((face.end - face.start) / 1.5))
    cuts = np.linspace(face.start, face.end, count + 1)
    start = None
    for a, b in [*zip(cuts, cuts[1:]), (face.end, None)]:
        open_ = b is not None and not free.solid([face.point(p, face.top - 0.15, 0.1) for p in (a + 0.05, b - 0.05)]).any()
        if open_ and start is None:
            start = a
        elif not open_ and start is not None:
            face.box(start, face.top - 0.26, a, face.top - 0.02, -0.02, 0.1, STUCCO, STONE, 0, 1.6)
            start = None


def marks_of_life(plan, free):
    """Climbing plants, awnings, laundry between the houses and wires."""
    def on(x, z, side):
        for low, high, kind in plan.boxes:
            if kind not in (STUCCO, RUBBLE) or high[1] - low[1] < 3:
                continue
            face = lay_face(low, high, side)
            plane, along = (x, z) if face.axis == 0 else (z, x)
            if abs(face.plane - plane) < 0.05 and face.start < along < face.end:
                return face, along
        return None

    for x, z, side, wide, high, tint in ((-26, 6.0, "+x", 1.8, 4.2, (222, 84, 146)), (-4.5, 17.4, "+x", 2.0, 4.6, (206, 72, 128)), (0, -9.4, "-x", 1.8, 4.4, (236, 150, 80)), (15, -6.4, "+x", 2.2, 4.0, (222, 84, 146)),
                                         (6.4, 22, "+z", 2.2, 4.8, (206, 72, 128)), (4, -12.5, "-x", 1.7, 3.8, (120, 150, 80)), (18, 25, "-x", 1.8, 3.6, (236, 150, 80)), (-9, 29, "+x", 2.0, 3.8, (222, 84, 146)), (27, 16.4, "+x", 1.7, 4.2, (120, 150, 80))):
        found = on(x, z, side)
        if not found:
            continue
        face, a = found
        y = floor(plan, face, a)
        harbour.flowers(face, a, y, wide, high, tint)
    for a, b in (((-4.4, 5.6, 19.4), (-0.6, 5.4, 19.4)), ((-4.4, 5.4, 16.6), (-0.6, 5.7, 16.6)), ((-32.9, 5.8, 15.0), (-26.1, 5.5, 15.0)), ((0.1, 7.7, -14.6), (3.9, 7.6, -14.6)), ((-3.9, 7.6, -18.4), (-0.1, 7.4, -18.4)), ((27.1, 5.4, 18.4), (31.9, 5.3, 18.4)), ((-25.9, 6.2, 3.4), (-19.1, 6.0, 3.4))):
        laundry(np.array(a), np.array(b))
    for a, b in (((-26, 6.4, 13.4), (-33, 6.0, 12)), ((-4.6, 6.2, 21.4), (-0.4, 6.4, 21.0)), ((-5, 6.6, -2), (3, 6.2, 4.2)), ((9.2, 6.8, -3.2), (10, 6.9, 1.2)), ((-17, 5.2, 24), (-14, 5.0, 26.4)), ((4, 7.6, -23.9), (6, 7.0, -32)), ((27, 6.2, 21.5), (32, 6.0, 21.5))):
        for shift in (0, 0.09):
            edges.hanging((np.array(a, dtype=float), np.array(b, dtype=float)), 0.3 + shift, 0.01, (48, 46, 46), METAL, 7)


def laundry(a, b):
    """Line across an alley, high above all heads."""
    way, long = kit.unit(b - a), np.linalg.norm(b - a)
    rope = [a + (b - a) * t - (0, 0.8 * t * (1 - t) * 0.6, 0) for t in np.linspace(0, 1, 9)]
    edges.strand(rope, 0.008, "cloth", (224, 220, 208), 4)
    place = 0.5
    while place < long - 0.9:
        wide, deep = random.uniform(0.45, 0.85), random.uniform(0.5, 0.85)
        p, q = (a + (b - a) * t - (0, 0.8 * t * (1 - t) * 0.6 + 0.01, 0) for t in (place / long, (place + wide) / long))
        out = np.cross(way, (0, 1, 0)) * random.uniform(-0.1, 0.1)
        tint = ((246, 242, 232), (236, 190, 168), (196, 212, 222), (240, 222, 168), (176, 192, 160))[int(random.integers(0, 5))]
        cloth([p, q, q + out - (0, deep, 0), p + out - (0, deep, 0)], tint, None, 0.02, 5, 4)
        place += wide + random.uniform(0.1, 0.4)


# ---------- Ends of the area ----------

def gate(side):
    """Gate of the town at one end of the lower street. The road goes on behind a chain."""
    x0, x1 = sorted((side * 36.12, side * 37.4))
    y = 7.4
    tone = shade(STONE, 0.98)
    low, high, middle, half, spring = 21.0, 33.2, 27.0, 2.3, 3.0
    for a, b in ((low, middle - half), (middle + half, high)):
        mesh.box((x0, -0.5, a), (x1, y, b), RUBBLE, tone, 0.03, 0.9, ("-y",))
    inner = lay_face((x0, 0, low), (x1, y, high), "-x" if side > 0 else "+x")
    turns = np.linspace(0, math.pi, 17)
    for t0, t1 in zip(turns, turns[1:]):
        outline = [(middle - math.cos(t) * half, spring + math.sin(t) * half) for t in (t0, t1)]
        mesh.extrude([*outline, (outline[1][0], y), (outline[0][0], y)], x0, x1, 0, RUBBLE, tone)
    arch_ring(inner, middle, spring, half, 0.45, -0.05, 0.07, CONCRETE, STONE, 17)
    for s in (-1, 1):
        for i in range(8):
            p, q = sorted((middle + s * half, middle + s * (half + (0.36 if i % 2 else 0.52))))
            inner.box(p, spring * i / 8 + 0.006, q, spring * (i + 1) / 8 - 0.006, -0.05, 0.06, CONCRETE, shade(STONE, random.uniform(0.88, 1.02)), 0.012)
        # Wing of the gate, wide open
        hinge = np.array((side * 37.42, 0, middle + s * (half - 0.05)))
        for k in range(7):
            p = hinge + (side * k * 0.3, 0, 0)
            mesh.box(p + (0, 0.06, -0.05), p + (side * 0.29, 3.0, 0.05), WOOD, shade(BROWN, random.uniform(1.1, 1.4)), 0)
        for h in (0.6, 2.4):
            mesh.box(hinge + (0, h, -0.07), hinge + (side * 2.1, h + 0.12, 0.07), METAL, IRON, 0)
    inner.box(low, y - 0.5, high, y - 0.25, -0.05, 0.14, STUCCO, STONE, 0.02, 1.2)
    for a in np.arange(low + 0.2, high - 0.8, 1.5):
        mesh.box((x0, y, a), (x1, y + 0.9, a + 0.85), RUBBLE, tone, 0.03, 0.9)
    lantern(inner, middle - half - 0.95, 3.6)
    lantern(inner, middle + half + 0.95, 3.6)
    # Coat of arms above the arch
    panel(inner, [(middle - 0.5, 6.6), (middle + 0.5, 6.6), (middle + 0.5, 6.0), (middle + 0.3, 5.7), (middle, 5.55), (middle - 0.3, 5.7), (middle - 0.5, 6.0)], 0.0, 0.1, CONCRETE, STONE)
    panel(inner, [(middle - 0.38, 6.5), (middle, 6.5), (middle, 5.7), (middle - 0.22, 5.8), (middle - 0.38, 6.05)], 0.09, 0.115, STUCCO, (168, 60, 46))
    a, b = (side * 36.3, middle + half - 0.3), (side * 36.3, middle - half + 0.3)
    harbour.chains(*((a, b) if side > 0 else (b, a)), 0.0)


def parapet():
    """Balustrade on the edge of the hill, with the view over the valley."""
    z = 32.16
    # It ends at both walls of the house that stands on the edge.
    raster = np.arange(-35.9, 36.2, 3.12)
    posts = [*(x for x in raster if x < -14.5), -14.2, -8.8, *(x for x in raster if x > -8.5)]
    turned = stones.moulded([(0, 0.09), (0.06, 0.06), (0.2, 0.115), (0.32, 0.1), (0.5, 0.05), (0.56, 0.085)], 1)
    for x in posts:
        mesh.box((x - 0.2, -0.05, z - 0.02), (x + 0.2, 1.02, z + 0.38), STUCCO, shade(STONE, random.uniform(0.9, 1.0)), 0.02, 0.7)
        mesh.box((x - 0.25, 1.02, z - 0.05), (x + 0.25, 1.12, z + 0.43), STUCCO, STONE, 0.02)
    for i, (p, q) in enumerate(zip(posts, posts[1:])):
        if q - p > 4:
            continue
        mesh.box((p + 0.2, -0.05, z + 0.02), (q - 0.2, 0.2, z + 0.34), STUCCO, shade(STONE, 0.95), 0.012, 0.8)
        mesh.box((p + 0.2, 0.76, z), (q - 0.2, 0.92, z + 0.36), STUCCO, STONE, 0.02, 0.8)
        if i % 3 == 1:
            mesh.box((p + 0.2, 0.15, z + 0.06), (q - 0.2, 0.8, z + 0.3), STUCCO, CREAM, 0, 0.9, ("-y", "+y"))
            continue
        count = max(1, round((q - p - 0.4) / 0.39))
        for k in range(count):
            x = p + 0.2 + (q - p - 0.4) * (k + 0.5) / count
            if random.random() < 0.02:
                continue
            mesh.lathe((x, 0.2, z + 0.18), (0, 1, 0), turned, STUCCO, shade(STONE, random.uniform(0.88, 1.02)), 8, False, exact=True)
        if i % 6 == 2:
            urn(p, z + 0.18, 1.12)


def urn(x, z, y):
    profile = stones.moulded([(0, 0.14), (0.05, 0.08), (0.12, 0.1), (0.3, 0.22), (0.42, 0.24), (0.46, 0.27)], 2)
    mesh.lathe((x, y, z), (0, 1, 0), profile, ROOF, (240, 206, 184), 18, exact=True)
    for _ in range(4):
        tuft((x + random.uniform(-0.08, 0.08), y + 0.42, z + random.uniform(-0.08, 0.08)), 0.4, (112, 140, 78), random)


def northern_street(plan):
    """The houses on the northern side of the upper street, with alleys between them that go on uphill."""
    rows = [(-22.0, -18.2, 8.6, OCHRE, GREEN), (-11.0, -4.6, 8.8, ROSE, GREEN), (-1.8, 6.0, 9.4, HONEY, BROWN), (6.0, 13.2, 8.2, CREAM, GREEN), (16.0, 20.4, 9.0, TERRACOTTA, OLIVE), (23.0, 33.2, 8.6, PALE, GREEN)]
    for x0, x1, top, tint, shutters in rows:
        low, high = np.array((x0, HIGH - 0.1, -42.0)), np.array((x1, top, -32.3))
        mesh.box(low, high, STUCCO, tint, 0.02, 1.2, ("-y", "-z"))
        pitched(x0, -42, x1, -32.3, top, shade((255, 244, 232), random.uniform(0.86, 1.0)), tint)
        face, rng = lay_face(low, high, "+z"), own_numbers(x0, -37, 5)
        face.box(x0, HIGH - 0.05, x1, HIGH + 0.52, -0.02, 0.03, RUBBLE, shade(STONE, 0.94), 0, 1.6)
        face.box(x0, top - 0.28, x1, top - 0.02, -0.02, 0.1, STUCCO, STONE, 0, 1.6)
        count = max(2, round((x1 - x0) / 2.6))
        gate_at = int(rng.integers(0, count))
        for i in range(count):
            a = x0 + (i + 0.5) * (x1 - x0) / count
            if i == gate_at:
                door(face, a, HIGH, 1.2, 2.3, BROWN if shutters == GREEN else GREEN, STONE, studs=False)
                if x1 - x0 > 5:
                    awning(face, a, HIGH + 3.1, 2.2, 1.0, *STRIPES[int(rng.integers(0, 3))])
                    plan.hidden(face.point(a - 1.15, HIGH + 2.45, 0), face.point(a + 1.15, HIGH + 3.12, 1.02), "canopy")
            else:
                state = "barred" if rng.random() < 0.5 else "open"
                window(face, a, HIGH + 1.12, 0.85, 1.2, shutters, state == "open", state)
            if top - HIGH > 5.0:
                window(face, a, HIGH + 3.55, 0.82, 1.25, shutters, False)
                if rng.random() < 0.5:
                    window_box(face, a, HIGH + 3.5, rng)
        for side in ("-x", "+x"):
            flank = lay_face(low, high, side)
            for z in (-35.2, -39.0):
                window(flank, z, HIGH + 3.4, 0.82, 1.25, shutters, False)
        face.dirt(x0, x1, HIGH, 0.5, 0.6)
        if rng.random() < 0.7:
            lantern(face, x0 + 0.5, HIGH + 3.5)
    edges.patch(-36, -32.5, 36, -31.98, HIGH - 0.012, SETTS, shade(STONE, 0.94), 2)
    for x0, x1 in ((-18.2, -14.0), (-4.6, -1.8), (13.2, 16.0), (20.4, 23.0)):
        edges.patch(x0, -35, x1, -31.98, HIGH - 0.012, SETTS, shade(STONE, 0.94), 2)
        for i in range(16):
            mesh.box((x0, HIGH - 0.2, -35 - (i + 1) * 0.5), (x1, HIGH + 0.16 * (i + 1), -35 - i * 0.5), CONCRETE, shade(STONE, random.uniform(0.84, 1.0)), 0, 2, ("-y", "-z"))
        edges.patch(x0 - 4, -52, x1 + 4, -43, HIGH + 2.55, SETTS, shade(STONE, 0.94), 3)
        if x1 - x0 > 9:
            harbour.chains((x0 + 0.1, -32.3), (x1 - 0.1, -32.3), HIGH)
        else:
            edges.picket_fence((x0 + 0.02, -32.3), (x1 - 0.02, -32.3), 1.15, HIGH, tint=(150, 110, 80), missing=0.05, broken=0.05)
        laundry(np.array((x0, 7.0, -36.4)), np.array((x1, 6.9, -36.4)))


def height_outside(x, z, r):
    """The town sits on a ridge: it rises in the north and falls into a wide valley in the south."""
    x, z, r = (np.asarray(v, dtype=float) for v in (x, z, r))
    street = np.where(z < -24, HIGH, np.where(z < 12, MIDDLE, LOW)) - 0.15
    north = 12 * np.clip((-z - 34) / 60, 0, 1) ** 0.9
    sides = -22 * np.clip((np.abs(x) - 62) / 90, 0, 1) ** 0.85
    south = np.clip((z - 32.4) / 0.8, 0, 1) * (-5.5) - 24 * np.clip((z - 33) / 85, 0, 1) ** 0.75
    back = -22 * np.clip((-z - 110) / 90, 0, 1)
    rolling = np.clip((r - 60) / 80, 0, 1) * (9 * fractal(x, z, 90, 61, 4) + 2.5 * fractal(x, z, 28, 62, 3))
    ridge = np.clip((r - 170) / 250, 0, 1) ** 1.3 * (52 + 34 * fractal(x, z, 140, 63, 5))
    return street + north + np.maximum(sides + south, -30) + back + rolling + ridge


def level(x, z):
    return float(height_outside(np.array([x]), np.array([z]), np.array([math.hypot(x, z)]))[0])


def surroundings():
    """Tuscan hills: fields, vines, olives, rows of cypresses, farms and a second town far away."""
    mesh.group = "far"
    meadow, straw, scrub, wood = (142, 146, 84), (196, 176, 110), (106, 116, 66), (74, 90, 54)

    def color(x, z, y, slope):
        base = mix(meadow, straw, np.clip(0.5 + 0.9 * fractal(x, z, 70, 64, 4), 0, 1))
        base = mix(base, scrub, np.clip(1.3 * fractal(x, z, 36, 65, 4), 0, 0.8))
        base = countryside(base, x, z, 78, 66, -0.02, ((206, 184, 112), (128, 142, 76), (170, 150, 92), (112, 128, 66), (152, 122, 84), (214, 196, 128), (94, 116, 60)), 40.0, 0.85)
        base = mix(base, wood, np.clip(2.2 * fractal(x, z, 80, 67, 4) - 0.5, 0, 0.85) * np.clip((np.hypot(x, z) - 90) / 60, 0, 1))
        road = np.clip(1.5 - np.abs(z - 92 - 24 * np.sin(x / 38) - 0.12 * x) / 2.6, 0, 1) * (z > 60)
        base = mix(base, (222, 206, 170), 0.85 * road)
        return base * (1 + 0.08 * fractal(x, z, 6, 68, 3))[..., None]

    landscape((36.1, 32.5), 520, height_outside, color, 160, 40, 1.8)
    edges.turf(70, GRASS, (0.13, 0.17, 0.055), 0.9)
    # Wall that carries the edge of the town, with buttresses
    mesh.box((-60, -9, 31.9), (60, -0.03, 32.62), RUBBLE, shade(STONE, 0.9), 0, 2.4, ("-y",))
    for x in np.arange(-57, 58, 6.0):
        mesh.box((x - 0.5, -9, 32.5), (x + 0.5, -1.6, 33.4), RUBBLE, shade(STONE, 0.86), 0.05, 2.4, ("-y",))
    for side in (-1, 1):
        a, b = sorted((side * 36, side * 62))
        mesh.box((a, -9, 21.6), (b, -0.03, 32.5), RUBBLE, shade(STONE, 0.9), 0, 3, ("-y",))
        edges.patch(a, 21.6, b, 32.5, -0.012, SETTS, shade(STONE, 0.94), 3)
        x0, x1 = sorted((side * 39.5, side * 61.5))
        edges.ragged_wall((x0, 32.0), (x1, 32.0), ((0, 1.0), (0.3, 0.9), (0.5, 1.05), (1, 0.95)), 0.4, RUBBLE, STONE, shade(STONE, 0.8), 0.0, seed=40 + side, rough=0.05)
    rows = [(-49.5, 12.6, 11, 9, LOW, 6.6, ROSE), (-61.5, 12.8, 11, 8.8, LOW, 7.4, OCHRE), (38.4, 12.4, 10, 9.2, LOW, 7.0, HONEY), (49.2, 12.8, 11.5, 8.8, LOW, 6.4, CREAM), (-75, 20, 10, 9, -4, 7, PALE), (66, 19, 10, 9, -3, 7, TERRACOTTA),
            (-46.8, -31, 10.4, 9, HIGH, 5.8, TERRACOTTA), (-58, -20.5, 9.5, 9.5, HIGH - 0.6, 6.4, HONEY), (-46.6, -7, 10, 9.5, MIDDLE, 6.6, OCHRE), (-46.4, 3, 10, 8.6, MIDDLE, 6.0, CREAM),
            (36.6, -32, 10, 9.4, HIGH, 5.4, CREAM), (36.6, -21.6, 10, 9.6, MIDDLE, 7.4, OCHRE), (36.6, -11, 10, 10, MIDDLE, 6.4, ROSE), (36.6, 0, 10, 11.4, MIDDLE, 6.0, PALE), (48.4, -26, 10, 10, HIGH, 6.2, TERRACOTTA), (48.4, -12, 10, 10, MIDDLE, 7, HONEY)]
    for i, (x, z, w, d, y, h, tint) in enumerate(rows):
        if abs(x + w / 2) > 45 or z < 12:
            far_home(x, z, w, d, y, h, tint, WOODS[i % 3], own_numbers(x, z, 6), 1)
        else:
            gabled(x, z, x + w, z + d, y - 1, y + h, y + h + min(w, d) * 0.2, STUCCO, tint, along="x" if w > d else "z", shutters=WOODS[i % 3])
        if z in (12.6, 12.8, 12.4):
            face = lay_face((x, y, z), (x + w, y + h, z + d), "+z")
            door(face, x + w * 0.4, 0, 1.2, 2.3, BROWN, STONE, studs=False)
    rng = own_numbers(3, -60, 2)
    for z, n, shift in ((-54, 9, 0), (-66, 8, 4), (-79, 7, -3), (-93, 5, 2)):
        for i in range(n):
            x = -56 + shift + i * 112 / n + rng.uniform(-2, 2)
            w, d, h = rng.uniform(7.5, 10.5), rng.uniform(7.5, 9.5), rng.uniform(5.4, 8.4)
            y = level(x + w / 2, z + d / 2)
            far_home(x, z, w, d, y, h, TINTS[int(rng.integers(0, 6))], WOODS[i % 3], rng)
    # Towers of old families above the roofs
    for x, z, wide, high in ((-23, -60, 5.4, 27), (9, -71, 5.0, 33), (31, -57, 5.6, 24), (-43, -76, 5.0, 25), (54, -44, 5.0, 21)):
        y = level(x, z)
        low, up = np.array((x - wide / 2, y - 2, z - wide / 2)), np.array((x + wide / 2, y + high, z + wide / 2))
        mesh.box(low, up, RUBBLE, shade(STONE, rng.uniform(0.86, 1.0)), 0, 2.5, ("-y",))
        for face in around(low, up):
            face.box(face.start - 0.25, y + high - 0.4, face.end + 0.25, y + high, 0, 0.3, CONCRETE, STONE, 0)
            for a in np.linspace(face.start + 0.1, face.end - 0.1, 4):
                face.box(a - 0.42, y + high, a + 0.42, y + high + 1.0, -0.5, 0.25, RUBBLE, STONE, 0)
            for h in (high * 0.35, high * 0.62, high * 0.84):
                face.box((face.start + face.end) / 2 - 0.35, y + h, (face.start + face.end) / 2 + 0.35, y + h + 1.7, 0, 0.02, "cloth", (34, 32, 32), 0)
    # Cypresses, olives and farms
    for x, z, high in ((-31, 38.5, 9.5), (-27.6, 39.6, 11), (-23.6, 38.8, 8.8), (5.5, 40, 10.4), (8.6, 38.6, 9.2), (27.8, 39, 10.8), (31.0, 40.2, 9.4), (-52, 35.5, 9), (47, 36, 10), (-40.2, 34.6, 10.5), (41.4, 34.8, 9.8)):
        cypress(x, z, level(x, z) - 0.2, high)
    for x, z in ((-14, 41), (-3, 44), (16, 42), (21.5, 45), (-19, 47), (36, 44), (-38, 45), (12, 50)):
        tree(x, z, level(x, z) - 0.1, rng.uniform(4.4, 5.6), 2.2, (150, 164, 118), 0.2, 140, None)
    for i in range(34):
        x = -95 + i * 5.8
        z = 92 + 24 * math.sin(x / 38) + 0.12 * x
        for s in (-3.4, 3.4):
            if rng.random() < 0.8:
                cypress(x + rng.uniform(-0.5, 0.5), z + s, level(x, z + s) - 0.2, rng.uniform(6.5, 9.5), False)
    for x, z in ((-62, 74), (24, 78), (78, 96), (-24, 132), (112, 60), (-118, 88), (52, 150)):
        y = level(x, z)
        far_home(x, z, 14, 9, y, 5.6, TINTS[int(rng.integers(0, 6))], GREEN, rng)
        gabled(x + 14.4, z + 1, x + 21, z + 8, y - 2, y + 3.6, y + 5.2, RUBBLE, STONE, along="x", windows=False)
        for k in range(5):
            cypress(x - 3 - k * 0.4 + rng.uniform(-1, 1), z - 3 + k * 3.6, level(x - 3, z + k * 3.6) - 0.2, rng.uniform(7, 11), False)
    trees = []
    for _ in range(4000):
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(72, 230)
        x, z = math.cos(turn) * far, math.sin(turn) * far
        if len(trees) < 130 and not (z < -30 and abs(x) < 66 and far < 112) and (fractal(np.array([x]), np.array([z]), 80, 67, 4)[0] > 0.12 or rng.random() < 0.06):
            trees.append((x, level(x, z), z, rng.uniform(4.0, 7.5)))
    edges.thin_far_trees(trees, [(104, 118, 70), (132, 138, 92), (88, 104, 60)], rng, 0.0)
    # Rows of vines on the slope below the parapet
    for row in range(9):
        z = 54 + row * 3.0
        points = [(x, level(x, z), z) for x in np.arange(-34, 6, 2.5)]
        for p, q in zip(points, points[1:]):
            low, up = np.array(p), np.array(q)
            for wire in (0.8, 1.4):
                mesh.beam(low + (0, wire, 0), up + (0, wire, 0), 0.03, 0.03, WOOD, (150, 132, 112))
            mesh.beam(low, low + (0, 1.7, 0), 0.07, 0.07, WOOD, (150, 132, 112))
            count = 15
            places = low + (up - low) * rng.random((count, 1)) + np.stack([np.zeros(count), rng.uniform(0.5, 1.5, count), rng.uniform(-0.3, 0.3, count)], 1)
            leaf_cards(places, np.stack([rng.normal(0, 0.4, count), np.full(count, 0.5), rng.choice((-1.0, 1.0), count)], 1), 1.0, (112, 138, 70), rng.uniform(0.7, 1.05, count), 0.4, "broad")
    # Another town on a hill far away
    for i in range(46):
        turn, far = rng.uniform(0, 2 * math.pi), 34 * math.sqrt(rng.random())
        x, z = 150 + math.cos(turn) * far, 235 + math.sin(turn) * far * 0.6
        y = level(150, 235) + 15 - far * 0.42
        w, h = rng.uniform(7, 11), rng.uniform(6, 10)
        gabled(x, z, x + w, z + 8, y - 14, y + h, y + h + 2, STUCCO, TINTS[int(rng.integers(0, 6))], along="x", windows=False)
    y = level(150, 235) + 15
    mesh.box((151, y - 8, 233), (156, y + 28, 238), RUBBLE, STONE, 0, 6, ("-y",))
    edges.cart(-41.6, 29.4, 25, 0)
    edges.cart(42.4, 24.4, 160, 0)
    for x, z, y_ in ((-39.2, 23.4, 0), (39.4, 30.4, 0)):
        kit.wooden_crate(np.array((x - 0.5, y_, z - 0.5)), np.array((x + 0.5, y_ + 1.0, z + 0.5)), (255, 236, 208), braces=False)
    for x, z in ((-60, 30.4), (-52, 31.0), (59, 30.6), (50, 31)):
        cypress(x, z, 0, 8.5)
    mesh.group = "map"


# ---------- Traces of time ----------

def weather(plan):
    time = Weather(plan.boxes, plan.size)
    core = {STUCCO: (214, 180, 144), RUBBLE: (236, 222, 200)}
    time.edges(lambda kind: core.get(kind, (214, 180, 144)), (STUCCO,), 0.6, whole=lambda x, z: 8 <= z <= 11.5 and (-13.7 < x < -6.9 or 10.5 < x < 16.3))
    time.dirt((250, 242, 228), 0.65, 0.8, 0.5, wall=0.4)
    time.weeds(0.1, (134, 148, 82), 0.2)
    time.scatter("joints", 44, (0.8, 1.7), alpha=0.9)
    time.scatter("blotch", 26, (1.6, 3.2), (236, 222, 196), 0.5)
    time.scatter("litter", 14, (1.0, 1.8), alpha=0.9)
    time.scatter("damp", 9, (1.4, 2.8), alpha=0.7)
    time.scatter("repair", 6, (1.2, 1.9), (214, 200, 178), 0.9)
    for x, z in ((-23, 11), (2, 9.8), (29.4, 17), (-2.4, 24), (-18, -29), (22, -8), (-24, -10), (28, -28)):
        y = float(plan.height(np.array(x), np.array(z)))
        ground("grime", x, z, 3.4, 3.4, random.uniform(0, 360), y, alpha=0.5)
    for x, z in ((-29.6, 23.4), (12.6, 24.6), (-7.6, 0.4), (-20.4, -29.6), (24.4, -8.6)):
        ground("manhole", x, z, 0.75, 0.75, 0, float(plan.height(np.array(x), np.array(z))), tint=(210, 206, 198))
    decoration(plan, time)
    harm = edges.Damage(time)
    size = plan.size
    faces = [face for low, high, kind in plan.boxes if kind == STUCCO and high[1] - low[1] > 1.3 and max(high[0] - low[0], high[2] - low[2]) > 1.1 and low[1] < plan.height(np.array((low[0] + high[0]) / 2), np.array((low[2] + high[2]) / 2)) + 1 for face in around(low, high) if abs(face.plane) < (size[0] if face.axis == 0 else size[1]) - 0.1]
    harm.walls(faces, ("loss_1", "loss_2", "loss_3"), 0.16, (0.7, 1.6), 0.8, (0.6, 5.0), (216, 178, 140), (1.0, 1.0), 0.0075, "wear")
    harm.walls(faces, ("streak_1", "streak_2"), 0.24, (0.4, 0.9), (1.2, 2.0), (1.6, 5.5), (210, 192, 164), (0.3, 0.7), 0.005, "wear")
    harm.walls(faces, ("split_1", "split_2"), 0.08, (0.35, 0.6), 3.2, (1.1, 4.6), (250, 236, 214))
    harm.walls(faces, ("bullet", "chip"), 0.24, (0.13, 0.25), 1.0, (0.5, 2.8), (240, 222, 196))
    harm.walls(faces, "burst", 0.04, (0.9, 1.4), 0.5, (0.8, 2.6), (240, 222, 196))
    harm.walls(faces, "flakes", 0.1, (0.9, 1.7), 0.9, (0.6, 4.6), (230, 208, 176))
    harm.rubble([(236, 214, 184), (206, 140, 104), (214, 204, 186)], 0.03, (3, 7), 0.09, STUCCO, (STUCCO,), True)
    harm.ground("gravel", 16, (0.7, 1.4), (228, 214, 192), 0.9)
    harm.ground("rubbish", 12, (0.8, 1.3))
    harm.ground("roots", 14, (1.2, 2.2))


def decoration(plan, time):
    """Loose things at the foot of the walls."""
    rng, d = own_numbers(9, 9, 9), plan.decor
    levels = (LOW, MIDDLE, HIGH, 4.8, 6.4)
    for face, a, b, y, box in time.feet(2.1, 0.9):
        p = face.point((a + b) / 2, y, 0.42)
        if box[2] in ("round", WOOD) or not any(abs(y - level_) < 0.02 for level_ in levels) or abs(p[0]) > 35.4 or abs(p[2]) > 31.4 or rng.random() < 0.12:
            continue
        kinds = ("barrel", "crate_small", "bucket") if y < 1 else ("plant", "plant_tall", "jar_large", "crate_small", "bucket", "stool")
        d(p[0], y, p[2], 0, *kinds)


def dress(plan, town):
    parts.WHITE = (246, 232, 206)
    free = fronts(plan, town)
    marks_of_life(plan, free)
    gate(-1)
    gate(1)
    parapet()
    northern_street(plan)
    plan.joints()
    weather(plan)
    # No stains that would hang in the air of the open arches
    for low, high in town.portals:
        mesh.pieces[:] = [p for p in mesh.pieces if p["material"] not in ("wear", "scars", "decals") or np.ptp(p["positions"][:, 1]) < 0.05 or not ((p["positions"].max(0) > low) & (p["positions"].min(0) < high)).all()]
    surroundings()
    edges.drop_unseen(plan)
