"""Builds the map "Freibad": a small public open-air pool of the sixties, somewhere at the edge of a town.

Usage: python freibad.py <mods/base> [rays] [--plan picture.png]
Layout: an L-shaped basin (swimming lanes and a shallow bay) between four different sides: the long changing block with its
walk-through cubicles in the west, concrete seat steps in the north, the pump house and the diving platform in the east,
the lawn with hedges, a paddling pool and the kiosk in the south.
"""
import math
import sys

import numpy as np

import map_edges as edges
import map_kit as kit
import scars
from map_kit import Face, METAL, CONCRETE, WOOD, around, ground, line, mesh, random, shade
from map_finish import canopy, countryside, Weather, fractal, landscape, mix, tuft
from map_plan import Plan
from map_scenery import (GRASS, SLABS, ROOF, SAND, STUCCO, TILES, bench, gabled, hedge, parasol, tree, water)

AQUA, NAVY, SUNNY, MINT, WHITE_PAINT = (150, 205, 222), (58, 92, 142), (240, 196, 84), (166, 208, 190), (246, 244, 236)
SLAB, WARM = (250, 247, 240), (244, 236, 222)
plan = Plan("freibad", 25, 19, 11)


def land():
    pool = (TILES, AQUA)
    plan.ground([
        (-25, -19, 25, 19, 0, GRASS, (236, 240, 220)),
        (-25, -19, -13, 11, 0, SLABS, SLAB), (-13, -10.6, 15, 8.4, 0, SLABS, SLAB), (15, -8, 25, -5.6, 0, SLABS, SLAB), (15, -18.7, 24, -8, 0, CONCRETE, (240, 236, 228)), (3.4, 8.4, 20, 16.4, 0, SLABS, WARM),
        (16.4, -4.6, 24.6, 4.6, -0.2, SAND, (255, 246, 228), (WOOD, (190, 160, 130))),
        (-9, -6, 9, 2, -1.2, *pool, pool), (-9, 2, -1, 7, -0.6, *pool, pool),
        (-12.6, 10.6, -5.4, 16, -0.4, TILES, (166, 214, 226), pool),
    ])
    white = (244, 246, 244)
    plan.stairs(-9, -6, -6.6, -2, -1.2, 0, "-x", TILES, white, NAVY)
    plan.stairs(0, -6, 5, -3.6, -1.2, 0, "-z", TILES, white, NAVY)
    plan.stairs(6.6, -2, 9, 2, -1.2, 0, "+x", TILES, white, NAVY)
    plan.stairs(1, -0.4, 5, 2, -1.2, 0, "+z", TILES, white, NAVY)
    plan.stairs(-9, 0.8, -1, 2, -1.2, -0.6, "+z", TILES, white, NAVY)
    plan.stairs(-9, 5.8, -1, 7, -0.6, 0, "+z", TILES, white, NAVY)
    plan.stairs(-12.6, 14.8, -5.4, 16, -0.4, 0, "+z", TILES, white, NAVY)
    plan.stairs(-12.6, 10.6, -5.4, 11.4, -0.4, 0, "-z", TILES, white, NAVY)
    water(-9, -6, 9, 2, -0.16)
    water(-9, 2, -1, 7, -0.16)
    water(-12.6, 10.6, -5.4, 16, -0.14)
    # Rim of the basins: light stones, a dark line and a gutter
    for x0, z0, x1, z1 in ((-9.4, -6.4, 9.4, -6), (9, -6, 9.4, 2.4), (-1, 2, 9, 2.4), (-1, 2.4, -0.6, 7.4), (-9.4, 7, -1, 7.4), (-9.4, -6, -9, 7),
                           (-12.9, 10.3, -5.1, 10.6), (-12.9, 16, -5.1, 16.3), (-12.9, 10.6, -12.6, 16), (-5.4, 10.6, -5.1, 16)):
        mesh.box((x0, -0.03, z0), (x1, 0.012, z1), TILES, WHITE_PAINT, 0.005, 1.2, ("-y",))
    # Lanes on the bottom and their numbers at the edge
    for i, z in enumerate((-4.6, -3.0, -1.4)):
        for a, b in ((-6.2, -0.4), (-0.4, 6.2)):
            line((a, z), (b, z), 0.22, (30, 56, 104), -1.2, 0.95)
        ground(str(i + 1), 9.75, z, 0.45, 0.8, 90, tint=(40, 70, 120), alpha=0.9, sheet="markings")
    for x, z, name in ((-9.8, -4, "1"), (2.4, -6.9, "1"), (-4, 7.9, "2")):
        ground(name, x, z, 0.4, 0.7, 0, tint=(40, 70, 120), alpha=0.8, sheet="markings")
    for x, z, size in ((-11, -8, 3), (10.8, 3.4, 2.6), (1.6, 5.4, 3), (6, 9.6, 3.4), (17, -7, 2.5), (-11.4, 2, 2.4), (-19, 9.6, 3)):
        ground("grime", x, z, size, size, random.uniform(0, 360), alpha=0.6)
    for x, z, size in ((-10.6, -1.5, 1.6), (0.6, 3.6, 2.0), (10.6, -0.6, 1.5), (3, -7.6, 1.7), (-7, 8.2, 1.4)):
        ground("puddle", x, z, size, size * 0.8, random.uniform(0, 360), alpha=0.75)
    for x, z in ((-11.8, -5), (-11.8, 4.2), (11.4, 5.6), (2.2, 7.4)):
        ground("drain", x, z, 0.8, 0.4, 0, tint=(215, 212, 206))
    # Path through the grass
    for i, (x, z) in enumerate(((-3.6, 9.2), (-3.2, 10.6), (-2.9, 12.0), (-2.8, 13.4), (-2.2, 14.8), (-1.0, 16.0), (0.6, 16.6), (2.2, 16.6))):
        mesh.box((x - 0.42, -0.02, z - 0.42), (x + 0.42, 0.018, z + 0.42), SLABS, shade(SLAB, random.uniform(0.9, 1)), 0.01, None, ("-y",))


def fence():
    """The border: a wall that has seen better days, wire mesh, hedges and boards. One looks over most of it."""
    wall = (238, 226, 200)
    # What one looks through or over stands right behind the invisible border, so that it alone stops everybody there.
    plan.hidden((-11.2, 0, -19), (8.2, 2.6, -18.7), "round")
    plan.solid((-25, 0, -10.4), (-24.7, 2.6, 8.3), STUCCO, wall)
    # Back wall of the pump house
    plan.solid((15, 0, -19), (25, 2.6, -18.7), STUCCO, wall)
    mesh.box((15, 2.6, -19.05), (25.05, 2.7, -18.65), CONCRETE, (232, 228, 220), 0.02, 1.5)
    mesh.box((-25.05, 2.6, -10.45), (-24.65, 2.7, 8.35), CONCRETE, (232, 228, 220), 0.02, 1.5)
    # North west: wire mesh towards the street
    edges.wire_fence((-25.14, -19.14), (-11.3, -19.14), 1.75, torn=(3,), plinth=0.22)
    edges.wire_fence((-25.14, -10.45), (-25.14, -19.14), 1.75, plinth=0.22)
    # North east: here the wall has come down
    edges.ragged_wall((8.25, -19.15), (15, -19.15), ((0, 2.6), (0.17, 2.6), (0.2, 2.0), (0.27, 1.75), (0.31, 0.95), (0.42, 0.7), (0.6, 0.62), (0.68, 1.0), (0.72, 1.7), (0.8, 1.95), (0.84, 2.6), (1, 2.6)), 0.26, STUCCO, wall, (255, 236, 222), seed=12, inside=kit.BRICK)
    edges.rails((9.6, -19.36), (13.9, -19.36), 1.05, tint=(222, 120, 84), levels=(0.55, 0.94), radius=0.03, post=2.1, material=METAL)
    entrance()
    # South west: wire mesh in front of the car park, a low hedge around the corner
    edges.wire_fence((-25.14, 18.4), (-25.14, 11.6), 1.75, torn=(1,))
    for x0, z0, x1, z1, height in ((-25, 18.3, -13.5, 19, 1.15), (-13.5, 18.3, -2.5, 19, 2.7), (9.4, 18.3, 18.6, 19, 2.7), (24.3, 5.4, 25, 11.8, 1.15)):
        plan.hidden((x0, 0, z0), (x1, height, z1), GRASS)
        hedge(plan, x0, z0, x1, z1, height, collide=False, sides="-z+y-x+x" if z0 > 18 else "-x+y-z+z")
    # South: a low fence that somebody painted white long ago, and wire mesh in the corner
    edges.picket_fence((9.35, 19.05), (-2.45, 19.05), 1.05, paint=(255, 253, 246), tint=(196, 170, 140), wood=kit.BOARDS)
    edges.wire_fence((25.1, 19.1), (18.65, 19.1), 1.75)
    edges.wire_fence((25.1, 11.85), (25.1, 19.1), 1.75, torn=(1,))
    # East: high boards behind the platform, what is left of them behind the sand
    plan.hidden((24.7, -0.2, -8), (25, 2.7, -3.8), WOOD)
    for i in range(round(4.2 / 0.18)):
        z = -8 + i * 0.18
        mesh.box((24.74, 0.02, z + 0.006), (24.8, 2.62 + 0.05 * (i % 2) - (0.5 if i in (13, 20) else 0), z + 0.174), kit.BOARDS, shade((206, 176, 140), random.uniform(0.7, 1.05)), 0)
    mesh.box((24.79, -0.2, -8), (24.98, 2.66, -3.8), WOOD, (120, 96, 74), 0, 1.5)
    mesh.box((24.71, 2.66, -8), (24.99, 2.71, -3.8), WOOD, (170, 140, 110), 0.01, 2)
    for y in (0.5, 2.0):
        mesh.box((24.69, y, -8), (24.75, y + 0.1, -3.8), WOOD, (150, 118, 88), 0, 2)
    mesh.box((24.7, -0.2, -4.7), (24.98, 0.05, 5.4), CONCRETE, (206, 202, 192), 0.01, 2)
    edges.picket_fence((25.08, -3.75), (25.08, 5.35), 1.2, tint=(214, 204, 190), missing=0.14, broken=0.2, board=0.14, gap=0.05, wood=kit.BOARDS)


