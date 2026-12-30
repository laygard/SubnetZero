"""Houses behind the borders of the maps: windows with frames, reveals and curtains, gutters, chimneys, doors and traces of rain."""
import math

import numpy as np

import map_kit as kit
from geometry import unit
from map_kit import CONCRETE, METAL, WOOD, mesh, shade
from plants import own_numbers

STUCCO, ROOF = "base:stucco", "base:roof_tiles"
GLASS, NIGHT, STONE = (34, 40, 45), (15, 16, 18), (196, 188, 174)


def glass_window(face, along, y, width, height, rng, near=True, distant=False, frame=(226, 222, 212), surround=STONE, shutters=None):
    """Window as one sees it from the street. Far away the reveal is only a shadow below the lintel."""
    a, b, top = along - width / 2, along + width / 2, y + height
    if near:
        # Four stones around it stand out, so the glass really lies deeper.
        for box in ((a - 0.11, y, a, top), (b, y, b + 0.11, top), (a - 0.11, top, b + 0.11, top + 0.13)):
            face.box(*box, 0, 0.075, STUCCO, surround, 0)
        face.box(a - 0.17, y - 0.1, b + 0.17, y, 0, 0.15, CONCRETE, shade(surround, 0.94), 0)
    elif distant:
        face.flat(a - 0.1, y - 0.1, b + 0.1, top + 0.1, 0.03, STUCCO, surround)
    else:
        face.box(a - 0.1, y - 0.1, b + 0.1, top + 0.1, 0, 0.03, STUCCO, surround, 0)
    out = 0.012 if near else 0.034
    tone = rng.uniform(0.55, 1.35)
    face.flat(a, y, b, top, out, "window", shade(GLASS, tone))
    luck = rng.random()
    if luck < 0.3:
        # Curtains, pushed to both sides
        cloth = ((186, 180, 166), (170, 150, 128), (150, 164, 166))[int(rng.integers(0, 3))]
        for side in (0, 1):
            wide = width * rng.uniform(0.14, 0.32)
            face.flat(a if side == 0 else b - wide, y, a + wide if side == 0 else b, top, out + 0.003, "cloth", shade(cloth, rng.uniform(0.42, 0.62)))
    elif luck < 0.42:
        face.flat(a, top - height * rng.uniform(0.3, 0.85), b, top, out + 0.003, "cloth", shade((178, 170, 152), rng.uniform(0.5, 0.75)))
    # Shadow of the lintel and of one side
    face.flat(a, top - 0.13, b, top, out + 0.005, "cloth", NIGHT)
    edge = out + (0.03 if near else 0.008)
    if near:
        for box in ((a, y, a + 0.055, top), (b - 0.055, y, b, top), (along - 0.03, y, along + 0.03, top), (a, y, b, y + 0.06), (a, y + height * 0.64, b, y + height * 0.64 + 0.04)):
            face.box(*box, out, edge, WOOD, frame, 0)
    else:
        for box in ((along - 0.035, y, along + 0.035, top), (a, y + height * 0.62, b, y + height * 0.62 + 0.05)):
            face.flat(*box, edge, WOOD, frame)
    if shutters:
        for side in (-1, 1):
            if rng.random() < 0.07:
                continue  # lost
            p = a - 0.13 - width * 0.5 if side < 0 else b + 0.13
            if distant:
                face.flat(p, y - 0.02, p + width * 0.5, top + 0.02, 0.045, WOOD, shade(shutters, rng.uniform(0.75, 1.0)))
                continue
            face.box(p, y - 0.02, p + width * 0.5, top + 0.02, 0, 0.045, WOOD, shade(shutters, rng.uniform(0.75, 1.0)), 0)
            if near:
                for k in range(4):
                    h = y + 0.12 + (height - 0.2) * k / 4
                    face.flat(p + 0.06, h, p + width * 0.5 - 0.06, h + (height - 0.2) * 0.09, 0.05, "cloth", shade(shutters, 0.35))
    if distant:
        return
    # Rain washes the dust from the sill down the wall.
    for side in (-1, 1) if near else (int(rng.choice((-1, 1))),):
        if rng.random() < 0.7:
            face.decal(str(rng.choice(["streak_1", "streak_2"])), along + side * width * 0.46, y - 0.62, 0.4, 1.1, (206, 198, 184), rng.uniform(0.45, 0.85), 0.006, rng.random() < 0.5, "wear")


