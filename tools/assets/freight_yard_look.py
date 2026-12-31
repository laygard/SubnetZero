"""What surrounds the map "Freight yard": fences, tracks with wagons and overhead wires, a container terminal, works, a water tower and a town.
Also the traces of weather and use in the yard itself."""
import math

import numpy as np

import map_edges as edges
import map_kit as kit
import map_outskirts as out
from freight_yard_parts import RED_BRICK, SLAB, WAGON_BROWN, WAGON_GREY, box_wagon, rails, tank_wagon
from map_finish import Weather, canopy, countryside, far_trees, fractal, landscape, mix
from geometry import unit
from map_kit import ASPHALT, BLACK, BRICK, CLADDING, CONCRETE, DARK, FLOOR, GALVANIZED, METAL, PLASTER, STEEL, WOOD, Face, around, ground, line, mesh, random, shade
from map_scenery import SETTS, STUCCO
from plants import own_numbers, tree

GRAVEL, STONES = "base:ballast", (236, 234, 230)
WIDE, DEEP = 38, 32


def plain_wagon(x, z, tint, hopper):
    """Wagon in the second row, of which only the upper half shows."""
    half, high = 5.2, 3.1 if hopper else 3.5
    mesh.box((x - 1.35, 1.0, z - half), (x + 1.35, high, z + half), METAL if hopper else WOOD, tint, 0, None, ("-y",))
    mesh.box((x - 1.0, 0.3, z - half + 0.5), (x + 1.0, 1.0, z + half - 0.5), METAL, (44, 40, 38), 0, None, ("-y",))
    for s in (-1, 1):
        for dz in np.linspace(-half + 0.1, half - 0.1, 8):
            mesh.box((x + s * 1.35 - 0.06, 1.0, z + dz - 0.05), (x + s * 1.35 + 0.06, high, z + dz + 0.05), METAL, shade(tint, 0.7), 0, None, ("-y",))
        stick = str(random.choice(["rust_1", "rust_2"]))
        out.stick(stick, (x + s * 1.36, 2.2, z + random.uniform(-3, 3)), (s, 0, 0), 1.6, 1.6, alpha=0.8)
    if not hopper:
        mesh.extrude([(x - 1.45, high), (x + 1.45, high), (x + 0.9, high + 0.42), (x - 0.9, high + 0.42)], z - half - 0.05, z + half + 0.05, 2, METAL, (112, 110, 106))


def far_container(tint):
    """Container for the stacks behind the tracks."""
    mesh.box((-3.0, 0.02, -1.17), (3.0, 2.56, 1.17), METAL, tint, 0, None, ("-y", "-z", "+z"))
    for z in (-1.2, 1.2):
        out.ribbed((-2.9, 0, z), (2.9, 0, z), 0.12, 2.5, (0, 0, 1 if z > 0 else -1), METAL, tint, 1.15, 0.05)
        for y in (0.0, 2.48):
            mesh.box((-3.03, y, z - 0.04), (3.03, y + 0.12, z + 0.04), METAL, shade(tint, 0.84), 0, None, ("-y",))
    for x in (-3.03, 2.93):
        for z in (-1.23, 1.13):
            mesh.box((x, 0, z), (x + 0.1, 2.6, z + 0.1), METAL, shade(tint, 0.84), 0, None, ("-y", "+y"))
    out.stick(str(random.choice(["rust_1", "rust_2"])), (random.uniform(-2, 2), 1.7, 1.21), (0, 0, 1), 1.2, 1.4, alpha=0.7)


def fences():
    """No walls: wire fences, a gate for vehicles, barriers and closed gates across the tracks."""
    sides = {side: out.Edge(side, (WIDE, DEEP)) for side in ("-z", "+z", "-x", "+x")}
    stretches = [("-z", -38, -4), ("-z", 4.6, 38), ("+z", -38, 27.8), ("+z", 31.4, 34.2), ("+x", -32, 32), ("-x", -32, -22.4), ("-x", 21, 32), ("-x", -1, 3)]
    for side, start, end in stretches:
        p, q = sides[side].point(start, 0, 0.35), sides[side].point(end, 0, 0.35)
        # The mesh shows only towards the players.
        p, q = (p, q) if side in ("-z", "+x") else (q, p)
        edges.wire_fence((p[0], p[2]), (q[0], q[2]), 2.4, post=2.8, tint=(132, 146, 138), plinth=0.3)
        # Barbed wire above
        for y in (2.5, 2.62):
            mesh.rod(p + (0, y, 0), q + (0, y, 0), 0.007, METAL, (120, 118, 112), 3, False)
    for x in (29.6, 36.0):
        with sides["+z"].prop(x, 0.4):
            out.site_fence(3.5)
        with sides["+z"].prop(x, 0.32):
            for i in range(6):
                mesh.box((-1.2 + 0.4 * i, 1.0, 0.02), (-0.8 + 0.4 * i, 1.3, 0.05), METAL, (196, 48, 38) if i % 2 else (228, 226, 218), 0)
    # Gate in the north with a booth
    for x, turn in ((-3.6, 0), (4.2, 180)):
        with sides["-z"].prop(x, 0.7, turn):
            out.boom(3.7)
    with out.placed(6.6, -33.9, 180):
        out.booth()
    for x in (-2.4, 0.3, 3.0):
        with sides["-z"].prop(x, 0.15, random.uniform(-3, 3)):
            out.leitwand(2.2)


