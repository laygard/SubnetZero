"""The three buildings of the power plant that one can enter: control building, machine hall and boiler house.

Usage: python power_plant_rooms.py <mods/base/maps/power_plant.json>   writes their collision into the map file.
power_plant.py builds what they look like. Doors and windows lie where the outside always had them.
"""
import sys

import numpy as np

import map_kit as kit
import rooms
from map_kit import (BLACK, BLUE, BRICK, CLADDING, CONCRETE, DARK, GALVANIZED, GREEN, GREY, METAL, OCHRE, PLASTER, RED, STEEL, YELLOW, Face, around, cable_tray, mesh, shade)
from rooms import DOOR, WINDOW, Room


def control():
    room = Room((-5, 0, -3), (5, 5.2, 8), [
        ("-z", 2.25, 3.75, 0, 2.2, DOOR), ("+x", 5.45, 6.95, 0, 2.2, DOOR), ("-x", -2.2, -0.6, 0.95, 2.1, WINDOW), ("+x", -2.2, -0.6, 0.95, 2.1, WINDOW),
        ("-x", -1.4, 0.4, 3.55, 4.7, WINDOW), ("+x", -1.4, 0.4, 3.55, 4.7, WINDOW)])
    room.add((-3.2, 2.4, -2.7), (4.7, 2.6, 7.7), "base:floor")
    room.add((-4.7, 2.4, -2.7), (-3.2, 2.6, 2.2), "base:floor")
    room.flights.append((-4.7, 2.2, -3.2, 6.6, 0, 2.6, "-z"))
    room.cabinets = room.add((-0.3, 0, 1.2), (0.3, 2.3, 5.2), "base:cover")
    room.desk = room.add((0.8, 0, 6.6), (2.6, 0.9, 7.3), "base:crate")
    room.console = room.add((1.4, 2.6, 2.4), (3.4, 3.55, 3.2), "base:cover")
    room.guard = room.add((-3.2, 2.6, 2.2), (-3.14, 3.5, 7.7), "base:metal")
    # Closes the side of the stairs. Next to them somebody would hit the floor above with the head.
    room.side = room.add((-3.2, 0, 2.2), (-3.1, 2.4, 6.6), "base:cover")
    room.skylights.append((-0.1, 5.4 - 0.2, 2.9, 7.4))
    room.lamps += [(2.2, 1.95, -0.6, 7, 1.5), (2.4, 1.95, 4.2, 7, 1.5), (-2.0, 1.95, 0.4, 7, 1.5), (3.4, 4.5, -0.6, 7, 1.5), (-1.8, 4.5, 0.4, 7, 1.5), (-1.8, 4.5, 5.0, 7, 1.5)]
    return room


def pipes_of(low, high):
    return low[0] + 1.4, low[0] + (high[0] - low[0]) * 0.58 - 1.0


def hall():
    room = Room((-30, 0, 2), (-14, 6.4, 16), [
        ("+x", 3.0, 4.6, 0, 2.4, DOOR), ("-x", 13.1, 15.4, 0, 2.8, DOOR), ("-z", -24.75, -23.25, 0, 2.4, DOOR), ("-z", -28.6, -27.4, 3.75, 4.9, WINDOW)])
    room.add((-29.7, 2.6, 2.3), (-26, 2.8, 8), "base:metal")
    room.flights.append((-29.7, 8, -28.2, 12.6, 0, 2.8, "-z"))
    room.guards = [room.add((-26.06, 2.8, 2.3), (-26, 3.7, 8), "base:metal"), room.add((-28.2, 2.8, 7.94), (-26.06, 3.7, 8), "base:metal")]
    room.machines = [room.add((-24.4, 0, 6), (-17, 2.4, 8.2), "base:container"), room.add((-26, 0, 11), (-19.5, 2.4, 13), "base:container")]
    for low, high in room.machines:
        for x in pipes_of(low, high):
            room.add((x - 0.17, 2.4, (low[2] + high[2]) / 2 - 0.17), (x + 0.17, 4.2, (low[2] + high[2]) / 2 + 0.17), "base:metal")
    room.skylights += [(-27.1, 4.35, -16.9, 6.65), (-27.1, 10.85, -16.9, 13.15)]
    room.lamps += [(x, 4.6, z, 9, 2) for x in (-25.0, -17.6) for z in (4.6, 9.4, 14.2)]
    return room


