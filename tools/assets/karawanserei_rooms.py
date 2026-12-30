"""The two buildings of the desert town that were closed before: the weaving mill in the west and the storehouse in the east.

karawanserei.py builds their outside, this script what is inside. Both are only a part of a longer house.
"""
import math

import numpy as np

import map_kit as kit
import rooms
from map_kit import METAL, WOOD, Face, around, mesh, random, shade
from map_scenery import PAVING, SAND, STUCCO
from rooms import DOOR, WINDOW, Room

MUD, PALE, OCHRE, STONE = (222, 184, 136), (238, 214, 176), (208, 162, 104), (255, 238, 208)
BEAM, TURQUOISE, INDIGO, SAFFRON, CRIMSON, WOOL = (236, 200, 164), (110, 214, 208), (110, 136, 206), (240, 186, 84), (206, 84, 72), (238, 226, 200)
BRASS = (150, 120, 70)


def weaving_mill():
    room = Room((-21, 0, 1), (-12, 4, 8.6), [
        ("-z", -18.75, -17.25, 0, 2.3, DOOR), ("+z", -15, -13.5, 0, 2.3, DOOR), ("+x", 3.4, 5, 0.95, 2.1, WINDOW), ("+z", -20.4, -19.0, 0.95, 2.1, WINDOW)], material=STUCCO)
    room.partition = room.add((-17, 0, 2.8), (-16.7, 2.4, 6), STUCCO)
    room.furniture((-15.6, 0, 3.4), (-13.6, 1.0, 4.6))
    room.table = room.add((-13.1, 0, 6.4), (-12.3, 0.85, 8.2), "base:crate")
    room.lamps += [(-18.9, 3.0, 4.6, 7.5, 2), (-14.4, 3.0, 4.8, 7.5, 2)]
    return room


def storehouse():
    room = Room((14, 0, -22), (20, 4.6, -9.4), [
        ("-z", 18, 19.5, 0, 2.3, DOOR), ("+z", 14.6, 16.1, 0, 2.3, DOOR), ("-x", -18.6, -17.1, 0.95, 2.1, WINDOW)], material=STUCCO)
    room.partition = room.add((16, 0, -15.2), (19.7, 2.6, -14.8), STUCCO)
    room.crate = room.add((14.4, 0, -21.4), (15.8, 1.2, -20), "base:crate")
    room.rack = room.add((19.25, 0, -13.6), (19.7, 2.1, -10.4), "bench")  # open in front
    room.lamps += [(17, 3.2, -18.6, 7.5, 2), (16.8, 3.2, -12.2, 7, 2)]
    return room


MILL, STORE = weaving_mill(), storehouse()
ROOMS = [MILL, STORE]