def far_track(x, z0, z1):
    """Track that is only seen from a distance."""
    for z in np.arange(z0, z1, 0.75):
        mesh.box((x - 1.25, -0.02, z - 0.13), (x + 1.25, 0.03, z + 0.13), CONCRETE, shade((186, 178, 168), random.uniform(0.75, 1.05)), 0, None, ("-y", "-x", "+x"))
    for s in (-0.75, 0.75):
        mesh.box((x + s - 0.035, 0.02, z0 - (110 if x > 40 else 0)), (x + s + 0.035, 0.14, z1 + 150), METAL, (150, 120, 100), 0, None, ("-y",))


def mast(x, z, way, reach=3.4):
    """Mast of the overhead line with its arm."""
    for a, b in ((-0.14, -0.1), (0.1, 0.14)):
        mesh.box((x - 0.12, 0, z + a), (x + 0.12, 8.2, z + b), METAL, (112, 124, 116), 0)
    for i, y in enumerate(np.arange(0.4, 7.6, 1.2)):
        mesh.beam((x, y, z - 0.12), (x, y + 1.2, z + 0.12) if i % 2 else (x, y, z + 0.12), 0.1, 0.03, METAL, (112, 124, 116))
    mesh.box((x - 0.4, -0.05, z - 0.4), (x + 0.4, 0.3, z + 0.4), CONCRETE, SLAB, 0)
    mesh.rod((x, 7.4, z), (x + way * reach, 6.9, z), 0.035, METAL, GALVANIZED, 6, False)
    mesh.rod((x, 5.9, z), (x + way * reach, 6.9, z), 0.035, METAL, GALVANIZED, 6, False)
    mesh.rod((x + way * reach * 0.4, 6.2, z), (x + way * (reach + 0.3), 5.9, z), 0.022, METAL, GALVANIZED, 5, False)
    for y in (7.4, 5.9):
        mesh.lathe((x + way * 0.12, y, z), (way, 0, 0), [(k * 0.05, 0.09 if k % 2 else 0.05) for k in range(8)], METAL, (128, 84, 62), 10)
    return np.array((x + way * reach, 6.9, z)), np.array((x + way * reach, 5.75, z))


def railway():
    """Field of tracks in the east and the way on to the south."""
    out.yard(38, -150, 60, 170, GRAVEL, STONES, -0.012, 6, seed=11)
    out.yard(26, 32, 38, 170, GRAVEL, STONES, -0.012, 6, seed=12)
    for x in (29.6, 36.0):
        rails(x, 32, 56, concrete=x > 30)
        far_track(x, 56.3, 70)
    for x in (42.4, 47.0, 51.6, 56.2):
        far_track(x, -45, 62)
    for x, z, kind, tint in ((42.4, -29, "box", WAGON_BROWN), (42.4, -17.6, "box", (112, 92, 74)), (42.4, 6, "tank", WAGON_GREY), (42.4, 17.4, "box", WAGON_BROWN), (36.0, 44, "box", (120, 70, 56)), (47.0, -8, "tank", (72, 74, 78))):
        (box_wagon if kind == "box" else tank_wagon)(None, x, z, z + 11, tint, collide=False)
    for x, start, kinds in ((47.0, 14, "hhbbh"), (47.0, -62, "bbh"), (51.6, -50, "hhhhhhb"), (56.2, -30, "bhhbbbh"), (29.6, 60, "hhb")):
        for i, kind in enumerate(kinds):
            plain_wagon(x, start + i * 11.4 + 5.5, shade(((112, 78, 62), (104, 100, 94), (128, 76, 58), (92, 104, 98))[i % 4], random.uniform(0.85, 1.1)), kind == "h")
    wires = {}
    for z in np.arange(-70, 131, 33.0):
        for x, way in ((39.9, 1), (54.0, -1), (54.0, 1)):
            for k, p in enumerate(mast(x, z + (4 if way < 0 or x > 50 else 0), way, 2.3)):
                wires.setdefault((x, way, k), []).append(p)
    for (x, way, k), points in wires.items():
        for p, q in zip(points, points[1:]):
            if k == 0:
                steps = [p + (q - p) * t - np.array((0, 3.2 * t * (1 - t), 0)) for t in np.linspace(0, 1, 9)]
                mesh.tube(steps, 0.016, METAL, (40, 40, 42), 3, 0.3)
            else:
                mesh.rod(p, q, 0.016, METAL, (46, 40, 36), 3, False)
                for t in np.linspace(0.12, 0.88, 6):
                    a = p + (q - p) * t
                    mesh.rod(a, a + (0, 1.15 - 3.2 * t * (1 - t), 0), 0.007, METAL, (46, 40, 36), 3, False)
    # Signals beside the tracks
    for x, z in ((39.6, 38), (49.3, -38), (33.0, 58)):
        mesh.rod((x, 0, z), (x, 4.6, z), 0.06, METAL, GALVANIZED, 8)
        mesh.box((x - 0.26, 3.6, z - 0.1), (x + 0.26, 4.7, z + 0.02), METAL, (30, 31, 32), 0.03)
        for y in (3.85, 4.2, 4.5):
            mesh.lathe((x, y, z - 0.1), (0, 0, -1), [(0, 0.09), (0.09, 0.09)], METAL, (24, 24, 25), 12, False)
        mesh.lathe((x, 3.85, z - 0.11), (0, 0, -1), [(0, 0.075), (0.01, 0.01)], "lamp", (255, 60, 40), 12, False)


