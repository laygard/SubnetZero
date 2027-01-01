"""What surrounds the map "Skigebiet": mountains, a forest under snow, the village in the valley, the cable car and fences along the slopes.
Also the traces that people, machines and the wind have left in the snow."""
import math

import numpy as np

import map_edges as edges
import map_kit as kit
import map_outskirts as out
from map_finish import Weather, far_trees, fractal, landscape, mix
from map_kit import CONCRETE, DARK, GALVANIZED, METAL, WHITE, around, ground, mesh, random, shade
from map_scenery import RUBBLE, STUCCO
from plants import land, own_numbers
from skigebiet_parts import (BLUE, BROWN, CREAM, DARK_WOOD, FRESH, GREEN, GREY_WOOD, HONEY, RED, SHUTTERS, SNOW, STONE, TIMBER, TRODDEN, WARM, bare_tree, blanket, cabin, chimney,
                             cushion, fir, hanger, rock, snow_roof)

WIDE, DEEP = 40, 34
SNOWY = (SNOW, TRODDEN, "base:snow_road")
INSIDE = ((-26, -12, -6, 10), (-2, -8, 8, 6), (13, -22.4, 27.4, -9), (12, -9.4, 34.4, 10))
WHITE_LAND, SHADED = (238, 242, 249), (206, 217, 234)


def border(x, z):
    """Height of the ground along the border. The slopes in the west and in the east begin and end at other places."""
    west = np.interp(z, (-22, -13.6, 8, 14), (4.8, 2, 2, 0))
    east = np.interp(z, (-22, -13.6, 10, 14), (4.8, 2, 2, 0))
    return np.where(x < 0, west, east)


def ridges(x, z):
    """0 to about 1: sharp crests with ribs that run down from them, bent so that no line stays straight."""
    x, z = x + 34 * fractal(x, z, 120, 88, 3), z + 34 * fractal(x, z, 120, 89, 3)
    total, weight, above = 0, 0, 1
    for step, size in enumerate((250, 118, 56, 27)):
        crest = np.clip(1 - np.abs(1.55 * fractal(x, z, size, 90 + step, 1)), 0, 1) ** 1.15
        share = 0.46 ** step
        total, weight, above = total + share * crest * above, weight + share, np.clip(0.25 + crest, 0, 1)
    return total / weight


def height(x, z, r):
    """The valley runs down to the south, high mountains stand in the north."""
    away = np.maximum(np.maximum(np.abs(x) - WIDE, np.abs(z) - DEEP), 0)
    base = border(np.clip(x, -WIDE, WIDE), np.clip(z, -DEEP, DEEP))
    near = np.clip(away / 14, 0, 1)
    north, side = np.maximum(-z - DEEP, 0), np.maximum(np.abs(x) - WIDE - 4, 0)
    south = np.maximum(z - DEEP, 0)
    # The piste goes on up to the north west, so there the land rises evenly.
    hills = 0.30 * north + 0.0009 * north ** 1.7 + side * 0.32 * (1 - 0.45 * np.clip(south / 160, 0, 1))
    hills = 190 * np.tanh(hills / 190)
    far = np.clip((r - 170) / 330, 0, 1)
    peaks = far ** 1.3 * 285 * ridges(x, z) * np.interp(z, (-200, 100, 330, 420), (1.0, 0.75, 0.45, 0.75))
    rough = near * (2.4 * fractal(x, z, 34, 82, 4) * np.clip(away / 60, 0.12, 1) + 0.3 * fractal(x, z, 6, 83, 2))
    return base - 0.06 + hills + peaks - 0.05 * south * (south < 200) - 10 * (south >= 200) + rough


def forested(x, z):
    """0 to 1: how close the trees stand. The pistes, the village and the way of the cable car stay free."""
    x, z = np.asarray(x, dtype=float), np.asarray(z, dtype=float)
    result = np.clip(fractal(x, z, 70, 84, 3) * 2.2 + 0.75, 0, 1)
    piste = np.abs(x + 47 + 0.22 * np.maximum(-z - 20, 0) + 9 * np.sin(z / 46)) < 11 + 0.05 * np.maximum(-z, 0)
    second = np.abs(x - 78 - 14 * np.sin(z / 60)) < 9
    aisle = (np.abs(x - 3) < 8) & (z < 0)
    village = (z > DEEP - 4) & (z < 150) & (np.abs(x) < 78)
    return np.where((piste & (z < 60)) | (second & (z < 20)) | aisle | village, 0, result)


