"""The house of the dyer in the south of the wadi: from the street through two rooms to the alley, with a view over the river.

wadi.py builds its outside, this script what is inside.
"""
import math

import numpy as np

import rooms
from karawanserei_rooms import carpet_on_ground, inner_wall, jars, shelf
from map_kit import METAL, WOOD, Face, around, mesh, random, shade
from map_scenery import PAVING, RUBBLE, STUCCO, cloth
from rooms import DOOR, WINDOW, Room

WHITE, STONE, BEAM, SKY = (252, 250, 244), (255, 238, 208), (236, 200, 164), (150, 190, 222)
BLUE, DEEP, INDIGO, SAFFRON, CRIMSON, WOOL = (92, 138, 186), (62, 98, 160), (70, 92, 172), (240, 186, 84), (206, 84, 72), (238, 226, 200)
BRASS = (150, 120, 70)


def dyer():
    room = Room((-12.4, 0, 5.5), (-5.6, 4.8, 20), [
        ("-z", -7.35, -6, 0, 2.3, DOOR), ("-x", 15.6, 17.1, 0, 2.3, DOOR), ("+z", -9.6, -8.1, 1.0, 2.1, WINDOW), ("-z", -12, -10.7, 0.95, 2.1, WINDOW)], material=STUCCO)
    room.partition = room.add((-10, 0, 12.4), (-5.9, 2.8, 12.7), STUCCO)
    room.pool = room.add((-8.4, 0, 16), (-7, 1.1, 17.4), STUCCO)
    room.lamps += [(-9.0, 3.4, 9.0, 7.5, 2), (-9.2, 3.4, 16.0, 7.5, 2)]
    return room


DYER = dyer()
ROOMS = [DYER]