# What chimneys are built of. Villages with plastered houses change it, that saves them a material.
CHIMNEY = "base:brick"


def chimney(x, z, foot, top, rng, tint=(255, 236, 222)):
    """Chimney with a cap, two pots and soot."""
    mesh.box((x - 0.32, foot, z - 0.26), (x + 0.32, top, z + 0.26), CHIMNEY, tint, 0, None, ("-y",))
    mesh.box((x - 0.4, top, z - 0.34), (x + 0.4, top + 0.1, z + 0.34), CONCRETE, (160, 154, 146), 0)
    for s in (-0.16, 0.16):
        mesh.lathe((x + s, top + 0.1, z), (0, 1, 0), [(0, 0.1), (rng.uniform(0.2, 0.42), 0.085)], ROOF, (190, 150, 130), 7)


def gabled(x0, z0, x1, z1, y, eaves, ridge, wall, tint, roof=ROOF, roof_tint=(255, 250, 244), along="x", overhang=0.35, windows=True, step=3.0, shutters=None, door=False):
    """House with a pitched roof for the surroundings. Close to the area it has more details."""
    rng, center = own_numbers((x0 + x1) / 2, (z0 + z1) / 2, 7), np.array(((x0 + x1) / 2, (z0 + z1) / 2))
    near, distant = np.hypot(*center) < (47 if not shutters else 42), np.hypot(*center) > (54 if not shutters else 47)
    mesh.box((x0, y, z0), (x1, eaves, z1), wall, tint, 0, step, ("-y",))
    if along == "x":
        middle = (z0 + z1) / 2
        ends = [((x, eaves, z0), (x, eaves, z1), (x, ridge, middle), s) for x, s in ((x0, -1), (x1, 1))]
        slopes = [((x0 - overhang, z0 - overhang), (x1 + overhang, middle), -1), ((x0 - overhang, z1 + overhang), (x1 + overhang, middle), 1)]
    else:
        middle = (x0 + x1) / 2
        ends = [((x0, eaves, z), (x1, eaves, z), (middle, ridge, z), s) for z, s in ((z0, -1), (z1, 1))]
        slopes = [((x0 - overhang, z0 - overhang), (middle, z1 + overhang), -1), ((x1 + overhang, z0 - overhang), (middle, z1 + overhang), 1)]
    for a, b, c, s in ends:
        # Its upper edge lies between the boards and the tiles, or the sky would shine through below the roof.
        up = np.array((0, 0.06, 0))
        mesh.add(wall, [a, b, up + b, up + c, up + a], [(s, 0, 0) if along == "x" else (0, 0, s)] * 5, [[0, 1, 2], [0, 2, 4], [4, 2, 3]], tint)
    half = (z1 - z0) / 2 if along == "x" else (x1 - x0) / 2
    low = eaves - (ridge - eaves) / half * overhang
    for (a, b), (c, d), s in slopes:
        points = [(a, low, b), (c, low, b), (c, ridge, d), (a, ridge, d)] if along == "x" else [(a, low, b), (a, low, d), (c, ridge, d), (c, ridge, b)]
        points = np.array(points, dtype=float)
        normal = unit(np.cross(points[1] - points[0], points[3] - points[0]))
        normal = normal if normal[1] > 0 else -normal
        # Tiles above, boards below, and a rim all around
        mesh.add(roof, points + (0, 0.12, 0), [normal] * 4, [[0, 1, 2], [0, 2, 3]], roof_tint)
        mesh.add(WOOD, points, [-normal] * 4, [[0, 1, 2], [0, 2, 3]], (196, 164, 132))
        for i in range(4):
            p, q = points[i], points[(i + 1) % 4]
            out = unit(np.cross(q - p, normal))
            out = out if out @ ((p + q) / 2 - points.mean(0)) > 0 else -out
            mesh.add(roof, [p, q, q + (0, 0.12, 0), p + (0, 0.12, 0)], [out] * 4, [[0, 1, 2], [0, 2, 3]], shade(roof_tint, 0.7))
            mesh.pieces[-1]["fine"] = True
        if windows:
            # Gutter below the tiles and a pipe down to the ground at one end
            p, q = points[0] + (0, 0.02, 0), points[1] + (0, 0.02, 0)
            side = np.array((0, 0, s) if along == "x" else (s, 0, 0), dtype=float)
            mesh.rod(p + side * 0.05, q + side * 0.05, 0.075, METAL, (150, 146, 138), 5)
            way = unit(q - p)
            foot = (p if rng.random() < 0.5 else q - way * (overhang * 2 + 0.3)) + way * (overhang + 0.15)
            wall_side = foot - side * (overhang - 0.09)
            mesh.tube([foot + side * 0.05, foot - (0, 0.18, 0), wall_side - (0, 0.5, 0), (wall_side[0], y + 0.2, wall_side[2])], 0.045, METAL, (150, 146, 138), 5, 0.08)
    if not windows:
        return
    if near:
        # Ridge tiles
        a, b = ((x0 - overhang, ridge + 0.1, middle), (x1 + overhang, ridge + 0.1, middle)) if along == "x" else ((middle, ridge + 0.1, z0 - overhang), (middle, ridge + 0.1, z1 + overhang))
        mesh.rod(a, b, 0.12, roof, shade(roof_tint, 0.82), 6)
    for i in range(1 + (rng.random() < 0.4)):
        t, off = rng.uniform(0.18, 0.82), rng.uniform(-0.35, 0.35) * half
        place = (x0 + (x1 - x0) * t, middle + off) if along == "x" else (middle + off, z0 + (z1 - z0) * t)
        chimney(*place, ridge - abs(off) * (ridge - eaves) / half - 0.4, ridge + rng.uniform(0.5, 0.9), rng)
    faces = kit.around(np.array((x0, y, z0)), np.array((x1, eaves, z1)))
    # Doors are on the side that looks to the area.
    front = max(faces, key=lambda f: -(f.point((f.start + f.end) / 2, 0)[[0, 2]] @ f.normal[[0, 2]]))
    for face in faces:
        length = face.end - face.start
        face.box(face.start - 0.03, y, face.end + 0.03, y + 0.55, 0, 0.05, CONCRETE, shade(STONE, 0.72), 0, 5)
        face.dirt(face.start, face.end, y + 0.5, 0.8, 0.8, 0.007)
        for _ in range(max(1, round(length / 3.5))):
            face.decal(str(rng.choice(["leak_1", "leak_2"])), rng.uniform(face.start + 1, face.end - 1), eaves - 0.95, rng.uniform(1.0, 2.0), 1.9, alpha=rng.uniform(0.35, 0.7), out=0.005)
        if rng.random() < 0.6:
            face.decal(str(rng.choice(["loss_1", "loss_2", "loss_3"])), rng.uniform(face.start + 1, face.end - 1), y + rng.uniform(0.9, 1.5), 1.3, 1.0, (214, 194, 174), 1, 0.008, rng.random() < 0.5, "wear")
        count = max(1, round(length / (3 if not shutters else 3.4)))
        gate = int(rng.integers(0, count)) if door and face is front else -1
        for i in range(count):
            a = face.start + (i + 0.5) * length / count
            for number, level in enumerate(np.arange(y + 1.0, eaves - 1.4, 2.8)):
                if i == gate and number == 0:
                    face.box(a - 0.62, y, a + 0.62, y + 2.3, 0, 0.07, STUCCO, STONE, 0)
                    face.box(a - 0.5, y, a + 0.5, y + 2.15, 0.02, 0.085, WOOD, ((116, 74, 52), (70, 92, 84), (92, 98, 112))[int(rng.integers(0, 3))], 0)
                    face.flat(a - 0.3, y + 1.3, a + 0.3, y + 1.95, 0.09, "window", GLASS)
                    face.box(a - 0.8, y, a + 0.8, y + 0.16, 0, 0.6, CONCRETE, STONE, 0)
                else:
                    glass_window(face, a, level, 0.9, 1.3, rng, near, distant, shutters=shutters)
    # A small window below the roof
    for a, b, c, s in ends:
        face = kit.Face(np.array((x0, eaves, z0)), np.array((x1, ridge, z1)), ("+" if s > 0 else "-") + ("x" if along == "x" else "z"))
        if ridge - eaves > 2.2:
            glass_window(face, middle, eaves + 0.35, 0.65, 0.85, rng, near, distant)