def entrance():
    """The way in from the car park: turnstile, bars and a gate for prams that is locked with a chain."""
    paint, steel = (86, 158, 170), (196, 200, 200)
    x = -25.15
    for z in (8.55, 9.5, 10.5, 11.55):
        mesh.box((x - 0.09, 0, z - 0.09), (x + 0.09, 1.2, z + 0.09), CONCRETE, (228, 222, 210), 0.015)
        mesh.box((x - 0.11, 1.2, z - 0.11), (x + 0.11, 1.26, z + 0.11), CONCRETE, (206, 202, 192), 0.01)
    # Turnstile with three arms
    mesh.lathe((x, 0, 10.0), (0, 1, 0), [(0, 0.1), (0.04, 0.1), (0.05, 0.05), (1.02, 0.05), (1.03, 0.09), (1.12, 0.09), (1.15, 0.03)], METAL, paint, 12)
    for i in range(3):
        t = 0.55 + i * math.pi * 2 / 3
        # The arms stay behind the invisible border.
        end = np.array((float(np.clip(math.cos(t) * 0.42, -0.42, 0.11)), 0.0, math.sin(t) * 0.42))
        for y in (0.62, 0.96):
            mesh.rod((x, y, 10.0), np.array((x, y, 10.0)) + end, 0.017, METAL, steel, 7)
    for z0, z1, broken in ((8.64, 9.41, False), (10.59, 11.46, True)):
        for y in (0.3, 0.65, 1.0):
            mesh.rod((x, y, z0), (x, y - (0.12 if broken and y > 0.9 else 0), z1), 0.02, METAL, paint, 7)
    edges.chain((x + 0.05, 0.86, 10.6), (x + 0.07, 0.84, 11.45), 0.16)
    # Sign on the wall beside it
    board = Face(np.array((-25, 0, -10.4)), np.array((-24.7, 2.6, 8.3)), "+x")
    board.box(7.1, 1.35, 7.9, 2.15, -0.01, 0.03, METAL, (238, 236, 226), 0.006)
    board.decal("no_fire", 7.3, 1.95, 0.3, 0.3, out=0.036)
    board.decal("warning", 7.7, 1.95, 0.3, 0.3, out=0.036)
    board.decal("rust_run", 7.5, 1.55, 0.7, 0.4, alpha=0.8, out=0.035, sheet="scars")


def roof_plate(x0, z0, x1, z1, y, tint=(255, 254, 248), edge=SUNNY, thick=0.22, hole=None):
    """Flat roof of the sixties: a thin plate with a colored edge. hole: (x0, z0, x1, z1) that is open to the sky."""
    a, b, c, d = hole or (x1, z1, x1, z1)
    for p, q, r, s in ((x0, z0, a, z1), (c, z0, x1, z1), (a, z0, c, b), (a, d, c, z1)) if hole else ((x0, z0, x1, z1),):
        plan.solid((p, y, q), (r, y + thick, s), CONCRETE, tint, 0, 1.1)
    if hole:
        # Thin bars across the opening
        for z in np.arange(b + 1.5, d - 0.5, 1.5):
            plan.solid((a, y + 0.06, z - 0.05), (c, y + 0.16, z + 0.05), METAL, (246, 244, 236), 0)
    for face in around(np.array((x0, y, z0)), np.array((x1, y + thick, z1))):
        face.box(face.start - 0.01, y + 0.03, face.end + 0.01, y + thick + 0.03, -0.02, 0.03, METAL, edge, 0.008, 2)


def changing_block():
    """Two corridors with cubicles in between that have a door on both sides, and showers on the outside."""
    x0, x1, z0, z1 = -23.6, -14.6, -10, 8
    height, paint = 2.7, (250, 246, 232)
    plan.wall(x0, z0, x0 + 0.2, z1, 0, height, STUCCO, paint, [(-7.6, -6.4, 1.7, 2.3), (-3.6, -2.4, 1.7, 2.3), (0.4, 1.6, 1.7, 2.3), (4.4, 5.6, 1.7, 2.3)])
    plan.wall(x1 - 0.2, z0, x1, z1, 0, height, STUCCO, paint, [(-8, -6, 0, 2.2), (-2, 0, 0, 2.2), (5, 7, 0, 2.2)])
    ends = [(-22.6, -21, 0, 2.2), (-17.6, -16, 0, 2.2)]
    plan.wall(x0 + 0.2, z0, x1 - 0.2, z0 + 0.2, 0, height, STUCCO, paint, ends)
    plan.wall(x0 + 0.2, z1 - 0.2, x1 - 0.2, z1, 0, height, STUCCO, paint, ends)
    roof_plate(x0 - 0.3, z0 - 0.5, x1 + 1.9, z1 + 0.5, height, hole=(-22, -9, -16.4, 7))
    # Cubicles: every one can be entered from the shoe side, most of them also lead to the pool side.
    a, b, count = -20.4, -18.4, 11
    pitch = (z1 - z0 - 0.8) / count
    colors = [(226, 96, 72), (240, 190, 70), (86, 158, 170), (120, 172, 116)]
    for i in range(count + 1):
        z = z0 + 0.4 + i * pitch
        plan.solid((a, 0, z - 0.04), (b, 2.1, z + 0.04), METAL, (232, 230, 220), 0.006)
        for x in (a, b):
            mesh.box((x - 0.035, 0, z - 0.05), (x + 0.035, 2.14, z + 0.05), METAL, (150, 156, 158), 0)
    for i in range(count):
        low, high = z0 + 0.44 + i * pitch, z0 + 0.36 + (i + 1) * pitch
        tint = colors[i % 4]
        closed = {2: b, 5: a, 8: b, 9: a}.get(i)
        if closed is not None:
            plan.solid((closed - 0.03, 0.12, low), (closed + 0.03, 2.0, high), METAL, tint, 0.008)
        # Open doors lie flat against the partition
        for x, s in ((a, 1), (b, -1)):
            if closed != x:
                mesh.box((x + s * 0.02, 0.14, high - 0.045), (x + s * 0.85, 1.98, high - 0.004), METAL, tint, 0)
                mesh.box((x + s * 0.72, 1.0, high - 0.07), (x + s * 0.78, 1.12, high - 0.045), METAL, (190, 194, 196), 0)
        if i in (2, 5, 8, 9):
            x = a + 1.55 if closed == b else a + 0.45
            plan.solid((x - 0.2, 0.36, low + 0.02), (x + 0.2, 0.42, high - 0.02), WOOD, (214, 184, 148), 0.008)
    for x in (a, b):
        plan.solid((x - 0.03, 2.1, z0 + 0.4), (x + 0.03, 2.16, z1 - 0.4), METAL, (150, 156, 158), 0)
    # Lockers along the outer wall
    for start, end in ((-9.0, -5.4), (-1.6, 2.6)):
        plan.hidden((x0 + 0.2, 0, start), (x0 + 0.62, 1.55, end), METAL)
        n = round((end - start) / 0.4)
        for i in range(n):
            z = start + (end - start) * i / n
            for k in range(2):
                mesh.box((x0 + 0.2, 0.05 + k * 0.75, z + 0.004), (x0 + 0.61, 0.79 + k * 0.75, z + (end - start) / n - 0.004), METAL, shade(MINT, random.uniform(0.93, 1.0)), 0.006)
                mesh.box((x0 + 0.61, 0.4 + k * 0.75, z + 0.06), (x0 + 0.63, 0.46 + k * 0.75, z + 0.1), METAL, (120, 124, 126), 0)
        mesh.box((x0 + 0.2, 0, start), (x0 + 0.58, 0.06, end), CONCRETE, (200, 196, 188), 0)
        mesh.box((x0 + 0.2, 1.54, start), (x0 + 0.62, 1.555, end), METAL, shade(MINT, 0.9), 0)
    # Washing place at the southern end of the barefoot corridor, a mirror over it
    plan.solid((-17.2, 0.72, 2.2), (-15.2 + 0.4, 0.86, 4.2), TILES, WHITE_PAINT, 0.02)
    plan.solid((-15.4, 0, 2.3), (-14.8, 0.72, 4.1), TILES, (214, 226, 226), 0.01)
    plan.solid((-17.1, 0, 2.3), (-16.9, 0.72, 4.1), TILES, (214, 226, 226), 0.01)
    inner = Face(np.array((x1 - 0.2, 0, z0)), np.array((x1 - 0.2, height, z1)), "-x")
    # Tiles up to the height of the hands, inside and on the pool side
    outside = Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "+x")
    for face, out in ((outside, 0.012), (inner, 0.012)):
        for p, q in ((z0 + 0.02, -8), (-6, -2), (0, 5), (7, z1 - 0.02)):
            face.box(p, 0, q, 1.45, -0.02, out, TILES, (186, 220, 228), 0, 1.0)
            face.box(p, 1.45, q, 1.51, -0.02, out + 0.012, TILES, NAVY, 0, 2)
    # Showers under the roof on the pool side. None where the wall can be blown up, their heads would hang in the air.
    for z in (-5.4, -4.4, 3.0, 4.0):
        outside.tube([(z, 1.15, 0.05), (z, 2.32, 0.05), (z, 2.4, 0.09)], 0.016, (206, 210, 212), sides=6)
        mesh.lathe(outside.point(z, 2.38, 0.09), (0, -1, 0), [(0, 0.02), (0.05, 0.05), (0.07, 0.05)], METAL, (206, 210, 212), 10)
        outside.box(z - 0.045, 1.12, z + 0.045, 1.2, 0, 0.07, METAL, (206, 210, 212), 0)
        place = outside.point(z, 0, 0.55)
        ground("drain", place[0], place[2], 0.36, 0.18, 0, tint=(225, 224, 220))
    for z in (-9.6, -2.6, 0.6, 7.6):
        plan.solid((-12.98, 0, z - 0.09), (-12.8, height, z + 0.09), METAL, WHITE_PAINT, 0.01)
    for z, digit in ((-7, "1"), (-1, "2"), (6, "3")):
        outside.decal(digit, z, 2.45, 0.24, 0.42, (40, 70, 120), 0.95, 0.012, sheet="markings")
    outside.decal("no_entry", -8.6, 1.95, 0.34, 0.34, out=0.012)
    outside.decal("exit", 7.5, 1.95, 0.34, 0.34, out=0.012)
    outside.decal("warning", 2.5, 1.95, 0.34, 0.34, out=0.012)
    for z in (-7, -2, 3):
        for x in (-22.6, -15.6):
            mesh.box((x - 0.06, height - 0.07, z - 0.6), (x + 0.06, height, z + 0.6), METAL, (220, 220, 214), 0)
            mesh.box((x - 0.045, height - 0.09, z - 0.56), (x + 0.045, height - 0.065, z + 0.56), "lamp")
    west = Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "-x")
    west.dirt(z0, z1, 0, 0.5, 0.7)
    for x in (-18.8, -23.0, -20.6):
        Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "+z").decal("leak_1", x, 1.9, 0.8, 1.5, alpha=0.5)