def gantry_crane(z, tint, legs=(61.4, 81.0), ends=(50.0, 90.0), high=17.0):
    """Gantry crane for containers: two girders on four legs that run on rails, a trolley with its winch, the cab and the spreader below."""
    dark, rail, hot = shade(tint, 0.82), (104, 92, 82), (206, 160, 52)

    def girder(a, b, w0, h0, w1, h1, color):
        """Box girder that changes its section on the way."""
        a, b = np.array(a, dtype=float), np.array(b, dtype=float)
        way = unit(b - a)
        side = unit(np.cross(way, (0, 1, 0) if abs(way[1]) < 0.7 else (1, 0, 0)))
        up = np.cross(side, way)
        near, far = ([p + side * w / 2 * i + up * h / 2 * j for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for p, w, h in ((a, w0, h0), (b, w1, h1)))
        for k in range(4):
            m = (k + 1) % 4
            corners = [near[k], near[m], far[m], far[k]]
            normal = unit(sum(corners) / 4 - (a + b) / 2 - way * (sum(corners) / 4 - (a + b) / 2).dot(way))
            mesh.add(METAL, corners, [normal] * 4, [[0, 1, 2], [0, 2, 3]], color)
        for points, normal in ((near, -way), (far, way)):
            mesh.add(METAL, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], color)

    def railing(a, b, step=2.0):
        """Thicker than real ones, because thinner bars flicker from so far away."""
        a, b = np.array(a, dtype=float), np.array(b, dtype=float)
        for h in (0.55, 1.1):
            mesh.beam(a + (0, h, 0), b + (0, h, 0), 0.085, 0.085, METAL, hot)
        for t in np.linspace(0, 1, max(2, round(np.linalg.norm(b - a) / step) + 1)):
            p = a + (b - a) * t
            mesh.beam(p, p + (0, 1.1, 0), 0.085, 0.085, METAL, hot)

    top = high + 1.7
    for sign in (-1, 1):
        g = z + sign * 2.6
        # Girder, lower at both ends, with the plates it is welded from
        girder((legs[0] - 3, high + 0.85, g), (legs[1] + 3, high + 0.85, g), 0.9, 1.7, 0.9, 1.7, tint)
        for a, b in ((legs[0] - 3, ends[0]), (legs[1] + 3, ends[1])):
            girder((a, high + 0.85, g), (b, high + 1.25, g), 0.9, 1.7, 0.9, 0.9, tint)
        for x in np.arange(legs[0] - 3, legs[1] + 3.1, 2.2):
            mesh.box((x - 0.04, high + 0.02, g - 0.49), (x + 0.04, top - 0.02, g + 0.49), METAL, dark, 0)
        mesh.box((ends[0], top, g - 0.52), (ends[1], top + 0.05, g + 0.52), METAL, dark, 0)
        mesh.box((ends[0] + 0.3, top + 0.05, g - 0.05), (ends[1] - 0.3, top + 0.18, g + 0.05), METAL, rail, 0)
        # Walkway along its outer side
        far = g + sign * 1.25
        mesh.box((ends[0] + 0.5, top - 0.08, min(g + sign * 0.5, far)), (ends[1] - 0.5, top - 0.02, max(g + sign * 0.5, far)), METAL, GALVANIZED, 0)
        railing((ends[0] + 0.5, top, far), (ends[1] - 0.5, top, far))
        for x in np.arange(ends[0] + 2, ends[1] - 1, 4.4):
            mesh.beam((x, high + 0.7, g + sign * 0.45), (x, top - 0.08, far), 0.08, 0.08, METAL, dark)
        for x in (legs[0] - 6, 71.2, legs[1] + 5):
            # Floodlights
            mesh.box((x - 0.35, high - 0.4, g - 0.25), (x + 0.35, high - 0.1, g + 0.25), METAL, DARK, 0)
            mesh.box((x - 0.3, high - 0.42, g - 0.2), (x + 0.3, high - 0.4, g + 0.2), METAL, (226, 226, 214), 0)
    for x in (ends[0] + 0.25, ends[1] - 0.25):
        mesh.box((x - 0.25, high + 0.85, z - 2.6), (x + 0.25, high + 1.6, z + 2.6), METAL, dark, 0)
        for sign in (-1, 1):
            mesh.box((x - 0.3, top, z + sign * 2.6 - 0.35), (x + 0.3, top + 0.75, z + sign * 2.6 + 0.35), METAL, (190, 60, 44), 0)
    for x in legs:
        for sign in (-1, 1):
            foot, head = np.array((x, 1.9, z + sign * 5.6)), np.array((x, high, z + sign * 2.6))
            girder(foot, head, 0.75, 0.75, 1.0, 1.25, tint)
            for t in (0.3, 0.65):
                p, w = foot + (head - foot) * t, 0.44 + 0.13 * t
                mesh.box(p - (w, 0.06, w + 0.12 * t), p + (w, 0.06, w + 0.12 * t), METAL, dark, 0)
            mesh.box(head - (0.75, 0.12, 0.9), head + (0.75, 0.0, 0.9), METAL, dark, 0)
            # Bogie with four wheels on the rail
            for dz in (-1.25, 1.25):
                c = np.array((x, 0.0, z + sign * 5.6 + dz))
                mesh.box(c + (-0.32, 0.55, -1.05), c + (0.32, 1.0, 1.05), METAL, dark, 0)
                for k in (-0.6, 0.6):
                    mesh.lathe(c + (-0.14, 0.5, k), (1, 0, 0), [(0, 0.4), (0.05, 0.4), (0.05, 0.34), (0.28, 0.34)], METAL, STEEL, 16, exact=True)
                mesh.lathe(c + (0.32, 0.8, 0.5), (1, 0, 0), [(0, 0.2), (0.5, 0.2), (0.52, 0.16)], METAL, (74, 98, 112), 10, exact=True)
            mesh.box((x - 0.22, 1.0, z + sign * 5.6 - 1.7), (x + 0.22, 1.5, z + sign * 5.6 + 1.7), METAL, tint, 0)
            mesh.box((x - 0.36, 0.35, z + sign * 7.95 - 0.2), (x + 0.36, 1.1, z + sign * 7.95 + 0.2), METAL, (214, 178, 44), 0)
        girder((x, 1.95, z - 6.6), (x, 1.95, z + 6.6), 0.7, 0.9, 0.7, 0.9, tint)
        girder((x, 10.4, z - 3.9), (x, 10.4, z + 3.9), 0.5, 0.7, 0.5, 0.7, tint)
        mesh.box((x - 0.12, 0, z - 30), (x + 0.12, 0.1, z + 30), METAL, rail, 0)
        for sign in (-1, 1):
            mesh.beam((x, 10.7, z), (x, high - 0.1, z + sign * 2.2), 0.28, 0.28, METAL, tint)
    # Way up: ladder with hoops and platforms between
    x = legs[0] - 0.75
    for low, up, side in ((2.4, 10.4, 1), (10.4, top, -1)):
        lz = z + side * 1.1
        for dz in (-0.25, 0.25):
            mesh.beam((x, low, lz + dz), (x, up + 1.0, lz + dz), 0.05, 0.05, METAL, GALVANIZED)
        for h in np.arange(low + 0.3, up + 0.9, 0.6):
            mesh.beam((x, h, lz - 0.25), (x, h, lz + 0.25), 0.035, 0.035, METAL, GALVANIZED)
        for h in np.arange(low + 2.4, up + 0.9, 1.5):
            hoop = [(x - 0.7 * math.sin(a), h, lz - 0.38 * math.cos(a)) for a in np.linspace(0, math.pi, 7)]
            for p, q in zip(hoop, hoop[1:]):
                mesh.beam(p, q, 0.05, 0.03, METAL, hot)
        mesh.box((x - 1.1, up - 0.05, z - 1.9), (x + 0.4, up, z + 1.9), METAL, GALVANIZED, 0)
        railing((x - 1.05, up, z - 1.9), (x - 1.05, up, z + 1.9), 1.3)
    # Drum with the cable that feeds it
    mesh.lathe((legs[1] + 0.4, 3.9, z), (1, 0, 0), [(0, 1.35), (0.05, 1.35), (0.05, 0.7), (0.4, 0.7), (0.4, 1.35), (0.45, 1.35)], METAL, (150, 154, 156), 24, exact=True)
    mesh.lathe((legs[1] + 0.45, 3.9, z), (1, 0, 0), [(0, 1.05), (0.34, 1.05)], METAL, BLACK, 20, False, exact=True)
    # Trolley: frame on wheels, winch, motors, and a house for the switches
    c = 69.0
    for sign in (-1, 1):
        mesh.box((c - 3.2, top + 0.45, z + sign * 2.6 - 0.25), (c + 3.2, top + 0.9, z + sign * 2.6 + 0.25), METAL, (70, 84, 96), 0)
        for dx in (-2.5, 2.5):
            mesh.lathe((c + dx, top + 0.45, z + sign * 2.6 - 0.12), (0, 0, 1), [(0, 0.3), (0.24, 0.3)], METAL, STEEL, 14, exact=True)
        railing((c - 3.2, top + 0.95, z + sign * 3.1), (c + 3.2, top + 0.95, z + sign * 3.1), 1.6)
    for dx in (-3.0, -0.2, 1.4, 3.0):
        mesh.box((c + dx - 0.2, top + 0.45, z - 2.6), (c + dx + 0.2, top + 0.88, z + 2.6), METAL, (70, 84, 96), 0)
    mesh.box((c - 3.2, top + 0.88, z - 3.1), (c + 3.2, top + 0.93, z + 3.1), METAL, GALVANIZED, 0)
    mesh.box((c - 3.0, top + 0.93, z - 2.3), (c - 0.5, top + 3.1, z + 2.3), CLADDING, (206, 208, 204), 0)
    mesh.box((c - 3.15, top + 3.1, z - 2.45), (c - 0.35, top + 3.22, z + 2.45), METAL, (120, 126, 130), 0)
    for sign in (-1, 1):
        house = Face(np.array((c - 3.0, top + 0.93, z - 2.3)), np.array((c - 0.5, top + 3.1, z + 2.3)), "+z" if sign > 0 else "-z")
        house.box(c - 2.7, top + 1.0, c - 1.9, top + 2.8, 0, 0.05, METAL, (92, 104, 112), 0)
        for k in range(6):
            house.box(c - 1.6, top + 1.7 + k * 0.17, c - 0.8, top + 1.78 + k * 0.17, 0, 0.06, METAL, DARK, 0)
        # Winch: grooved drum, gear box, motor, brake
        d = z + sign * 1.3
        mesh.lathe((c + 1.5, top + 1.75, d - 0.85), (0, 0, 1), [(0, 0.62), (0.08, 0.62), *((0.12 + k * 0.1, 0.46 + 0.04 * (k % 2)) for k in range(15)), (1.6, 0.62), (1.68, 0.62)], METAL, (146, 138, 124), 18, exact=True)
        mesh.box((c + 0.9, top + 0.93, d - sign * 1.0 - 0.14), (c + 2.1, top + 2.2, d - sign * 1.0 + 0.14), METAL, (76, 104, 92), 0)
        mesh.lathe((c + 2.45, top + 1.35, d - 0.5), (0, 0, 1), [(0, 0.3), (0.1, 0.34), (0.9, 0.34), (1.0, 0.26)], METAL, (74, 98, 112), 14, exact=True)
    # Cab of the driver, that looks down through its slanted front
    k0, k1 = np.array((c - 4.6, 14.2, z - 1.2)), np.array((c - 2.6, high - 0.35, z + 1.2))
    mesh.box((k0[0], k0[1], k0[2]), (k1[0], k0[1] + 0.18, k1[2]), METAL, DARK, 0)
    mesh.box((k0[0] - 0.15, k1[1] - 0.2, k0[2] - 0.1), (k1[0] + 0.1, k1[1], k1[2] + 0.1), METAL, (214, 212, 204), 0)
    mesh.box((k1[0] - 0.75, k0[1], k0[2]), (k1[0], k1[1] - 0.2, k1[2]), METAL, (214, 212, 204), 0)
    for sx in (k0[0] + 0.05, k1[0] - 0.8):
        for sz in (k0[2] + 0.05, k1[2] - 0.05):
            mesh.beam((sx, k0[1], sz), (sx, k1[1], sz), 0.1, 0.1, METAL, (190, 188, 180))
    mesh.box(k0 + (0.06, 0.18, 0.06), (k1[0] - 0.75, k1[1] - 0.2, k1[2] - 0.06), "window", (70, 80, 88), 0)
    for dx in (-4.3, -2.9):
        for sign in (-1, 1):
            mesh.beam((c + dx, k1[1], z + sign * 0.9), (c + dx, top + 0.6, z + sign * 0.9), 0.14, 0.14, METAL, (70, 84, 96))
    # Ropes, head block with its sheaves, and the spreader that takes hold of the corners of a container
    s = c + 1.5
    for dx in (-0.7, 0.7):
        for dz in (-1.7, -0.9, 0.9, 1.7):
            mesh.beam((s + dx * 0.7, 10.3, z + dz), (s + dx, top + 0.6, z + dz), 0.06, 0.06, METAL, DARK)
    mesh.box((s - 0.7, 9.85, z - 2.0), (s + 0.7, 10.15, z + 2.0), METAL, hot, 0)
    for dx in (-0.45, 0.45):
        for dz in (-1.3, 1.3):
            mesh.lathe((s + dx - 0.07, 10.3, z + dz), (1, 0, 0), [(0, 0.36), (0.03, 0.36), (0.07, 0.3), (0.11, 0.36), (0.14, 0.36)], METAL, DARK, 14, exact=True)
    mesh.box((s - 0.4, 9.45, z - 1.6), (s + 0.4, 9.85, z + 1.6), METAL, (190, 74, 44), 0)
    for dx in (-0.45, 0.45):
        mesh.box((s + dx - 0.13, 9.2, z - 3.0), (s + dx + 0.13, 9.5, z + 3.0), METAL, (190, 74, 44), 0)
    for dz in (-3.0, 3.0):
        mesh.box((s - 1.22, 9.15, z + dz - 0.15), (s + 1.22, 9.5, z + dz + 0.15), METAL, (190, 74, 44), 0)
        for dx in (-1.15, 1.15):
            mesh.box((s + dx - 0.09, 8.95, z + dz - 0.09), (s + dx + 0.09, 9.15, z + dz + 0.09), METAL, STEEL, 0)
            mesh.beam((s + dx, 9.3, z + dz), (s + dx * 1.35, 8.75, z + dz * 1.05), 0.2, 0.05, METAL, hot)