def shell(room, tint, band, floor, floor_tint):
    """Walls of plaster, a ceiling of boards on round poles, and the floor."""
    x0, z0, x1, z1, top = room.inner
    first = rooms.lining(room, STUCCO, tint, band, high=1.0, ceiling=WOOD, ceiling_tint=shade(BEAM, 0.7))
    rooms.used_walls(room, random)
    rooms.cut_openings(room, first)
    rooms.frames(room, shade(BEAM, 0.85), STUCCO, shade(tint, 0.95), WOOD)
    mesh.sheet((x0, 0.012, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, floor, floor_tint, 1.0)
    along_x = x1 - x0 < z1 - z0
    a0, a1 = (z0, z1) if along_x else (x0, x1)
    count = round((a1 - a0) / 0.75)
    for i in range(count):
        a = a0 + (i + 0.5) * (a1 - a0) / count
        p, q = ((x0, top - 0.06, a), (x1, top - 0.06, a)) if along_x else ((a, top - 0.06, z0), (a, top - 0.06, z1))
        mesh.rod(p, q, random.uniform(0.065, 0.085), WOOD, shade(BEAM, random.uniform(0.75, 1)), 8, False)


def inner_wall(low, high, tint, band):
    """Wall inside of a room, with the same band of paint."""
    mesh.box(low, high, STUCCO, tint, 0.03, 1.0, ("-y",))
    for face in around(low, high):
        face.flat(face.start + 0.03, 0, face.end - 0.03, 1.0, 0.004, STUCCO, band, 1.0)
        face.dirt(face.start, face.end, 0, 0.5, 0.8, 0.008)


def lantern(x, y, z, drop):
    mesh.rod((x, y, z), (x, y - drop, z), 0.008, METAL, BRASS, 4, False)
    y -= drop
    mesh.lathe((x, y, z), (0, -1, 0), [(0, 0.01), (0.12, 0.05), (0.16, 0.12), (0.18, 0.12)], METAL, BRASS, 8)
    mesh.lathe((x, y - 0.18, z), (0, -1, 0), [(0, 0.09), (0.2, 0.09)], "lamp", (255, 255, 255), 8)
    mesh.lathe((x, y - 0.38, z), (0, -1, 0), [(0, 0.12), (0.04, 0.12), (0.12, 0.03)], METAL, BRASS, 8)


def shelf(face, a0, a1, heights, goods):
    """Boards on the wall, so narrow that nobody runs into them."""
    for y in heights:
        face.box(a0, y, a1, y + 0.035, -0.01, 0.13, WOOD, shade(BEAM, 0.85), 0)
        for a in (a0 + 0.12, a1 - 0.15):
            face.box(a, y - 0.12, a + 0.03, y, -0.01, 0.1, WOOD, shade(BEAM, 0.7), 0)
        goods(face, a0 + 0.1, a1 - 0.1, y + 0.035)


def nothing(face, a0, a1, y):
    """An empty shelf, furnish.py puts things on it."""


def jars(face, a0, a1, y):
    for i in range(int((a1 - a0) / 0.2)):
        if random.random() < 0.15:
            continue
        size = random.uniform(0.8, 1.1)
        mesh.lathe(face.point(a0 + 0.1 + i * 0.2, y, 0.065), (0, 1, 0), [(0, 0.035), (0.06 * size, 0.06), (0.13 * size, 0.058), (0.18 * size, 0.03), (0.21 * size, 0.04)], STUCCO, [(206, 128, 84), (226, 170, 124), TURQUOISE, (178, 104, 70)][int(random.integers(0, 4))], 9)


def mill_inside(room):
    wall, band = (240, 208, 162), (120, 166, 172)
    shell(room, wall, band, PAVING, shade(STONE, 0.92))
    south, east = (room.lining_face(side) for side in ("+z", "+x"))
    rooms.board_door(room, "-z", -18.75, 0, 1.35, 2.2, INDIGO, -1, BRASS)
    rooms.board_door(room, "+z", -15, 0, 1.35, 2.2, TURQUOISE, -1, BRASS)
    inner_wall(*room.partition, wall, band)
    # Carpets, yarn, the loom and everything else come from furnish.py
    shelf(east, 5.4, 8.1, (1.35, 1.75, 2.15), nothing)
    shelf(south, -18.6, -16.9, (1.3, 1.7), nothing)
    # Table for rolls of cloth
    low, high = room.table
    mesh.box(low, (high[0], high[1] - 0.06, high[2]), WOOD, (186, 140, 100), 0.012, 1.0, ("-y",))
    mesh.box((low[0] - 0.03, high[1] - 0.07, low[2] - 0.03), (high[0], high[1], high[2]), WOOD, (206, 160, 118), 0.01, 1.0)
    for x, _, z, _, _ in room.lamps:
        lantern(x, room.ceiling, z, 0.12)


def store_inside(room):
    wall, band = (236, 206, 164), (196, 150, 108)
    shell(room, wall, band, PAVING, shade(MUD, 1.0))
    east, west = (room.lining_face(side) for side in ("+x", "-x"))
    rooms.board_door(room, "-z", 18, 0, 1.35, 2.2, CRIMSON, -1, BRASS)
    rooms.board_door(room, "+z", 16.1, 0, 1.35, 2.2, INDIGO, 1, BRASS)
    inner_wall(*room.partition, wall, band)
    low, high = room.crate
    kit.wooden_crate(low, high, (236, 214, 186), braces=True)
    # Rack, furnish.py fills it. Its back and sides are closed, so it looks as solid as it is.
    low, high = room.rack
    mesh.box((high[0] - 0.05, 0, low[2]), high, WOOD, shade(BEAM, 0.6), 0, 1.0)
    for z in (low[2], (low[2] + high[2]) / 2 - 0.03, high[2] - 0.06):
        mesh.box((low[0], 0, z), (high[0], high[1], z + 0.06), WOOD, shade(BEAM, 0.8), 0.006, 1.0)
    for y in (0.06, 0.72, 1.38, high[1] - 0.05):
        mesh.box((low[0], y, low[2]), (high[0], y + 0.05, high[2]), WOOD, shade(BEAM, 0.85), 0.004, 1.0)
    shelf(west, -14.4, -12.0, (1.35, 1.8), jars)
    shelf(east, -21.2, -18.4, (1.4, 1.85), jars)
    back = Face(*room.partition, "-z")
    # Ropes, a yoke and tools on hooks
    for i in range(3):
        a = 16.9 + i * 0.55
        ring = [back.point(a + math.cos(t) * 0.16, 1.6 + math.sin(t) * 0.24, 0.05) for t in np.linspace(0, 2 * math.pi, 13)]
        mesh.tube(ring, 0.03, "cloth", ((214, 190, 146), (178, 150, 110), (214, 190, 146))[i], 6, 0.05)
        back.box(a - 0.02, 1.82, a + 0.02, 1.86, 0, 0.1, METAL, (70, 60, 52), 0)
    for a, long in ((18.7, 1.7), (18.95, 1.5), (19.2, 1.6)):
        back.box(a - 0.018, 0.25, a + 0.018, 0.25 + long, 0.02, 0.055, WOOD, shade(BEAM, 0.9), 0)
        back.box(a - 0.09, 0.14, a + 0.09, 0.34, 0.025, 0.045, METAL, (112, 108, 102), 0.004)
    # Grain that ran out of a sack, flat on the ground
    for x, z, r in ((14.9, -19.6, 0.42), (18.6, -13.0, 0.3)):
        mesh.lathe((x, 0.012, z), (0, 1, 0), [(0, r), (0.006, r * 0.6), (0.01, 0.01)], SAND, (240, 206, 140), 14)
    for x, _, z, _, _ in room.lamps:
        lantern(x, room.ceiling, z, 0.6)


def inside():
    rooms.open_all(ROOMS, (mill_inside, store_inside))