def seat_steps():
    """Seat steps of concrete with wooden planks. Three flights of stairs lead up to the walkway in front of the wall."""
    x0, x1, front, depth, rows = -11, 8, -10.6, 1.3, 4
    aisles = [(-11, -9.4), (-2.4, -0.8), (6.4, 8)]
    blocks = [(-9.4, -2.4), (-0.8, 6.4)]
    for p, q in aisles:
        plan.stairs(p, front - depth * rows, q, front, 0, 1.6, "-z", CONCRETE, (232, 226, 216), SUNNY)
    for p, q in blocks:
        for i in range(rows):
            z = front - depth * i
            plan.hidden((p, 0, front - depth * rows), (q, 0.4 * (i + 1), z), CONCRETE)
            mesh.box((p, 0.4 * i, z - depth), (q, 0.4 * (i + 1), z), CONCRETE, shade((236, 230, 220), random.uniform(0.94, 1)), 0.02, 0.95, ("-y", "-z"))
            for k in range(3):
                # Every plank has two halves. Some are gone, some are broken off.
                for a, b in ((p + 0.15, (p + q) / 2 - 0.005), ((p + q) / 2 + 0.005, q - 0.15)):
                    luck = random.random()
                    if luck < 0.08:
                        continue
                    b = b if luck > 0.2 else a + (b - a) * random.uniform(0.35, 0.8)
                    mesh.box((a, 0.4 * (i + 1) + 0.002, z - 0.14 - k * 0.13), (b, 0.4 * (i + 1) + 0.03, z - 0.03 - k * 0.13), WOOD, shade((226, 180, 132), random.uniform(0.62, 1.05)), 0, 2.4)
            face = Face(np.array((p, 0, z - depth)), np.array((q, 0.4 * (i + 1), z)), "+z")
            for _ in range(3):
                face.decal("leak_2", random.uniform(p + 0.5, q - 0.5), 0.4 * i + 0.2, 0.7, 0.4, alpha=0.5)
    # Walkway at the top with a roof on slender posts
    top = front - depth * rows
    plan.solid((x0, 0, -18.7), (x1, 1.6, top), CONCRETE, (232, 226, 216), 0.02, skip=("-y",))
    ground("grime", -4, -17.2, 3, 2, 10, 1.6)
    plan.solid((x0 + 0.5, 4.3, -18.7), (x1 - 0.5, 4.46, -15.6), CONCRETE, WHITE_PAINT, 0.02, 1.2)
    mesh.box((x0 + 0.44, 4.3, -15.62), (x1 - 0.44, 4.5, -15.56), METAL, SUNNY, 0.008, 3)
    for x in (-9.8, -5.6, -1.6, 2.6, 6.8):
        plan.solid((x - 0.08, 1.6, -16.18), (x + 0.08, 4.3, -16.02), METAL, WHITE_PAINT, 0.01)
    plan.solid((x0, 1.6, -18.7), (x1, 4.3, -18.5), STUCCO, (120, 178, 196), 0.01)
    back = Face(np.array((x0, 1.6, -18.7)), np.array((x1, 4.3, -18.5)), "+z")
    # A wave painted on the wall, the sign of this pool
    for k, tint in enumerate(((240, 238, 226), (242, 196, 84), (226, 96, 72))):
        for i in range(60):
            a, b = (x0 + 0.4 + (x1 - x0 - 0.8) * t / 60 for t in (i, i + 1))
            ya, yb = (2.75 + k * 0.32 + 0.28 * math.sin(v * 0.95 + k * 0.5) for v in (a, b))
            points = [back.point(a, ya, 0.008), back.point(b, yb, 0.008), back.point(b, yb + 0.22, 0.008), back.point(a, ya + 0.22, 0.008)]
            mesh.add(STUCCO, points, [(0, 0, 1)] * 4, [[0, 1, 2], [0, 2, 3]], tint)
    for p, q in ((x0 - 0.12, x0), (x1, x1 + 0.12)):
        plan.solid((p, 0, -18.7), (q, 2.6, front - depth), CONCRETE, (228, 222, 212), 0.015)


def diving_platform():
    """Platform of concrete, 2.6 m above the water, with a board over the edge of the pool."""
    x0, x1, z0, z1, top = 11.6, 14.4, -5.6, -2.6, 2.6
    concrete = (240, 236, 228)
    plan.solid((x0, top - 0.26, z0), (x1, top, z1), CONCRETE, concrete, 0.02)
    kit.keep()
    for x, z in ((x0 + 0.2, z0 + 0.2), (x0 + 0.2, z1 - 0.55), (x1 - 0.55, z0 + 0.2)):
        plan.solid((x, 0, z), (x + 0.35, top - 0.26, z + 0.35), CONCRETE, concrete, 0.03)
    plan.solid((8.2, top - 0.14, -4.6), (x0, top, -3.4), CONCRETE, concrete, 0.015)
    mesh.box((8.2, top - 0.002, -4.55), (x0, top + 0.012, -3.45), TILES, (86, 150, 172), 0, 1)
    plan.stairs(12.8, z1, x1, z1 + 5.2, 0, top, "-z", CONCRETE, concrete, SUNNY)
    # Railings with plates of sheet metal, so that they give cover
    rails = [((x0, z0), (x1, z0)), ((x1, z0), (x1, z1)), ((x0, z1), (12.8, z1)), ((x0, z0), (x0, -4.7)), ((x0, -3.3), (x0, z1))]
    for (a, b), (c, d) in rails:
        low, high = (min(a, c) - 0.04, top, min(b, d) - 0.04), (max(a, c) + 0.04, top + 1.0, max(b, d) + 0.04)
        plan.hidden(low, high, METAL)
        mesh.box((low[0] + 0.02, top + 0.08, low[2] + 0.02), (high[0] - 0.02, top + 0.9, high[2] - 0.02), METAL, (86, 150, 172), 0.006, 1)
        mesh.box((low[0] - 0.01, top + 0.94, low[2] - 0.01), (high[0] + 0.01, top + 1.0, high[2] + 0.01), METAL, WHITE_PAINT, 0.012, 1.5)
        # One looks up through the gap below the plate, so it needs its lower side.
        kit.keep(-2)
    face = Face(np.array((x0, 0, z0)), np.array((x1, top, z1)), "-x")
    face.decal("3", -5.0, top - 0.13, 0.12, 0.22, (40, 70, 120), 0.9, sheet="markings")
    side = Face(np.array((12.8, 0, z1)), np.array((x1, 1, z1 + 5.2)), "-x")
    for i in range(12):
        z = z1 + (i + 0.5) * 0.4
        side.decal("leak_2", z, max(0.15, top - 0.2 * (i + 1) - 0.35), 0.4, min(0.6, max(0.25, top - 0.2 * (i + 1))), alpha=0.4)


def pump_house():
    """Technical room with filters, pipes and a control cabinet. Doors in the west and in the south."""
    x0, x1, z0, z1, height = 15, 24, -18.7, -8, 3.3
    brick = (255, 250, 242)
    plan.wall(x0, z0, x0 + 0.3, z1, 0, height, kit.BRICK, brick, [(-11.2, -9.6, 0, 2.3), (-17, -15.4, 0, 2.3), (-14.4, -12.6, 1.5, 2.5)])
    plan.wall(x0 + 0.3, z1 - 0.3, x1, z1, 0, height, kit.BRICK, brick, [(20.2, 21.8, 0, 2.3), (16.6, 18.6, 1.5, 2.5)])
    plan.wall(x1 - 0.3, z0, x1, z1 - 0.3, 0, height, kit.BRICK, brick)
    plan.solid((x1, 0, z0), (25, 2.6, z1), STUCCO, (238, 226, 200))
    roof_plate(x0 - 0.35, z0, x1 + 0.3, z1 + 0.35, height, edge=(226, 96, 72), hole=(16.6, -17, 20.6, -10))
    # Three filters: round tanks on a common base, that fills the space between them up to the hip
    plan.solid((20.6, 0, -17.6), (23.7, 0.3, -10.6), CONCRETE, (222, 218, 210), 0.02)
    for z in (-16.5, -14.1, -11.7):
        plan.hidden((21.25, 0.3, z - 1.1), (23.15, 2.5, z + 1.1), "round")
        mesh.lathe((22.2, 0.3, z), (0, 1, 0), [(0, 0.7), (0.12, 0.7), (0.14, 0.93), (0.3, 0.97), (1.75, 0.97), (1.95, 0.86), (2.12, 0.55), (2.18, 0.2), (2.2, 0.02)], METAL, (98, 146, 178), 26)
        # Tub of sheet metal that catches the water, with rust at its seams
        mesh.box((21.27, 0.3, z - 1.08), (23.13, 1.45, z + 1.08), METAL, (74, 104, 122), 0.02, 0.9, ("-y",))
        tub = np.array((21.27, 0.3, z - 1.08)), np.array((23.13, 1.45, z + 1.08))
        for face in around(*tub):
            face.box(face.start, 1.37, face.end, 1.45, -0.02, 0.02, METAL, (58, 82, 98), 0)
            for k in range(2):
                face.decal("rust_run", random.uniform(face.start + 0.3, face.end - 0.3), 1.0, 0.4, 0.7, alpha=0.85, out=0.008, sheet="scars")
        for y in (1.7,):
            mesh.lathe((22.2, y, z), (0, 1, 0), [(0, 0.97), (0, 1.0), (0.08, 1.0), (0.08, 0.97)], METAL, (78, 118, 146), 26, False)
        # The square corners belong to the collision, so pipes stand there.
        for sx, sz in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
            mesh.tube([(22.2 + sx * 0.84, 0.3, z + sz * 1.0), (22.2 + sx * 0.84, 2.5, z + sz * 1.0)], 0.07, METAL, (206, 200, 186) if sx > 0 else (62, 128, 78), 10)
        front = Face(np.array((21.23, 0.3, z - 0.95)), np.array((23, 2.5, z + 0.95)), "-x")
        front.decal("gauge", z, 1.7, 0.24, 0.24, out=0.0)
    mesh.tube([(21.36, 2.44, -17.5), (21.36, 2.44, -10.8)], 0.07, METAL, (62, 128, 78), 10)
    mesh.tube([(23.04, 2.44, -17.5), (23.04, 2.44, -10.8)], 0.07, METAL, (206, 200, 186), 10)
    for x, z in ((19.6, -15.4), (19.6, -12.2), (16.4, -10.4)):
        ground("drain", x, z, 0.9, 0.45, 90, tint=(225, 222, 216))
    ground("puddle", 19.2, -11.4, 1.5, 1.1, 20, alpha=0.8)
    # Pumps on a low base and the control cabinets on the north wall
    plan.hidden((17.4, 0, -14.2), (19.0, 1.0, -12.6), METAL)
    mesh.box((17.4, 0, -14.2), (19.0, 0.9, -12.6), METAL, (92, 116, 134), 0.03, 0.9)
    mesh.lathe((17.7, 0.92, -13.4), (1, 0, 0), [(0, 0.05), (0.02, 0.16), (0.9, 0.16), (1.0, 0.09)], METAL, (226, 96, 72), 14)
    pump = Face(np.array((17.4, 0, -14.2)), np.array((19.0, 0.9, -12.6)), "+z")
    pump.decal("louvre", 18.2, 0.45, 0.7, 0.5)
    Face(np.array((17.4, 0, -14.2)), np.array((19.0, 0.9, -12.6)), "-x").decal("panel", -13.4, 0.5, 0.6, 0.6)
    plan.solid((16.6, 0, z0), (19.4, 2.0, z0 + 0.45), METAL, (188, 190, 184), 0.015)
    cabinet = Face(np.array((16.6, 0, z0)), np.array((19.4, 2.0, z0 + 0.45)), "+z")
    for i, name in enumerate(("panel", "switches", "screen", "louvre")):
        cabinet.decal(name, 16.95 + i * 0.7, 1.4, 0.55, 0.55 if i in (0, 3) else 0.28)
        cabinet.decal("voltage", 16.95 + i * 0.7, 0.8, 0.2, 0.2)
    inside = Face(np.array((x0, 0, z0)), np.array((x0 + 0.3, height, z1)), "+x")
    # White tiles make the room bright.
    for face, spans in ((inside, ((z0, -17.05), (-15.35, -14.4), (-12.6, -11.25), (-9.55, z1 - 0.3))), (Face(np.array((x1 - 0.3, 0, z0)), np.array((x1, height, z1)), "-x"), ((z0, z1 - 0.3),)),
                        (Face(np.array((x0, 0, z1 - 0.3)), np.array((x1, height, z1)), "-z"), ((x0 + 0.3, 16.6), (18.6, 20.15), (21.85, x1 - 0.3)))):
        for a, b in spans:
            face.box(a, 0.05, b, 2.4, -0.02, 0.012, TILES, (252, 252, 248), 0, 1.0)
            face.box(a, 2.4, b, 3.28, -0.02, 0.01, STUCCO, (255, 253, 246), 0, 1.0)
    kit.cable_tray(inside, -18.2, -8.6, 2.75)
    west, south = Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "-x"), Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "+z")
    for face, a, b in ((west, -11.2, -9.6), (west, -17, -15.4), (south, 20.2, 21.8)):
        for p in (a - 0.07, b):
            face.box(p, 0, p + 0.07, 2.36, -0.31, 0.03, METAL, (226, 96, 72), 0)
        face.box(a - 0.07, 2.3, b + 0.07, 2.37, -0.31, 0.03, METAL, (226, 96, 72), 0)
    for face, a, b in ((west, -14.4, -12.6), (south, 16.6, 18.6)):
        face.box(a - 0.08, 1.42, b + 0.08, 1.5, -0.3, 0.06, CONCRETE, (228, 224, 216), 0.01)
    west.decal("voltage", -12.0, 1.8, 0.4, 0.4)
    west.decal("no_fire", -17.6, 1.8, 0.4, 0.4)
    south.decal("helmet", 19.6, 1.8, 0.4, 0.4)
    south.dirt(x0, 20.2, 0, 0.5, 0.8)
    west.dirt(-15.4, -11.2, 0, 0.5, 0.8)
    kit.downpipe(south, 15.5, 0, 3.1, 0.07, (150, 154, 150))
    for z in (-17.6, -9.4):
        mesh.box((18.0, height - 0.07, z - 0.6), (18.12, height, z + 0.6), METAL, (220, 220, 214), 0)
        mesh.box((18.015, height - 0.09, z - 0.56), (18.105, height - 0.065, z + 0.56), "lamp")