def terminal():
    """Containers and a gantry crane behind the tracks."""
    out.yard(60, -110, 130, 110, FLOOR, (206, 202, 194), -0.015, 8, seed=13)
    tints = ((164, 74, 54), (74, 108, 138), (106, 128, 92), (178, 132, 66), (150, 148, 140), (96, 62, 58), (62, 82, 104))
    for x in (64.5, 67.4, 74.0, 76.9):
        for z in np.arange(-64, 66, 6.5):
            for level in range(int(random.integers(1, 4))):
                if random.random() < 0.9:
                    with out.placed(x, z, 90 + random.uniform(-0.6, 0.6), level * 2.6):
                        far_container(shade(tints[int(random.integers(0, 7))], random.uniform(0.85, 1.08)))
    for z, tint in ((-24, (196, 148, 48)), (36, (66, 104, 146))):
        gantry_crane(z, tint)
    for z in (-76, 78):
        out.works_hall(62, z - 16, 118, z + 16, 9, CLADDING, (176, 188, 194), "-x" + ("+z" if z < 0 else "-z"), 7.0, "flat", 0.06, 0.02, (1, 3))


def water_tower(x, z):
    """Brick shaft with a round steel tank and a pointed roof."""
    mesh.lathe((x, 0, z), (0, 1, 0), [(0, 3.4), (1.2, 3.4), (1.25, 3.1), (17, 2.6), (17.1, 3.0), (17.8, 3.1)], BRICK, RED_BRICK, 32)
    mesh.lathe((x, 17.8, z), (0, 1, 0), [(0, 3.1), (1.6, 4.5), (1.8, 4.6), (7.0, 4.6), (7.1, 4.9), (7.3, 4.9), (9.6, 1.0), (9.7, 0.6), (11.0, 0.5), (11.6, 0.05)], METAL, (128, 140, 140), 36)
    for h in (19.7, 21.6, 23.4):
        mesh.lathe((x, h, z), (0, 1, 0), [(0, 4.64), (0.14, 4.64)], METAL, (100, 110, 110), 36, False)
    for k in range(8):
        t = k * math.pi / 4 + 0.2
        for h in (4.5, 10.5):
            r = 3.1 - (h - 1.2) * 0.031
            p = np.array((x + math.cos(t) * (r - 0.02), h, z + math.sin(t) * (r - 0.02)))
            way = np.array((math.cos(t), 0, math.sin(t)))
            side = np.array((-way[2], 0, way[0]))
            for w, tint, o in ((0.5, SLAB, 0.05), (0.38, (52, 60, 66), 0.07)):
                mesh.add("window" if o > 0.06 else CONCRETE, [p + way * o - side * w - (0, w * 0.2, 0), p + way * o + side * w - (0, w * 0.2, 0), p + way * o + side * w + (0, 1.7 + w * 0.2, 0), p + way * o - side * w + (0, 1.7 + w * 0.2, 0)], [way] * 4, [[2, 1, 0], [3, 2, 0]], tint)


