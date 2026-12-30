"""The two buildings of the fishing village that were closed before: the staircase between lane and upper street, and the church.

fischerdorf.py builds their outside and lays their floors, this script what is inside.
"""
import math

import numpy as np

import map_kit as kit
import rooms
from map_kit import CONCRETE, METAL, WOOD, Face, mesh, random, shade
from map_scenery import STUCCO, cloth
from rooms import DOOR, WINDOW, Room

CREAM, LEMON, WHITEWASH, STONE, BEAM = (250, 238, 212), (248, 220, 150), (252, 250, 244), (244, 236, 220), (232, 200, 168)
SEA_GREEN, BLUE, WINE, OLIVE, BRASS = (112, 168, 150), (92, 138, 186), (172, 82, 78), (140, 152, 100), (206, 170, 96)
LANE, UPPER = 1.6, 3.2


def staircase():
    """Its lower end lies at the level of the lane, below the walls of the room. The ground around it closes that part."""
    room = Room((-8.5, UPPER, -11), (0, 8.6, -6), [
        ("-z", -7.9, -6.4, UPPER, 5.5, DOOR), ("+z", -1.75, -0.4, LANE, 3.9, DOOR), ("+z", -7.8, -6.4, 4.2, 5.45, WINDOW)], material=STUCCO, ceiling=7.0)
    room.flights.append((-4.7, -10.7, -2, -6.3, LANE, UPPER, "-x"))
    room.chest = room.add((-1.5, LANE, -10.7), (-0.3, LANE + 0.75, -10.15), "base:crate")
    room.lamps += [(-6.4, 6.3, -8.5, 7.5, 2), (-1.6, 5.2, -8.5, 7, 1.8)]
    return room


def church():
    room = Room((0, UPPER, -26), (10, 10.2, -21), [
        ("+z", 4.1, 5.9, UPPER, 6.1, DOOR), ("+x", -22.6, -21.4, UPPER, 5.5, DOOR), ("-x", -24.4, -23, 4.15, 5.4, WINDOW)], material=STUCCO, ceiling=9.4)
    room.benches = []
    for x in (1.6, 3.0):
        # Backs in the west, so one looks at the altar
        room.benches.append((x, -24.9, x + 0.5, -22.9))
        room.add((x, UPPER, -24.9), (x + 0.1, UPPER + 0.9, -22.9), "base:crate")
        room.add((x + 0.1, UPPER, -24.9), (x + 0.5, UPPER + 0.46, -22.9), "base:crate")
    room.altar = room.add((6.4, UPPER, -24.8), (7.6, UPPER + 1.1, -23.6), STUCCO)
    room.lamps += [(2.6, 7.1, -23.5, 8, 2.2), (7.2, 7.1, -23.5, 8, 2.2)]
    return room


STAIRCASE, CHURCH = staircase(), church()
ROOMS = [STAIRCASE, CHURCH]


def beams(room, along, spacing, deep=0.16, wide=0.14):
    """Old beams below the ceiling."""
    x0, z0, x1, z1, top = room.inner
    a0, a1 = (x0, x1) if along == "z" else (z0, z1)
    count = round((a1 - a0) / spacing)
    for i in range(count):
        a = a0 + (i + 0.5) * (a1 - a0) / count
        low, high = ((a - wide / 2, top - deep, z0), (a + wide / 2, top + 0.02, z1)) if along == "z" else ((x0, top - deep, a - wide / 2), (x1, top + 0.02, a + wide / 2))
        mesh.box(low, high, WOOD, shade(BEAM, random.uniform(0.62, 0.8)), 0.01, 1.2)


def bulb(x, y, z, drop):
    """Simple lamp on its cable: enamel shade and a bulb."""
    mesh.rod((x, y, z), (x, y - drop, z), 0.008, METAL, (40, 38, 36), 5, False)
    mesh.lathe((x, y - drop, z), (0, -1, 0), [(-0.02, 0.03), (0.05, 0.05), (0.16, 0.2), (0.17, 0.2), (0.16, 0.17), (0.06, 0.04)], METAL, (92, 138, 120), 16)
    mesh.lathe((x, y - drop - 0.08, z), (0, -1, 0), [(0, 0.03), (0.05, 0.055), (0.09, 0.04), (0.105, 0.005)], "lamp", (255, 255, 255), 10)


def picture(face, a, y, wide, high, tint, second):
    """Framed picture of the sea."""
    face.box(a - wide / 2, y - high / 2, a + wide / 2, y + high / 2, -0.01, 0.03, WOOD, (150, 104, 68), 0.004)
    face.flat(a - wide / 2 + 0.05, y - high / 2 + 0.05, a + wide / 2 - 0.05, y, 0.032, "cloth", second)
    face.flat(a - wide / 2 + 0.05, y, a + wide / 2 - 0.05, y + high / 2 - 0.05, 0.032, "cloth", tint)