def kiosk():
    """Round the corner everybody meets here: a hatch on two sides, shelves inside, tables outside."""
    x0, x1, z0, z1, height = 11, 18, 10, 15, 2.7
    paint, trim = (244, 206, 112), (226, 96, 72)
    plan.wall(x0, z0, x1, z0 + 0.2, 0, height, STUCCO, paint, [(12, 14.6, 1.0, 2.2)])
    plan.wall(x0, z0 + 0.2, x0 + 0.2, z1 - 0.2, 0, height, STUCCO, paint, [(11.4, 13.4, 1.0, 2.2)])
    plan.wall(x1 - 0.2, z0 + 0.2, x1, z1 - 0.2, 0, height, STUCCO, paint, [(11.4, 13, 0, 2.2)])
    plan.wall(x0, z1 - 0.2, x1, z1, 0, height, STUCCO, paint, [(15.2, 16.8, 0, 2.2)])
    roof_plate(x0 - 0.9, z0 - 0.9, x1 + 0.4, z1 + 0.4, height, edge=trim, hole=(12.6, 11.3, 16.4, 13.8))
    # Counter behind the hatches, fridges and shelves
    plan.solid((x0 + 0.2, 0, z0 + 0.2), (14.8, 0.92, z0 + 0.75), WOOD, (232, 206, 172), 0.01)
    plan.solid((x0 + 0.2, 0, z0 + 0.75), (x0 + 0.75, 0.92, 13.6), WOOD, (232, 206, 172), 0.01)
    for low, high in (((x0 + 0.18, 0.92, z0 + 0.18), (14.84, 0.96, z0 + 0.8)), ((x0 + 0.18, 0.92, z0 + 0.8), (x0 + 0.8, 0.96, 13.64))):
        mesh.box(low, high, TILES, WHITE_PAINT, 0.008)
    plan.solid((15.6, 0, z0 + 0.2), (17.6, 1.95, z0 + 0.8), METAL, (236, 238, 236), 0.02)
    fridge = Face(np.array((15.6, 0, z0 + 0.2)), np.array((17.6, 1.95, z0 + 0.8)), "+z")
    for i in range(2):
        a = 16.1 + i * 1.0
        fridge.box(a - 0.44, 0.3, a + 0.44, 1.75, 0, 0.012, METAL, (60, 66, 70), 0)
        fridge.flat(a - 0.4, 0.34, a + 0.4, 1.71, 0.014, "window", (150, 176, 186))
        for k in range(4):
            fridge.box(a - 0.4, 0.62 + k * 0.32, a + 0.4, 0.64 + k * 0.32, 0.012, 0.02, METAL, (206, 208, 206), 0)
    plan.solid((11.2, 0, 14.4), (14.6, 1.9, 14.8), WOOD, (206, 172, 134), 0.01)
    shelf = Face(np.array((11.2, 0, 14.4)), np.array((14.6, 1.9, 14.8)), "-z")
    for k in range(4):
        shelf.box(11.25, 0.35 + k * 0.42, 14.55, 0.38 + k * 0.42, 0, 0.09, WOOD, (232, 206, 172), 0)
        for i in range(17):
            tone = [(226, 96, 72), (92, 140, 170), (240, 200, 96), (130, 168, 104), (240, 238, 230)][(i * 3 + k) % 5]
            shelf.box(11.35 + i * 0.19, 0.38 + k * 0.42, 11.49 + i * 0.19, 0.38 + k * 0.42 + 0.14 + 0.08 * ((i + k) % 3), 0.0, 0.075, METAL, tone, 0)
    # Awnings and shutters that are held open above the hatches
    north, west = Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "-z"), Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "-x")
    for face, a, b in ((north, 12, 14.6), (west, 11.4, 13.4)):
        face.box(a - 0.1, 0.96, b + 0.1, 1.02, -0.2, 0.12, TILES, WHITE_PAINT, 0.008)
        for p in (a - 0.08, b):
            face.box(p, 0.96, p + 0.08, 2.28, -0.21, 0.03, WOOD, WHITE_PAINT, 0)
        count = round((b - a) / 0.26)
        for i in range(count):
            p, q = a + (b - a) * i / count, a + (b - a) * (i + 1) / count
            points = [face.point(p, 2.66, 0.02), face.point(q, 2.66, 0.02), face.point(q, 2.56, 0.12), face.point(p, 2.56, 0.12)]
            mesh.add("cloth", points, [face.normal + (0, 1, 0)] * 4, [[0, 1, 2], [0, 2, 3]], trim if i % 2 else (244, 240, 228))
            points = [face.point(p, 2.56, 0.12), face.point(q, 2.56, 0.12), face.point(q, 2.36, 0.125), face.point(p, 2.36, 0.125)]
            mesh.add("cloth", points, [face.normal] * 4, [[0, 1, 2], [0, 2, 3]], trim if i % 2 else (244, 240, 228))
    for face in (north, west):
        face.dirt(face.start, face.end, 0, 0.35, 0.5, 0.004)
    south = Face(np.array((x0, 0, z0)), np.array((x1, height, z1)), "+z")
    south.decal("extinguisher", 14.6, 1.7, 0.36, 0.36)
    # A cone with two scoops above the roof tells everybody what they sell
    mesh.lathe((10.9, 3.2, 9.9), (0, 1, 0), [(0, 0.02), (0.75, 0.26), (0.8, 0.26)], METAL, (226, 172, 104), 16)
    mesh.lathe((10.9, 3.95, 9.9), (0, 1, 0), [(0, 0.24), (0.08, 0.3), (0.2, 0.3), (0.34, 0.2), (0.42, 0.05)], METAL, (244, 214, 214), 16)
    mesh.lathe((10.9, 4.25, 9.9), (0, 1, 0), [(0, 0.22), (0.08, 0.27), (0.2, 0.26), (0.32, 0.16), (0.38, 0.03)], METAL, (150, 96, 66), 16)
    plan.hidden((10.7, 2.92, 9.7), (11.1, 4.6, 10.1), "canopy")
    mesh.rod((10.9, 2.9, 9.9), (10.9, 3.25, 9.9), 0.03, METAL, WHITE_PAINT, 8)