def houses(rows, tints):
    """Brick houses of the workers with steep roofs."""
    from borgo_parts import far_home
    rng = own_numbers(5, 5, 5)
    for i, (x, z, w, d, h) in enumerate(rows):
        far_home(x, z, w, d, 0, h, tints[i % len(tints)], ((92, 74, 60), (74, 96, 84), (96, 104, 112))[i % 3], rng, street=True)


def surroundings():
    mesh.group = "far"
    out.seam(WIDE, DEEP)
    fences()
    railway()
    terminal()
    # North: road, forwarding halls, water tower
    out.yard(-80, -60, 38, -32, ASPHALT, (230, 228, 224), -0.012, 5, seed=14)
    for x in np.arange(-76, 36, 5.0):
        line((x, -40.6), (x + 2.4, -40.6), 0.16, y=-0.01)
    out.works_hall(-62, -76, -8, -52, 8.5, BRICK, RED_BRICK, "+z+x", 5.4, "saw", 0.12, 0.04, (2, 5, 8))
    out.works_hall(-2, -84, 34, -58, 7, CLADDING, (190, 186, 172), "+z-x+x", 6, "gable", 0.05, 0.02, (0, 2, 4))
    water_tower(27, -47)
    with out.placed(-14.5, -46.5, 4):
        out.lorry((68, 98, 138))
    with out.placed(-34, -36.5, 183):
        out.lorry((172, 62, 48))
    for x, z, yaw, tint in ((12.4, -47.4, 90, (70, 88, 108)), (15.4, -47.2, 92, (190, 190, 186)), (18.4, -47.6, 89, (134, 58, 50))):
        with out.placed(x, z, yaw):
            out.car(tint)
    # South: depot of the tracks, street and sheds
    out.yard(-80, 32, 26, 62, ASPHALT, (228, 226, 222), -0.012, 5, seed=15)
    out.works_hall(-58, 52, -14, 74, 8, BRICK, RED_BRICK, "-z+x", 5.5, "saw", 0.15, 0.05, (1, 4, 6))
    out.works_hall(-8, 56, 22, 78, 6.5, BRICK, shade(RED_BRICK, 0.92), "-z-x+x", 5, "gable", 0.15, 0.05, (0, 3, 5))
    with out.placed(2, 44, 178):
        out.lorry((206, 158, 60))
    for x, z, yaw, y, tint in ((-9, 38.4, 2, 0, (164, 74, 54)), (-9.2, 38.4, 0, 2.6, (150, 148, 140)), (-16, 38.6, -1, 0, (74, 108, 138)), (18, 37.4, 90, 0, (106, 128, 92)), (21.4, 37.8, 91, 0, (178, 132, 66))):
        with out.placed(x, z, yaw, y):
            out.container(tint)
    # West: street with houses of the workers
    out.yard(-60, -60, -38, 62, SETTS, (200, 194, 186), -0.012, 5, seed=16)
    for z in np.arange(-58, 58, 9.6):
        mesh.box((-52.4, -0.02, z), (-52.0, 0.12, z + 9.6), CONCRETE, SLAB, 0)
    houses([(-66 + (i % 3) * 0.4, -56 + i * 11.4, 11, 10.6, 6.4 + (i * 7 % 3) * 0.7) for i in range(10)], (RED_BRICK, (226, 208, 176), shade(RED_BRICK, 0.9), (206, 196, 178)))
    for z, yaw, tint in ((-24, 90, (70, 88, 108)), (-12.4, 91, (134, 58, 50)), (13.6, 268, (196, 198, 194)), (26, 90, (96, 110, 98))):
        with out.placed(-50.6, z, yaw):
            out.car(tint, van=z == 13.6)
    for x, z, yaw in ((-41, -26, 180), (-41, 1, 180), (-41, 27, 180), (-24, -35, 90), (12, -35, 90), (-4, 35, -90), (24.5, 35, -90)):
        with out.placed(x, z, yaw):
            out.lamp_post(8.0, 1.8)
    out.pole_line([(-46, -58), (-46, -24), (-46, 8), (-46, 40), (-46, 72)])
    for x, z in ((-78, -20), (-80, 24), (-70, 66), (30, -88), (-34, -84), (6, 86), (22, 48), (20.5, 53)):
        tree(x, z, 0, random.uniform(7, 10.5), random.uniform(2.6, 3.8), (random.uniform(126, 150), random.uniform(146, 166), random.uniform(80, 100)), 0.24, 130, size=1.5, kind="broad")
    out.wild([(-40.2, 24.6, 1.2), (-40.0, -28.4, 1.4), (39.4, -26, 0.9), (39.3, 9, 0.8), (39.5, 24, 1.0), (33.0, 35, 1.1), (24.6, 36, 1.3), (-30, 34.4, 1.0), (-20, -34.2, 1.2), (30, -34, 1.5), (22, -34.4, 1.0), (45, 2, 0.8)], 5)
    town()
    mesh.group = "map"