def boilers():
    room = Room((14, 0, 3), (30, 6.4, 16), [
        ("-x", 3.8, 5.4, 0, 2.4, DOOR), ("+x", 13.2, 15.5, 0, 2.8, DOOR), ("-z", 27.65, 29.15, 0, 2.4, DOOR), ("-z", 14.8, 16.4, 0.95, 2.1, WINDOW), ("+x", 10.3, 11.9, 0.95, 2.1, WINDOW)])
    room.boiler = room.add((20.5, 0, 6.6), (25, 4.4, 12), "base:container")
    room.skylights.append((15.2, 13.7, 27.2, 15.3))
    room.lamps += [(17.4, 5.0, 5.0, 9, 2), (17.4, 5.0, 11.0, 9, 2), (27.6, 5.0, 6.0, 9, 2), (27.6, 5.0, 11.5, 9, 2), (22.6, 5.0, 4.6, 8, 1.6), (22.6, 5.0, 14.0, 8, 1.6)]
    return room


CONTROL, HALL, BOILERS = control(), hall(), boilers()
ROOMS = [HALL, BOILERS, CONTROL]


# ---------- Outside ----------

def skylight(room, x0, z0, x1, z1, high):
    """Glass roof above an opening. high: how far its ridge stands above the roof, 0 for a flat one."""
    top, middle = room.high[1], (z0 + z1) / 2
    for low, up in (((x0 - 0.1, z0 - 0.1), (x1 + 0.1, z0)), ((x0 - 0.1, z1), (x1 + 0.1, z1 + 0.1)), ((x0 - 0.1, z0), (x0, z1)), ((x1, z0), (x1 + 0.1, z1))):
        mesh.box((low[0], top - rooms.ROOF - 0.03, low[1]), (up[0], top + 0.2, up[1]), METAL, STEEL, 0, 1.5)
    # The roof stays solid, so there is a pane right on it as well.
    mesh.sheet((x0, top - 0.02, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, "pane")
    count = max(2, round((x1 - x0) / 1.1))
    for i in range(count + 1):
        x = x0 + (x1 - x0) * i / count
        if high:
            for z in (z0, z1):
                mesh.beam((x, top + 0.2, z), (x, top + high, middle), 0.05, 0.06, METAL, DARK)
        else:
            mesh.box((x - 0.025, top - 0.05, z0), (x + 0.025, top + 0.03, z1), METAL, DARK, 0)
    if high:
        mesh.beam((x0, top + high, middle), (x1, top + high, middle), 0.08, 0.08, METAL, STEEL)
        for z, sign in ((z0, -1), (z1, 1)):
            slope = np.array((0, high - 0.2, middle - z))
            start = np.array((x1 if sign < 0 else x0, top + 0.2, z))
            mesh.sheet(start, (sign, 0, 0), slope, x1 - x0, np.linalg.norm(slope), "pane")


# ---------- Inside ----------

def control_inside(room):
    first = rooms.lining(room, PLASTER, (226, 222, 206), (112, 134, 122), high=1.3, ceiling=PLASTER, ceiling_tint=(212, 208, 198))
    # The same band of paint on the upper floor
    for side in ("-x", "+x", "-z", "+z"):
        face = room.lining_face(side)
        face.flat(face.start, 2.6, face.end, 3.45, 0.004, PLASTER, (112, 134, 122), 1.2)
    rooms.used_walls(room, kit.random)
    rooms.cut_openings(room, first)
    rooms.frames(room, DARK)
    for low, high, kind in room.inside[:2]:
        mesh.box(low, high, CONCRETE, (206, 202, 194), 0, 1.0)
    # Worn linoleum above
    for x0, z0, x1, z1 in ((-3.2, -2.7, 4.7, 7.7), (-4.7, -2.7, -3.2, 2.2)):
        mesh.sheet((x0, 2.604, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, "base:floor", (170, 164, 150), 1.0)
    rooms.stairs(room)
    guard(*room.guard)
    low, high = room.side
    mesh.box(low, high, PLASTER, (226, 222, 206), 0, 1.0)
    for side in ("-x", "+x"):
        face = Face(low, high, side)
        face.flat(low[2], 0, high[2], 1.3, 0.004, PLASTER, (112, 134, 122), 1.0)
        face.dirt(low[2], high[2], 0, 0.5, 0.8, 0.008)
    from power_plant import cabinet_row
    cabinet_row(*room.cabinets, GREY)
    desk(*room.desk)
    console(*room.console)
    rooms.open_leaf(room, "-z", 2.25, 0, 1.3, 2.15, GREEN, -1)
    rooms.open_leaf(room, "+x", 5.45, 0, 1.3, 2.15, GREEN, -1)
    # Cabinets and pictures of the plant along the northern and southern wall, flat enough to pass them
    south, north = room.lining_face("+z"), room.lining_face("-z")
    for face, base, a0, a1 in ((north, 0, -3.4, 0.4), (south, 2.6, -2.6, 4.2), (north, 2.6, -1.6, 3.4)):
        count = round((a1 - a0) / 0.8)
        for i in range(count):
            a = a0 + (i + 0.5) * (a1 - a0) / count
            face.box(a - 0.39, base + 0.02, a + 0.39, base + 2.05, -0.02, 0.1, METAL, shade((176, 190, 178), kit.random.uniform(0.92, 1)), 0.01)
            face.box(a - 0.34, base + 0.12, a + 0.34, base + 1.95, 0.09, 0.112, METAL, (160, 174, 164), 0.006)
            face.decal(("panel", "switches", "gauge", "screen", "switches")[i % 5], a, base + 1.5, 0.54, (0.54, 0.27, 0.54, 0.27, 0.27)[i % 5], out=0.117)
            face.decal(("louvre", "panel", "voltage")[i % 3], a, base + 0.75, 0.4, 0.4, out=0.117)
            if i % 2:
                face.box(a - 0.02, base + 1.84, a + 0.02, base + 1.88, 0.11, 0.122, "led", (255, 255, 255), 0)
    cable_tray(room.lining_face("+x"), -2.6, 5.2, 2.2)
    for x, z in ((2.4, -0.6), (2.4, 4.2), (-2.0, 0.4)):
        rooms.strip_light(x, 2.4, z, 1.5, "z")
    for x, z in ((3.6, -0.6), (-1.8, 0.4), (-1.8, 5.0)):
        rooms.strip_light(x, 5.0, z, 1.5, "z")
    skylight(room, *room.skylights[0], 0)


def guard(low, high):
    """Railing with a sheet of metal, low enough to jump over it."""
    x = 0 if high[0] - low[0] > high[2] - low[2] else 2
    mesh.box(low + 0.012, high - 0.012, METAL, shade(STEEL, 1.25), 0, 1.0)
    for y in (low[1], high[1] - 0.05):
        a, b = low.copy(), high.copy()
        a[1], b[1] = y, y + 0.05
        mesh.box(a, b, METAL, YELLOW, 0.008, 1.5)
    count = max(1, round((high[x] - low[x]) / 1.2))
    for i in range(count + 1):
        a, b = low.copy(), high.copy()
        a[x] = low[x] + (high[x] - low[x] - 0.05) * i / count
        b[x] = a[x] + 0.05
        mesh.box(a, b, METAL, YELLOW, 0.008)


def desk(low, high):
    """Old steel desk with papers."""
    mesh.box(low + (0.02, 0, 0.02), high - (0.02, 0.05, 0.02), METAL, (138, 150, 142), 0.012, 0.8, ("-y",))
    mesh.box((low[0], high[1] - 0.06, low[2]), high, "base:crate", (190, 160, 128), 0.01, 0.8)
    face = Face(low, high, "-z")
    for i in range(3):
        a = low[0] + (i + 0.5) * (high[0] - low[0]) / 3
        for y in (0.12, 0.38, 0.62):
            face.box(a - 0.26, y, a + 0.26, y + 0.2, -0.03, -0.006, METAL, (122, 134, 126), 0.006)
            face.box(a - 0.07, y + 0.09, a + 0.07, y + 0.115, -0.01, 0.012, METAL, GALVANIZED, 0)
    for i in range(7):
        x, z = kit.random.uniform(low[0] + 0.25, high[0] - 0.25), kit.random.uniform(low[2] + 0.2, high[2] - 0.2)
        mesh.box((x - 0.1, high[1], z - 0.145), (x + 0.1, high[1] + 0.003 + 0.002 * i, z + 0.145), "cloth", shade((222, 218, 204), kit.random.uniform(0.8, 1)), 0)


def console(low, high):
    """Control desk with screens, seen from the south."""
    mesh.box(low + (0.0, 0, 0.0), high - (0, 0.08, 0), METAL, (172, 182, 174), 0.015, 0.8, ("-y",))
    mesh.box((low[0] - 0.02, high[1] - 0.09, low[2] - 0.02), (high[0] + 0.02, high[1], high[2] + 0.02), METAL, (92, 100, 98), 0.015, 0.8)
    for side in ("-z", "+z"):
        face = Face(low, high, side)
        for i in range(4):
            a = low[0] + (i + 0.5) * (high[0] - low[0]) / 4
            face.decal(("panel", "switches", "gauge", "panel")[i], a, low[1] + 0.55, 0.4, 0.4 if i != 1 else 0.2, out=0.006)
    for i in range(3):
        x = low[0] + (i + 0.5) * (high[0] - low[0]) / 3
        mesh.box((x - 0.24, high[1] - 0.01, low[2] + 0.2), (x + 0.24, high[1] + 0.13, low[2] + 0.34), METAL, BLACK, 0.01)
        Face(np.array((x - 0.24, high[1], low[2] + 0.2)), np.array((x + 0.24, high[1] + 0.13, low[2] + 0.34)), "+z").flat(x - 0.21, high[1] + 0.015, x + 0.21, high[1] + 0.115, 0.004, "monitor", (255, 255, 255))


def hall_inside(room):
    first = rooms.lining(room, BRICK, (236, 226, 214), (128, 148, 132), PLASTER, 1.6, METAL, (120, 124, 126))
    rooms.used_walls(room, kit.random)
    # Pillars of brick between the windows, and the windows themselves with the light behind them
    for side, count in (("-x", 4), ("+x", 4), ("-z", 4), ("+z", 4)):
        face, outer = room.lining_face(side), room.wall(side)
        for i in range(1, count):
            a = outer.start + (outer.end - outer.start) * i / count
            face.box(a - 0.22, 0, a + 0.22, 6.2, -0.02, 0.09, BRICK, (214, 202, 192), 0.012, 1.1)
        for a in [outer.start + (outer.end - outer.start) * (i + 0.5) / count for i in range(count)]:
            kit.window(face, a, 2.2, 3.1, 5.15, 4, 2, 0.0, broken=0.0, sill=False)
    rooms.cut_openings(room, first)
    rooms.frames(room, DARK)
    # Gallery of steel with its stairs
    low, high, _ = room.inside[0]
    mesh.box(low, high, METAL, (122, 126, 128), 0, 0.95)
    for x in np.arange(low[0] + 0.5, high[0], 0.9):
        mesh.box((x - 0.05, low[1] - 0.12, low[2]), (x + 0.05, low[1], high[2]), METAL, OCHRE, 0, 1.5)
    rooms.stairs(room, METAL, (128, 132, 134))
    for low, high in room.guards:
        guard(low, high)
    for (low, high), tint in zip(room.machines, ((120, 146, 128), (104, 134, 158))):
        turbine(low, high, tint)
    rooms.open_leaf(room, "+x", 4.6, 0, 1.4, 2.35, RED, 1)
    rooms.open_leaf(room, "-z", -23.25, 0, 1.4, 2.35, GREEN, 1)
    # Roof trusses, a crane on its rails and lamps, all of it high above
    for x in (-24.4, -21.6, -18.8, -16.2):
        mesh.beam((x, 5.45, 2.3), (x, 5.45, 15.7), 0.09, 0.14, METAL, STEEL)
        mesh.beam((x, 6.1, 2.3), (x, 6.1, 15.7), 0.09, 0.1, METAL, STEEL)
        for i in range(8):
            z = 2.3 + i * 13.4 / 8
            mesh.beam((x, 5.45 if i % 2 else 6.1, z), (x, 6.1 if i % 2 else 5.45, z + 13.4 / 8), 0.05, 0.05, METAL, STEEL)
    mesh.box((-20.5, 4.75, 2.4), (-20.1, 5.2, 15.6), METAL, YELLOW, 0.01, 1.2)
    mesh.box((-20.75, 4.55, 8.9), (-19.85, 4.85, 9.8), METAL, DARK, 0.02)
    mesh.rod((-20.3, 4.55, 9.35), (-20.3, 3.7, 9.35), 0.012, METAL, DARK, 6, False)
    mesh.lathe((-20.3, 3.5, 9.35), (0, 1, 0), [(0, 0.03), (0.05, 0.09), (0.16, 0.09), (0.2, 0.03)], METAL, RED, 12)
    for x in (-25.6, -17.6):
        for z in (4.6, 9.4, 14.2):
            rooms.strip_light(-23.4 if x < -20 and z < 9 else x, 5.4, z, 1.6, "x", 0.35)
    south = room.lining_face("+z")
    kit.wall_pipes(south, -29.4, -14.5, 5.3, (GALVANIZED, OCHRE), 0.09, 0.26, 0.16)
    cable_tray(room.lining_face("+x"), 5.0, 15.4, 2.6)
    north = room.lining_face("-z")
    for i in range(4):
        north.box(-21.6 + i * 0.82, 0.05, -20.84 + i * 0.82, 2.1, -0.02, 0.11, METAL, GREY, 0.01)
        north.decal(("panel", "gauge", "switches", "panel")[i], -21.22 + i * 0.82, 1.5, 0.5, 0.5 if i != 2 else 0.25, out=0.116)
    for area in room.skylights:
        skylight(room, *area, 1.3)


def turbine(low, high, tint):
    """Turbine and generator below one long hood. The hood fills the box, so nothing is thinner than it feels."""
    mesh.box(low, (high[0], 0.35, high[2]), CONCRETE, (196, 192, 184), 0.02, 0.9, ("-y",))
    split = low[0] + (high[0] - low[0]) * 0.58
    for x0, x1, tone in ((low[0] + 0.02, split - 0.12, tint), (split + 0.12, high[0] - 0.02, shade(tint, 0.86))):
        mesh.box((x0, 0.3, low[2] + 0.03), (x1, high[1] - 0.02, high[2] - 0.03), METAL, tone, 0.12, 0.8)
        for x in np.arange(x0 + 0.5, x1 - 0.2, 0.75):
            mesh.box((x - 0.05, 0.34, low[2]), (x + 0.05, high[1], high[2]), METAL, shade(tone, 0.8), 0.02, 0.9)
    mesh.box((split - 0.13, 0.3, low[2] + 0.08), (split + 0.13, high[1] - 0.05, high[2] - 0.08), METAL, DARK, 0.02, 0.9)
    for face in around(np.array(low), np.array(high)):
        if face.axis != 2:
            continue
        for i, name in enumerate(("panel", "gauge", "warning", "hot")):
            face.decal(name, low[0] + 1.25 + i * (high[0] - low[0]) / 4.4, 1.45, 0.46, 0.46, out=0.004)
        face.stripes(low[0] + 0.02, high[0] - 0.02, 0.2, 0.2, 0.005)
        face.tube([(split + 0.5, 0.6, 0.03), (high[0] - 0.3, 0.6, 0.03)], 0.05, GALVANIZED)
        for x in (low[0] + 1.6, split + 1.2):
            face.decal(str(kit.random.choice(["rust_1", "rust_2", "leak_1"])), x, 1.7, 0.8, 1.1, alpha=0.6, out=0.003)
    middle = (low[2] + high[2]) / 2
    for x in pipes_of(low, high):
        mesh.tube([(x, high[1] - 0.05, middle), (x, 4.8, middle), (x, 4.8, middle + 0.9), (x, 6.2, middle + 0.9)], 0.17, METAL, GALVANIZED, 14, flanges=1.6)
        mesh.lathe((x, 4.13, middle), (0, 1, 0), [(0, 0.25), (0.07, 0.25)], METAL, DARK, 16)


def boilers_inside(room):
    first = rooms.lining(room, CLADDING, (186, 194, 196), (206, 202, 194), CONCRETE, 1.1, METAL, (120, 124, 126))
    rooms.used_walls(room, kit.random)
    for side, count in (("-x", 3), ("+x", 3), ("-z", 4), ("+z", 4)):
        face, outer = room.lining_face(side), room.wall(side)
        for i in range(count + 1):
            a = min(max(outer.start + (outer.end - outer.start) * i / count, face.start + 0.1), face.end - 0.1)
            face.box(a - 0.1, 0, a + 0.1, 6.2, -0.02, 0.12, METAL, shade(BLUE, 0.9), 0.012, 1.1)
        for y in (2.95, 5.3):
            face.box(face.start, y, face.end, y + 0.12, -0.02, 0.07, METAL, shade(BLUE, 0.8), 0.01, 2)
    rooms.cut_openings(room, first)
    rooms.frames(room, DARK)
    boiler(*room.boiler)
    rooms.open_leaf(room, "-x", 5.4, 0, 1.4, 2.35, BLUE, 1)
    rooms.open_leaf(room, "-z", 27.65, 0, 1.4, 2.35, BLUE, -1)
    for x in (16.2, 18.9, 26.6, 28.6):
        mesh.beam((x, 5.9, 3.3), (x, 5.9, 15.7), 0.1, 0.22, METAL, STEEL)
    for x, z in ((17.4, 5.0), (17.4, 11.0), (27.6, 6.0), (27.6, 11.5), (22.6, 4.8), (22.6, 13.0)):
        rooms.strip_light(x, 5.8, z, 1.6, "z" if x < 20 or x > 26 else "x", 0.35)
    south = room.lining_face("+z")
    kit.wall_pipes(south, 14.6, 29.4, 3.5, (RED, GALVANIZED, OCHRE), 0.1, 0.3, 0.17)
    for i in range(5):
        a = 17.4 + i * 1.5
        south.tube([(a, 0.1, 0.07), (a, 3.4, 0.07)], 0.045, (RED, GALVANIZED, OCHRE)[i % 3], clamps=1.4)
        south.decal("gauge", a, 1.5, 0.26, 0.26, out=0.125)
    west = room.lining_face("-x")
    for i in range(4):
        west.box(9.0 + i * 0.82, 0.05, 9.76 + i * 0.82, 2.1, -0.02, 0.11, METAL, GREY, 0.01)
        west.decal(("panel", "screen", "switches", "gauge")[i], 9.38 + i * 0.82, 1.5, 0.5, (0.5, 0.25, 0.25, 0.5)[i], out=0.116)
    skylight(room, *room.skylights[0], 0.75)


def boiler(low, high):
    """Boiler with fire doors in the north and south, bands of rivets, and pipes up to the chimneys."""
    low, high = np.array(low), np.array(high)
    mesh.box(low, (high[0], 0.4, high[2]), CONCRETE, (196, 192, 184), 0.02, 0.9, ("-y",))
    mesh.box((low[0] + 0.04, 0.35, low[2] + 0.04), high - (0.04, 0.02, 0.04), METAL, (134, 96, 76), 0.1, 0.8)
    for y in (0.4, 1.7, 3.0, high[1] - 0.14):
        for face in around(low, high):
            face.box(face.start, y, face.end, y + 0.12, -0.05, 0, METAL, shade((134, 96, 76), 0.72), 0.012, 1.4)
    for side in ("-z", "+z"):
        face = Face(low, high, side)
        for a in (low[0] + 1.1, high[0] - 1.1):
            face.box(a - 0.5, 0.75, a + 0.5, 1.6, -0.05, 0.03, METAL, BLACK, 0.03)
            face.box(a - 0.4, 0.85, a + 0.4, 1.5, 0.02, 0.05, METAL, DARK, 0.02)
            face.box(a - 0.26, 1.12, a + 0.26, 1.2, 0.045, 0.054, "glow", (255, 150, 70), 0)
            face.box(a + 0.42, 1.1, a + 0.5, 1.26, 0.02, 0.09, METAL, GALVANIZED, 0.008)
        middle = (low[0] + high[0]) / 2
        for i in range(3):
            face.decal("gauge", middle - 0.45 + i * 0.45, 2.35, 0.36, 0.36, out=0.006)
        face.decal("hot", middle, 1.2, 0.42, 0.42, out=0.006)
        face.stripes(low[0] + 0.02, high[0] - 0.02, 0.2, 0.22, 0.005)
    for side in ("-x", "+x"):
        face = Face(low, high, side)
        for z in np.linspace(low[2] + 0.6, high[2] - 0.6, 5):
            face.tube([(z, 0.5, -0.0), (z, high[1] - 0.2, -0.0)], 0.06, (150, 112, 90))
        for z in (low[2] + 1.2, high[2] - 1.4):
            face.decal(str(kit.random.choice(["rust_1", "rust_2"])), z, 2.3, 1.1, 1.5, alpha=0.8, out=0.004)
    for x in (21.6, 23.9):
        for z in (8.0, 10.6):
            mesh.rod((x, high[1] - 0.1, z), (x, 6.2, z), 0.34, METAL, GALVANIZED, 18, False)
            mesh.lathe((x, high[1], z), (0, 1, 0), [(-0.02, 0.45), (0.1, 0.45), (0.1, 0.34)], METAL, DARK, 18)


def inside():
    """Cuts the openings into the finished map and builds the rooms."""
    before = mesh.triangle_count()
    count = len(mesh.pieces)
    for room in ROOMS:
        rooms.cut_openings(room, 0, count)
        count = len(mesh.pieces)
    for room, build in zip(ROOMS, (hall_inside, boilers_inside, control_inside)):
        first = mesh.triangle_count()
        build(room)
        print(f"   {build.__name__}: {mesh.triangle_count() - first} triangles")
    print(f"   {before} triangles before the rooms")


if __name__ == "__main__":
    rooms.write_boxes(sys.argv[1], ROOMS)