def mountains():
    def color(x, z, y, slope):
        far = np.hypot(x, z)
        base = mix(SHADED, WHITE_LAND, np.clip(0.62 + 0.8 * fractal(x, z, 24, 85, 4), 0, 1))
        base = mix(base, (120, 136, 134), 0.62 * forested(x, z) * np.clip((far - 60) / 40, 0, 1) * np.clip((150 - y) / 50, 0, 1) * (far < 420))
        # Snow does not hold on steep walls, there the bare rock looks out.
        bare = np.clip((slope - 0.36 + 0.2 * fractal(x, z, 46, 94, 5, 0.75) + 0.05 * np.sin(y / 5 + 3 * fractal(x, z, 90, 96, 2))) * 6, 0, 1) * np.clip((far - 130) / 70, 0, 1)
        stone = mix((78, 76, 80), (142, 136, 134), np.clip(0.5 + 1.1 * fractal(x, z, 40, 95, 5, 0.75), 0, 1))
        return mix(base, stone, 0.92 * bare)

    landscape((WIDE - 0.5, DEEP - 0.5), 760, height, color, 320, 96, 1.6, 1.7)
    rng = np.random.default_rng(86)
    level, places = land(), []
    for _ in range(9000):
        if len(places) >= 620:
            break
        turn, far = rng.uniform(0, 2 * math.pi), 74 + 330 * rng.random() ** 1.5
        x, z = math.cos(turn) * far, math.sin(turn) * far
        if abs(x) < 70 and abs(z) < 62 or rng.random() > forested(x, z):
            continue
        y = float(level(x, z))
        if -40 < y < 165:
            places.append((x, y, z, rng.uniform(4.6, 7.4)))
    far_trees(places, [(150, 168, 164), (118, 140, 134), (176, 192, 194), (92, 116, 104)], rng, 1.0)
    print(len(places), "groups of far trees")


def near_forest():
    """Trees that one can look at closely, right behind the fences."""
    rng = np.random.default_rng(87)
    level, stood = land(), []
    for _ in range(6000):
        if len(stood) >= 84:
            break
        x, z = rng.uniform(-76, 76), rng.uniform(-74, 60)
        away = max(abs(x) - WIDE, abs(z) - DEEP)
        if away < 2.4 or rng.random() > forested(x, z) * (1.0 if away < 16 else 0.5) or any(math.hypot(x - a, z - b) < 3.4 for a, b in stood):
            continue
        stood.append((x, z))
        fir(x, z, float(level(x, z)) - 0.1, rng.uniform(7.5, 14.5), away < 9)
    # Rocks between the trees, half in the snow
    for _ in range(34):
        x, z = rng.uniform(-70, 70), rng.uniform(-70, 44)
        away = max(abs(x) - WIDE, abs(z) - DEEP)
        if away > 2.5 and forested(x, z) > 0.25 and all(math.hypot(x - a, z - b) > 2.2 for a, b in stood):
            size = rng.uniform(0.5, 1.9)
            stood.append((x, z))
            rock(x, float(level(x, z)) - size * 0.55, z, (size, size * rng.uniform(0.9, 1.5), size * rng.uniform(0.7, 1.1)), rng.uniform(0, 6))
    for x, z in ((-30, 37.5), (12.6, 37), (35, 38), (-6, 39)):
        bare_tree(x, z, float(level(x, z)), 7.5)


def apron():
    """Snow that joins the ground of the area to the land around it."""
    for x0, x1, z0, z1 in ((-WIDE - 5, -WIDE + 0.02, -DEEP - 5, DEEP + 5), (WIDE - 0.02, WIDE + 5, -DEEP - 5, DEEP + 5), (-WIDE, WIDE, -DEEP - 5, -DEEP + 0.02), (-WIDE, WIDE, DEEP - 0.02, DEEP + 5)):
        a, b = np.linspace(x0, x1, max(6, round((x1 - x0) / 1.4))), np.linspace(z0, z1, max(6, round((z1 - z0) / 1.4)))
        x, z = np.meshgrid(a, b, indexing="ij")
        away = np.maximum(np.maximum(np.abs(x) - WIDE, np.abs(z) - DEEP), 0)
        y = border(np.clip(x, -WIDE, WIDE), np.clip(z, -DEEP, DEEP)) + 0.02
        smooth = height(x, z, np.hypot(x, z))
        # A bank of snow behind the fence, then down to the land
        t = np.clip(away / 5, 0, 1)
        lumps = kit.soft_noise(np.stack([x, y, z], -1).reshape(-1, 3), 2.2, 88).reshape(x.shape)
        blanket(np.stack([x, y * (1 - t) + (smooth - 0.25) * t + np.sin(np.pi * np.clip(away / 4.2, 0, 1)) * (0.45 + 0.2 * lumps), z], -1), shade(FRESH, 0.98))