def far_flats(x0, z0, x1, z1, floors, tint, sides):
    """Block of flats far away, whose windows are only pictures of light and dark."""
    high = floors * 2.8 + 0.9
    low, top = np.array((x0, 0.0, z0)), np.array((x1, high, z1))
    mesh.box(low, top, PLASTER, tint, 0, 8, ("-y",))
    mesh.box((x0 - 0.3, high, z0 - 0.3), (x1 + 0.3, high + 0.5, z1 + 0.3), CONCRETE, shade(tint, 0.85), 0)
    for number in range(0, len(sides), 2):
        face = Face(low, top, sides[number:number + 2])
        count = round((face.end - face.start) / 3.3)
        for level in range(floors):
            y = 1.7 + level * 2.8
            face.flat(face.start, y - 0.95, face.end, y - 0.8, 0.03, CONCRETE, shade(tint, 0.78))
            for i in range(count):
                a = face.start + (face.end - face.start) * (i + 0.5) / count
                face.picture(str(random.choice(("flat", "flat_open", "flat_curtains", "flat_curtains"))), a, y, 1.6, 1.4, shade((255, 255, 255), random.uniform(0.8, 1.05)), 0.03, random.random() < 0.5)
                if i % 3 == 1 and level:
                    face.box(a - 1.5, y - 0.95, a + 1.5, y + 0.15, 0, 1.0, CONCRETE, shade((172, 184, 186), random.uniform(0.85, 1.05)), 0)


