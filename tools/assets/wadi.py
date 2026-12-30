"""Builds the map "Wadi": a whitewashed desert town on the bank of a dry river.

Usage: python wadi.py <mods/base> [rays] [--plan picture.png]
Layout: attackers come from the western yard, defenders from the eastern one. Three ways lead through the town: the wide river bed
in the south with its long view, the market street in the middle with the round water tank that nobody can look past, and a
vaulted cellar in the north. Target A is a terrace above the river with three flights of steps, target B a walled courtyard with a
gallery. Alleys join the street with the river, with both targets and with the cellar.
"""
import math
import sys

import numpy as np

import fischerdorf as harbour
import map_edges as edges
import map_kit as kit
import rooms
import scars
import stones
from geometry import linear, quads, unit
from map_finish import Weather, drop_empty, fractal, landscape, mix, tuft
from map_kit import keep, METAL, WOOD, around, ground, mesh, random, shade
from map_plan import Plan
from map_scenery import PAVING, RUBBLE, STUCCO, cloth, palm
from plants import bush, own_numbers
from wadi_rooms import ROOMS, inside
from wadi_parts import (BEAM, BLUE, BLUES, DEEP, FADED, FLAGS, IRON, LINEN, OCHRE, ROCK, SAND, SANDY, SKY, STONE, STRIPES, WHITE, Fronts, arch_ring, awning, bay, ceiling_lamp, cone_of_spice, curved, door, far_house, fruit, goods, lantern, lay_face, layered_rock,
                        niche_window, opening, panel, roof, spout, tile_band, vault, window)

RIVER, CELLAR, TERRACE, GALLERY, LEDGE = -1.2, -1.8, 1.2, 2.8, 3.2
A, B = (14.2, 13.6), (13.4, -20.2)
FLOOR, WORN = (255, 252, 246), (246, 236, 220)
CREAM, SUN = (252, 242, 222), (246, 226, 190)
ALBEDO = (0.6056, 0.4684, 0.284, )  # average color of the sand in linear light, printed by wadi_textures.py
plan = Plan("wadi", 38, 34, 14)
houses = []


def land():
    bank = (STUCCO, shade(SANDY, 0.86))
    cellar_wall, floor = (STUCCO, shade(WHITE, 0.84)), shade(STONE, 0.82)
    plan.ground([
        (-38, -34, 38, 34, 0, SAND, SANDY, bank),
        (-29, -6.5, 29, 5.5, 0, FLAGS, FLOOR), (-29, -6.5, 29, -5.55, 0, PAVING, WORN), (-29, 4.55, 29, 5.5, 0, PAVING, WORN), (-12, -18.4, -9, -6.5, 0, PAVING, STONE), (-15, 5.5, -12.4, 20, 0, PAVING, STONE), (3, -13, 12, -6.5, 0, PAVING, STONE), (1, 5.5, 8, 20, 0, PAVING, STONE), (6.5, -28, 21, -13, 0, FLAGS, FLOOR),
        (1, -26, 6.5, -19, 0, PAVING, shade(STONE, 0.86)), (20.4, 8.9, 29, 20, 0, PAVING, STONE), (8, 18.4, 20.4, 20, 0, PAVING, STONE),
        (-38, 20, 27, 34, RIVER, SAND, shade(SANDY, 0.94), bank),
        (-27, -25, 1, -22, CELLAR, PAVING, floor, cellar_wall), (-17.5, -27, -13, -20.4, CELLAR, PAVING, floor, cellar_wall), (-12, -22, -9, -18.4, CELLAR, PAVING, floor, cellar_wall),
        (8, 8.9, 20.4, 18.4, TERRACE, FLAGS, FLOOR, (RUBBLE, STONE)),
    ])
    # Down to the river
    for x0, x1 in ((-37, -31), (-15, -12.4), (1, 4.6), (11.6, 15)):
        plan.stairs(x0, 20, x1, 22.1, RIVER, 0, "-z", ROCK, STONE)
    plan.stairs(24.88, 20.6, 27, 27, RIVER, 0, "+x", ROCK, STONE)
    # Terrace
    plan.stairs(6.2, 11, 8, 15.4, 0, TERRACE, "+x", ROCK, STONE)
    plan.stairs(20.4, 11, 22.2, 15.4, 0, TERRACE, "-x", ROCK, STONE)
    plan.stairs(11.6, 18.4, 15, 20, 0, TERRACE, "-z", ROCK, STONE, rise=0.24)
    # Cellar: entrance in the west, way out to the alley, end below the store room
    plan.stairs(-27, -25, -23.4, -22, CELLAR, 0, "-x", ROCK, shade(STONE, 0.86))
    plan.stairs(-12, -22, -9, -18.4, CELLAR, 0, "+z", ROCK, shade(STONE, 0.86))
    plan.stairs(-2.6, -25, 1, -22, CELLAR, 0, "+x", ROCK, shade(STONE, 0.86))


def stone_row(a, b, wide, y=0.0, lengths=(0.45, 0.8), tint=STONE, missing=0.04, lift=0.004):
    """Row of single stones in the ground, from a to b along one axis: a curb, a gutter or the border of a pattern."""
    a, b = np.array((a[0], y + lift, a[1]), dtype=float), np.array((b[0], y + lift, b[1]), dtype=float)
    way, length, place = unit(b - a), np.linalg.norm(b - a), 0.0
    up = np.cross((0, 1, 0), way)
    while place < length - 0.05:
        long = min(random.uniform(*lengths), length - place)
        if random.random() > missing:
            inset = random.uniform(0.003, 0.012)
            mesh.sheet(a + way * (place + inset) - up * wide * random.uniform(0.44, 0.5), way, up, long - 2 * inset, wide * random.uniform(0.93, 1.0), ROCK, shade(tint, random.uniform(0.78, 1.04)))
        place += long


def pavement():
    """Curbs, a gutter that leads the rare rain to the river, a ring around the fountain, and sand that the wind has carried in."""
    for z in (-5.5, 4.5):
        for x0, x1 in ((-29, -20.6), (-15.2, 29)) if z > 0 else ((-29, 12.4), (17.4, 29)):
            stone_row((x0, z), (x1, z), 0.17, tint=(248, 234, 208))
    # Gutter in the southern half of the street: two rows of long stones and a dark channel between them
    for shift, wide, tone in ((-0.2, 0.2, (238, 222, 194)), (0.0, 0.17, (168, 140, 108)), (0.2, 0.2, (238, 222, 194))):
        stone_row((-28.9, 3.55 + shift), (-20.7, 3.55 + shift), wide, tint=tone, lengths=(0.6, 1.1), lift=0.005)
        stone_row((-15.1, 3.55 + shift), (28.9, 3.55 + shift), wide, tint=tone, lengths=(0.6, 1.1), lift=0.005)
    for x in (-24, -8.6, 9.0, 25.4):
        ground("drain", x, 3.55, 0.8, 0.36, 0, 0, tint=(214, 196, 170))
    x, z = B
    for count, near, far, tones in ((30, 1.36, 1.72, ((214, 186, 146), (250, 230, 194))), (44, 1.74, 1.98, ((120, 142, 166), (246, 224, 186)))):
        for i in range(count):
            t0, t1 = 2 * math.pi * (i + 0.03) / count, 2 * math.pi * (i + 0.97) / count
            points = [(x + math.cos(t) * r, 0.005, z + math.sin(t) * r) for t, r in ((t0, near), (t1, near), (t1, far), (t0, far))]
            mesh.add(ROCK, points, [(0, 1, 0)] * 4, [[0, 1, 2], [0, 2, 3]], shade(tones[i % 2], random.uniform(0.85, 1.05)))
    for a, b in (((8.1, 9.05), (20.3, 9.05)), ((8.15, 9.2), (8.15, 11)), ((20.25, 9.2), (20.25, 11)), ((8.4, 18.0), (11.6, 18.0)), ((15, 18.0), (20, 18.0))):
        stone_row(a, b, 0.24, TERRACE, tint=(248, 234, 208))
    rng = own_numbers(1, 1, 1)
    for _ in range(46):
        x, z = rng.uniform(-28, 28), rng.uniform(-5.6, 4.6)
        if not plan_solid(x, z, 0.4):
            ground("sand_run" if rng.random() < 0.6 else "gravel", x, z, rng.uniform(1.6, 3.8), rng.uniform(0.9, 1.7), rng.uniform(60, 120), 0, (238, 224, 198), rng.uniform(0.5, 0.9), "scars", rng.random() < 0.5)
    for x, z, y in ((9.7, 16.5, TERRACE), (12.4, 11.6, TERRACE), (18.6, 13.6, TERRACE), (16.4, 9.9, TERRACE), (9.4, -14.6, 0), (19.6, -16.6, 0), (12, -23.6, 0), (15.8, -18, 0), (8, -26.4, 0)):
        ground("sand_run", x, z, 2.3 if y else 3.2, 1.1 if y else 1.5, rng.uniform(0, 360), y, (238, 224, 198), 0.85, "scars")


def house(x0, z0, x1, z1, height, tint=WHITE, foot=0.0, band=None, top=True):
    """Closed house with a flat roof. foot: how far it goes down if it stands at the river, band: color of the paint near the ground."""
    low, high = np.array((x0, foot, z0), dtype=float), np.array((x1, height, z1), dtype=float)
    plan.solid(low, high, STUCCO, tint, 0.045, 1.6, skip=("-y",))
    houses.append((low, high, band))
    if top:
        roof(x0, z0, x1, z1, height, tint)


def low_wall(x0, z0, x1, z1, height, base=0.0, tint=WHITE):
    """Wall with a coping of flat stones. The coping keeps within the height of the wall."""
    thick = 0.07 if height > 0.6 else 0.0
    plan.hidden((x0, base, z0), (x1, base + height, z1), STUCCO)
    # On a floor with rounded edges it has to begin below them.
    sunk = 0.04 if base else 0.0
    mesh.box((x0 - sunk / 10, base - sunk, z0 - sunk / 10), (x1 + sunk / 10, base + height - thick, z1 + sunk / 10), STUCCO, tint, 0.03, 0.7, () if sunk else ("-y",))
    along, length = 0 if x1 - x0 > z1 - z0 else 2, max(x1 - x0, z1 - z0)
    count = max(1, round(length / 0.62))
    for i in range(count):
        p, q = (x0 if along == 0 else z0) + length * i / count, (x0 if along == 0 else z0) + length * (i + 1) / count
        low, high = ((p + 0.004, z0 - 0.045), (q - 0.004, z1 + 0.045)) if along == 0 else ((x0 - 0.045, p + 0.004), (x1 + 0.045, q - 0.004))
        lift = random.uniform(-0.012, 0.0)
        mesh.box((low[0], base + height - thick, low[1]), (high[0], base + height + lift, high[1]), ROCK, shade(STONE, random.uniform(0.88, 1.04)), 0.022, 0.9)


def lamp(x, y, z):
    """Lamp below a ceiling. Its cage stops shots."""
    ceiling_lamp(x, y, z)
    plan.hidden((x - 0.14, y - 0.14, z - 0.14), (x + 0.14, y + 0.02, z + 0.14), "round")


def crate(x, z, size, base=0.0):
    half = size / 2
    low, high = np.array((x - half, base, z - half)), np.array((x + half, base + size, z + half))
    plan.hidden(low, high, WOOD)
    goods(low, high, own_numbers(x, z, 21))


# ---------- North: cellar and courtyard ----------