def slat_fence(a, b):
    """Snow fence of thin slats held by wire, following the slope."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    length = np.linalg.norm(b - a)
    way = (b - a) / length
    for i in range(round(length / 0.17)):
        p = a + way * (i + 0.5) * 0.17
        y = float(border(p[0], p[1])) + random.uniform(-0.03, 0.03)
        side = np.array((way[0], 0, way[1])) * 0.035
        thin = np.array((-way[1], 0, way[0])) * 0.009
        foot, top = np.array((p[0], y, p[1])), np.array((p[0] + way[0] * random.uniform(-0.03, 0.03), y + 1.32, p[1] + way[1] * random.uniform(-0.03, 0.03)))
        for s in (1, -1):
            mesh.add(TIMBER, [foot - side + thin * s, foot + side + thin * s, top + side + thin * s, top - side + thin * s], [np.array((-way[1], 0, way[0])) * s] * 4, [[0, 1, 2], [0, 2, 3]], shade(((196, 84, 52), HONEY)[i % 14 < 9], random.uniform(0.8, 1.0)))
    for i in range(round(length / 2.6) + 1):
        p = a + way * min(i * 2.6, length)
        y = float(border(p[0], p[1]))
        mesh.box((p[0] - 0.05, y - 0.3, p[1] - 0.05), (p[0] + 0.05, y + 1.6, p[1] + 0.05), TIMBER, GREY_WOOD, 0)
        cushion(p[0] - 0.06, p[1] - 0.06, p[0] + 0.06, p[1] + 0.06, y + 1.6, 0.07, 0.01)
    for h in (0.35, 0.75, 1.12):
        points = [(p[0], float(border(p[0], p[1])) + h, p[1]) for p in (a + (b - a) * t for t in np.linspace(0, 1, max(2, round(length / 2.6) + 1)))]
        mesh.tube(points, 0.006, METAL, (120, 120, 118), 3)


def plank_fence(a, b):
    """Fence of round timber with a cap of snow."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    length = np.linalg.norm(b - a)
    count = max(1, round(length / 2.4))
    places = [a + (b - a) * i / count for i in range(count + 1)]
    levels = [float(border(p[0], p[1])) for p in places]
    for p, y in zip(places, levels):
        mesh.rod((p[0], y - 0.3, p[1]), (p[0], y + 1.25, p[1]), 0.075, TIMBER, BROWN, 9)
        cushion(p[0] - 0.07, p[1] - 0.07, p[0] + 0.07, p[1] + 0.07, y + 1.24, 0.09, 0.01)
    for (p, y), (q, h) in zip(zip(places, levels), zip(places[1:], levels[1:])):
        for up in (0.5, 1.05):
            mesh.rod((p[0], y + up, p[1]), (q[0], h + up, q[1]), 0.055, TIMBER, shade(HONEY, random.uniform(0.76, 0.92)), 8)
        # Snow on the upper rail
        s, t = np.meshgrid(np.linspace(0.03, 0.97, 7), np.linspace(-1, 1, 5), indexing="ij")
        across = np.array((-(q - p)[1], (q - p)[0])) / np.linalg.norm(q - p)
        x, z = p[0] + (q - p)[0] * s + across[0] * t * 0.055, p[1] + (q - p)[1] * s + across[1] * t * 0.055
        blanket(np.stack([x, y + (h - y) * s + 1.08 + 0.075 * (1 - t * t) * np.sin(np.pi * s) ** 0.3, z], -1))