def lawn():
    for x0, z0, x1, z1, height in ((-21.4, 11.6, -15.6, 12.4, 1.25), (-3.6, 11.4, -2.8 + 2.6, 12.2, 1.25), (3.4, 11.2, 4.2, 14.4, 1.25), (20.6, 8.6, 21.4, 12.2, 1.25), (-17, 15.4, -14.4, 16.2, 1.25)):
        hedge(plan, x0, z0, x1, z1, height)
    for x, z, height, radius in ((-22.5, 16, 7.2, 2.5), (-4, 16.5, 6.6, 2.3), (7.5, 16.5, 7.0, 2.4), (22.5, 15, 7.6, 2.7), (21.5, 6.5, 6.0, 2.0), (-14.5, -14.5, 6.8, 2.4)):
        tree(x, z, 0, height, radius, leaves=1450, plan=plan, size=0.62)
        ground("grime", x, z, 2.4, 2.4, alpha=0.8)
    # Wooden decks for lying in the sun
    for x0, z0, x1, z1 in ((-21, 13.6, -18.2, 16), (6, 11, 8.6, 13.4), (17, 5.4, 20, 7.6)):
        plan.hidden((x0, 0, z0), (x1, 0.28, z1), WOOD)
        mesh.box((x0 + 0.06, 0, z0 + 0.06), (x1 - 0.06, 0.24, z1 - 0.06), WOOD, (128, 102, 80), 0, None, ("-y",))
        for i in range(round((z1 - z0) / 0.15)):
            luck = random.random()
            a, b = (x0, x1) if luck > 0.2 else (x0 + (x1 - x0) * random.uniform(0.15, 0.5), x1) if luck > 0.12 else (x0, x0 + (x1 - x0) * random.uniform(0.4, 0.85))
            if luck > 0.05:
                mesh.box((a, 0.235, z0 + i * 0.15 + 0.005), (b, 0.28, z0 + i * 0.15 + 0.145), WOOD, shade((222, 200, 174), random.uniform(0.7, 1.04)), 0, 1.5, ("-y",))
    # Table tennis table of concrete
    plan.solid((-0.6, 0.62, 13.6), (2.1, 0.76, 15.1), CONCRETE, (112, 150, 142), 0.015)
    for x in (-0.1, 1.3):
        plan.solid((x, 0, 13.9), (x + 0.3, 0.62, 14.8), CONCRETE, (226, 222, 214), 0.02)
    mesh.box((0.735, 0.76, 13.58), (0.765, 0.9, 15.12), METAL, (190, 194, 196), 0)
    for z in (13.62, 15.08):
        line((-0.58, z), (2.08, z), 0.03, (240, 240, 234), 0.76)
    # Mushroom of the paddling pool: water would run over its cap
    plan.hidden((-9.2, -0.4, 13.0), (-8.8, 1.9, 13.4), "round")
    mesh.lathe((-9, -0.4, 13.2), (0, 1, 0), [(0, 0.26), (0.3, 0.2), (2.1, 0.18)], TILES, (226, 96, 72), 16)
    plan.hidden((-9.98, 1.8, 12.22), (-8.02, 2.2, 14.18), "round")
    mesh.lathe((-9, 1.72, 13.2), (0, 1, 0), [(0, 0.2), (0.06, 1.06), (0.16, 1.12), (0.34, 0.9), (0.48, 0.5), (0.54, 0.03)], TILES, (240, 238, 230), 26)
    for i in range(7):
        t = i * 0.9
        p = np.array((-9 + math.cos(t) * 0.72, 2.12, 13.2 + math.sin(t) * 0.72))
        mesh.lathe(p, (math.cos(t) * 0.45, 1, math.sin(t) * 0.45), [(0, 0.16), (0.03, 0.13), (0.045, 0.02)], TILES, (226, 96, 72), 12)
    # Playground in the sand: three painted concrete tubes and a wall to climb
    for x0, z0, x1, z1, y, tint in ((18, -3.2, 19.4, -1.8, 1.1, (240, 190, 70)), (21.4, -1.0, 22.8, 0.4, 1.5, (86, 158, 170)), (18.8, 1.6, 21.6, 2.4, 1.2, (226, 96, 72))):
        plan.solid((x0, -0.2, z0), (x1, y - 0.2, z1), CONCRETE, tint, 0.05, 0.5)
        for face in around(np.array((x0, -0.2, z0)), np.array((x1, y - 0.2, z1))):
            face.dirt(face.start, face.end, -0.2, 0.35, 0.8)
            if face.end - face.start < 1.6:
                middle = (face.start + face.end) / 2
                mesh.lathe(face.point(middle, y / 2 - 0.2, -0.03), face.normal, [(0, 0.34), (0.036, 0.34)], CONCRETE, (70, 66, 60), 20)
    for x, z, tint in ((5.5, 9.5, (226, 96, 72)), (8.5, 9.5, (86, 158, 170)), (20.5, -6.5, (240, 190, 70)), (-12, 9, (86, 158, 170)), (-19.5, 15, (226, 96, 72)), (6, 15, (240, 190, 70))):
        parasol(plan, x, z, 0.28 if (x, z) == (-19.5, 15) else 0, tint)
    for x, z, yaw in ((2, 9, 0), (12, 8.2, 0), (15.4, 8.2, 0), (-0.2, 5.2, 90), (10.6, -8.4, 0), (-12.4, -9.4, 0), (19.0, 17.2, 0), (23.4, 6.4 + 2, 90)):
        bench(plan, x, z, yaw)
    # Chair of the lifeguard: a post with a seat, only its foot can be touched
    plan.solid((10.2, 0, 3.6), (11.2, 1.3, 4.6), METAL, WHITE_PAINT, 0.02)
    guard = np.array((10.2, 0, 3.6)), np.array((11.2, 1.3, 4.6))
    for face in around(*guard):
        for k in range(3):
            face.box(face.start + 0.12, 0.2 + k * 0.38, face.end - 0.12, 0.42 + k * 0.38, 0, 0.012, WOOD, (226, 96, 72) if k % 2 else (240, 238, 230), 0)
    mesh.box((10.25, 1.3, 3.65), (11.15, 1.34, 4.55), WOOD, (226, 96, 72), 0.01)


def surroundings():
    """A street with houses, the car park, a meadow with goals, gardens, a water tower and wooded hills. The sun comes from the south west, tall things stand elsewhere."""
    mesh.group = "far"
    lawn, meadow, field, wood, earth = (96, 118, 58), (120, 134, 70), (176, 164, 98), (70, 92, 50), (138, 120, 84)

    def height(x, z, r):
        rise = np.clip((r - 130) / 210, 0, 1) ** 1.3
        return -0.06 + 0.5 * fractal(x, z, 30, 81, 3) * np.clip((r - 66) / 40, 0, 1) + rise * (30 + 22 * fractal(x, z, 120, 82, 5)) + canopy(x, z, 402) * np.clip((r - 135) / 20, 0, 1)

    def color(x, z, y, slope):
        # Meadows and fields with soft edges, woods on the hills
        base = mix(lawn, meadow, 0.5 + 0.9 * fractal(x, z, 24, 83, 4))
        base = mix(base, field, np.clip(3 * fractal(x * 0.7, z, 70, 84, 3) - 0.4, 0, 0.85) * np.clip((np.hypot(x, z) - 75) / 30, 0, 1))
        base = mix(base, wood, np.clip(2.2 * fractal(x, z, 58, 85, 4) + 0.02 * y - 0.25, 0, 0.92) * np.clip((np.hypot(x, z) - 90) / 40, 0, 1))
        base = mix(base, earth, 0.3 * np.clip(fractal(x, z, 9, 86, 3), 0, 1))
        base = countryside(base, x, z, 118, 400)
        return base * (1 + 0.1 * fractal(x, z, 5, 87, 3))[..., None]

    landscape((24.8, 18.8), 430, height, color, 230, 62, 1.7)
    edges.turf(78, GRASS, (0.099, 0.148, 0.0385), 1.0)
    # Close to the fence the meadow has the green of the lawn, so that nobody sees where the one ends.
    near = mesh.pieces[-2]
    light, green = near["tint"].mean(1, keepdims=True), np.array((0.79, 0.85, 0.66))
    share = np.clip((90 - np.hypot(near["positions"][:, 0], near["positions"][:, 2])) / 40, 0, 1)[:, None]
    near["tint"] = near["tint"] * (1 - share) + green * np.clip(light / light.mean(), 0.82, 1.12) * share
    street()
    car_park()
    meadow_games()
    places = []
    for _ in range(5000):
        if len(places) >= 235:
            break
        turn, far = random.uniform(0, 2 * math.pi), random.uniform(95, 230)
        x, z = np.array([math.cos(turn) * far]), np.array([math.sin(turn) * far])
        if fractal(x, z, 58, 85, 4)[0] > 0.12 or random.random() < 0.05:
            places.append((x[0], height(x, z, np.array([far]))[0], z[0], random.uniform(6, 10)))
    edges.thin_far_trees(places, [(86, 108, 56), (104, 122, 66), (74, 96, 52)], random, 0.2, airy=True)
    for x, z in ((-28.4, -14), (-28.6, -5), (-21, -30.5), (-5, -31), (17, -21.3), (29.5, -14), (30, -5), (29.5, 9), (34, 3), (24, -31), (31, 19), (-19, 23), (4, 27.5), (-7, 24)):
        edges.young_tree(x, z, 0, random.uniform(6.2, 7.6), random.uniform(2.3, 2.8), (random.uniform(128, 164), random.uniform(166, 196), random.uniform(84, 112)), 340, 1.05)
    for x0, z0, w, d, eaves, ridge, wall, along in ((-46, -46, 12, 9, 5.8, 10, (240, 226, 196), "x"), (-26, -44, 10, 11, 5.6, 9.6, (226, 206, 176), "z"), (-8, -47, 13, 9, 5.8, 10.2, (244, 238, 226), "x"),
                                                    (12, -43, 10, 12, 5.8, 9.8, (222, 196, 160), "z"), (30, -45, 13, 9, 6, 10.4, (240, 230, 206), "x"), (42, -20, 9, 12, 5.8, 9.8, (230, 212, 186), "z"),
                                                    (43, 2, 10, 11, 5.6, 9.6, (244, 236, 220), "z"), (-56, -18, 9, 13, 5.6, 9.4, (236, 220, 190), "z"), (-58, 6, 10, 10, 5.4, 9, (244, 238, 226), "z"),
                                                    (-28, 42, 12, 9, 5.2, 8.6, (232, 216, 188), "x"), (4, 45, 13, 9, 5.2, 8.8, (244, 236, 220), "x")):
        gabled(x0, z0, x0 + w, z0 + d, 0, eaves, ridge, STUCCO, wall, along=along, door=True)
    # Water tower
    mesh.lathe((64, 0, -88), (0, 1, 0), [(0, 5.0), (3, 4.2), (24, 3.6), (26, 7.6), (33, 8.0), (35.5, 7.6), (39, 1.2), (40.5, 0.2)], kit.BRICK, (250, 240, 230), 28)
    mesh.lathe((64, 34, -88), (0, 1, 0), [(0, 8.3), (0.5, 8.4), (6.5, 0.3)], ROOF, (240, 226, 214), 28, False)
    for x, z, r in ((-70, -80, 5), (-58, -92, 6), (90, -50, 6), (84, -28, 5), (-86, -30, 6), (-88, 14, 5)):
        for k in range(4):
            edges.young_tree(x + random.uniform(-8, 8), z + random.uniform(-8, 8), 0, random.uniform(9, 14), random.uniform(3.5, r), (132, 166, 90), 100, 1.9)
    mesh.group = "map"