def cellar():
    """Vaulted cellar below two houses. Only its ways in are open to the sky."""
    wall, ceiling = shade(WHITE, 0.86), 0.75
    x0, x1, z0, z1, top = -27, 1, -28, -19, 4.4
    for a, b, c, d in ((x0, z0, -17.5, -25), (-13, z0, x1, -25), (-17.5, z0, -13, -27), (x0, -22, -17.5, z1), (-13, -22, -12, z1), (-9, -22, x1, z1), (-17.5, -20.4, -13, z1)):
        plan.solid((a, 0, b), (c, top, d), STUCCO, WHITE, 0.0, skip=("-y",))
    for a, b, c, d, y in ((-27, -25, -23.4, -22, 2.4), (-23.4, -25, -17.5, -22, ceiling), (-17.5, -27, -13, -20.4, ceiling), (-13, -25, -2.6, -22, ceiling), (-2.6, -25, x1, -22, 2.4), (-12, -22, -9, z1, 2.4)):
        plan.solid((a, y, b), (c, top, d), STUCCO, wall, 0)
    houses.append((np.array((x0, 0.0, z0)), np.array((x1, top, z1)), None))
    roof(-27, -28, -12, -19, top, WHITE, 1)
    roof(-12, -28, 1, -19, top, OCHRE, 2)
    for a, b in ((-23.4, -17.5), (-9, -2.6)):
        vault(plan, 2, -25, -22, -0.4, ceiling, a, b, wall)
    # A pillar in the wide part, so that nobody sees from one end to the other
    plan.hidden((-16, CELLAR, -24.6), (-14.6, ceiling, -23.2), RUBBLE)
    stones.block((-16, CELLAR, -24.6), (-14.6, ceiling, -23.2), RUBBLE, shade(STONE, 0.9), 0.1, 0.34, 0.02, ("-y", "+y"))
    for y, wide in ((CELLAR, 0.1), (ceiling - 0.22, 0.12)):
        mesh.box((-16 - wide, y, -24.6 - wide), (-14.6 + wide, y + 0.22, -23.2 + wide), ROCK, shade(STONE, 0.84), 0.05, 0.8)
    for z in np.arange(-26.6, -20.5, 0.62):
        if not -24.8 < z < -23.0:
            mesh.rod((-17.5, ceiling - 0.05, z), (-13, ceiling - 0.05, z), 0.085, WOOD, shade(BEAM, random.uniform(0.6, 0.85)), 12, False)
    crate(-20.6, -22.7, 1.0, CELLAR)
    crate(-6.4, -24.4, 1.1, CELLAR)
    for x, z in ((-20.4, -23.5), (-15.3, -25.8), (-15.3, -21.7), (-10.5, -23.5), (-5.8, -23.5)):
        lamp(x, ceiling - (0.055 if x == -20.4 or x == -5.8 else 0.0 if x == -10.5 else 0.1), z)
    # Lines of the lamps along the ceiling
    edges.hanging([(-23.3, 0.69, -23.4), (-20.4, 0.68, -23.5), (-17.6, 0.69, -23.45)], 0.015, 0.009, (60, 56, 52), METAL)
    edges.hanging([(-12.9, 0.74, -23.5), (-10.5, 0.73, -23.5), (-8.9, 0.7, -23.5), (-5.8, 0.68, -23.5)], 0.015, 0.009, (60, 56, 52), METAL)
    # Entrances
    opening(plan, 2, -25, -22, 0, 2.4, -27, -26.5, wall, STONE, 0.62, (True, False))
    opening(plan, 0, -12, -9, 0, 2.4, -19.5, -19, wall, STONE, 0.62, (False, True))
    for x, z in ((-25.6, -23.5), (-1.0, -23.5)):
        lamp(x, 2.4, z)
    lamp(-10.5, 2.4, -20.4)
    # Clay pipes and shelves for jars in the walls
    for face, places in ((lay_face((-27, CELLAR, -28), (1, 0.75, -25), "+z"), (-21.6, -19.2, -7.6, -4.4)), (lay_face((-27, CELLAR, -22), (1, 0.75, -19), "-z"), (-19.0, -4.0))):
        for a in places:
            face.box(a - 0.42, CELLAR + 0.62, a + 0.42, CELLAR + 0.68, 0, 0.12, WOOD, shade(BEAM, 0.7), 0.008)
            face.flat(a - 0.4, CELLAR + 0.68, a + 0.4, CELLAR + 1.24, 0.004, "cloth", (74, 66, 58))
            for s in (-0.27, 0.0, 0.27):
                mesh.lathe(face.point(a + s, CELLAR + 0.68, 0.055), (0, 1, 0), stones.moulded([(0, 0.035), (0.04, 0.06), (0.13, 0.068), (0.2, 0.05), (0.24, 0.028), (0.28, 0.036)], 1), STUCCO, shade((198, 132, 92), random.uniform(0.75, 1.05)), 14, False, exact=True)
    store()


def store():
    """Store room between the cellar and the courtyard."""
    wall = shade(WHITE, 0.92)
    plan.wall(1, -26.4, 6.5, -26, 0, 3.2, STUCCO, WHITE)
    plan.wall(1, -19.4, 6.5, -19, 0, 3.2, STUCCO, WHITE)
    plan.solid((1, 3.2, -26.4), (6.5, 3.5, -19), STUCCO, wall, 0.02)
    crate(2.1, -20.2, 1.2)
    crate(5.4, -25.3, 0.9)
    for x in np.arange(1.5, 6.3, 0.68):
        mesh.rod((x, 3.14, -26), (x, 3.14, -19.4), 0.075, WOOD, shade(BEAM, random.uniform(0.7, 0.95)), 12, False)
    for z in (-24.4, -21.0):
        lamp(3.8, 3.09, z)
    # Shelves with cloth and jars, so flat that nobody hangs on them
    south = lay_face((1, 0, -19.4), (6.5, 3.2, -19), "-z")
    for y in (1.05, 1.55, 2.05):
        south.box(3.2, y, 6.2, y + 0.04, 0, 0.14, WOOD, shade(BEAM, 0.8), 0.006)
        for i in range(9):
            a = 3.4 + i * 0.32
            if random.random() < 0.55:
                mesh.lathe(south.point(a, y + 0.04, 0.07), (0, 1, 0), stones.moulded([(0, 0.04), (0.05, 0.065), (0.14, 0.068), (0.21, 0.045), (0.25, 0.035)], 1), STUCCO, ((206, 140, 98), SKY, WHITE, (222, 176, 110))[int(random.integers(0, 4))], 12, False, exact=True)
            else:
                south.box(a - 0.12, y + 0.04, a + 0.12, y + 0.04 + random.uniform(0.12, 0.28), 0.01, 0.13, "cloth", (LINEN, BLUE, (190, 84, 60), (222, 170, 84))[int(random.integers(0, 4))], 0.02)
    west = lay_face((0, 0, -26), (1, 3.2, -19.4), "+x")
    west.dirt(-22, -19.4, 0, 0.6, 0.8)


def courtyard():
    """Target B: high walls, a gallery on pillars along the northern side."""
    top = 4.0
    plan.wall(6.5, -28, 7, -13, 0, top, STUCCO, WHITE, [(-24.6, -22.4, 0, 2.5), (-20.9, -19.9, 1.2, 2.1)], 0.02)
    plan.wall(7, -13.5, 21.5, -13, 0, top, STUCCO, WHITE, [(8, 10.6, 0, 2.7)], 0.02)
    plan.wall(21, -28, 21.5, -13.5, 0, top, STUCCO, WHITE, [(-17.6, -15, 0, 2.7)], 0.02)
    opening(plan, 2, -24.6, -22.4, 0, 2.5, 6.5, 7)
    opening(plan, 0, 8, 10.6, 0, 2.7, -13.5, -13)
    opening(plan, 2, -17.6, -15, 0, 2.7, 21, 21.5)
    for low, high in (((6.44, top, -28), (7.06, top + 0.1, -12.94)), ((7.06, top, -13.56), (21.56, top + 0.1, -12.94)), ((20.94, top, -28), (21.56, top + 0.1, -13.56))):
        mesh.box(low, high, STUCCO, WHITE, 0.04, 1.2)
    for x, z in ((6.75, -13.25), (21.25, -13.25), (21.25, -20), (14, -13.25)):
        mesh.lathe((x, top + 0.08, z), (0, 1, 0), stones.moulded([(0, 0.2), (0.12, 0.22), (0.2, 0.14), (0.26, 0.11), (0.36, 0.17), (0.48, 0.14), (0.56, 0.04), (0.58, 0.002)], 1), STUCCO, WHITE, 20, False, exact=True)
    house(1, -34, 21.5, -28, 5.4)
    # From the crates of the gallery one nearly touches the edge of its roof.
    plan.hidden((1, 5.4, -28.4), (21.5, 5.95, -28), "round")
    # Gallery
    plan.hidden((10, GALLERY - 0.3, -28), (21, GALLERY, -25), WOOD)
    # Its rounded edges disappear in the walls behind it.
    mesh.box((10, GALLERY - 0.3, -28.05), (21.05, GALLERY, -25), WOOD, (214, 186, 152), 0.02, 1.0)
    for x in np.arange(10.4, 20.9, 0.7):
        mesh.box((x - 0.06, GALLERY - 0.42, -27.9), (x + 0.06, GALLERY - 0.3, -24.92), WOOD, shade(BEAM, random.uniform(0.75, 1.0)), 0.01)
    for x in (10.3, 13.7, 17.1):
        plan.hidden((x - 0.2, 0, -25.4), (x + 0.2, GALLERY - 0.3, -25), "round")
        mesh.lathe((x, 0, -25.2), (0, 1, 0), stones.moulded([(0, 0.27), (0.1, 0.27), (0.16, 0.235), (0.22, 0.2), (0.3, 0.19), (1.2, 0.185), (2.0, 0.17), (2.06, 0.19), (2.12, 0.18), (2.2, 0.22), (2.32, 0.28), (2.4, 0.29)], 2), STUCCO, STONE, 32, False)
        mesh.box((x - 0.3, 2.38, -25.42), (x + 0.3, GALLERY - 0.29, -24.98), STUCCO, STONE, 0.02)
    low_wall(10, -25.25, 12.2, -25, 0.95, GALLERY)
    low_wall(13.6, -25.25, 19.2, -25, 0.95, GALLERY)
    low_wall(10, -28, 10.25, -25.25, 0.95, GALLERY)
    plan.stairs(19.2, -25, 21, -19.4, 0, GALLERY, "-z", ROCK, STONE)
    side = lay_face((19.2, 0, -25), (21, GALLERY, -19.4), "-x")
    side.dirt(-24.8, -20.4, 0, 0.5, 0.6)
    for x in (12, 15.4, 18.2):
        lamp(x, GALLERY - 0.3, -26.5)
    # Tiles along the walls
    tile_band(lay_face((7, 0, -13.5), (21.5, top, -13), "-z"), 11.2, 20.9, 1.0, 0.36, 1)
    tile_band(lay_face((21, 0, -28), (21.5, top, -13.5), "-x"), -19.2, -18.0, 1.0, 0.36, 2)
    tile_band(lay_face((6.5, 0, -28), (7, top, -13), "+x"), -19.6, -14.0, 1.0, 0.36, 3)
    tile_band(lay_face((1, 0, -34), (21.5, 5.4, -28), "+z"), 7.2, 9.9, 1.0, 0.36, 4)
    fountain()
    low_wall(8.4, -18.4, 8.9, -15.8, 1.1)
    crate(17.6, -23.2, 1.2)
    crate(16.4, -14.4, 1.2)
    crate(17.5, -14.3, 0.9)
    crate(11.4, -26.6, 1.2)


def fountain():
    """Round basin that has long been dry, with a broken column."""
    x, z = B
    for i in range(12):
        t = math.pi / 2 * (i + 0.5) / 12
        a, b = 1.15 * math.cos(t), 1.15 * math.sin(t)
        plan.hidden((x - a, 0, z - b), (x + a, 0.8, z + b), "round")
    first = len(mesh.pieces)
    mesh.lathe((x, 0, z), (0, 1, 0), stones.moulded([(0.0, 1.24), (0.08, 1.24), (0.12, 1.18), (0.2, 1.1), (0.45, 1.09), (0.6, 1.13), (0.67, 1.2), (0.74, 1.21), (0.8, 1.17), (0.81, 1.08), (0.78, 0.99), (0.6, 0.97), (0.34, 0.9), (0.28, 0.5), (0.27, 0.02)], 2), ROCK, STONE, 64, False)
    # What is left of the column in its middle, below the edge
    mesh.lathe((x, 0.26, z), (0.04, 1, 0.02), stones.moulded([(0, 0.26), (0.1, 0.26), (0.14, 0.18), (0.4, 0.15), (0.52, 0.14), (0.54, 0.09), (0.5, 0.002)], 3), ROCK, shade(STONE, 0.95), 32, False)
    stones.weather(first, 0.5, 0.35, (128, 112, 84))
    rng = own_numbers(x, z, 6)
    for i in range(16):
        # Tiles on the outside of the basin
        turn = 2 * math.pi * i / 16
        way, right = np.array((math.cos(turn), 0, math.sin(turn))), np.array((math.sin(turn), 0, -math.cos(turn)))
        if rng.random() < 0.85:
            middle = np.array((x, 0.36, z)) + way * 1.108
            points = [middle - right * 0.13, middle - (0, 0.13, 0), middle + right * 0.13, middle + (0, 0.13, 0)]
            mesh.add("base:tiles", points, [way] * 4, [[0, 1, 2], [0, 2, 3]], (BLUE, SKY)[i % 2])
    for _ in range(26):
        turn, far = rng.uniform(0, 6.28), rng.uniform(0.2, 0.84)
        size = rng.uniform(0.03, 0.09)
        stones.lump((x + math.cos(turn) * far, 0.29, z + math.sin(turn) * far), size, STUCCO, (206, 180, 142), rng, 2.4)