def fences():
    o = 0.45
    slat_fence((-WIDE - o, -DEEP - o), (-WIDE - o, DEEP + o))
    slat_fence((-WIDE - o, -DEEP - o), (-27.4, -DEEP - o))
    plank_fence((-15.8, -DEEP - o), (18.4, -DEEP - o))
    plank_fence((23.2, -DEEP - o), (WIDE + o, -DEEP - o))
    plank_fence((WIDE + o, -DEEP - o), (WIDE + o, DEEP + o))
    plank_fence((-WIDE - o, DEEP + o), (-24.2, DEEP + o))
    plank_fence((20.6, DEEP + o), (WIDE + o, DEEP + o))
    plank_fence((-17.4, DEEP + o), (15.8, DEEP + o))


def pylon(x, y, z, high):
    """Mast of the cable car with its rollers."""
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        mesh.beam((x + sx * 1.1, y - 2, z + sz * 1.1), (x + sx * 0.45, y + high, z + sz * 0.45), 0.2, 0.2, METAL, GALVANIZED)
    for k in range(round(high / 2.4)):
        h, g = k * 2.4 / high, min((k + 1) * 2.4 / high, 1)
        a, b = 1.1 - 0.65 * h, 1.1 - 0.65 * g
        for s in (-1, 1):
            mesh.beam((x - a, y + h * high, z + s * a), (x + b, y + g * high, z + s * b), 0.09, 0.09, METAL, GALVANIZED)
            mesh.beam((x + s * a, y + h * high, z - a), (x + s * b, y + g * high, z + b), 0.09, 0.09, METAL, GALVANIZED)
    mesh.box((x - 3.0, y + high, z - 0.25), (x + 3.0, y + high + 0.4, z + 0.25), METAL, GALVANIZED, 0)
    for s in (-1, 1):
        for dz in np.linspace(-1.2, 1.2, 5):
            mesh.lathe((x + s * 1.5 - 0.06, y + high + 0.7, z + dz), (1, 0, 0), [(0, 0.2), (0.12, 0.2)], METAL, (200, 156, 44), 10)
        mesh.box((x + s * 1.5 - 0.1, y + high + 0.35, z - 1.5), (x + s * 1.5 + 0.1, y + high + 0.6, z + 1.5), METAL, DARK, 0)
    cushion(x - 3.0, z - 0.25, x + 3.0, z + 0.25, y + high + 0.4, 0.14, 0.0)


def cable_car():
    level = land()
    stops = [np.array((3.0, 11.3, -7.7))]
    for z, high in ((-50, 17), (-104, 18), (-165, 20)):
        y = float(level(3.0, z))
        pylon(3.0, y, z, high)
        stops.append(np.array((3.0, y + high + 0.9, z)))
    end = float(level(3.0, -226))
    stops.append(np.array((3.0, end + 9, -226.0)))
    for s in (-1.5, 1.5):
        for p, q in zip(stops, stops[1:]):
            sag = np.linalg.norm(q - p) * 0.022
            points = [p + (q - p) * t - (0, 4 * sag * t * (1 - t), 0) + (s, 0, 0) for t in np.linspace(0, 1, 9)]
            mesh.tube(points, 0.035, METAL, (46, 48, 52), 4)
    for s, leg, t in ((-1.5, 0, 0.72), (1.5, 1, 0.45), (-1.5, 2, 0.3), (1.5, 2, 0.8), (-1.5, 3, 0.6)):
        p, q = stops[leg], stops[leg + 1]
        rope = p + (q - p) * t - (0, 4 * np.linalg.norm(q - p) * 0.022 * t * (1 - t), 0) + (s, 0, 0)
        cabin(rope[0], rope[1] - 4.4, rope[2], 1.15, 1.6, 2.1, RED if leg % 2 == 0 else (214, 170, 50), leg == 0, True)
        hanger(rope[0], rope[1] - 2.3, rope[2], rope[1])
    # Station on the mountain
    far_house(-8, -238, 22, 12, end - 3, 11, WARM, "x", RED)