def dyer_inside(room):
    wall, band = WHITE, (128, 172, 208)
    x0, z0, x1, z1, top = room.inner
    first = rooms.lining(room, STUCCO, wall, band, high=1.05, ceiling=WOOD, ceiling_tint=shade(BEAM, 0.72))
    rooms.used_walls(room, random)
    rooms.cut_openings(room, first)
    rooms.frames(room, BLUE, STUCCO, WHITE, WOOD)
    mesh.sheet((x0, 0.012, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, PAVING, shade(STONE, 0.94), 1.2)
    for z in np.arange(z0 + 0.5, z1 - 0.2, 0.95):
        mesh.rod((x0, top - 0.06, z), (x1, top - 0.06, z), 0.075, WOOD, shade(BEAM, random.uniform(0.75, 1)), 6, False)
    south, north, east, west = (room.lining_face(side) for side in ("+z", "-z", "+x", "-x"))
    rooms.board_door(room, "-z", -7.35, 0, 1.25, 2.2, BLUE, -1, BRASS)
    rooms.board_door(room, "-x", 15.6, 0, 1.35, 2.2, DEEP, -1, BRASS)
    inner_wall(*room.partition, wall, band)
    # Vat with walls of stone, its dye close to the rim
    low, high = room.pool
    for a, b in (((low[0], low[2]), (high[0], low[2] + 0.18)), ((low[0], high[2] - 0.18), (high[0], high[2])), ((low[0], low[2] + 0.18), (low[0] + 0.18, high[2] - 0.18)), ((high[0] - 0.18, low[2] + 0.18), (high[0], high[2] - 0.18))):
        mesh.box((a[0], 0, a[1]), (b[0], 1.1, b[1]), RUBBLE, (232, 216, 190), 0.012, 0.8, ("-y",))
    mesh.sheet((low[0] + 0.1, 1.0, high[2] - 0.1), (1, 0, 0), (0, 0, -1), high[0] - low[0] - 0.2, high[2] - low[2] - 0.2, "window", (44, 62, 150))
    for face in around(low, high):
        for a in np.linspace(face.start + 0.3, face.end - 0.3, 3):
            face.decal("streak_1", a, 0.75, 0.3, 0.7, (70, 92, 190), 0.9, 0.012, sheet="wear")
    mesh.rod((low[0] + 0.02, 1.12, low[2] + 0.5), (high[0] - 0.02, 1.12, low[2] + 0.62), 0.022, WOOD, shade(BEAM, 0.8), 6)
    # Dyed cloths dry below the ceiling, out of reach
    for z, tints in ((8.0, (INDIGO, SAFFRON, CRIMSON)), (10.4, (WOOL, INDIGO, SKY)), (14.2, (CRIMSON, INDIGO, SAFFRON)), (18.4, (SKY, DEEP, WOOL))):
        mesh.rod((x0, 4.25, z), (x1, 4.25, z), 0.012, METAL, (200, 190, 170), 4, False)
        for i, tint in enumerate(tints):
            a, wide = x0 + 0.5 + i * 2.0, random.uniform(1.2, 1.6)
            long = random.uniform(0.85, 1.1)
            cloth([(a, 4.25, z), (a + wide, 4.25, z), (a + wide, 4.25 - long, z + random.uniform(-0.1, 0.1)), (a, 4.25 - long, z + random.uniform(-0.1, 0.1))], shade(tint, 0.95), None, 0.03, 4, 3)
    shelf(east, 7.4, 9.6, (1.35, 1.8), jars)
    shelf(west, 8.2, 11.0, (1.4, 1.85), pigments)
    shelf(east, 17.9, 19.2, (1.35,), pigments)
    # Samples of colors on the partition
    front, back = Face(*room.partition, "-z"), Face(*room.partition, "+z")
    colors = (INDIGO, BLUE, SKY, SAFFRON, (222, 140, 70), CRIMSON, (150, 60, 90), (120, 150, 90))
    for face in (front, back):
        mesh.rod(face.point(-9.6, 2.1, 0.04), face.point(-6.3, 2.1, 0.04), 0.015, WOOD, shade(BEAM, 0.8), 6)
        for i, tint in enumerate(colors):
            a = -9.4 + i * 0.41
            face.flat(a - 0.15, 1.25 - 0.1 * (i % 3), a + 0.15, 2.1, 0.045, "cloth", tint if face is front else colors[-1 - i])
    carpet_on_ground(-9.2, 8.6, 1.8, 2.8, (DEEP, WOOL, SAFFRON))
    # Spilled dye on the ground
    for x, z, size, tint in ((-9.0, 16.9, 0.5, (90, 110, 190)), (-7.4, 15.5, 0.36, (90, 110, 190)), (-10.2, 14.0, 0.42, (190, 96, 90)), (-7.0, 18.6, 0.4, (220, 176, 96))):
        points = [(x + math.cos(t) * size * random.uniform(0.6, 1), 0.0135, z + math.sin(t) * size * random.uniform(0.6, 1)) for t in np.linspace(0, 2 * math.pi, 14)[:-1]]
        mesh.add("cloth", [(x, 0.0135, z)] + points, [(0, 1, 0)] * 14, [[0, i + 1, (i + 1) % 13 + 1] for i in range(13)], tint)
    for x, _, z, _, _ in room.lamps:
        lamp(x, top, z)


def lamp(x, y, z):
    mesh.rod((x, y, z), (x, y - 0.55, z), 0.01, METAL, BRASS, 5, False)
    mesh.lathe((x, y - 0.55, z), (0, -1, 0), [(0, 0.02), (0.05, 0.1), (0.2, 0.17), (0.22, 0.17)], METAL, BRASS, 12)
    mesh.lathe((x, y - 0.7, z), (0, -1, 0), [(0, 0.05), (0.06, 0.08), (0.12, 0.07), (0.15, 0.01)], "lamp", (255, 255, 255), 9)


def pigments(face, a0, a1, y):
    """Bowls with heaps of powder."""
    for i in range(int((a1 - a0) / 0.19)):
        tint = [INDIGO, SAFFRON, CRIMSON, (214, 110, 40), (90, 150, 130), DEEP, (238, 226, 200)][int(random.integers(0, 7))]
        place = face.point(a0 + 0.1 + i * 0.19, y, 0.068)
        mesh.lathe(place, (0, 1, 0), [(0, 0.03), (0.05, 0.062), (0.05, 0.055)], STUCCO, (206, 140, 100), 9)
        mesh.lathe(place + (0, 0.045, 0), (0, 1, 0), [(0, 0.055), (0.035, 0.03), (0.055, 0.003)], "cloth", tint, 9)


def inside():
    rooms.open_all(ROOMS, (dyer_inside,))