def street():
    """Street in the north with a pavement, lamps, power lines and garden fences."""
    gray, stone = (206, 206, 204), (214, 212, 206)
    edges.patch(-70, -28.4, 70, -23, -0.035, kit.ASPHALT, gray)
    edges.patch(-37.5, -23, -31.5, 4, -0.034, kit.ASPHALT, gray)
    for x0, x1 in ((-70, -38), (-31, 70)):
        edges.patch(x0, -23, x1, -21, 0.06, SLABS, SLAB)
        mesh.box((x0, -0.1, -23.12), (x1, 0.065, -22.98), CONCRETE, stone, 0, 8, ("-y",))
    mesh.box((-70, -0.1, -28.5), (70, 0.065, -28.36), CONCRETE, stone, 0, 8, ("-y",))
    for i in range(22):
        ground("line", -63 + i * 6, -25.7, 2.6, 0.13, 0, -0.03, (226, 224, 214), 0.8, "markings")
    for x, z, size in ((-14, -24.4, 2.4), (5, -26.6, 2.8), (12, -24.2, 2), (-34, -12, 2.4), (-22, -26.8, 2)):
        ground("patch", x, z, size, size, random.uniform(0, 360), -0.034)
    for x, z in ((-18, -25), (9, -25.4)):
        ground("manhole", x, z, 0.75, 0.75, 0, -0.03, (200, 198, 192))
    for x in (-27, -2, 22):
        edges.street_lamp(x, -21.3, -90)
    ends = [edges.pole(x, -29.2, 7.4, arms=(90,)) for x in (-52, -29, -6, 17, 40)]
    for a, b in zip(ends, ends[1:]):
        for p, q in zip(a, b):
            edges.hanging((p, q), 0.7, 0.012, (52, 50, 48), METAL, 7)
    for x0, x1, tint in ((-46, -34, (238, 234, 222)), (-26, -14, (150, 176, 132)), (-8, 6, (214, 190, 158)), (12, 23, (238, 234, 222))):
        for h in (0.35, 0.85):
            mesh.beam((x0, h, -30.4), (x1, h, -30.4), 0.03, 0.09, WOOD, shade(tint, 0.8))
        for i in range(round((x1 - x0) / 0.26)):
            mesh.sheet((x0 + i * 0.26, 0, -30.36), (1, 0, 0), (0, 1, 0), 0.15, 1.05, WOOD, shade(tint, random.uniform(0.8, 1.05)))
    for x, yaw, tint, van in ((-20.5, 180, (172, 74, 58), False), (-15, 180, (214, 206, 180), False), (-23.6, 0, (92, 126, 150), True), (11, 0, (236, 190, 90), False), (29, 180, (120, 150, 120), False)):
        edges.car(x, -27.4 if yaw else -24, yaw, tint, -0.03, van)


def car_park():
    """Car park in the west with a small house for the tickets."""
    edges.patch(-43, 2, -28.2, 24, -0.033, kit.ASPHALT, (212, 210, 206))
    edges.patch(-28.2, 8.2, -24.9, 11.8, -0.01, SLABS, SLAB)
    for x in (-43, -28.2):
        for z0, z1 in ((2, 8.2), (11.8, 24)) if x > -30 else ((2, 24),):
            mesh.box((x - 0.07, -0.1, z0), (x + 0.07, 0.08, z1), CONCRETE, (214, 212, 206), 0, 6, ("-y",))
    for i in range(6):
        for x in (-30.6, -40.6):
            if x < -40 or not 7 < 4.4 + i * 2.6 < 12.6:
                ground("line", x, 4.4 + i * 2.6 + 1.3, 4.4, 0.11, 0, -0.03, (228, 226, 216), 0.85, "markings")
    for x, z, yaw, tint, van in ((-30.6, 14.8, 180, (190, 84, 62), False), (-30.5, 20.0, 0, (226, 214, 186), False), (-40.4, 7.0, 0, (96, 134, 150), False), (-40.6, 12.2, 180, (150, 168, 120), True), (-30.7, 17.4, 180, (74, 88, 104), False)):
        edges.car(x, z, yaw, tint, -0.03, van)
    for x, z, name, size in ((-33, 13, "oil", 1.6), (-36, 18, "puddle", 2.4), (-35, 8, "crack", 2.6), (-32.6, 21, "patch", 2)):
        ground(name, x, z, size, size, random.uniform(0, 360), -0.03)
    # House for the tickets with a hatch towards the way
    mesh.box((-28.0, 0, 5.4), (-26.2, 2.5, 7.8), STUCCO, (244, 206, 112), 0.02, 2)
    mesh.box((-28.3, 2.5, 5.1), (-25.9, 2.66, 8.3), CONCRETE, (240, 236, 226), 0, 3)
    booth = Face(np.array((-28.0, 0, 5.4)), np.array((-26.2, 2.5, 7.8)), "+z")
    booth.flat(-27.7, 1.05, -26.5, 2.0, 0.01, "window", (112, 126, 134))
    booth.box(-27.8, 0.95, -26.4, 1.03, 0, 0.16, WOOD, (238, 236, 226), 0)
    booth.decal("shatter", -26.9, 1.5, 0.8, 0.8, out=0.016, sheet="scars")
    side = Face(np.array((-28.0, 0, 5.4)), np.array((-26.2, 2.5, 7.8)), "+x")
    side.decal("poster_1", 6.6, 1.5, 0.6, 1.1, out=0.01, sheet="wear")
    # Rack with bicycles
    for i in range(3):
        bicycle(-27.4 + i * 0.7, 13.4, (((176, 64, 52), (70, 110, 130), (214, 180, 90))[i]))
    mesh.tube([(-27.9, 0, 12.6), (-27.9, 0.5, 12.6), (-25.4, 0.5, 12.6), (-25.4, 0, 12.6)], 0.025, METAL, (186, 190, 188), 6)
    edges.street_lamp(-28.6, 24.4, 180)


def bicycle(x, z, tint):
    """Bicycle in a rack, seen from some meters away."""
    for c in (z - 0.52, z + 0.52):
        ring = [(x, 0.33 + 0.33 * math.sin(t), c + 0.33 * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 13)]
        edges.strand(ring, 0.018, METAL, (44, 44, 44))
        for t in (0.3, 1.35, 2.4):
            mesh.rod((x, 0.33 + 0.32 * math.sin(t), c + 0.32 * math.cos(t)), (x, 0.33 - 0.32 * math.sin(t), c - 0.32 * math.cos(t)), 0.004, METAL, (170, 172, 172), 3, False)
    for a, b in (((0.33, 0.52), (0.72, 0.12)), ((0.72, 0.12), (0.74, -0.4)), ((0.72, 0.12), (0.3, 0.02)), ((0.3, 0.02), (0.74, -0.4)), ((0.33, -0.52), (0.92, -0.42))):
        mesh.rod((x, a[0], z + a[1]), (x, b[0], z + b[1]), 0.017, METAL, tint, 5, False)
    mesh.rod((x - 0.26, 0.93, z - 0.4), (x + 0.26, 0.93, z - 0.4), 0.014, METAL, (190, 192, 190), 5)
    mesh.box((x - 0.07, 0.86, z + 0.05), (x + 0.07, 0.92, z + 0.3), METAL, (50, 44, 40), 0.02)


def meadow_games():
    """Meadow in the south with two goals and a path, allotments in the east."""
    edges.patch(-26, 20.6, 60, 22, -0.045, SAND, (214, 196, 164))
    for x in (-3.5, 20.5):
        side = 1 if x < 8 else -1
        a, b, c, d = (x, 0, 28), (x, 2.0, 28), (x, 2.0, 32.4), (x, 0, 32.4)
        mesh.tube([a, b, c, d], 0.05, METAL, (238, 238, 232), 7, 0.02)
        back = [(x - side * 1.1, 0, 28), (x - side * 0.5, 2.0, 28)], [(x - side * 1.1, 0, 32.4), (x - side * 0.5, 2.0, 32.4)]
        for p, q in back:
            mesh.tube([p, q, (x, 2.0, q[2])], 0.025, METAL, (226, 226, 220), 5, 0.02)
        for k in range(2):
            z = 28 + 2.2 * k
            right = (0, 0, 1) if side < 0 else (0, 0, -1)
            edges.card((x - side * 1.1, 0, z if right[2] > 0 else z + 2.2), right, (side * 0.29, 1, 0), 2.2, 2.05, "net", (236, 236, 230))
        ground("grime", x + side, 30.2, 3.4, 4, 0, -0.05, (190, 160, 120), 0.8)
    edges.rails((58, 24), (26, 24), 1.05)
    # Allotments: beds, a shed and a greenhouse with broken panes
    for i in range(4):
        edges.patch(28 + i * 3, -2, 30.2 + i * 3, 4.5, -0.04, SAND, (150, 122, 92))
        for k in range(5):
            tuft((29.1 + i * 3, -0.05, -1.2 + k * 1.25), random.uniform(0.35, 0.6), ((120, 150, 70), (96, 140, 84), (160, 160, 80), (110, 130, 60))[i], random)
    mesh.box((31, 0, -10), (34, 2.1, -7.4), WOOD, (190, 152, 116), 0, 2)
    mesh.extrude([(30.7, 2.05), (34.3, 2.05), (32.5, 2.9)], -10.3, -7.1, 2, ROOF, (220, 210, 200))
    Face(np.array((31, 0, -10)), np.array((34, 2.1, -7.4)), "-x").flat(-9.2, 0.9, -8.2, 1.6, 0.01, "window", (116, 128, 132))
    house = Face(np.array((27.2, 0, 6)), np.array((30, 1.9, 10.4)), "-x")
    house.flat(6, 0.3, 10.4, 1.9, 0, "window", (150, 172, 172))
    for a in np.linspace(6, 10.4, 6):
        house.box(a - 0.03, 0, a + 0.03, 1.94, -0.02, 0.03, METAL, (232, 234, 228), 0)
    house.box(6, 0, 10.4, 0.3, -0.05, 0.03, CONCRETE, (206, 202, 192), 0)
    house.decal("shatter", 7.4, 1.2, 0.85, 0.9, out=0.012, sheet="scars")
    house.decal("shatter", 9.1, 0.9, 0.85, 0.9, out=0.012, sheet="scars", flip=True)