def far_house(x, z, w, d, y, high, tint, along, shutters, stone=2.6, wood=True):
    """House of the village with few triangles."""
    rng = own_numbers(x, z, 41)
    low, top = np.array((x, y - 3.0, z)), np.array((x + w, y + high, z + d))
    mesh.box(low, top, STUCCO, tint, 0, 5, ("-y", "+y"))
    close = math.hypot(x + w / 2, z + d / 2) < 62
    for face in around(low, top):
        middle = face.point((face.start + face.end) / 2, 0)
        if middle @ face.normal > 6:
            continue
        face.box(face.start - 0.05, y - 3, face.end + 0.05, y + 1.0, 0, 0.07, RUBBLE, STONE, 0, 5)
        if wood:
            face.box(face.start - 0.04, y + high - 2.6, face.end + 0.04, y + high, 0, 0.06, TIMBER, BROWN, 0, 5)
        count = max(1, round((face.end - face.start) / 2.9))
        for number, level in enumerate(np.arange(y + 1.05, y + high - 1.3, 2.75)):
            out_ = 0.06 if level > y + high - 2.6 and wood else 0.0
            for i in range(count):
                a = face.start + (i + 0.5) * (face.end - face.start) / count
                if number == 0 and i == count // 2:
                    face.picture("door_glass" if i % 2 else "door", a, y + 0.02, 1.24, 2.35, shade((190, 150, 110), rng.uniform(0.8, 1.2)), 0.075)
                    continue
                look, flip = str(rng.choice(("clear", "curtains", "lace", "ajar", "drawn"))), rng.random() < 0.5
                face.picture(look, a, level, 1.0, 1.35, shade(WHITE, rng.uniform(0.85, 1.05)), 0.035 + out_, flip)
                if close and look in ("clear", "lace", "ajar"):
                    face.picture_glass(look, a, level, 1.0, 1.35, (40, 46, 50), 0.041 + out_, flip=flip)
                for s in (-1, 1):
                    face.picture("shutter", a + s * 0.86, level, 0.5, 1.35, shade(shutters, rng.uniform(0.85, 1.1)), 0.045 + out_, s > 0)
        if high > 6.5 and face.end - face.start > 6 and middle @ face.normal < -4:
            h = y + high - 2.75
            face.box(face.start + 0.6, h - 0.15, face.end - 0.6, h, 0, 1.0, TIMBER, shade(BROWN, 0.8), 0)
            face.box(face.start + 0.6, h, face.end - 0.6, h + 0.85, 0.93, 0.98, TIMBER, shade(BROWN, 1.05), 0)
            p, q = face.point(face.start + 0.6, 0, 0.88), face.point(face.end - 0.6, 0, 1.03)
            cushion(min(p[0], q[0]), min(p[2], q[2]), max(p[0], q[0]), max(p[2], q[2]), h + 0.85, 0.1, 0.0, 3)
    ridge = snow_roof(x, z, x + w, z + d, y + high, along, 0.36, 0.8, 0.4, icicles=False)
    chimney(x + w * rng.uniform(0.3, 0.7), z + d * 0.36, y + high, ridge + 0.4)


def church(x, z, y):
    """Village church with an onion tower."""
    far_house(x, z, 8, 17, y, 7.5, CREAM, "z", DARK_WOOD, wood=False)
    tx, tz = x + 4, z - 2.4
    mesh.box((tx - 2.2, y - 3, tz - 2.2), (tx + 2.2, y + 19, tz + 2.2), STUCCO, CREAM, 0, 4, ("-y",))
    for face in around(np.array((tx - 2.2, y, tz - 2.2)), np.array((tx + 2.2, y + 19, tz + 2.2))):
        middle = (face.start + face.end) / 2
        face.box(face.start - 0.12, y + 14.2, face.end + 0.12, y + 14.5, 0, 0.15, CONCRETE, STONE, 0)
        face.box(face.start - 0.2, y + 18.8, face.end + 0.2, y + 19.1, 0, 0.25, CONCRETE, STONE, 0)
        for s in (-0.55, 0.55):
            face.picture("shutter", middle + s, y + 15.2, 1.0, 2.2, (120, 104, 88), 0.03, s > 0)
        face.box(middle - 0.9, y + 11.2, middle + 0.9, y + 13.0, 0.02, 0.05, METAL, (232, 228, 214), 0)
        for turn, long in ((0.6, 0.55), (2.2, 0.75)):
            a, b = face.point(middle, y + 12.1, 0.07), face.point(middle + math.sin(turn) * long, y + 12.1 + math.cos(turn) * long, 0.07)
            mesh.beam(a, b, 0.09, 0.02, METAL, DARK)
    mesh.lathe((tx, y + 19, tz), (0, 1, 0), [(0, 2.7), (0.5, 2.3), (1.4, 1.75), (2.2, 2.1), (3.2, 2.35), (4.2, 1.9), (5.2, 0.9), (6.2, 0.35), (8.6, 0.06)], METAL, (96, 128, 116), 24)
    mesh.lathe((tx, y + 21.6, tz), (0, 1, 0), [(0, 2.3), (0.9, 2.42), (1.7, 1.98), (2.7, 0.95), (3.2, 0.5)], SNOW, FRESH, 24, False)
    mesh.lathe((tx, y + 27.6, tz), (0, 1, 0), [(0, 0.05), (0.2, 0.3), (0.5, 0.36), (0.8, 0.3), (1.0, 0.04)], METAL, (226, 184, 82), 14)