def town():
    grit, soil, grass, scrub = (128, 122, 112), (136, 122, 98), (124, 130, 84), (84, 98, 60)

    def height(x, z, r):
        flat = np.clip((np.abs(x - 45) - 18) / 20, 0, 1)
        return -0.1 + flat * (0.5 * fractal(x, z, 26, 71, 3) * np.clip((r - 105) / 40, 0, 1) + np.clip((r - 190) / 260, 0, 1) ** 1.4 * (24 + 26 * fractal(x, z, 130, 72, 5)) + canopy(x, z, 73) * np.clip((r - 170) / 60, 0, 1))

    def color(x, z, y, slope):
        far = np.hypot(x, z)
        base = mix(grit, soil, np.clip(0.4 + 0.9 * fractal(x, z, 30, 74, 4), 0, 1))
        base = mix(base, grass, np.clip((far - 75) / 50 + 1.4 * fractal(x, z, 34, 75, 4), 0, 0.95))
        base = mix(base, scrub, np.clip(1.8 * fractal(x, z, 55, 76, 4) + (far - 200) / 200, 0, 0.85) * np.clip((far - 90) / 50, 0, 1))
        return countryside(base, x, z, 150, 77) * (1 + 0.09 * fractal(x, z, 5, 78, 3))[..., None]

    landscape((WIDE - 1, DEEP - 1), 480, height, color, 150, 40, 1.6)
    rng = np.random.default_rng(79)
    for x0, z0, x1, z1, floors, sides in ((-112, -70, -96, -34, 5, "+x+z"), (-116, -14, -100, 26, 6, "+x-z"), (-70, -122, -34, -108, 5, "+z+x"), (-20, -128, 16, -114, 7, "+z"), (-96, 88, -60, 102, 5, "-z+x")):
        far_flats(x0, z0, x1, z1, floors, (214, 206, 190), sides)
    for x, z, high in ((-90, -100, 48), (104, -96, 62)):
        mesh.lathe((x, 0, z), (0, 1, 0), [(0, 3.0), (high * 0.5, 2.3), (high, 1.7), (high, 2.0), (high + 0.8, 2.0)], BRICK, RED_BRICK, 24)
    places = []
    for _ in range(5000):
        if len(places) >= 90:
            break
        turn, far = rng.uniform(0, 2 * math.pi), rng.uniform(125, 270)
        x, z = np.array([math.cos(turn) * far]), np.array([math.sin(turn) * far])
        if fractal(x, z, 55, 76, 4)[0] > 0.05 and abs(x[0] - 45) > 26 and not (55 < x[0] < 135 and abs(z[0]) < 112):
            places.append((x[0], height(x, z, np.array([far]))[0], z[0], rng.uniform(6, 11)))
    far_trees(places, [(90, 104, 60), (106, 114, 68), (78, 92, 54)], rng, 0.25)