def staircase_inside(room):
    first = rooms.lining(room, STUCCO, CREAM, (150, 186, 168), high=1.15, ceiling=STUCCO, ceiling_tint=(236, 226, 206))
    rooms.used_walls(room, random)
    rooms.cut_openings(room, first)
    rooms.frames(room, WHITEWASH, CONCRETE, STONE, STUCCO)
    beams(room, "z", 1.0)
    rooms.stairs(room, CONCRETE, STONE, (150, 108, 76))
    south, north, east, west = (room.lining_face(side) for side in ("+z", "-z", "+x", "-x"))
    # Rails along both walls of the stairs
    for face in (south, north):
        rail = [(-5.0, UPPER + 0.92, 0.07), (-4.6, UPPER + 0.92, 0.07), (-2.0, LANE + 1.0, 0.07)]
        face.tube(rail, 0.024, (110, 78, 54), sides=7)
        for a, y in ((-4.7, UPPER + 0.92), (-3.4, 3.38), (-2.1, LANE + 1.05)):
            face.box(a - 0.02, y - 0.06, a + 0.02, y - 0.02, 0, 0.08, METAL, (60, 58, 56), 0)
    rooms.board_door(room, "-z", -6.4, UPPER, 1.35, 2.25, BLUE, 1)
    rooms.board_door(room, "+z", -1.75, LANE, 1.2, 2.2, SEA_GREEN, -1)
    # Letter boxes, meter and pictures
    for i in range(6):
        a, y = -10.3 + (i % 3) * 0.42, LANE + 1.35 + (i // 3) * 0.34
        east.box(a - 0.19, y, a + 0.19, y + 0.3, -0.01, 0.13, METAL, [(92, 122, 112), (120, 130, 128), (150, 96, 80)][i % 3], 0.008)
        east.box(a - 0.13, y + 0.21, a + 0.13, y + 0.235, 0.128, 0.135, METAL, (36, 34, 34), 0)
        east.box(a - 0.05, y + 0.06, a + 0.05, y + 0.12, 0.128, 0.134, METAL, BRASS, 0)
    north.box(-3.4, UPPER + 1.5, -2.95, UPPER + 2.1, -0.01, 0.12, METAL, (196, 196, 188), 0.012)
    north.decal("meter", -3.175, UPPER + 1.8, 0.4, 0.5, out=0.124, sheet="wear")
    north.tube([(-3.175, UPPER + 2.1, 0.03), (-3.175, 6.95, 0.03)], 0.012, (58, 56, 54), sides=5)
    picture(west, -9.4, UPPER + 1.75, 0.8, 0.6, (156, 196, 220), (62, 112, 150))
    picture(west, -7.7, UPPER + 1.7, 0.5, 0.65, (230, 190, 150), (88, 120, 126))
    # Hooks with a coat and a hat of straw
    south.box(-6.1, UPPER + 1.72, -5.0, UPPER + 1.82, -0.01, 0.03, WOOD, (150, 104, 68), 0.004)
    for i in range(5):
        south.box(-6.0 + i * 0.22, UPPER + 1.7, -5.98 + i * 0.22, UPPER + 1.76, 0.02, 0.09, METAL, BRASS, 0)
    for a, tint in ((-5.99, (86, 106, 128)), (-5.33, (212, 176, 72))):
        cloth([south.point(a + s * w, UPPER + y, d) for s, w, y, d in ((-1, 0.09, 1.72, 0.05), (1, 0.09, 1.72, 0.05), (1, 0.21, 0.85, 0.1), (-1, 0.21, 0.85, 0.1))], tint, None, 0.03, 7, 5)
    low, high = room.chest
    mesh.box(low, high, WOOD, (196, 150, 110), 0.015, 0.8, ("-y",))
    front = Face(low, high, "+z")
    for i in range(3):
        a = low[0] + (i + 0.5) * (high[0] - low[0]) / 3
        front.box(a - 0.17, LANE + 0.1, a + 0.17, LANE + 0.64, -0.01, 0.014, WOOD, (176, 130, 92), 0.004)
        front.box(a + 0.1, LANE + 0.36, a + 0.13, LANE + 0.42, 0.01, 0.035, METAL, BRASS, 0)
    for x, _, z, _, _ in room.lamps:
        bulb(x, room.ceiling, z, 0.3 if x < -4 else 1.4)


def church_inside(room):
    x0, z0, x1, z1, top = room.inner
    first = rooms.lining(room, STUCCO, WHITEWASH, (226, 206, 170), high=1.0, ceiling=WOOD, ceiling_tint=shade(BEAM, 0.72))
    rooms.used_walls(room, random)
    south, north, east, west = (room.lining_face(side) for side in ("+z", "-z", "+x", "-x"))
    # Pilasters carry a cornice below the ceiling
    for face, places in ((south, (0.42, 2.6, 7.4, 9.58)), (north, (0.42, 3.4, 6.6, 9.58)), (west, (-25.58, -21.42)), (east, (-25.58, -24.15))):
        for a in places:
            face.box(a - 0.14, UPPER, a + 0.14, top - 0.35, -0.02, 0.08, STUCCO, LEMON, 0.012, 1.6)
            face.box(a - 0.19, UPPER, a + 0.19, UPPER + 0.2, -0.02, 0.11, CONCRETE, STONE, 0.012)
            face.box(a - 0.19, top - 0.55, a + 0.19, top - 0.35, -0.02, 0.13, STUCCO, WHITEWASH, 0.012)
        for low, out in ((0.35, 0.1), (0.22, 0.16)):
            face.box(face.start, top - low, face.end, top - low + 0.13, -0.02, out, STUCCO, LEMON if out < 0.12 else WHITEWASH, 0.01, 2)
    rooms.cut_openings(room, first)
    rooms.frames(room, STONE, CONCRETE, STONE, CONCRETE)
    beams(room, "z", 1.55, 0.2, 0.18)
    rooms.board_door(room, "+z", 4.1, UPPER, 0.88, 2.85, WINE, -1)
    rooms.board_door(room, "+z", 5.9, UPPER, 0.88, 2.85, WINE, 1)
    rooms.board_door(room, "+x", -22.6, UPPER, 1.15, 2.25, WINE, -1)
    # The tall windows beside the portal, from inside in colors
    colors = ((96, 140, 200), (222, 176, 92), (190, 92, 84), (120, 172, 130), (206, 214, 220))
    for a in (1.6, 8.4):
        south.box(a - 0.42, UPPER + 2.18, a + 0.42, UPPER + 4.42, -0.02, 0.05, STUCCO, LEMON, 0.01)
        for i in range(3):
            for k in range(8):
                p, y = a - 0.3 + i * 0.2, UPPER + 2.3 + k * 0.25
                south.flat(p + 0.008, y + 0.008, p + 0.192, y + 0.242, 0.054, "glow", shade(colors[(i * 2 + k * 3 + (k // 2)) % 5], 0.5))
    # Benches
    for x, z0, x1, z1 in room.benches:
        for z in (z0, z1 - 0.07):
            mesh.box((x, UPPER, z), (x + 0.1, UPPER + 0.88, z + 0.07), WOOD, (164, 116, 80), 0.008)
            mesh.box((x + 0.1, UPPER, z), (x1, UPPER + 0.42, z + 0.07), WOOD, (164, 116, 80), 0.008)
        mesh.box((x + 0.02, UPPER + 0.02, z0), (x + 0.07, UPPER + 0.9, z1), WOOD, (180, 130, 90), 0.008, 1.0)
        mesh.box((x, UPPER + 0.84, z0), (x + 0.1, UPPER + 0.9, z1), WOOD, (196, 146, 102), 0.01, 1.0)
        mesh.box((x + 0.04, UPPER + 0.41, z0), (x1, UPPER + 0.46, z1), WOOD, (188, 138, 96), 0.008, 1.0)
        mesh.box((x1 - 0.06, UPPER + 0.02, z0 + 0.05), (x1 - 0.02, UPPER + 0.42, z1 - 0.05), WOOD, (160, 114, 78), 0.004, 1.0)
    # Altar with cloth, candles and book, a step around it that is only painted
    low, high = room.altar
    mesh.box(low, high - (0, 0.06, 0), CONCRETE, STONE, 0.02, 0.8, ("-y",))
    mesh.box((low[0] - 0.03, high[1] - 0.07, low[2] - 0.03), (high[0] + 0.03, high[1], high[2] + 0.03), CONCRETE, shade(STONE, 0.95), 0.015, 0.8)
    mesh.box((low[0] + 0.25, high[1] - 0.45, low[2] - 0.036), (high[0] - 0.25, high[1] + 0.008, high[2] + 0.036), "cloth", (240, 236, 224), 0)
    mesh.box((low[0] + 0.25, high[1] - 0.45, low[2] - 0.039), (high[0] - 0.25, high[1] - 0.38, high[2] + 0.039), "cloth", BRASS, 0)
    middle = (low[2] + high[2]) / 2
    for x in (low[0] + 0.14, high[0] - 0.14):
        for z in (low[2] + 0.2, high[2] - 0.2):
            candle(x, high[1], z, 0.03)
    mesh.box((6.86, high[1], middle - 0.13), (7.14, high[1] + 0.05, middle + 0.13), "cloth", WINE, 0.006)
    # Behind it a niche with a ship, as they hang in churches at the sea, and a cross
    north.box(6.45, UPPER + 1.5, 7.55, UPPER + 1.6, -0.02, 0.14, CONCRETE, STONE, 0.012)
    north.box(6.97, UPPER + 2.75, 7.03, UPPER + 3.95, -0.01, 0.05, WOOD, (120, 82, 54), 0.006)
    north.box(6.68, UPPER + 3.5, 7.32, UPPER + 3.56, -0.01, 0.052, WOOD, (120, 82, 54), 0.006)
    for a in (6.6, 7.4):
        candle(*north.point(a, UPPER + 1.6, 0.075), 0.14)
    ship(5.0, 7.7, -23.5)
    for a, tints in ((1.9, ((214, 186, 140), (120, 96, 88))), (8.3, ((160, 190, 206), (92, 110, 90))), (5.0, ((226, 198, 150), (150, 84, 70)))):
        picture(north, a, UPPER + 1.95, 0.9, 1.15, *tints)
    # Bowl for water beside the door
    south.box(3.62, UPPER + 0.9, 3.78, UPPER + 0.98, -0.02, 0.135, CONCRETE, STONE, 0.01)
    for x, _, z, _, _ in room.lamps:
        chandelier(x, room.ceiling - 0.2, z, 1.75)


def candle(x, y, z, high):
    mesh.lathe((x, y, z), (0, 1, 0), [(0, 0.045), (0.015, 0.045), (0.02, 0.018), (0.05, 0.018)], METAL, BRASS, 8)
    mesh.rod((x, y + 0.04, z), (x, y + 0.05 + high, z), 0.014, "cloth", (248, 244, 230), 6, True)
    mesh.lathe((x, y + 0.055 + high, z), (0, 1, 0), [(0, 0.004), (0.015, 0.009), (0.045, 0.001)], "glow", (255, 190, 90), 5)


def chandelier(x, y, z, drop):
    """Ring of brass with eight candles."""
    mesh.rod((x, y, z), (x, y - drop + 0.5, z), 0.012, METAL, BRASS, 5, False)
    ring = [(x + math.cos(t) * 0.48, y - drop, z + math.sin(t) * 0.48) for t in np.linspace(0, 2 * math.pi, 17)]
    for a, b in zip(ring, ring[1:]):
        mesh.beam(a, b, 0.05, 0.025, METAL, BRASS)
    for i in range(8):
        px, py, pz = ring[i * 2]
        if i % 2 == 0:
            mesh.rod((px, py, pz), (x, y - drop + 0.5, z), 0.007, METAL, BRASS, 4, False)
        mesh.rod((px, py, pz), (px, py + 0.12, pz), 0.016, "cloth", (248, 244, 230), 6, True)
        mesh.lathe((px, py + 0.12, pz), (0, 1, 0), [(0, 0.006), (0.025, 0.018), (0.075, 0.002)], "lamp", (255, 255, 255), 6)


def ship(x, y, z):
    """Model of a sailing boat that hangs from the ceiling."""
    for s in (-0.3, 0.3):
        mesh.rod((x + s, y + 0.1, z), (x + s * 0.4, CHURCH.ceiling - 0.1, z), 0.004, METAL, (60, 58, 56), 4, False)
    outline = [(-0.5, 0.1), (-0.36, -0.06), (0.3, -0.08), (0.56, 0.14)]
    for side in (-1, 1):
        points = [(x + a, y + b, z) for a, b in outline] + [(x - 0.42, y + 0.1, z + side * 0.09), (x, y + 0.09, z + side * 0.13), (x + 0.36, y + 0.11, z + side * 0.08)]
        mesh.add(WOOD, points, [(0, -0.3, side)] * 7, [[0, 1, 4], [1, 5, 4], [1, 2, 5], [2, 6, 5], [2, 3, 6]], WINE)
        mesh.add(WOOD, [points[0], points[4], points[5], points[6], points[3]], [(0, 1, 0)] * 5, [[0, 1, 2], [0, 2, 4], [2, 3, 4]], (226, 190, 150))
        for a, w, h in ((-0.14, 0.34, 0.5), (0.2, 0.28, 0.42)):
            mesh.add("cloth", [(x + a - w / 2, y + 0.18, z + side * 0.004), (x + a + w / 2, y + 0.18, z + side * 0.004), (x + a, y + 0.18 + h, z + side * 0.004)], [(0, 0, side)] * 3, [[0, 1, 2]], (244, 238, 222))
    for a, h in ((-0.14, 0.75), (0.2, 0.65)):
        mesh.rod((x + a, y + 0.05, z), (x + a, y + h, z), 0.01, WOOD, (150, 104, 68), 5, False)


def inside():
    """Cuts the openings into the finished map and builds the rooms."""
    rooms.open_all(ROOMS, (staircase_inside, church_inside))