def village():
    level = land()

    def on(x, z):
        return float(level(x, z))

    rows = [(-66, 40, 11, 9, 7.8, "x"), (-50, 42, 10, 8.4, 6.6, "x"), (-34, 44, 11, 9, 8.6, "z"), (-19, 45, 10, 9, 7.6, "x"), (9, 45, 9, 10, 8.6, "z"), (22, 43, 12, 9, 7.6, "x"), (39, 41, 10, 9, 8.6, "z"), (54, 42, 11, 9, 6.8, "x"),
            (-58, 66, 12, 10, 8.6, "x"), (-40, 68, 10, 10, 7.6, "z"), (-24, 70, 11, 9, 8.6, "x"), (14, 72, 11, 10, 8.4, "z"), (32, 68, 12, 9, 7.6, "x"), (50, 66, 10, 10, 8.6, "z"),
            (-34, 94, 11, 10, 8.4, "x"), (-8, 98, 12, 10, 7.6, "x"), (12, 96, 10, 10, 8.4, "z"), (34, 94, 11, 9, 7.8, "x")]
    tints = (CREAM, WARM, (232, 216, 200), (222, 226, 224), (240, 224, 190))
    for i, (x, z, w, d, high, along) in enumerate(rows):
        far_house(x, z, w, d, on(x + w / 2, z + 0.5), high, tints[i % 5], along, SHUTTERS[i % 4])
    church(-7, 66, on(-3, 66))
    # Street with parked cars under snow, and lamps
    a, b = np.meshgrid(np.linspace(-80, 80, 60), np.linspace(35.8, 40.4, 5), indexing="ij")
    blanket(np.stack([a, np.vectorize(on)(a, b) + 0.16, b], -1), WHITE, "base:snow_road")
    for x, z, yaw, tint, van in ((-28, 37, 92, (70, 88, 108), False), (-12.6, 39.4, 88, (134, 58, 50), False), (3, 37, 91, (196, 198, 194), True), (26.5, 39.3, 90, (72, 92, 78), False), (33.2, 37.2, 269, (206, 160, 60), False)):
        with out.placed(x, z, yaw, on(x, z) + 0.2):
            out.car(tint, van=van)
    for x in (-36, -21, -2, 14, 29):
        with out.placed(x, 41.4, 90, on(x, 41.4)):
            out.lamp_post(6.0, 1.4)
    # Lifts for those who learn, in the east
    for z in (-60, -36, -12, 10):
        y = on(79, z)
        mesh.rod((79, y - 1, z), (79, y + 6.4, z), 0.16, METAL, GALVANIZED, 8)
        mesh.box((77.4, y + 6.3, z - 0.12), (80.6, y + 6.5, z + 0.12), METAL, GALVANIZED, 0)


# ---------- Traces ----------