def northern_houses():
    house(-38, -34, -27, -30.5, 4.2, OCHRE)
    house(-27, -34, -14, -28, 5.2, CREAM)
    house(-14, -34, 1, -28, 6.0, WHITE)
    house(-29, -19, -20.5, -6.5, 4.8, WHITE, band=SKY)
    house(-20.5, -19, -12, -6.5, 5.9, CREAM)
    house(-9, -19, -3.2, -6.5, 5.6, OCHRE)
    house(-3.2, -19, 3, -6.5, 4.4, WHITE, band=BLUE)
    house(3, -19, 6.5, -13, 3.6, CREAM)
    house(6.5, -10, 17.4, -6.5, 4.2, WHITE)
    house(17.4, -10, 29, -6.5, 5.2, SUN)
    house(12, -13, 21, -10, 5.0, OCHRE)
    house(21, -13, 29, -10, 4.4, WHITE)
    house(21.5, -34, 29.6, -20.6, 4.6, WHITE, band=SKY)
    house(29.6, -34, 38, -20.6, 5.8, OCHRE)


# ---------- Middle ----------

def water_tower():
    """Round water tank of the town: a whitewashed drum below a shallow dome, with pipes, a ladder and a band of tiles."""
    x, z, r = -4, -0.6, 3.3
    for i in range(18):
        t = math.pi / 2 * (i + 0.5) / 18
        a, b = r * math.cos(t), r * math.sin(t)
        plan.hidden((x - a, 0, z - b), (x + a, 5.2, z + b), "round")
    up = (0, 1, 0)
    mesh.lathe((x, 0, z), up, [(-0.02, 3.36), (0.32, 3.36), (0.38, 3.33), (0.4, 3.28)], RUBBLE, STONE, 96, False, exact=True)
    rows = np.arange(0.4, 4.41, 0.8)
    mesh.lathe((x, 0, z), up, [(y, 3.27) for y in rows], STUCCO, WHITE, 96, False, exact=True)
    mesh.lathe((x, 0, z), up, [(4.4, 3.27), (4.46, 3.33), (4.8, 3.33), (4.86, 3.27), (4.98, 3.29), (5.05, 3.36), (5.16, 3.44), (5.26, 3.45), (5.3, 3.4), (5.32, 3.1)], STUCCO, WHITE, 96, False, exact=True)
    mesh.lathe((x, 0, z), up, [(0.42, 3.284), (1.16, 3.284)], STUCCO, SKY, 96, False, exact=True)
    mesh.lathe((x, 5.3, z), up, [(1.25 * math.sin(t), 3.12 * math.cos(t)) for t in np.linspace(0, math.pi / 2 - 0.03, 14)], STUCCO, shade(WHITE, 0.97), 72, False)
    mesh.lathe((x, 6.5, z), up, stones.moulded([(0, 0.5), (0.1, 0.5), (0.16, 0.34), (0.5, 0.32), (0.56, 0.4), (0.62, 0.36), (0.8, 0.12), (0.84, 0.002)], 3), STUCCO, WHITE, 32, False)
    # Tiles below the edge, vents between them
    for i in range(48):
        turn = 2 * math.pi * i / 48
        way, right = np.array((math.cos(turn), 0, math.sin(turn))), np.array((math.sin(turn), 0, -math.cos(turn)))
        middle = np.array((x, 4.63, z)) + way * 3.338
        points = [middle - right * 0.13, middle - (0, 0.13, 0), middle + right * 0.13, middle + (0, 0.13, 0)]
        if random.random() < 0.93:
            mesh.add("base:tiles", points, [way] * 4, [[0, 1, 2], [0, 2, 3]], (BLUE, SKY, DEEP)[i % 3])
    for i in range(8):
        turn = 2 * math.pi * (i + 0.5) / 8
        way = np.array((math.cos(turn), 0, math.sin(turn)))
        mesh.lathe(np.array((x, 3.7, z)) + way * 3.24, way, [(0, 0.24), (0.07, 0.24), (0.07, 0.18), (0.035, 0.17)], STUCCO, WHITE, 18, False, exact=True)
        mesh.lathe(np.array((x, 3.7, z)) + way * 3.28, way, [(0, 0.18), (0.004, 0.001)], "cloth", (30, 30, 32), 18, False, exact=True)
    # Iron pipes with valves on the southern and the western side
    for turn in (1.2, 3.5):
        way = np.array((math.cos(turn), 0, math.sin(turn)))
        at = np.array((x, 0, z)) + way * 3.3
        mesh.tube([at + (0, 0.02, 0), at + (0, 5.0, 0), at - way * 0.1 + (0, 5.12, 0)], 0.045, METAL, (126, 120, 112), 12, 0.05)
        for y in (0.95, 2.3, 3.4):
            mesh.lathe(at + (0, y, 0), up, [(0, 0.045), (0, 0.075), (0.05, 0.075), (0.05, 0.045)], METAL, (112, 82, 60), 12, False)
        mesh.lathe(at + way * 0.005 + (0, 1.35, 0), way, [(0, 0.02), (0.045, 0.02), (0.045, 0.09), (0.065, 0.09), (0.065, 0.015)], METAL, (176, 58, 44), 16, False)
    turn = 5.0
    way, right = np.array((math.cos(turn), 0, math.sin(turn))), np.array((math.sin(turn), 0, -math.cos(turn)))
    for s in (-0.22, 0.22):
        foot = np.array((x, 0, z)) + way * 3.39 + right * s
        mesh.rod(foot + (0, 3.2, 0), foot + (0, 5.6, 0), 0.016, METAL, (120, 92, 72), 8)
    for y in np.arange(3.35, 5.5, 0.3):
        mid = np.array((x, y, z)) + way * 3.39
        mesh.rod(mid - right * 0.22, mid + right * 0.22, 0.011, METAL, (120, 92, 72), 6)
    # Time: plaster has fallen, water has run down below the pipes
    rng = own_numbers(x, z, 9)
    for i in range(15):
        size = rng.uniform(0.7, 1.7)
        curved((x, z), 3.285, rng.uniform(0, 6.28), rng.uniform(0.7, 4.0), size, size * 0.8, str(rng.choice(["loss_1", "loss_2", "loss_3"])), (224, 190, 146))
    for i in range(20):
        curved((x, z), 3.285, rng.uniform(0, 6.28), rng.uniform(3.1, 3.5), rng.uniform(0.4, 0.9), 2.0, str(rng.choice(["streak_1", "streak_2"])), (206, 186, 156), rng.uniform(0.4, 0.8), out=0.006)
    for i in range(16):
        curved((x, z), 3.285, i * 2 * math.pi / 16, 0.68, 1.4, 0.55, "dirt", alpha=0.8, sheet="decals", out=0.007)
    for turn, y in ((0.4, 1.9), (2.4, 1.5), (4.0, 2.1), (5.6, 1.7)):
        curved((x, z), 3.285, turn, y, 0.6, 2.6, "split_1", sheet="scars", out=0.0095)
        curved((x, z), 3.285, turn + 0.3, y - 0.3, 1.2, 0.6, "burst", (248, 230, 200), sheet="scars", out=0.0095)
    for turn in (1.2, 3.5):
        curved((x, z), 3.285, turn, 1.0, 0.7, 1.5, "rust_run", sheet="scars", out=0.01)


def stall(x0, z0, x1, z1, wares, stripes, height=2.55, filled=True):
    """Table of a trader with a striped roof on four posts. filled: with bowls, otherwise details.py puts scanned fruit on it."""
    rng = own_numbers(x0, z0, 4)
    plan.solid((x0, 0.9, z0), (x1, 1.0, z1), WOOD, (206, 176, 142), 0.012, 1.0)
    plan.hidden((x0, 0, z0), (x1, 0.9, z1), WOOD)
    mesh.box((x0 + 0.05, 0, z0 + 0.05), (x1 - 0.05, 0.9, z1 - 0.05), WOOD, (120, 96, 74), 0, 1.0, ("-y", "+y"))
    for face in around(np.array((x0, 0, z0)), np.array((x1, 0.9, z1))):
        count = max(2, round((face.end - face.start) / 0.32))
        for i in range(count):
            a, b = face.start + (face.end - face.start) * i / count, face.start + (face.end - face.start) * (i + 1) / count
            points = [face.point(a, 0.93, 0.012), face.point((a + b) / 2, 0.93, 0.03), face.point(b, 0.93, 0.012), face.point(b, 0.12, 0.02), face.point((a + b) / 2, 0.09, 0.055), face.point(a, 0.12, 0.02)]
            mesh.add("cloth", points, [face.normal - face.right * 0.3 * face.way, face.normal, face.normal + face.right * 0.3 * face.way] * 2, [[0, 1, 4], [0, 4, 5], [1, 2, 3], [1, 3, 4]], shade(stripes[i % 2], rng.uniform(0.86, 0.98)))
    for x in (x0 + 0.05, x1 - 0.05):
        for z in (z0 + 0.05, z1 - 0.05):
            plan.hidden((x - 0.05, 1.0, z - 0.05), (x + 0.05, height, z + 0.05), "round")
            mesh.rod((x, 1.0, z), (x, height + 0.02, z), 0.04, WOOD, shade(BEAM, rng.uniform(0.85, 1.05)), 12)
    plan.hidden((x0 - 0.1, height - 0.2, z0 - 0.1), (x1 + 0.1, height + 0.08, z1 + 0.1), "canopy")
    plan.hidden((x0 + 0.06, 1.0, z0 + 0.06), (x1 - 0.06, 1.17, z1 - 0.06), "round")
    middle = (z0 + z1) / 2
    for s in (-1, 1):
        cloth([(x0 - 0.12, height + 0.06, middle), (x1 + 0.12, height + 0.06, middle), (x1 + 0.12, height - 0.12, middle + s * (z1 - z0 + 0.3) / 2), (x0 - 0.12, height - 0.12, middle + s * (z1 - z0 + 0.3) / 2)], stripes[0], stripes[1], 0.05, 9, 4, max(4, round((x1 - x0) * 2)))
    count = round((x1 - x0) / 0.5) if filled else 0
    for i in range(count):
        x = x0 + (i + 0.5) * (x1 - x0) / count
        for z in (z0 + 0.3, z1 - 0.3):
            tint = wares[(i + (z > middle)) % len(wares)]
            if len(wares) > 4:
                cone_of_spice(x, 1.0, z, 0.19, tint)
            else:
                fruit(x, 1.0, z, 0.21, tint, rng)