def starts():
    """Starting points all around, everybody looks to the middle."""
    places = [(-22, -9), (-22, -4), (-22, 3.4), (-22, 7), (-17, -9), (-17, -1), (-17, 6.6), (-20, 9.6), (-23.4, 9.8), (-23, 13), (-17.6, 17.2), (-13.6, 13.6), (-11.4, 17.4), (-6.4, 17.4), (1.8, 17.4), (5.2, 17.4),
              (10, 17.2), (13.4, 17.2), (21, 17.4), (23.4, 12.4), (19.4, 13.6), (17.2, 13.4), (23.4, 3.6), (23.4, -3.6), (23.2, -6.6), (17.2, -6.6), (18.6, -9.4), (16.4, -12), (19.8, -16.6), (12.6, -12.4), (12.6, -16.6), (9.8, -14.4),
              (-13.4, -17.4), (-17.4, -17.4), (-21, -17.4), (-23.4, -13), (-18.4, -12.4), (-7, -17.2), (3.4, -17.2)]
    for x, z in places:
        y = 1.6 if -11 < x < 8 and z < -15.8 else None
        plan.spawn(x, z, round(math.degrees(math.atan2(x, z))) % 360, y=y)


def decoration():
    """Suggestions for loose things. Everything stays free there."""
    d = plan.decor
    for z in (-3.6, 3.6, 5.2, 6.8):
        d(-23.1, 0, z, -90, "locker", "waste_bin", "bucket")
    for z in (-9.2, -4.6, -3.4, 1.0, 4.8):
        d(-15.2, 0, z, 90, "stool", "bucket", "waste_bin", "plant")
    for i, z in enumerate((-8.8, -7.1, -5.5, -2.4, -0.8, 2.4)):
        d(-19.4, 0, z, 90, "stool", "carton", "bucket")
    for x, z in ((-21.8, -12), (-17.2, -11.4), (-24, -16.6), (-15.6, -17.8), (-12.2, -17.8), (-19.4, -17.9)):
        d(x, 0, z, 180, "trash_bin", "pallet", "crate_small", "plant_tall")
    for x in (-8.4, -5.0, 1.6, 5.0):
        d(x, 1.6, -18.1, 180, "chair", "table_small", "plant", "waste_bin")
    for x, y, z in ((-7.6, 0.4, -11.4), (-4, 0.8, -12.7), (0.8, 0.4, -11.4), (4.6, 1.2, -14), (2.4, 0.8, -12.7)):
        d(x, y + 0.03, z, 180, "bottle", "mug", "carton", "plant")
    for x, z in ((-11.6, -7.2), (-10.6, 5.0), (10.6, -5.6), (10.8, 1.2), (0.4, 7.6), (6.8, 3.6), (4, 5.2), (9.4, 7.0), (-10.8, 8.6)):
        d(x, 0, z, int(random.integers(0, 360)), "chair", "stool", "table_small", "cone", "plant")
    for x, z in ((5.4, 7.6), (7.4, 7.4), (9.8, 9.0), (9.2, 13.8), (9.4, 15.4), (5, 15.6), (19.2, 10.8), (19.2, 12.8), (13, 16.2)):
        d(x, 0, z, int(random.integers(0, 360)), "table_small", "chair", "stool", "waste_bin", "sign_stand")
    for x, y, z in ((12.2, 0.96, 10.5), (13.8, 0.96, 10.5), (11.5, 0.96, 12.0), (11.5, 0.96, 13.2)):
        d(x, y, z, 0, "bottle", "mug", "carton", "cactus")
    for x, z in ((14.9, 14.4), (17.4, 14.2), (17.4, 11.0), (13.2, 13.9)):
        d(x, 0, z, 180, "carton_stack", "crate_small", "canister", "stool")
    for x, z in ((15.7, -14.6), (15.8, -13), (19.9, -17.9), (19.8, -11.2), (16.2, -8.8), (18.8, -8.8), (23.2, -9.3), (19.9, -9.2)):
        d(x, 0, z, 90, "canister", "barrel", "toolbox", "gas_bottle", "trolley", "extinguisher")
    for x, z in ((13.4, -9.4), (14.2, -14.2), (12.4, -17.9), (9.4, -17.8), (23.8, -7.2), (13.8, 4.6)):
        d(x, 0, z, 0, "pallet", "crate", "tires", "barrel")
    for x, z in ((17.4, 3.8), (23.6, 1.8), (20.2, -3.6), (23.2, -4.0), (17.2, 0.2)):
        d(x, -0.2, z, 0, "bucket", "cone", "tires")
    for x, z in ((-23.6, 17.4), (-15, 13.6), (-14.2, 17.4), (-18.6, 12.9), (-13.6, 11), (-4.4, 14.6), (0.6, 12.8), (3.2, 15.6), (14.6, 17.4), (22.8, 10.2), (22.6, 17.0), (19.4, 8.6), (-22.8, 11.2)):
        d(x, 0, z, int(random.integers(0, 360)), "chair", "table_small", "plant_tall", "trash_bin", "cone")
    for x, z in ((-20.2, 14.2), (-18.8, 15.4), (6.8, 11.6), (8, 12.8), (17.6, 6), (19.4, 7)):
        d(x, 0.28, z, int(random.integers(0, 360)), "chair", "stool", "carton", "bottle")


def weather():
    """Sixty summers: dark joints, worn lawn, wet feet, paint that comes off."""
    time = Weather(plan.boxes, plan.size)
    core = {STUCCO: (206, 196, 178), CONCRETE: (196, 192, 184), kit.BRICK: (198, 120, 88)}
    time.edges(lambda kind: core[kind], core, 0.6)
    time.dirt((255, 255, 255), 0.6, 0.85, 0.45, wall=0.35)
    time.weeds(0.4, (128, 154, 74), 0.2)
    stone = lambda x, z, y: abs(y) < 0.01 and (-24 < x < -12 and z < 10 or -12 < x < 15 and -10 < z < 8.4 or 4 < x < 20 and 8.6 < z < 16)
    time.scatter("joints", 34, (0.8, 1.6), alpha=0.85, where=stone)
    time.scatter("damp", 24, (1.2, 2.8), alpha=0.85, where=lambda x, z, y: stone(x, z, y) and -13 < x < 13 and -9.5 < z < 8.4)
    time.scatter("litter", 18, (1.0, 1.8), alpha=0.9, where=lambda x, z, y: abs(y) < 0.01)
    time.scatter("crackle", 10, (1.2, 2.2), alpha=0.55, where=stone)
    time.scatter("repair", 5, (1.2, 1.8), (236, 234, 228), 1, where=stone)
    # Sand that children carried out of the pit
    time.scatter("dust", 9, (1.2, 2.4), (238, 214, 170), 0.8, where=lambda x, z, y: abs(y) < 0.01 and x > 13 and -8 < z < 8)
    walls = (((-25, 0, -10.4), (-24.7, 2.6, 8.3), "+x"), ((-23.6, 0, -10), (-14.6, 2.7, 8), "-x"), ((-23.6, 0, -10), (-14.6, 2.7, 8), "-z"), ((-23.6, 0, -10), (-14.6, 2.7, 8), "+z"))
    for low, high, side in walls:
        face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
        for a in np.arange(face.start + 1.2, face.end - 1, 1.9):
            a += random.uniform(-0.6, 0.6)
            # Only where the wall is closed from the ground to the top and the ground in front of it is free
            if time.floor(*face.point(a, high[1], 0.15)) not in (0, None) or not all(time.is_solid(*face.point(a + b, y, -0.1)) for b in (-1.1, -0.5, 0, 0.5, 1.1) for y in (0.4, 1.3, 2.0, 2.5)):
                continue
            face.decal(str(random.choice(["streak_1", "streak_2"])), a, high[1] - 0.75, random.uniform(0.3, 0.8), 1.4, (226, 222, 210), random.uniform(0.3, 0.7), 0.004, random.random() < 0.5, "wear")
            if random.random() < 0.25 and side in ("+z", "+x") and low[1] == 0 and abs(face.plane) > 18:
                wide = random.uniform(0.6, 1.2)
                face.decal(str(random.choice(["loss_1", "loss_2", "loss_3"])), a + 0.5, random.uniform(0.5, 1.7), wide, wide * 0.8, (214, 196, 176), 1, 0.0035, random.random() < 0.5, "wear")
    # Longer grass where nobody mows: at the trees, the hedges and in single tufts
    rng = np.random.default_rng(88)
    for _ in range(700):
        x, z = rng.uniform(-24.3, 24), rng.uniform(-18.4, 18)
        size = rng.uniform(0.05, 0.12)
        if time.floor(x, 0.05, z) != 0 or time.is_solid(x, 0.1, z) or -24.9 < x < -13 and -19 < z < 11 or -13.2 < x < 15.2 and -10.8 < z < 8.6 or x > 14.8 and z < 4.8 or 3.2 < x < 20.2 and 8.2 < z < 16.6 or -13.2 < x < -4.8 and 10 < z < 16.6:
            continue
        tuft((x, 0, z), size, (126, 150, 72), rng)
    # and along the fences
    for _ in range(260):
        side = rng.integers(0, 4)
        x, z = ((rng.uniform(-24.8, -11.6), -18.93), (-24.93, rng.uniform(-18.8, -10.6)), (rng.uniform(-2.4, 9.2), 18.93), (24.93, rng.uniform(12, 18.8)))[side]
        tuft((x, 0, z), rng.uniform(0.07, 0.135), (136, 152, 78), rng)
    damage(time)