def relief(plan):
    """Snow is never flat. It is a few centimeters higher in places, and people sink in a little."""

    levels = plan.height

    def rise(p):
        x, y, z = p.T
        soft = 0.045 + 0.05 * kit.soft_noise(p * (1, 0, 1), 2.6, 91) + 0.03 * kit.soft_noise(p * (1, 0, 1), 0.9, 92)
        room = np.full(len(p), 9.0)
        for x0, z0, x1, z1 in INSIDE:
            room = np.minimum(room, np.maximum(np.maximum(x0 - x, x - x1), np.maximum(z0 - z, z - z1)))
        # Even where the level changes: at stairs, slopes and walls
        for dx, dz in ((0.7, 0), (-0.7, 0), (0, 0.7), (0, -0.7)):
            room = np.where(np.abs(levels(np.clip(x + dx, -WIDE, WIDE), np.clip(z + dz, -DEEP, DEEP)) - levels(x, z)) > 0.05, 0, room)
        return np.clip(soft, 0, 0.12) * np.clip(room / 0.8, 0, 1)

    for piece in mesh.pieces:
        p = piece["positions"]
        painted = piece["material"] in ("decals", "markings", "wear", "scars")
        if piece["group"] != "map" or not (piece["material"] in SNOWY or painted) or np.ptp(p[:, 1]) > 0.02 or piece["normals"][:, 1].min() < 0.99:
            continue
        flat = np.abs(p[:, 1] - levels(p[:, 0], p[:, 2])) < 0.03
        if flat.all() and not piece.get("keep"):
            p[:, 1] += rise(p)
            slope_x, slope_z = ((rise(p + d) - rise(p - d)) / 0.2 for d in ((0.1, 0, 0), (0, 0, 0.1)))
            normal = np.stack([-slope_x, np.ones(len(p)), -slope_z], 1)
            piece["normals"] = normal / np.linalg.norm(normal, axis=1, keepdims=True)



def fine_snow():
    """Cuts the large flat sheets of snow into small squares, so that they can be uneven."""
    for piece in list(mesh.pieces):
        p = piece["positions"]
        if piece["group"] != "map" or piece["material"] not in SNOWY or np.ptp(p[:, 1]) > 0.001 or piece.get("keep") or piece["normals"][:, 1].min() < 0.99:
            continue
        (x0, y, z0), (x1, _, z1) = p.min(0), p.max(0)
        first = len(mesh.pieces)
        mesh.sheet((x0, y, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, piece["material"], WHITE, 0.85)
        fresh = mesh.pieces.pop(first)
        fresh["tint"][:] = piece["tint"][0]
        piece.update(fresh)


def tracks(plan):
    """Trails of the groomer, of cars and of boots."""
    cold = (150, 164, 186)
    for x, z, yaw, wide, y in ((-35.2, -10.6, 90, 3.0, 2), (-35.2, -2.0, 90, 3.0, 2), (-34.8, 4.6, 88, 3.0, 2), (-35.6, 21.6, 86, 3.0, 0), (-34, -25.4, 92, 3.0, 4.8), (-36, -31, 80, 3.0, 4.8)):
        ground("tyres", x, z, 6.4, wide, yaw, y, cold, 0.55)
    for x, z, yaw in ((-9, 25.0, 2), (4, 24.6, -2), (12, 25.6, 3), (-3, 28.4, 0)):
        ground("tyres", x, z, 6.4, 1.8, yaw, 0, (120, 126, 138), 0.7)


def weather(plan):
    time = Weather(plan.boxes, plan.size)
    time.drifts(FRESH, 0.8, SNOW, 0.14)
    harm = edges.Damage(time)
    faces = [face for low, high, kind in plan.boxes if kind == STUCCO and high[1] - low[1] > 1.3 and max(high[0] - low[0], high[2] - low[2]) > 1.1
             for face in around(low, high) if face.end - face.start > 1.1 and abs(face.plane) < plan.size[face.axis // 2] - 0.2]
    harm.walls(faces, ("streak_1", "streak_2"), 0.1, (0.4, 0.9), (1.2, 2.0), (1.8, 4.6), (196, 190, 180), (0.25, 0.5), 0.0175, "wear")
    rng = own_numbers(4, 9, 3)
    for face, a, b, y, box in time.feet(2.0, 0.9):
        p = face.point((a + b) / 2, y, 0.45)
        if box[2] == "round" or abs(p[0]) > WIDE - 0.7 or abs(p[2]) > DEEP - 0.7 or rng.random() < 0.12:
            continue
        plan.decor(p[0], y, p[2], 0, "crate_small", "barrel", "pail_wood", "sack")


def dress(plan):
    fine_snow()
    tracks(plan)
    plan.joints()
    weather(plan)
    relief(plan)
    mesh.group = "far"
    mountains()
    apron()
    near_forest()
    fences()
    cable_car()
    village()
    mesh.group = "map"
    edges.drop_unseen(plan)
    # The same photo is behind both, so one material is enough.
    for piece in mesh.pieces:
        if piece["material"] == "base:crate":
            piece["material"] = TIMBER