def street():
    """Market street. The water tower stands in the middle, one passes it on both sides."""
    water_tower()
    # The gates of both yards do not lie on one line.
    plan.wall(-29.5, -6.5, -29, 5.5, 0, 4.0, STUCCO, OCHRE, [(-3.6, -0.6, 0, 3.0)], 0.04)
    plan.wall(29, -6.5, 29.5, 5.5, 0, 4.0, STUCCO, OCHRE, [(2.8, 5.3, 0, 3.0)], 0.04)
    for x, p, q in ((-29.5, -3.6, -0.6), (29, 2.8, 5.3)):
        opening(plan, 2, p, q, 0, 3.0, x, x + 0.5, OCHRE)
        mesh.box((x - 0.06, 4.0, -6.5), (x + 0.56, 4.1, 5.5), STUCCO, WHITE, 0.04, 1.2)
        for z in np.arange(-6.2, 5.4, 1.45):
            # Merlons with round heads
            mesh.box((x + 0.03, 4.08, z), (x + 0.47, 4.42, z + 0.7), STUCCO, OCHRE, 0.04)
            mesh.lathe((x + 0.03, 4.42, z + 0.35), (1, 0, 0), [(0, 0.35), (0.44, 0.35)], STUCCO, OCHRE, 28)
        for side in ("-x", "+x"):
            tile_band(lay_face((x, 0, -6.5), (x + 0.5, 4.0, 5.5), side), p - 0.5, q + 0.2, 3.36, 0.3, round(x))
    # Two houses step into the street and close the views past the tower.
    house(-20.6, 0.6, -15.2, 5.5, 3.6, WHITE, band=BLUE)
    house(12.4, -6.5, 17.4, -2.4, 3.8, CREAM)
    spices, oranges = ((214, 110, 40), (188, 52, 40), (232, 188, 70), (126, 140, 66), (150, 96, 60)), ((232, 134, 40), (150, 168, 70), (206, 62, 46), (236, 200, 90))
    for (a, b, c, d), wares, stripes in (((-24.4, -6.5, -21.6, -5.4), oranges, STRIPES[0]), ((8.6, -6.5, 11.4, -5.4), spices, STRIPES[1]), ((20.4, -1.4, 23.2, -0.3), oranges, STRIPES[2])):
        stall(a, b, c, d, wares, stripes)
    crate(-12.3, 0.9, 1.2)
    crate(-11.1, 0.5, 0.9)
    crate(6.6, 4.6, 1.2)
    crate(24.4, -5.6, 1.8)
    low_wall(20.6, 1.6, 21.1, 3.4, 1.1)
    # Cloth over the street on ropes from roof to roof, high above everybody
    for x0, x1, a, b, tint in ((-27.4, -24.0, 4.7, 4.5, SKY), (-14.6, -11.0, 4.75, 4.85, LINEN), (2.6, 6.2, 4.8, 4.5, (206, 104, 72)), (6.8, 10.4, 4.5, 4.8, LINEN), (18.4, 22.0, 4.9, 4.6, BLUE), (23.0, 26.6, 4.6, 4.9, (228, 176, 92))):
        for x, y in ((x0, a), (x1, b)):
            edges.hanging([(x, y + 0.02, -6.6), (x, y - 0.12, -0.5), (x, y + 0.02, 5.6)], 0.05, 0.012, (170, 150, 116), parts=8)
        for z0, z1 in ((-6.2, -0.8), (0.2, 5.2)):
            if random.random() < 0.88:
                cloth([(x0, a - 0.02, z0), (x1, b - 0.02, z0), (x1, a - 0.1, z1), (x0, b - 0.1, z1)], shade(tint, random.uniform(0.9, 1.05)), None, 0.34, 10, 9)


# ---------- South: river and terrace ----------

def southern_houses():
    house(-29, 5.5, -22.4, 20, 5.4, OCHRE, RIVER)
    house(-22.4, 5.5, -15, 20, 4.4, WHITE, RIVER)
    house(-12.4, 5.5, -5.6, 20, 4.8, WHITE, RIVER, band=SKY)
    house(-5.6, 5.5, 1, 20, 5.9, SUN, RIVER)
    house(29, 20, 38, 34, 4.2, OCHRE, RIVER)
    house(-31, 14, -29, 20, 3.4, WHITE, RIVER)


def terrace():
    """Target A: a terrace above the river, below a ledge that one reaches from both ends."""
    plan.solid((4.6, 0, 5.5), (22.6, LEDGE + 2.4, 5.9), STUCCO, WHITE, 0.03, skip=("-y",))
    mesh.box((4.55, LEDGE + 2.4, 5.42), (22.65, LEDGE + 2.5, 5.98), STUCCO, WHITE, 0.035, 1.2)
    houses.append((np.array((4.6, 0, 5.5)), np.array((22.6, LEDGE + 2.4, 5.9)), BLUE))
    plan.stairs(4.58, 5.9, 10.6, 7.3, 0, LEDGE, "+x", ROCK, STONE)
    plan.stairs(16.6, 5.9, 22.6, 7.3, 0, LEDGE, "-x", ROCK, STONE)
    plan.solid((10.6, 0, 5.9), (16.6, LEDGE, 7.3), FLAGS, STONE, 0.0, skip=("-y",))
    plan.solid((6.6, 0, 7.3), (20.6, LEDGE, 8.9), STUCCO, WHITE, 0.0, skip=("-y", "+y"))
    mesh.sheet((6.6, LEDGE, 8.9), (1, 0, 0), (0, 0, -1), 14.0, 1.6, FLAGS, STONE, 0.95)
    for a, b in ((6.6, 9.4), (10.8, 13.2), (15.2, 17.6), (19.0, 20.6)):
        low_wall(a, 8.65, b, 8.9, 0.95, LEDGE)
    low_wall(6.6, 7.3, 6.85, 8.65, 0.95, LEDGE)
    low_wall(20.35, 7.3, 20.6, 8.65, 0.95, LEDGE)
    # Blind arches carry the ledge.
    front = lay_face((6.6, TERRACE, 7.3), (20.6, LEDGE, 8.9), "+z")
    for i, a in enumerate(np.linspace(9.7, 18.7, 5)):
        spring = TERRACE + 0.95
        panel(front, [(a - math.cos(t) * 0.68, spring + math.sin(t) * 0.68) for t in np.linspace(0, math.pi, 17)] + [(a + 0.68, TERRACE), (a - 0.68, TERRACE)], -0.02, 0.006, STUCCO, shade(SANDY, 0.72) if i % 2 else FADED)
        arch_ring(front, a, spring, 0.68, 0.2, -0.02, 0.07, STUCCO, STONE, 11)
        for s in (-1, 1):
            p, q = sorted((a + s * 0.68, a + s * 0.88))
            front.box(p, TERRACE, q, spring, -0.02, 0.065, STUCCO, STONE, 0.015, 0.6)
    front.box(8.0, LEDGE - 0.16, 20.4, LEDGE - 0.02, -0.02, 0.09, ROCK, STONE, 0.025, 1.2)
    # Parapet above the river, and a high piece of wall beside the last steps
    low_wall(16, 19.7, 26, 20.1, 3.4, RIVER)
    low_wall(8, 18.1, 11.6, 18.4, 0.9, TERRACE)
    low_wall(15, 18.1, 20.4, 18.4, 0.9, TERRACE)
    low_wall(8, 15.4, 8.3, 18.1, 0.9, TERRACE)
    low_wall(20.1, 15.4, 20.4, 18.1, 0.9, TERRACE)
    crate(9.4, 9.8, 1.2, TERRACE)
    crate(18.8, 17.2, 1.2, TERRACE)
    crate(17.6, 17.4, 0.9, TERRACE)
    low_wall(10.4, 14.6, 10.9, 17, 1.05, TERRACE)
    crate(17.8, 10.6, 1.2, TERRACE)
    # Sails above both corners at the river. Their posts stand on the parapet, so the ground stays free.
    for corner, side, front, tints in (((20.25, 18.25), (20.25, 15.65), (15.25, 18.25), (LINEN, (196, 104, 74))), ((8.15, 18.25), (8.15, 15.65), (11.35, 18.25), (SKY, LINEN))):
        tops = []
        for number, (x, z) in enumerate((corner, side, front)):
            top = TERRACE + (4.75, 4.4, 4.4)[number]
            plan.hidden((x - 0.05, TERRACE + 0.9, z - 0.05), (x + 0.05, top, z + 0.05), "round")
            mesh.rod((x, TERRACE + 0.88, z), (x, top, z), 0.045, WOOD, BEAM, 12)
            mesh.lathe((x, TERRACE + 0.9, z), (0, 1, 0), [(0, 0.1), (0.05, 0.1), (0.09, 0.05)], METAL, IRON, 12, False)
            tops.append(np.array((x, top - 0.05, z)))
        c, a, b = tops
        cloth([c, a, a * 0.42 + b * 0.42 + c * 0.16, b], *tints, 0.12, stripes=5)
        for p, q in ((c, a), (c, b), (a, b)):
            edges.hanging((p, q), 0.04, 0.009, (206, 184, 140), parts=6)


def pier(x0, z0, x1, z1, top, end):
    """Rest of the old bridge: hewn stones, a string course, blind arches at the sides, and stones where the next arch began."""
    y, rng = RIVER, own_numbers(x0, z0, 8)
    low, high = plan.hidden((x0, y, z0), (x1, top, z1), RUBBLE)
    stones.block(low, high, RUBBLE, STONE, 0.12, 0.85, 0.035)
    # The lower edge of the stones is uneven. This stands behind it and goes into the ground.
    mesh.box((x0 + 0.06, y - 0.25, z0 + 0.06), (x1 - 0.06, y + 0.3, z1 - 0.06), RUBBLE, shade(STONE, 0.7), 0, None, ("-y", "+y"))
    keep(hidden=True)
    for h in (y + 0.32, top - 0.42):
        for face in around(low, high):
            count = max(1, round((face.end - face.start) / 1.1))
            for i in range(count):
                a, b = (face.start + (face.end - face.start) * k / count for k in (i, i + 1))
                face.box(a + 0.01, h, b - 0.01, h + 0.2, -0.05, 0.09, ROCK, shade(STONE, rng.uniform(0.78, 0.98)), 0.03)
    for side in ("-x", "+x"):
        face = lay_face(low, high, side)
        middle, wide = (face.start + face.end) / 2, min(2.2, (face.end - face.start) * 0.3)
        spring = y + 1.25
        panel(face, [(middle - math.cos(t) * wide * 0.8, spring + math.sin(t) * wide * 0.62) for t in np.linspace(0, math.pi, 19)] + [(middle + wide * 0.8, y + 0.54), (middle - wide * 0.8, y + 0.54)], -0.05, 0.03, STUCCO, shade(SANDY, 0.6))
        arch_ring(face, middle, spring, wide * 0.8, 0.34, -0.05, 0.1, ROCK, shade(STONE, 0.95), 15, 0.16, 0.775)
    # The first stones of the arch that has fallen reach out above everybody.
    way = 1 if end > (z0 + z1) / 2 else -1
    plan.hidden((x0, top - 0.62, end), (x1, top + 0.3, end + way * 0.95), "round")
    plan.hidden((x0, top - 0.3, end), (x1, top + 0.4, end + way * 1.6), "round")
    for k in range(5):
        for i in range(4):
            wide = (x1 - x0) / 4
            if k > 2 and rng.random() < 0.45:
                continue
            reach, rise = 0.12 + k * 0.32, top - 0.42 + 0.17 * k ** 0.8
            middle, half = np.array((x0 + (i + 0.5) * wide, rise, end + way * (reach - 0.05))), np.array((wide * 0.485, 0.21, 0.2))
            mesh.box(middle - half * rng.uniform(0.92, 1, 3), middle + half * rng.uniform(0.92, 1, 3), ROCK, shade(STONE, rng.uniform(0.74, 0.98)), 0.05)
    # Broken edge of the way on top
    for face in around(low, high):
        a = face.start
        while a < face.end - 0.2:
            wide = rng.uniform(0.35, 0.85)
            if rng.random() < 0.42:
                place = face.point(min(a + wide / 2, face.end - 0.1), top + 0.1, -0.24)
                stones.lump(place, (wide, rng.uniform(0.24, 0.62), 0.42) if face.axis == 2 else (0.42, rng.uniform(0.24, 0.62), wide), ROCK, shade(STONE, rng.uniform(0.76, 1.0)), rng, 4.5, 0.0, 0.08, 0.08)
            a += wide
    for _ in range(9):
        tuft((rng.uniform(x0 + 0.3, x1 - 0.3), top, rng.uniform(z0 + 0.3, z1 - 0.3)), rng.uniform(0.3, 0.6), (132, 124, 70), rng)
    for face in around(low, high):
        for _ in range(3):
            face.decal(str(rng.choice(["leak_1", "leak_2"])), rng.uniform(face.start + 0.4, face.end - 0.4), top - 1.3, 0.9, 1.6, alpha=0.6, out=0.045)


# Large pieces have broken off the big rock at the river, one box would stand 1.6 m out of the stone. From its middle:
# x0, z0, x1, z1, height. Nobody can climb it, even its lowest part is higher than a jump.
BROKEN = ((-1.35, -1.15, 0.95, 1.6, 2.86), (-1.35, -1.6, 1.0, -1.15, 2.35), (-1.3, -2.05, 0.95, -1.6, 1.25),
          (-1.35, 1.6, -0.6, 2.05, 1.6), (-0.6, 1.6, 0.0, 2.05, 2.05), (0.0, 1.6, 0.98, 2.15, 2.75),
          (0.95, 0.0, 1.35, 1.3, 2.86), (0.95, -0.8, 1.35, -0.4, 2.1), (0.95, -0.4, 1.35, 0.0, 2.65),
          (1.35, -0.75, 1.58, 0.1, 1.3), (1.35, 0.1, 1.58, 1.3, 1.9), (-1.62, -1.97, -1.3, -1.2, 1.1), (-1.6, -1.2, -1.35, 0.0, 1.6),
          (-1.58, 0.0, -1.35, 0.8, 1.8), (0.95, 1.3, 1.45, 2.1, 2.25), (0.95, -1.2, 1.4, -0.8, 1.75),
          (0.95, -2.0, 1.4, -1.2, 1.1), (-1.7, 0.8, -1.35, 1.35, 1.55), (-1.6, 1.35, -1.3, 1.9, 1.15))