def damage(time):
    """What sixty summers, some winters without anybody and a few shots have done."""
    harm = edges.Damage(time)
    # A green line and lime where the water ends, on all sides of the basins that are free
    for x0, z0, x1, z1, bottom, level in ((-9, -6, 9, 2, -1.2, -0.16), (-9, 2, -1, 7, -0.6, -0.16), (-12.6, 10.6, -5.4, 16, -0.4, -0.14)):
        for side, low, high in (("+z", (x0, bottom, z0 - 1), (x1, 0, z0)), ("-z", (x0, bottom, z1), (x1, 0, z1 + 1)), ("+x", (x0 - 1, bottom, z0), (x0, 0, z1)), ("-x", (x1, bottom, z0), (x1 + 1, 0, z1))):
            face = Face(np.array(low, dtype=float), np.array(high, dtype=float), side)
            count = max(1, round((face.end - face.start) / 1.5))
            wide = (face.end - face.start) / count
            for i in range(count):
                a = face.start + (i + 0.5) * wide
                harm.on_wall(face, "algae", a, level - 0.12, wide, 0.46, (200, 235, 190), random.uniform(0.75, 1), 0.006, strict=False)
                harm.on_wall(face, "lime", a, level + 0.02, wide, 0.24, alpha=random.uniform(0.4, 0.8), out=0.008, strict=False)
    for x, z, y, size in ((-6, -4.9, -1.2, 1.5), (5.9, -2.6, -1.2, 1.3), (-2.6, -0.6, -1.2, 1.7), (-5.4, 4.0, -0.6, 1.4), (-7.6, 13.2, -0.4, 1.2), (3.2, -2.6, -1.2, 1.1)):
        ground("lost_tiles", x, z, size, size, 90 * int(random.integers(0, 4)), y, (206, 212, 210), sheet="scars")
        ground("damp", x + 0.6, z + 0.5, 1.6, 1.4, random.uniform(0, 360), y, (150, 190, 130), 0.6, "wear")
    # Tiles have come off the changing block, and what fell lies below
    block = Face(np.array((-23.6, 0, -10)), np.array((-14.6, 2.7, 8)), "+x")
    for a, y, size in ((-9.2, 0.6, 1.0), (-4.2, 0.55, 0.9), (2.6, 0.75, 1.2), (7.45, 0.5, 0.8)):
        block.decal("lost_tiles", a, y, size, size, (222, 220, 212), 1, 0.016, random.random() < 0.5, "scars")
        edges.crumbs(block, a - 0.5, a + 0.5, 0, [(186, 220, 228), (222, 220, 212), (186, 220, 228)], 7, 0.06, TILES)
    inner = Face(np.array((-14.8, 0, -10)), np.array((-14.6, 2.7, 8)), "-x")
    for a, y, size in ((-5, 0.7, 1.1), (3.6, 1.0, 0.9)):
        inner.decal("lost_tiles", a, y, size, size, (222, 220, 212), 1, 0.016, sheet="scars")
    # Rust below everything that is made of iron
    for z in (-5.4, -3.4, 2.0, 4.0):
        block.decal("rust_run", z, 0.72, 0.2, 0.85, alpha=0.85, out=0.0145, sheet="scars")
    brick, plaster = (206, 128, 96), (232, 222, 200)
    houses = [(low, high, kind) for low, high, kind in plan.boxes if kind in (STUCCO, kit.BRICK, CONCRETE) and high[1] - low[1] > 1.1 and max(high[0] - low[0], high[2] - low[2]) > 0.7]
    faces = [face for low, high, _ in houses for face in around(low, high)]
    harm.walls(faces, ("split_1", "split_2"), 0.15, (0.35, 0.5), 3.4, (1.0, 1.7), alpha=(0.75, 1))
    harm.walls(faces, "burst", 0.09, (0.9, 1.3), 0.5, (0.8, 1.9), (238, 230, 214))
    harm.walls(faces, ("bullet", "chip"), 0.32, (0.13, 0.22), 1.0, (0.5, 2.1), (238, 230, 214))
    harm.walls(faces, "flakes", 0.16, (0.8, 1.4), 0.9, (0.5, 1.9), (214, 204, 186))
    plastered = [face for low, high, kind in houses if kind == STUCCO for face in around(low, high)]
    harm.walls(plastered, ("loss_1", "loss_2", "loss_3"), 0.16, (0.7, 1.3), 0.8, (0.45, 1.7), (226, 158, 128), (1.0, 1.0), 0.0072, "wear")
    harm.walls(faces, "wet_run", 0.12, (0.3, 0.6), (0.9, 1.5), (1.4, 2.2), alpha=(0.5, 0.9))
    harm.walls(faces, "rust_run", 0.05, (0.2, 0.4), (0.6, 1.1), (1.4, 2.2))
    tints = {kit.BRICK: [brick, shade(brick, 0.85), (206, 200, 190)], CONCRETE: [(206, 202, 194), (176, 172, 164)], STUCCO: [plaster, shade(plaster, 0.9), brick]}
    harm.rubble(lambda kind: tints.get(kind, [plaster]), 0.3, (3, 8), kinds=tints)
    broken = Face(np.array((8.2, 0, -19.3)), np.array((15, 2.6, -19.14)), "+z")
    edges.crumbs(broken, 9.4, 13.8, 0, [plaster, brick, shade(brick, 0.8), (206, 200, 190)], 46, 0.12)
    for x, z in ((10.4, -18.1), (11.9, -18.0), (13.2, -18.2)):
        ground("gravel", x, z, 1.9, 1.2, random.uniform(-20, 20), tint=plaster, sheet="scars")
    # The painted wave fades and comes off, lockers and doors rust and have been shot at
    wave = Face(np.array((-11, 1.6, -18.7)), np.array((8, 4.3, -18.5)), "+z")
    for name, a, y, wide, high in (("flakes", -8.2, 2.9, 1.8, 1.6), ("flakes", 0.4, 3.3, 2.0, 1.5), ("flakes", 5.2, 2.5, 1.6, 1.4), ("split_1", -3.4, 3.0, 0.55, 2.3), ("burst", 3.6, 2.7, 1.5, 0.7), ("wet_run", -5.6, 3.7, 0.8, 1.1), ("wet_run", 7.0, 3.7, 0.6, 1.1)):
        wave.decal(name, a, y, wide, high, (222, 216, 204) if name == "flakes" else (255, 255, 255), 0.95, 0.0115, sheet="scars")
    wave.decal("loss_2", -1.7, 2.3, 1.3, 1.0, (226, 158, 128), 1, 0.0105, sheet="wear")
    lockers = Face(np.array((-23.4, 0, -10)), np.array((-22.99, 1.55, 8)), "+x")
    for a, y, wide, high in ((-8.5, 1.2, 0.36, 0.6), (-7.0, 0.45, 0.36, 0.65), (-5.9, 1.25, 0.36, 0.5), (-1.1, 0.5, 0.36, 0.7), (0.6, 1.2, 0.36, 0.6), (1.9, 0.45, 0.36, 0.65)):
        lockers.decal("rust_run", a, y, wide, high, alpha=0.75, out=0.006, sheet="scars")
    lockers.decal("burst", -0.2, 1.05, 1.2, 0.55, (150, 156, 152), 1, 0.008, sheet="scars")
    for x, side, i in ((-18.4, "+x", 2), (-20.4, "-x", 5), (-18.4, "+x", 8), (-20.4, "-x", 9)):
        shut = Face(np.array((x - 0.03, 0.12, -10)), np.array((x + 0.03, 2.0, 8)), side)
        middle = -9.6 + (i + 0.5) * 17.2 / 11
        shut.decal("rust_run", middle + 0.3, 0.42, 0.5, 0.55, alpha=0.8, out=0.005, sheet="scars")
        shut.decal("burst" if i % 3 else "flakes", middle - 0.1, 1.35, 0.9, 0.5, (190, 190, 184), 1, 0.006, sheet="scars")
    # Glass of the fridge in the kiosk, soot in the pump house, where a motor burned
    fridge = Face(np.array((15.6, 0, 10.2)), np.array((17.6, 1.95, 10.8)), "+z")
    fridge.decal("shatter", 17.1, 1.1, 0.78, 0.8, out=0.024, sheet="scars")
    ground("soot", 18.6, -13.2, 2.2, 2.2, 40, sheet="scars")
    Face(np.array((17.4, 0, -14.2)), np.array((19.0, 0.9, -12.6)), "+z").decal("soot", 17.9, 0.5, 0.9, 0.8, out=0.012, sheet="scars")
    kiosk_ice()
    dry = lambda x, z, y: abs(y) < 0.01
    stone = lambda x, z, y: dry(x, z, y) and (-24 < x < -12.6 and z < 10 or -12 < x < 15 and -10 < z < 8.2 or 4 < x < 20 and 8.6 < z < 16)
    for name in ("split_1", "split_2"):
        for _ in range(9):
            x, z = random.uniform(-23, 19), random.uniform(-17, 15)
            if stone(x, z, 0) and all(time.floor(x + a, 1e3, z + b) == 0 for a in (-1, 0, 1) for b in (-1, 0, 1)):
                ground(name, x, z, 0.5, 2.0, random.uniform(0, 360), sheet="scars", alpha=0.85)
    harm.ground("rubbish", 15, (0.8, 1.3), where=dry)
    harm.ground("gravel", 9, (0.7, 1.3), (222, 216, 204), 0.9, dry)
    harm.ground("lost_tiles", 3, (0.6, 0.9), (200, 196, 188), 1, lambda x, z, y: dry(x, z, y) and -13 < x < 15 and -10 < z < 8.4)
    # The wind gathers leaves and twigs at the foot of hedges and fences
    for x, z, yaw in ((-20.4, 18.0, 0), (-16.6, 18.05, 0), (-10.5, 18.05, 0), (-5.4, 18.05, 0), (1.2, 18.7, 0), (6.4, 18.65, 0), (12.2, 18.05, 0), (16.8, 18.05, 0), (21.6, 18.7, 0), (24.05, 8.4, 90), (24.65, 14.6, 90), (-24.65, -14, 90), (-24.65, 14.6, 90), (-20, -18.65, 180), (-15.2, -18.65, 180), (-10.7, 9.8, 0), (24.4, -6, 90)):
        ground("roots", x, z, 3.0, 0.62, yaw, sheet="scars")
        ground("litter", x + random.uniform(-0.5, 0.5), z + (0 if yaw % 180 else (-0.45 if z > 0 else 0.45)), 1.4, 1.1, random.uniform(0, 360), sheet="wear")
    for x, z, yaw, long in ((23.9, -2.4, 70, 0.95), (23.7, 0.6, 20, 0.7), (24.0, 2.7, 100, 0.8), (6.2, 17.7, 12, 0.8), (1.0, 17.6, -30, 0.6), (-6.4, -10.1, 14, 1.2), (3.4, -10.0, -8, 0.9)):
        level = 0.0 if abs(z) > 4.6 else -0.2
        edges.lying_board(x, z, yaw, level, long, 0.1, (206, 172, 134))
    # Loose cables below the roof of the changing block
    for a, b in ((-9.4, -6.2), (-6.2, -2.2), (0.4, 4.6)):
        edges.hanging(((-14.5, 2.66, a), (-14.5, 2.67, b)), 0.1, 0.011, (52, 50, 50), METAL)


def kiosk_ice():
    """The great cone above the kiosk has lost a piece, and paint runs down the wall below."""
    north = Face(np.array((11, 0, 10)), np.array((18, 2.7, 15)), "-z")
    north.decal("wet_run", 11.4, 2.1, 0.4, 1.1, alpha=0.8, out=0.008, sheet="scars")
    north.decal("burst", 16.0, 1.6, 1.3, 0.65, (244, 226, 170), 1, 0.008, sheet="scars")


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    for part in (land, fence, changing_block, seat_steps, diving_platform, pump_house, kiosk, lawn, starts, decoration):
        part()
    plan.joints()
    weather()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 20)
        return
    surroundings()
    edges.drop_unseen(plan)
    plan.finish(folder, rays, large=0.95, amount=0.014, high=0.02)


if __name__ == "__main__":
    main()