def ground_marks(plan):
    """Lines, oil, puddles and tracks of tyres."""
    for x0, z0, x1, z1 in ((-14.4, -18.6, -14.4, 12), (3.0, 16, 3.0, 20)):
        line((x0, z0), (x1, z1), 0.12, kit.MARK_WHITE)
    kit.hazard_ground((19.3, -4.4), (19.3, 1.0), 0.26)
    for x, z, size, yaw in ((-8.4, 9.6, 3.0, 20), (4.0, 1.4, 2.6, 70), (-22, 24.6, 3.4, 10), (22, -29, 3.2, 40), (-10, -30, 2.8, 0), (-24, 1, 2.2, 90), (20.3, 24.4, 1.9, 0), (9.6, -16.6, 2.4, 30)):
        ground("puddle", x, z, size, size * 0.8, yaw)
    for x, z, yaw in ((-10.6, 17.6, 88), (5.4, 18.4, 92), (-11.4, -17.4, 94), (7.2, -17.6, 86), (-6, 27.6, 4), (4, -29.4, 3), (-29, 1.2, 0), (20.3, 8, 90)):
        ground("tyres", x, z, 6.4, 1.8, yaw)
    for x, z, size in ((-26, 5.6, 1.4), (-19, 6.6, 1.2), (-18.4, -4.6, 1.6), (-29, -18, 1.5), (14.4, 4, 1.8), (-3, 21.9, 1.4), (30, 4.6, 1.8), (36, -4, 1.6), (29.6, 25, 1.8), (36, 20, 1.6)):
        ground("oil", x, z, size, size, random.uniform(0, 360))
    for x, z in ((-1, 12), (8.6, -8), (-12.8, 9), (-24, 28), (22, -26), (15.6, 3.8)):
        ground("manhole", x, z, 0.8, 0.8, 0)
    for x, z, size in ((-6, 23, 3), (18, 29.6, 2.6), (-28, 23, 2.8), (6, -23, 2.6), (-24, -28.6, 3), (26, -30, 2.8)):
        ground("crack", x, z, size, size, random.uniform(0, 360))


def weather(plan):
    time = Weather(plan.boxes, plan.size)
    time.edges(lambda kind: (206, 128, 98) if kind == BRICK else (206, 196, 180), (BRICK, PLASTER), 0.45)
    time.dirt((232, 226, 216), 0.7, 0.75, 0.5, wall=0.4)
    time.weeds(0.12, (134, 148, 82), 0.2)
    time.scatter("litter", 16, (1.0, 1.8), alpha=0.9)
    time.scatter("damp", 14, (1.4, 2.8), alpha=0.6)
    time.scatter("repair", 7, (1.4, 2.2), (206, 202, 194), 0.8, where=lambda x, z, y: x < 19 and abs(z) > 21)
    time.scatter("blotch", 22, (1.4, 3.0), (92, 88, 82), 0.35)
    harm = edges.Damage(time)
    size = plan.size
    faces = [face for low, high, kind in plan.boxes if kind == BRICK and high[1] - low[1] > 1.3 and max(high[0] - low[0], high[2] - low[2]) > 1.1 and low[1] < 0.6
             for face in around(low, high) if face.end - face.start > 1.1 and abs(face.plane) < size[face.axis // 2] - 0.2]
    harm.walls(faces, ("loss_3",), 0.12, (0.7, 1.4), 0.8, (0.8, 4.6), (216, 186, 164), (1.0, 1.0), 0.0185, "wear")
    harm.walls(faces, ("streak_1", "streak_2"), 0.16, (0.4, 0.9), (1.2, 2.0), (1.8, 4.6), (196, 186, 170), (0.3, 0.6), 0.0175, "wear")
    harm.walls(faces, ("bullet", "chip"), 0.24, (0.13, 0.25), 1.0, (0.6, 2.6), (232, 206, 186), out=0.019)
    harm.walls(faces, "burst", 0.05, (0.8, 1.3), 0.5, (0.8, 2.4), (232, 206, 186), out=0.0188)
    harm.walls(faces, ("wet_run", "rust_run"), 0.12, (0.4, 0.7), 2.4, (2.2, 4.4), out=0.018)
    harm.ground("rubbish", 14, (0.8, 1.3))
    harm.ground("gravel", 12, (0.8, 1.5), (206, 204, 198), 0.8, where=lambda x, z, y: x < 19)
    rng = own_numbers(4, 9, 2)
    for face, a, b, y, box in time.feet(2.0, 0.9):
        p = face.point((a + b) / 2, y, 0.45)
        if box[2] == "round" or abs(p[0]) > 37.3 or abs(p[2]) > 31.3 or rng.random() < 0.12:
            continue
        plan.decor(p[0], y, p[2], 0, "pallet", "barrel", "crate_small", "canister")


def dress(plan):
    ground_marks(plan)
    plan.joints()
    weather(plan)
    surroundings()
    edges.drop_unseen(plan)
    # One material less for the graphics card
    for piece in mesh.pieces:
        if piece["material"] == out.WIRE:
            piece["material"] = "cloth"
        elif piece["material"] == PLASTER:
            # Smooth plaster, because the paint of the other one comes off in patches
            piece["material"] = STUCCO