def rock(x, z, w, d, h, y=RIVER, seed=5, body=None):
    """Weathered rock with smaller stones and dry grass around it. Its collision is a box that it fills almost completely, or body."""
    rng = own_numbers(x, z, seed)
    layered_rock(x, z, w, d, h, y, rng, sides=44 if h < 2 else 64)
    for x0, z0, x1, z1, high in body or ((-w / 2, -d / 2, w / 2, d / 2, h),):
        plan.hidden((x + x0, y, z + z0), (x + x1, y + high, z + z1), "round")
    for _ in range(8):
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(0.54, 0.8) + 0.4 * rng.random() ** 2
        size = rng.uniform(0.04, 0.28) * rng.uniform(0.6, 1)
        high = min(size * rng.uniform(0.5, 0.8), 0.15)
        at = (x + math.cos(turn) * far * w, y + high * 0.36, z + math.sin(turn) * far * d)
        if 20.3 < at[2] < 31.7:
            stones.lump(at, (size * rng.uniform(1, 1.6), high, size), ROCK, (232, 220, 200), rng, 2.4, tip=0.1)
    for _ in range(7):
        turn = rng.uniform(0, 2 * math.pi)
        c, s = math.cos(turn), math.sin(turn)
        edge = min(w / 2 / max(abs(c), 1e-3), d / 2 / max(abs(s), 1e-3))
        edge *= 0.9 if body else 1
        at = (x + c * (edge + 0.03), y, z + s * (edge + 0.03))
        if 20.3 < at[2] < 31.8:
            tuft(at, rng.uniform(0.13, 0.19), ((132, 126, 72), (108, 114, 60))[int(rng.integers(0, 2))], rng)


def river():
    """Long open bed. Two broken bridge piers close the view in the west, rocks give the only cover."""
    y = RIVER
    pier(-23.4, 20, -19.4, 27.4, 2.2, 27.4)
    pier(-29.8, 26.4, -26.6, 34, 2.0, 26.4)
    house(27, 27, 29, 34, 3.0, OCHRE, y, top=False)
    mesh.box((26.95, 3.0, 26.95), (29.05, 3.1, 34), STUCCO, WHITE, 0.035, 1.2)
    for spot in ((-35.2, 28.6, 2.0, 1.6, 1.3), (-13.6, 29, 2.2, 1.8, 1.4), (-6.4, 23.4, 1.8, 1.4, 1.2), (3.4, 28.6, 2.2, 2.0, 2.6), (-16.4, 29.7, 3.2, 4.6, 2.9, RIVER, 5, BROKEN), (9.6, 24.0, 2.4, 1.9, 2.7), (19.6, 28.4, 2.1, 1.7, 1.4), (20.4, 22.4, 1.5, 1.2, 1.0)):
        rock(*spot)
    river_bank()
    rng = own_numbers(1, 2, 3)
    for _ in range(90):
        # Pebbles gather in long bands, as the water has left them.
        x, z = rng.uniform(-37.5, 24.5), rng.uniform(20.4, 31.7)
        if abs(math.sin(x * 0.13 + z * 0.75)) < 0.45 or plan_solid(x, z, y + 0.2):
            continue
        size = rng.uniform(0.05, 0.2)
        high = min(size * 0.55, 0.085)
        stones.lump((x, y + high * 0.32, z), (size * rng.uniform(1, 1.5), high, size), STUCCO, ((222, 210, 190), (190, 178, 160), (238, 230, 214))[int(rng.integers(0, 3))], rng, 2.2, tip=0.06)
    for x, z, size in ((-32, 24, 3.4), (-14, 25, 3.8), (-1, 25.6, 3.6), (6.6, 29.6, 3.2), (14.4, 26.6, 3.8), (22.4, 26, 3.0), (-9.4, 29.4, 3.0), (-25, 23.6, 2.6)):
        ground("crackle", x, z, size, size * 0.8, rng.uniform(0, 360), y, (238, 224, 198), 0.85, "wear")
    # A trunk that the last flood has left at the bank
    low, high = plan.hidden((6.2, y, 31.35), (11.4, y + 0.42, 31.85), "round")
    mesh.lathe((6.2, y + 0.2, 31.62), (1, 0.008, -0.006), [(i * 0.13 + k, r * (1 - i * 0.007)) for i in range(40) for k, r in ((0, 0.178), (0.105, 0.2))] + [(5.2, 0.12)], STUCCO, (122, 98, 74), 18, exact=True)


def plan_solid(x, z, y):
    return any(low[0] - 0.1 < x < high[0] + 0.1 and low[2] - 0.1 < z < high[2] + 0.1 and low[1] < y < high[1] for low, high, kind in plan.boxes if kind != "border")


def river_bank():
    """Washed out bank on the other side of the river, too high to climb, with palms, reeds and dry shrubs on it."""
    y0, y1 = RIVER, 0.6
    plan.hidden((-38, y0, 32), (27, y1, 34), "round")
    x = np.linspace(-39, 27.4, 134)
    share = np.concatenate([np.linspace(0, 1, 12), 1 + np.linspace(0.12, 1, 9) ** 1.5])
    u, v = np.meshgrid(x, share, indexing="ij")
    wall = np.clip(v, 0, 1)
    rough = 0.075 * fractal(u, wall * 1.6 + 5, 1.6, 21, 4) + 0.05 * fractal(u, wall * 3 + 9, 0.6, 22, 3)
    # Layers of earth and gravel stand out by different amounts.
    ledge = 0.04 * np.sin(wall * 17 + 1.5 * fractal(u, wall, 5, 23, 2))
    z = 32.02 + np.clip(rough + ledge, -0.13, 0.12) * (v <= 1) + 0.05 * wall + np.clip(v - 1, 0, 1) * 4.2
    y = y0 - 0.05 + (y1 - y0 + 0.03) * wall + (0.05 * fractal(u, z, 2.2, 24, 3) - 0.05) * (v >= 1)
    points = np.stack([u, y, z], -1)
    normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    normal *= np.where((normal * (0, 0.7, -0.7)).sum(-1, keepdims=True) < 0, -1, 1)
    tone = mix((206, 186, 156), (232, 216, 188), 0.5 + 0.5 * np.sin(wall * 17 + 1.5 * fractal(u, wall, 5, 23, 2)) * (v <= 1) + 0.5 * (v > 1)) * (0.86 + 0.14 * wall + 0.12 * fractal(u, y * 4 + z, 0.9, 25, 3))[..., None]
    index = np.arange(u.size).reshape(u.shape)
    for part, material in ((slice(0, 12), ROCK), (slice(11, None), SAND)):
        used = index[:, part]
        mesh.add(material, points[:, part].reshape(-1, 3), normal[:, part].reshape(-1, 3), quads(np.arange(used.size).reshape(used.shape)))
        mesh.pieces[-1]["tint"] = linear(np.clip(tone[:, part].reshape(-1, 3), 0, 255))
    rng = own_numbers(32, 34, 5)
    for _ in range(24):
        # Stones that look out of the bank
        a, size = rng.uniform(-37.5, 26), rng.uniform(0.08, 0.2)
        stones.lump((a, rng.uniform(y0, y1 - 0.1), 32.03), (size * 1.4, size, size * 0.7), ROCK, (226, 212, 188), rng, 2.6, 0.0, 0.3)
    mesh.group = "far"
    for a in np.arange(-36, 26, 2.1):
        if not -30.2 < a < -26.2:
            tuft((a + rng.uniform(-0.7, 0.7), y1 - 0.02, 32.32), rng.uniform(0.25, 0.42), ((132, 124, 70), (104, 114, 58), (146, 132, 80))[int(rng.integers(0, 3))], rng)
    for _ in range(80):
        a, b = rng.uniform(-37, 26.6), rng.uniform(32.2, 35.6)
        if not -30.2 < a < -26.2:
            tuft((a, y1 - 0.06, b), rng.uniform(0.4, 1.0), ((132, 124, 70), (104, 114, 58), (146, 132, 80))[int(rng.integers(0, 3))], rng)
    for a, b, radius, high in ((-36.4, 33.2, 0.8, 1.0), (-24.4, 33.0, 0.9, 1.2), (-19.2, 33.6, 0.7, 0.8), (-10.8, 33.5, 1.0, 1.3), (-3.0, 33.4, 0.8, 0.9), (1.4, 33.0, 0.7, 1.0), (8.4, 33.7, 1.0, 1.2), (13.6, 33.4, 0.8, 0.9), (17.6, 33.4, 0.9, 1.2), (24.6, 33.0, 0.8, 1.0)):
        bush(a, b, y1 - 0.05, radius, high, ((88, 104, 56), (108, 108, 62), (76, 98, 52))[int(rng.integers(0, 3))], 70, 0.42, "small")
    for a, b, high in ((-33.4, 33.6, 7.2), (-17.2, 34.4, 8.0), (-14.8, 33.4, 6.0), (-4.0, 34.2, 8.4), (11.2, 34.6, 8.4), (12.6, 33.5, 5.4), (21.4, 34.0, 7.6)):
        palm(a, b, y1 - 0.05, high, (74, 100, 48), 14, leaflets=3, ring=0.45)
    mesh.group = "map"


# ---------- Yards ----------

def yards():
    for z, spans in ((-12.5, ((-38, -36.2), (-31.2, -29), (29, 34), (37, 38))), (10, ((-38, -37.6), (-34.4, -29), (29, 34), (37, 38)))):
        for a, b in spans:
            low_wall(a, z, b, z + 0.5, 3.0, 0, OCHRE if a > 0 else CREAM)
    # A piece of wall closes the view along the whole western side, a palm has grown at its end.
    low_wall(-36.2, -18, -30.8, -17.5, 2.6)
    palm(-30.5, -17.75, 0, 6.4, (74, 100, 48), 17, plan)
    crate(-30, -14, 1.2)
    crate(-28.2, -28.6, 1.8)
    crate(-34.6, 14.4, 1.2)
    house(22.6, 5.5, 29, 9, 3.8, OCHRE, band=BLUE)
    # Screens beside the yard of the defenders: nobody looks far through the openings, and the way takes a moment longer.
    low_wall(29, 9, 29.5, 14.8, 3.0, 0, OCHRE)
    low_wall(29, 17.8, 29.5, 20, 3.0, 0, OCHRE)
    low_wall(30.8, -18, 31.3, -12.5, 3.0, 0, OCHRE)
    crate(28.2, -19.6, 1.2)
    crate(35.6, -16.8, 1.8)
    low_wall(26.2, 14.7, 26.7, 18.3, 2.4)
    crate(36.6, 17.6, 1.2)


def marks():
    for (x, z), y, letter in ((A, TERRACE, "a"), (B, 0, "b")):
        plan.zone(f"site_{letter}", (x, y + 1, z), (8, 2.2, 8))
        kit.frame_lines(x - 4, z - 4, x + 4, z + 4, 0.14, (70, 116, 160), y)
        ground(letter, x + (0 if letter == "a" else -2.6), z, 1.9, 1.9, 0, y, (70, 116, 160), 0.95, "markings")
    plan.zone("buy_attack", (-33.5, 1.5, -1), (9, 3, 22))
    plan.zone("buy_defend", (33.5, 1.5, -1), (9, 3, 22))
    for i in range(4):
        for k in range(6):
            plan.spawn(round(-36.6 + i * 1.8, 2), round(-9.4 + k * 3.2, 2), 270, "attack")
            plan.spawn(round(36.6 - i * 1.8, 2), round(-9.4 + k * 3.2, 2), 90, "defend")


# ---------- Fronts of the houses ----------

def dress():
    """Doors, windows, lattices, awnings and lamps wherever a wall is free. Signs show the ways to the targets."""
    fronts = Fronts(plan)
    signs = (((-29.5, 0, -6.5), (-29, 4, 5.5), "+x", 0.6, "b"), ((-20.5, 0, -19), (-12, 5.9, -6.5), "+z", -13.0, "b"), ((-3.2, 0, -19), (3, 4.4, -6.5), "+z", 2.2, "b"), ((4.6, 0, 5.5), (22.6, 5.6, 5.9), "-z", 5.6, "a"), ((-5.6, -1.2, 5.5), (1, 5.9, 20), "-z", 0.2, "a"),
             ((21.5, 0, -34), (29.6, 4.6, -20.6), "+z", 22.6, "b"), ((29, 0, 9), (29.5, 3, 14.8), "+x", 14.0, "a"), ((-22.4, -1.2, 5.5), (-15, 4.4, 20), "+z", -16.0, "a"), ((22.6, 0, 5.5), (29, 3.8, 9), "+z", 28.0, "a"))
    for room in ROOMS:
        for side, start, end, bottom, top, _ in room.openings:
            fronts.take(room.wall(side), (start + end) / 2, bottom, end - start + 0.5, top - bottom + 0.2)
    for low, high, side, a, letter in signs:
        face = lay_face(low, high, side)
        y = 2.0 if fronts.floor(face, a) > -0.5 else 1.1
        fronts.take(face, a, y - 0.45, 0.9, 0.9)
        face.box(a - 0.4, y - 0.4, a + 0.4, y + 0.4, -0.02, 0.05, "base:tiles", WHITE, 0.012)
        face.mark(letter, a, y, 0.62, 0.62, DEEP, 0.98, 0.056)
    for number, (low, high, band) in enumerate(houses):
        rng = own_numbers((low[0] + high[0]) / 2, (low[2] + high[2]) / 2, 31)
        blue = BLUES[int(rng.integers(0, len(BLUES)))]
        for face in around(low, high):
            length = face.end - face.start
            if length < 1.2:
                continue
            foot(fronts, face, band)
            count = max(1, round(length / 2.5))
            had_door = False
            for i in range(count):
                a = face.start + (i + 0.5) * length / count + rng.uniform(-0.15, 0.15)
                y = fronts.floor(face, a)
                luck = rng.random()
                market = abs(face.point(a, 0)[2]) < 7 and abs(a) < 29 and face.axis == 2
                if not had_door and luck < 0.42 and y > -0.5 and fronts.free(face, a, y + 0.02, 1.8, 2.5, 0.7):
                    tint = BLUES[int(rng.integers(0, len(BLUES)))]
                    door(face, a, y, 1.15, 2.2, tint)
                    fronts.take(face, a, y, 1.75, 2.5)
                    had_door = True
                    if market and fronts.free(face, a, y + 2.95, 2.4, 0.55, 1.5):
                        awning(face, a, y + 3.42, 2.4, 1.4, *STRIPES[int(rng.integers(0, 4))])
                        plan.hidden(face.point(a - 1.2, y + 2.8, 0), face.point(a + 1.2, y + 3.42, 1.42), "canopy")
                        fronts.take(face, a, y + 2.7, 2.4, 0.8)
                    elif fronts.free(face, a + 1.15, y + 3.0, 0.3, 0.7, 0.6):
                        lantern(face, a + 1.15, y + 3.4)
                        fronts.take(face, a + 1.15, y + 2.8, 0.4, 0.7)
                elif luck < 0.9 and fronts.free(face, a, y + 1.02, 1.95, 1.4, 0.4):
                    window(face, a, y + 1.12, 0.85, 1.12, blue, True)
                    fronts.take(face, a, y + 1.0, 1.9, 1.4)
                elif fronts.free(face, a, y + 1.02, 1.25, 1.4, 0.4):
                    window(face, a, y + 1.12, 0.85, 1.12, blue, True, "shut" if luck < 0.95 else "barred")
                    fronts.take(face, a, y + 1.0, 1.2, 1.4)
                # Second row, out of reach
                level = y + 3.05
                if face.top - level > 2.05 and luck > 0.68 and fronts.free(face, a, level - 0.5, 1.7, 2.3, 0.75):
                    bay(face, a, level, 1.45, 1.55, 0.58, blue)
                    plan.hidden(face.point(a - 0.74, level - 0.45, 0), face.point(a + 0.74, level + 1.7, 0.6), "round")
                    fronts.take(face, a, level - 0.5, 1.7, 2.3)
                elif face.top - level > 1.4 and fronts.free(face, a, level, 1.95, 1.35, 0.5):
                    window(face, a, level + 0.1, 0.8, 1.05, blue, False, "shut" if face.plane == 5.9 else None)
                    fronts.take(face, a, level, 1.9, 1.35)
                elif face.top - level > 0.75 and rng.random() < 0.7 and fronts.free(face, a, level, 0.7, 0.66, 0.3):
                    niche_window(face, a, level + 0.05, 0.48)
                    fronts.take(face, a, level, 0.7, 0.66)
                if rng.random() < 0.5 and face.top - y > 3.5 and round(face.plane, 1) not in (5.9, -28.0):
                    p = a + length / count / 2
                    if fronts.free(face, p, face.top - 0.34, 0.64, 0.26, 0.5):
                        spout(face, p, face.top - 0.2)
                        fronts.take(face, p, face.top - 0.4, 0.2, 0.36)
    flowers(fronts)


def foot(fronts, face, band):
    """Rubble or paint along the lowest part of a wall, where it is free."""
    count = max(1, round((face.end - face.start) / 1.2))
    cuts = np.linspace(face.start, face.end, count + 1)
    for a, b in zip(cuts, cuts[1:]):
        middle = (a + b) / 2
        y = fronts.floor(face, middle)
        if fronts.solid([face.point(p, y + 0.3, 0.08) for p in (a + 0.05, middle, b - 0.05)]).any() or not fronts.solid([face.point(p, y + 0.6, -0.05) for p in (a + 0.05, middle, b - 0.05)]).all() or abs(fronts.floor(face, a + 0.05) - fronts.floor(face, b - 0.05)) > 0.01:
            continue
        if y < -0.5:
            face.box(a, y, b, 0.12, -0.02, 0.05, RUBBLE, shade(STONE, 0.92), 0, 1.6)
            face.box(a, 0.12, b, 0.24, -0.02, 0.08, ROCK, shade(STONE, random.uniform(0.88, 1.0)), 0, 1.6)
        elif band:
            face.flat(a, y, b, y + 0.82, 0.0035, STUCCO, shade(band, random.uniform(0.96, 1.02)), 0.6)
        else:
            face.box(a, y - 0.02, b, y + 0.28, -0.02, 0.022, STUCCO, shade(STONE, 0.86), 0, 1.6)


def flowers(fronts):
    """Climbing plants, the only strong color beside the blue."""
    pink, orange = (222, 74, 140), (236, 150, 70)
    for low, high, side, a, y, w, h, tint in (((4.6, 0, 5.5), (22.6, 5.6, 5.9), "-z", 13.4, 0, 2.2, 5.0, pink), ((7, 0, -13.5), (21.5, 4, -13), "-z", 19.6, 0, 1.9, 3.8, pink), ((-12.4, -1.2, 5.5), (-5.6, 4.8, 20), "-z", -9.1, 0, 1.4, 4.4, orange),
                                              ((-29, 0, -19), (-20.5, 4.8, -6.5), "-x", -9.0, 0, 1.8, 4.4, pink), ((21, 0, -28), (21.5, 4, -13.5), "+x", -19.2, 0, 1.6, 3.6, orange), ((29, 0, 17.8), (29.5, 3, 20), "+x", 18.9, 0, 1.6, 2.8, pink), ((-5.6, -1.2, 5.5), (1, 5.9, 20), "+x", 17.8, 0, 1.7, 4.8, pink)):
        face = lay_face(low, high, side)
        harbour.flowers(face, a, y, w, h, tint)
        # Thin stems that carry them
        for s in (-0.12, 0.0, 0.14):
            edges.strand([face.point(a + s * (1 - t) + s * 4 * t * w * 0.35, y + h * 0.8 * t, 0.03 + 0.02 * math.sin(t * 9 + s * 20)) for t in np.linspace(0, 1, 9)], 0.012, WOOD, (112, 92, 72), 5)


# ---------- Ends of the area ----------
def ends():
    """The town, the roads and the river go on behind low walls, fences and a few drums. The invisible border alone stops everybody there."""
    def across(side, p, q):
        x = side * 38.19
        return ((x, q), (x, p)) if side < 0 else ((x, p), (x, q))

    fallen = ((0, 2.2), (0.12, 1.6), (0.2, 0.95), (0.5, 0.75), (0.7, 1.05), (0.86, 1.7), (1, 2.3))
    garden = ((0, 1.35), (0.06, 1.05), (0.45, 0.95), (0.52, 0.6), (0.64, 0.9), (0.94, 1.05), (1, 1.4))
    for side, p, q, tops, tint, seed in ((-1, -30.5, -21, fallen, CREAM, 71), (-1, -12.5, -6, garden, WHITE, 72), (-1, 2.5, 10, fallen, OCHRE, 73), (1, -12.5, -7.5, garden, WHITE, 74), (1, 1.5, 10, fallen, CREAM, 75)):
        edges.ragged_wall(*across(side, p, q), tops, 0.36, STUCCO, tint, shade(SANDY, 0.86), seed=seed, rough=0.12, inside=RUBBLE)
        face = lay_face((-38.2, 0, p) if side < 0 else (38, 0, p), (-38, 2, q) if side < 0 else (38.2, 2, q), "+x" if side < 0 else "-x")
        edges.crumbs(face, p + 0.8, q - 0.8, 0, [WHITE, SANDY, shade(SANDY, 0.8)], round((q - p) * 4), 0.12, STUCCO)
        for a in np.arange(p + 1.6, q - 1, 2.0):
            place = face.point(a, 0, 0.75)
            ground("gravel", place[0], place[2], 1.8, 1.1, 90, 0, (232, 218, 194), sheet="scars")
    edges.picket_fence(*across(-1, -21, -12.5), 1.15, 0, tint=(206, 184, 156), missing=0.12, broken=0.14, paint=(104, 146, 184))
    edges.rails(*across(-1, 10, 19.8), 1.1, 0, (186, 158, 126), (0.42, 0.9), broken=(2,), radius=0.06)
    edges.wire_fence(*across(-1, 20.1, 32), 1.7, RIVER, torn=(1, 3), tint=(136, 112, 92))
    edges.picket_fence(*across(1, -20.6, -12.5), 1.15, 0, tint=(206, 184, 156), missing=0.1, broken=0.14, paint=(104, 146, 184))
    edges.wire_fence(*across(1, 10, 19.8), 1.6, 0, torn=(2,), tint=(120, 134, 142), plinth=0.22)
    road_block(-1, -6, 2.5)
    road_block(1, -7.5, 1.5)
    # Driftwood in the fence of the river
    rng = own_numbers(38, 26, 2)
    for _ in range(9):
        a, h = rng.uniform(20.8, 31.4), rng.uniform(0.05, 0.6)
        p = np.array((-38.24, RIVER + h, a))
        edges.strand([p, p + (rng.uniform(-0.1, 0.1), rng.uniform(-0.05, 0.25), 0.5), p + (rng.uniform(-0.2, 0.1), rng.uniform(0, 0.4), rng.uniform(0.9, 1.4))], rng.uniform(0.018, 0.045), WOOD, (170, 150, 128), 6)


def road_block(side, p, q):
    """Drums, trestles and a painted bar where a road leaves the town."""
    x, rng = side * 38.36, own_numbers(side * 38, p, 4)
    count = 5
    places = [np.array((x, 0, p + 0.5 + (q - p - 1) * i / (count - 1))) for i in range(count)]
    for i, place in enumerate(places):
        tint = (BLUE, (176, 92, 58), (206, 198, 180), (96, 110, 96), BLUE)[i]
        mesh.lathe(place, (rng.uniform(-0.02, 0.02), 1, 0), [(0, 0.285), (0.28, 0.285), (0.3, 0.305), (0.33, 0.285), (0.57, 0.285), (0.6, 0.305), (0.63, 0.285), (0.88, 0.3), (0.85, 0.26), (0.85, 0.01)], METAL, tint, 18, False, exact=True)
        stones.lump(place + (0, 0.93, 0), (0.26, 0.17, 0.22), STUCCO, (206, 186, 156), rng, 2.6)
    for number, (a, b) in enumerate(zip(places, places[1:])):
        for i in range(6):
            u, v = a + (b - a) * i / 6, a + (b - a) * (i + 1) / 6
            mesh.beam(u + (-side * 0.02, 1.03 - 0.012 * number, 0), v + (-side * 0.02, 1.03 - 0.012 * number, 0), 0.035, 0.15, WOOD, ((206, 82, 62), LINEN)[i % 2])
    edges.hanging([place + (-side * 0.12, 0.7, 0) for place in places], 0.12, 0.014, (196, 176, 138))


def height_outside(x, z, r):
    """Hills around the town. The river goes on in the west in soft bends."""
    x, z, r = (np.asarray(v, dtype=float) for v in (x, z, r))
    slope = 13 * np.clip((-z - 46) / 95, 0, 1) ** 1.1
    ridge = np.clip((r - 120) / 260, 0, 1) ** 1.25 * (40 + 30 * fractal(x, z, 130, 83, 5) - 34 * np.abs(fractal(x, z, 62, 84, 5)))
    ground_ = -0.07 + slope + ridge + 0.9 * fractal(x, z, 22, 85, 3) * np.clip((r - 60) / 30, 0, 1) + np.clip((z - 32) / 3, 0, 1) * 0.6
    middle = 26 + 11 * np.sin(np.clip(-x - 40, 0, 900) / 46)
    bed = np.clip(1.25 - np.abs(z - middle) / (6.4 + np.clip(-x - 38, 0, 200) * 0.03), 0, 0.25) * 4 * (x < 0)
    return ground_ * (1 - bed) + (RIVER - 0.08 - np.clip((r - 120) / 260, 0, 1) * 2) * bed


def surroundings():
    """The town goes up a slope in the north, a palm grove lies in the south, dry hills stand all around."""
    mesh.group = "far"
    earth, pale, scrub, rubble = (186, 164, 130), (206, 186, 152), (146, 142, 104), (164, 146, 120)

    def color(x, z, y, slope):
        base = mix(earth, pale, 0.5 + 0.8 * fractal(x, z, 48, 86, 4))
        base = mix(base, scrub, np.clip(0.9 * fractal(x, z, 30, 87, 4) + 0.15, 0, 0.6) * np.clip((np.hypot(x, z) - 45) / 40, 0, 1))
        base = mix(base, rubble, np.clip(slope * 2.6 - 0.15 + 0.35 * fractal(x, z, 26, 90, 4), 0, 0.85))
        road = np.clip(1.6 - np.abs(z + np.where(x < 0, 1.8, 3.0) - 7 * np.sin(np.clip(np.abs(x) - 44, 0, 300) / 32)) / 2.4, 0, 1) * (np.abs(x) > 37)
        base = mix(base, (222, 208, 180), 0.7 * road)
        # Gardens and palms accompany the river.
        green = np.clip(1.5 - np.abs(z - 48 - 9 * np.sin(x / 40)) / 12, 0, 1) * (z > 36)
        base = mix(base, (126, 128, 80), green * (0.4 + 0.4 * fractal(x, z, 9, 88, 3)))
        return base * (1 + 0.08 * fractal(x, z, 6, 89, 3))[..., None]

    landscape((37.75, 33.75), 460, height_outside, color, 180, 40, 1.9)
    edges.turf(92, SAND, ALBEDO)
    rows = [
        # West and east of the yards
        (-52, -20.5, 10, 9, 5.0, WHITE), (-49.5, -9.6, 8, 5.4, 4.0, OCHRE), (-50, 2.8, 9, 8, 4.8, CREAM), (-63, -13, 9, 9, 5.2, WHITE), (-64, 3.6, 10, 9, 4.6, OCHRE), (-54, -33, 11, 9, 5.4, OCHRE), (-49, 11.8, 7, 5.5, 3.8, WHITE),
        (42.4, -23, 9, 9.6, 5.2, CREAM), (43, -12, 9, 5, 4.4, WHITE), (43.5, 2.6, 9, 7.4, 5.0, OCHRE), (42.6, 12.6, 10, 8.6, 4.4, WHITE), (57, -17, 10, 9, 5.4, WHITE), (57, 3, 10, 9, 4.8, CREAM), (43, 24, 10, 10, 5.2, WHITE), (56, 17, 10, 10, 4.6, OCHRE),
        # North, one row above the other
        (-36, -45, 10, 9, 6.0, WHITE), (-24, -44, 9, 8.6, 6.8, OCHRE), (-13, -45.5, 10, 9, 7.2, WHITE), (-1, -44, 9, 8.6, 6.4, CREAM), (10, -45, 9, 9, 7.4, WHITE), (21, -44, 10, 8.6, 6.4, OCHRE), (33, -45, 10, 9, 6.6, WHITE),
        (-44, -60, 11, 9, 5.6, CREAM), (-30, -59, 10, 9, 5.4, WHITE), (-18, -61, 9, 9, 6.0, WHITE), (-6, -59, 10, 9, 5.2, OCHRE), (7, -61, 10, 9, 5.8, WHITE), (20, -59, 9, 9, 5.4, CREAM), (32, -60, 11, 9, 5.8, WHITE), (45, -57, 9, 9, 5.2, OCHRE),
        (-22, -76, 10, 9, 5.6, OCHRE), (-8, -75, 10, 9, 6.0, WHITE), (6, -77, 10, 9, 5.2, WHITE), (-14, -92, 11, 9, 5.4, CREAM),
        # South, between the palms
        (-34, 58, 10, 8, 4.4, WHITE), (6, 62, 11, 8, 4.2, OCHRE), (24, 56, 9, 8, 4.4, WHITE)]
    for i, (x, z, w, d, h, tint) in enumerate(rows):
        middle = np.array([x + w / 2]), np.array([z + d / 2])
        y = float(height_outside(*middle, np.hypot(*middle))[0])
        far_house(x, z, w, d, y - 0.1, h, tint, i in (3, 10, 16, 20, 28, 34, 42), abs(x + w / 2) < 49 and abs(z) < 26)
    neighbours()
    rng = own_numbers(5, 60, 1)
    for x, z in ((-42.6, -24), (-44.5, 9.4), (-41.6, 17.6), (41.2, -8.2), (41.6, 21.4), (55, -5), (-57, -4.6), (-3.4, -38.6), (38.6, -38)):
        palm(x, z, 0, rng.uniform(6.0, 8.8), (74, 100, 48), 10, dates=False, leaflets=2, ring=0.9)
    grove = []
    for _ in range(400):
        x, z = rng.uniform(-60, 60), rng.uniform(38.5, 57)
        if len(grove) < 7 and all(math.hypot(x - a, z - b) > 5.5 for a, b in grove):
            grove.append((x, z))
            palm(x, z, 0.45, rng.uniform(6.0, 9.5), (74, 100, 48), 10, dates=False, leaflets=2, ring=0.9)
    trees = []
    for _ in range(3000):
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(72, 210)
        x, z = math.cos(turn) * far, math.sin(turn) * far
        if len(trees) < 64 and not (z < -30 and abs(x) < 52 and far < 105) and fractal(np.array([x]), np.array([z]), 30, 87, 4)[0] > 0.05:
            trees.append((x, float(height_outside(np.array([x]), np.array([z]), np.array([far]))[0]), z, rng.uniform(2.6, 5.0)))
    edges.thin_far_trees(trees, [(124, 132, 88), (142, 142, 98), (108, 120, 78)], rng, 0.0)
    mesh.group = "map"


def neighbours():
    """What stands right behind the barriers: carts, a lorry road with poles, garden walls, stones in the river."""
    edges.cart(-42.6, -3.2, 20, 0)
    edges.cart(42.0, -4.6, 170, 0)
    edges.car(47.5, -1.2, 8, (150, 164, 166), 0, True)
    for a, b, tops in (((-41, -21.4), (-49, -21.4), ((0, 1.3), (0.4, 0.9), (1, 1.6))), ((-40.6, 10.6), (-49, 10.6), ((0, 1.5), (0.6, 0.8), (1, 1.4))), ((40.4, 10.8), (52, 10.8), ((0, 1.2), (0.5, 1.5), (1, 0.9))), ((40.6, -13.2), (43, -13.2), ((0, 1.4), (1, 1.8)))):
        edges.ragged_wall(a, b, tops, 0.34, STUCCO, WHITE, shade(SANDY, 0.86), seed=int(abs(a[1]) * 3), inside=RUBBLE)
    for points in ([(-41, 2.0), (-55, 1.0), (-72, 3.6), (-92, 8)], [(41, 0.6), (56, -0.4), (74, 3.0), (95, 6)]):
        tops = [edges.pole(x, z, 6.8, float(height_outside(np.array([x]), np.array([z]), np.array([math.hypot(x, z)]))[0]), (90,)) for x, z in points]
        for a, b in zip(tops, tops[1:]):
            for p, q in zip(a, b):
                edges.hanging((p, q), 0.8, 0.012, (58, 52, 46), METAL, 7)
    rng = own_numbers(-46, 26, 7)
    for x, z, w in ((-41.6, 23.2, 1.7), (-44.5, 29.4, 2.4), (-49, 24.6, 2.0)):
        layered_rock(x, z, w * 1.2, w, w * 0.7, RIVER - 0.1, rng, sides=26)
    for _ in range(40):
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(1.03, 1.55)
        x, z = math.cos(turn) * 38.6 * far * 1.25, math.sin(turn) * 34.6 * far * 1.25
        if abs(x) > 39 or abs(z) > 36:
            tuft((x, float(height_outside(np.array([x]), np.array([z]), np.array([math.hypot(x, z)]))[0]), z), rng.uniform(0.3, 0.8), ((136, 126, 74), (112, 116, 64))[int(rng.integers(0, 2))], rng)
    for x, z in ((-40.4, -16.4), (-41.2, 5.8), (40.6, -16), (40.8, 5.6), (41.4, 17.0), (-42.4, 33.8), (-40.2, 13.2)):
        bush(x, z, 0.0, rng.uniform(0.7, 1.0), rng.uniform(0.9, 1.4), (96, 104, 58), 70, 0.42, "small")
    outside_ground(rng)
    # The other half of the bridge still stands behind the southern bank.
    for x, z, h in ((-28.2, 41.5, 2.4), (-21.4, 38.6, 1.5)):
        mesh.box((x - 1.6, 0, z - 2.4), (x + 1.6, h, z + 2.4), RUBBLE, shade(STONE, 0.92), 0.1, 1.2, ("-y",))


def level_outside(x, z):
    return float(height_outside(np.array([x]), np.array([z]), np.array([math.hypot(x, z)]))[0])


def outside_ground(rng):
    """Stones, dry grass, tracks and forgotten things, so that the ground behind the barriers is no empty plane."""
    for x, z, w in ((-46.5, 1.4, 0.9), (-52, -1.6, 1.3), (46, 5.6, 1.0), (52, -7.4, 1.5), (-27, 38.4, 1.4), (-9.6, 37.2, 1.0), (7.8, 38.2, 1.7), (17.6, 36.8, 0.9), (25, 39.6, 1.5), (-37.4, 37.4, 1.3)):
        layered_rock(x, z, w * 1.2, w, w * 0.6, level_outside(x, z) - 0.08, rng, sides=22)
    for _ in range(75):
        # Small stones along the roads and on the bank
        if rng.random() < 0.5:
            x, z = rng.uniform(-37, 28), 34.4 + 9 * rng.random() ** 1.5
        else:
            x, z = rng.choice((-1, 1)) * (39 + 16 * rng.random() ** 1.4), rng.uniform(-9, 10)
        size = rng.uniform(0.08, 0.3)
        stones.lump((x, level_outside(x, z) + size * 0.12, z), (size * rng.uniform(1, 1.5), size * 0.55, size), ROCK, ((222, 210, 190), (196, 182, 160))[int(rng.integers(0, 2))], rng, 2.3, tip=0.1)
    for _ in range(90):
        if rng.random() < 0.6:
            x, z = rng.uniform(-37, 28), 35.6 + 9 * rng.random() ** 1.3
        else:
            x, z = rng.choice((-1, 1)) * (39.4 + 13 * rng.random()), rng.choice((-1, 1)) * rng.uniform(4.2, 12)
        tuft((x, level_outside(x, z), z), rng.uniform(0.3, 0.75), ((136, 126, 74), (112, 116, 64), (150, 136, 84))[int(rng.integers(0, 3))], rng)
    # Tracks of cars and carts on both roads, and a path on the bank
    for side in (-1, 1):
        middle = -1.8 if side < 0 else -3.0
        for k in range(3):
            x = side * (42.6 + k * 7.6)
            ground("tyres", x, middle + 0.5 * k * side, 8.0, 1.9, 2 * side * k, level_outside(x, middle) + 0.035, alpha=0.75)
        for a, b in ((side * 40.6, middle - 3.1), (side * 45.5, middle + 3.0)):
            ground("gravel", a, b, 2.4, 1.6, 20, level_outside(a, b) + 0.03, (232, 218, 194), 1, "scars")
    for x in (-32, -22, -12, -2, 8, 18):
        ground("tyres", x, 37.6, 10.2, 1.5, 0, level_outside(x, 37.6) + 0.05, alpha=0.6)
        ground("crackle", x + 4, 41, 4, 3.4, 30, level_outside(x + 4, 41) + 0.05, (238, 224, 198), 0.9, "wear")
    # A field wall, a cart, jars that nobody has fetched, a tyre
    for a, b, tops, seed in (((-36, 42.6), (-24, 42.6), ((0, 0.9), (0.4, 0.6), (0.7, 0.8), (1, 0.4)), 81), ((-6, 44), (16, 44), ((0, 0.5), (0.3, 0.9), (0.6, 0.55), (1, 0.8)), 82)):
        edges.ragged_wall(a, b, tops, 0.5, RUBBLE, STONE, shade(SANDY, 0.86), 0.42, seed=seed, rough=0.1)
    edges.cart(2.6, 37.0, 200, 0.45)
    for x, z, tall in ((-11.6, 35.6, 0.8), (-11.0, 35.9, 0.6), (-42.6, 3.4, 0.8), (-43.1, 3.0, 0.65), (43.4, 1.0, 0.75)):
        profile = stones.moulded([(0, 0.16), (0.12, 0.26), (0.38, 0.34), (0.64, 0.28), (0.82, 0.15), (0.92, 0.14), (1.0, 0.19)], 1)
        mesh.lathe((x, level_outside(x, z) - 0.03, z), (0.05, 1, 0.02), [(h * tall, w * tall) for h, w in profile], STUCCO, (198, 132, 96), 18, False, exact=True)
    for x, z in ((-44.4, -6.2), (41.0, -7.4)):
        mesh.lathe((x, level_outside(x, z), z), (0, 1, 0), [(0.0, 0.22), (0.0, 0.32), (0.05, 0.36), (0.15, 0.36), (0.2, 0.32), (0.2, 0.22), (0.1, 0.2)], METAL, (46, 44, 42), 22, False, exact=True)


# ---------- Loose things and traces of time ----------

def decoration(time):
    """Places for loose things: at the foot of the walls, but not in front of doors, plus some that are chosen by hand."""
    rng, d = own_numbers(9, 9, 9), plan.decor
    for face, a, b, y, box in time.feet(2.3, 0.9):
        middle = (a + b) / 2
        p = face.point(middle, y, 0.42)
        if box[2] in ("round", WOOD) or not any(abs(y - level) < 0.02 for level in (0, RIVER, CELLAR, TERRACE, GALLERY, LEDGE)) or abs(p[0]) > 37.4 or abs(p[2]) > 31.6 or rng.random() < (0.0 if y == TERRACE else 0.3):
            continue
        d(p[0], y, p[2], 0, "crate_small", "barrel", "jar_large", "bucket")
    for x, z, y in ((-16.6, -26.4, CELLAR), (-13.8, -26.2, CELLAR), (-17.0, -21.2, CELLAR), (-13.6, -21.0, CELLAR), (2.0, -25.2, 0), (5.8, -20.0, 0), (1.8, -22.2, 0), (13, -27.4, GALLERY), (16, -27.4, GALLERY), (18.6, -27.4, GALLERY), (8.8, 17.6, TERRACE), (12.0, 9.5, TERRACE), (14.4, 9.5, TERRACE), (19.7, 9.6, TERRACE), (16.2, 17.6, TERRACE), (19.6, 16.2, TERRACE), (8.8, 16.0, TERRACE), (10.8, 17.7, TERRACE), (8.8, 7.8, LEDGE), (18.4, 7.8, LEDGE)):
        d(x, y, z, 0, "crate_small", "bucket")


def weather():
    """Wind and sun: sand in all corners, dust on the white walls, earth that shows through broken plaster."""
    time = Weather(plan.boxes, plan.size)
    core = {STUCCO: (222, 190, 146), RUBBLE: (232, 214, 184), PAVING: (232, 214, 184), FLAGS: (232, 214, 184)}
    time.edges(lambda kind: core.get(kind, (222, 190, 146)), (STUCCO,), 0.7)
    time.dirt((255, 250, 240), 0.55, 0.7, 0.55)
    time.dirt((244, 228, 200), 0.95, 0.7, 0.85, "wear", "drift", 0.45)
    time.drifts(SANDY, 0.24, SAND)
    time.weeds(0.16, (160, 156, 92), 0.2)
    time.scatter("blotch", 46, (1.8, 3.6), (244, 228, 200), 0.6)
    time.scatter("crackle", 12, (1.4, 2.6), alpha=0.6, where=lambda x, z, y: y < 0.5)
    time.scatter("joints", 22, (0.8, 1.6), alpha=0.8, where=lambda x, z, y: y > -0.5 and abs(x) < 29)
    time.scatter("repair", 6, (1.2, 1.9), (222, 206, 178), 1, where=lambda x, z, y: abs(x) < 28 and -6 < z < 5)
    time.scatter("litter", 10, (1.0, 1.7), alpha=0.9, where=lambda x, z, y: abs(x) < 28 and y == 0)
    for x, z, length, yaw in ((-34, -12, 9, 92), (-33.4, 3, 8, 86), (33.6, -13, 9, 88), (34, 6, 8, 94), (-20, -2.2, 9, 2), (20, 1.0, 8, 178)):
        ground("tyres", x, z, length, 1.8, yaw, 0, alpha=0.5)
    for x, z, y in ((13.4, -16.6, 0), (14, 15, TERRACE), (-4, 4.4, 0), (-20, -4, 0), (24, 2.4, 0), (4, -23, 0), (-15, -25.8, CELLAR), (10, -8.6, 0)):
        ground("grime", x, z, 3.2, 3.2, random.uniform(0, 360), y, alpha=0.5)
    decoration(time)
    damage(time)
    wires()


def damage(time):
    """Old shots, cracks, fallen plaster and rust. Something has hit the street and the terrace."""
    harm = edges.Damage(time)
    faces = [face for low, high, kind in plan.boxes if kind == STUCCO and high[1] - low[1] > 1.3 and max(high[0] - low[0], high[2] - low[2]) > 1.1 for face in around(low, high) if abs(face.plane) < (37.9 if face.axis == 0 else 33.8)]
    harm.walls(faces, ("loss_1", "loss_2", "loss_3"), 0.17, (0.7, 1.6), 0.8, (0.5, 5.0), (222, 188, 142), (1.0, 1.0), 0.0075, "wear")
    harm.walls(faces, ("streak_1", "streak_2"), 0.22, (0.4, 0.9), (1.2, 2.0), (1.4, 5.0), (216, 196, 164), (0.3, 0.7), 0.005, "wear")
    harm.walls(faces, ("split_1", "split_2"), 0.1, (0.35, 0.6), 3.3, (1.1, 4.6), (250, 236, 214))
    harm.walls(faces, "burst", 0.05, (0.9, 1.5), 0.5, (0.8, 2.6), (246, 226, 194))
    harm.walls(faces, ("bullet", "chip"), 0.26, (0.13, 0.25), 1.0, (0.5, 2.8), (244, 226, 198))
    harm.walls(faces, "flakes", 0.1, (0.9, 1.7), 0.9, (0.6, 4.6), (232, 212, 180))
    harm.walls(faces, "rust_run", 0.02, (0.25, 0.4), (0.7, 1.2), (1.6, 3.4), (255, 240, 220), (0.5, 0.8))
    harm.rubble([WHITE, SANDY, shade(SANDY, 0.8), (206, 150, 110)], 0.035, (3, 7), 0.1, STUCCO, (STUCCO,), True)
    for x, z, y, size in ((-9.4, 3.2, 0, 2.4), (15.6, 12.2, TERRACE, 2.2), (30.6, -9.0, 0, 2.2), (9.6, -23.4, 0, 1.8)):
        ground("soot", x, z, size, size, 0, y, sheet="scars")
        ground("gravel", x + 0.3, z + 0.2, size * 0.9, size * 0.7, random.uniform(0, 360), y, (232, 218, 194), sheet="scars")
    # Sand blows in through the gaps at the border.
    for x, z, yaw in ((-37.2, -26, 90), (-37.2, -3, 90), (-37.2, 7, 90), (-37.2, 14, 90), (37.2, -3, -90), (37.2, 6, -90), (37.2, -17, -90), (37.2, 14, -90)):
        for shift in (0, 0.8):
            ground("sand_run", x - shift * math.copysign(1, x), z + shift * 1.6, 4.6, 1.8, yaw, 0, (238, 224, 198), 0.8, "scars")
    harm.ground("gravel", 26, (0.8, 1.6), (232, 218, 194), 0.9)
    harm.ground("rubbish", 13, (0.8, 1.3), (250, 236, 214), 1, lambda x, z, y: y > -0.5)
    harm.ground("roots", 20, (1.2, 2.2), (255, 244, 220), 1)
    for x, z, yaw, long, y in ((-31.4, -15.2, 34, 1.1, 0), (-33.4, 16.0, 100, 0.8, 0), (-13.6, 2.4, 20, 0.9, 0), (7.6, 3.4, 60, 0.9, 0), (24.6, -3.6, 15, 1.0, 0), (34.6, 16.4, 40, 1.0, 0), (30.4, -18.9, 75, 0.9, 0), (-19.6, 28.6, 12, 1.2, RIVER), (12.8, 28.4, 50, 1.0, RIVER), (16.0, 11.4, 25, 0.8, TERRACE), (5.0, -22.8, 80, 0.8, 0)):
        edges.lying_board(x, z, yaw, y, long, 0.12, shade(BEAM, random.uniform(0.7, 1.0)))


def wires():
    """Loose lines from house to house, with meters beside the doors."""
    for points in ([(-25, 4.6, -6.6), (-21.6, 5.2, 5.4)], [(-10, 5.0, -6.6), (-8.6, 4.6, 5.4)], [(1.6, 4.2, -6.6), (0.4, 5.4, 5.4)], [(18.6, 4.8, -6.6), (21.6, 5.3, 5.6)], [(-12.1, 5.2, -9.6), (-8.9, 5.0, -10.4)], [(-15.1, 4.2, 12.0), (-12.3, 4.6, 13.2)], [(0.9, 5.3, 9.0), (4.6, 5.3, 5.8)]):
        for shift in (0, 0.1):
            edges.hanging(points, 0.3 + shift, 0.011, (52, 48, 46), METAL, 8)
    fronts = Fronts(plan)
    for low, high, side, a, y in (((-29, 0, -19), (-20.5, 4.8, -6.5), "+z", -20.9, 1.6), ((-9, 0, -19), (-3.2, 5.6, -6.5), "+z", -8.6, 1.6), ((-12.4, -1.2, 5.5), (-5.6, 4.8, 20), "-z", -5.8, 1.6), ((17.4, 0, -10), (29, 5.2, -6.5), "+z", 28.4, 1.6), ((-22.4, -1.2, 5.5), (-15, 4.4, 20), "+x", 12.5, 1.6)):
        face = lay_face(low, high, side)
        if fronts.free(face, a, y - 0.2, 0.36, 0.42):
            face.box(a - 0.17, y - 0.2, a + 0.17, y + 0.2, -0.01, 0.1, METAL, (196, 196, 188), 0.012)
            face.decal("meter", a, y, 0.34, 0.4, out=0.102, sheet="wear")
            face.tube([(a, y + 0.2, 0.03), (a, high[1] - 0.3, 0.03)], 0.012, (58, 54, 50), sides=6)


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    mesh.weld = True
    stones.SAVING = True
    for part in (land, cellar, courtyard, northern_houses, street, southern_houses, terrace, river, yards, pavement, marks, dress, ends):
        part()
    plan.joints()
    weather()
    rooms.open_boxes(plan, ROOMS)
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 14)
        return
    surroundings()
    inside()
    drop_empty()
    edges.drop_unseen(plan, [(30, 28, 46), (12, 3, 9)])
    plan.finish(folder, rays, large=4.5, narrow=5.0, amount=0.018, high=0.03)
    rooms.save_lamps(f"{folder}/maps/wadi.json", ROOMS)


if __name__ == "__main__":
    main()
