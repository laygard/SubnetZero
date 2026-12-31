"""Builds the map "Skigebiet": a ski resort on a mountainside, with a hotel, a cable car, changing rooms and an open thermal bath.

Usage: python skigebiet.py <mods/base> [rays] [--plan picture.png]
Attackers come from the top station in the north, 4.8 m up. Defenders start in the valley in the south. The hotel hall is target A,
the thermal bath target B. West: the long slope. East: a forest path. In between: a bridge to the gallery of the hotel, and the changing rooms.
"""
import math
import sys

import numpy as np

import map_kit as kit
import scars
from geometry import quads
from map_kit import CONCRETE, DARK, FLOOR, GALVANIZED, METAL, WHITE, Face, around, mesh, shade
from map_plan import Plan
from map_scenery import RUBBLE, STUCCO, water
from plants import BARE
from skigebiet_parts import (BLUE, BROWN, CREAM, DARK_WOOD, FRESH, GREEN, GREY_WOOD, HONEY, RED, ROAD, SNOW, STONE, TILES, TIMBER, TRODDEN, WARM, balcony, bank, beams, bench,
                             boulder, cabin, chalet, chimney, cushion, entrance, firewood, groomer, hanger, logs, shell, ski_wall, slope, snow_roof, timber_skin)

WIDE, DEEP = 40, 34
TOP, MIDDLE, VALLEY, BASIN = 4.8, 2.0, 0.0, 1.2
plan = Plan("skigebiet", WIDE, DEEP, 19)
TURQUOISE, SAND = (150, 206, 208), (226, 218, 202)
HOTEL = (-26, -12, -6, 10)
WALLS = [timber_skin(3.2, 7.0), (0.0, 1.0, RUBBLE, STONE)]
ROOM = [(0.0, 1.25, TIMBER, HONEY)]
WOODEN = {"material": TIMBER, "tint": HONEY, "nose": (90, 74, 62)}
STONES = {"material": CONCRETE, "tint": (196, 198, 202)}


def land():
    """Three terraces. Below every flight of steps lies the lower ground."""
    paving = (TILES, SAND)
    side = (RUBBLE, STONE)
    pool = (TILES, TURQUOISE)
    plan.ground([
        (-WIDE, -DEEP, WIDE, DEEP, MIDDLE, SNOW, FRESH, side),
        # Trodden ways between the houses
        (-28.6, -22, -2, -12, MIDDLE, TRODDEN, FRESH, side), (-6, -14.6, 13, 10, MIDDLE, TRODDEN, FRESH, side), (34.4, -13.6, 40, 10, MIDDLE, TRODDEN, FRESH, side),
        (-40, -34, 40, -22, TOP, SNOW, FRESH, side), (-16, -34, 18.6, -22, TOP, TRODDEN, FRESH, side), (-29, -26.4, -16, -22, TOP, TRODDEN, FRESH, side), (18.6, -26.4, 34, -22, TOP, TRODDEN, FRESH, side),
        (-40, 14, 40, 34, VALLEY, SNOW, FRESH, side), (-20, 14, 28, 22.4, VALLEY, TRODDEN, FRESH, side), (-17.6, 21, 16, 29, VALLEY, ROAD, WHITE, side),
        (-40, 8, -29, 34, VALLEY, SNOW, FRESH, side),
        # Below the slopes and stairs
        (-40, -22, -29, -13.6, MIDDLE, SNOW, FRESH), (34.4, -22, 40, -13.6, MIDDLE, SNOW, FRESH), (-6.6, -22, -3, -14, MIDDLE, TRODDEN, FRESH),
        (-20, 10, -14, 14, VALLEY, SNOW, FRESH), (3, 10, 8.6, 14, VALLEY, SNOW, FRESH), (20.6, 10, 26.4, 14, VALLEY, SNOW, FRESH), (35.6, 10, 40, 14, VALLEY, SNOW, FRESH),
        # Rooms
        (*HOTEL, MIDDLE, TIMBER, shade(HONEY, 0.92)), (-2, -8, 8, 6, MIDDLE, FLOOR, (206, 208, 210)), (13, -22, 27.4, -9, MIDDLE, TILES, SAND),
        (12, -9, 34.4, 10, MIDDLE, *paving, pool), (13, -4.6, 21, 4.6, BASIN, *pool), (26, -3, 32.4, 5.6, BASIN, *pool),
        (19.4, -2, 21, 1, BASIN, *pool), (26, 0.4, 27.6, 3, BASIN, *pool)], step=2.0)


def low_wall(x0, z0, x1, z1, y0, y1, tint=STONE):
    """Wall of field stone under snow."""
    plan.solid((x0, y0, z0), (x1, y1, z1), RUBBLE, tint, 0, 2.0)
    cushion(x0, z0, x1, z1, y1, 0.12, 0.03, 1.0)


def piste():
    """The long way in the west."""
    slope(plan, -40, -22, -29, -13.6, MIDDLE, TOP, "-z")
    slope(plan, -40, 8, -29, 14, VALLEY, MIDDLE, "-z")
    low_wall(-29, -22, -28.6, -13, MIDDLE, 6.4)
    low_wall(-29, 8, -28.6, 14, VALLEY, 4.4)
    groomer(plan, -37, -8.6, -33.4, -5.4, MIDDLE)
    bank(plan, -32.6, 1, -30.4, 2, MIDDLE, 1.1)
    firewood(plan, -38.6, 3.4, -36.4, 4.4, MIDDLE, 1.1)
    bank(plan, -32, -26, -30, -25, TOP, 1.1)
    ticket_hut(-35.6, 17, -33.8, 19, VALLEY, 2.6, "+x")


def ticket_hut(x0, z0, x1, z1, y, high, front):
    """Small hut where the lift passes are sold."""
    low, top = plan.hidden((x0, y, z0), (x1, y + high, z1), TIMBER)
    mesh.box(low, top, TIMBER, BROWN, 0.01, 1.4, ("-y",))
    for face in around(low, top):
        name = ("+" if face.sign > 0 else "-") + "xz"[face.axis // 2]
        middle, length = (face.start + face.end) / 2, face.end - face.start
        for a in (face.start, face.end - 0.1):
            face.box(a, y, a + 0.1, y + high, 0, 0.04, TIMBER, DARK_WOOD, 0)
        if name == front:
            face.box(middle - length * 0.36, y + 1.0, middle + length * 0.36, y + 1.05, 0, 0.14, TIMBER, HONEY, 0)
            face.flat(middle - length * 0.33, y + 1.08, middle + length * 0.33, y + 1.95, 0.012, "window", (54, 60, 64))
            face.box(middle - length * 0.33, y + 1.95, middle + length * 0.33, y + 2.02, 0, 0.05, TIMBER, DARK_WOOD, 0)
            face.box(middle - length * 0.4, y + 2.12, middle + length * 0.4, y + 2.42, 0, 0.05, METAL, BLUE, 0.01)
        elif length > 1.4:
            face.flat(middle - 0.3, y + 1.2, middle + 0.3, y + 1.8, 0.012, "window", (54, 60, 64))
            for p, q, c, d in ((middle - 0.36, middle - 0.3, 1.14, 1.86), (middle + 0.3, middle + 0.36, 1.14, 1.86), (middle - 0.36, middle + 0.36, 1.8, 1.86), (middle - 0.36, middle + 0.36, 1.14, 1.2)):
                face.box(p, y + c, q, y + d, 0, 0.04, TIMBER, DARK_WOOD, 0)
    cushion(x0, z0, x1, z1, y + high, 0.12, 0.07)


def parapet(x0, z0, x1, z1, y):
    """Railing of the gallery: boards between posts."""
    low, high = plan.hidden((x0, y, z0), (x1, y + 0.95, z1), TIMBER)
    along = x1 - x0 > z1 - z0
    a0, a1, b = (x0, x1, (z0 + z1) / 2) if along else (z0, z1, (x0 + x1) / 2)

    def block(p, q, y0, y1, half, tone):
        mesh.box(*(((p, y0, b - half), (q, y1, b + half)) if along else ((b - half, y0, p), (b + half, y1, q))), TIMBER, tone, 0)

    count = round((a1 - a0) / 0.21)
    for i in range(count):
        p, q = a0 + (a1 - a0) * i / count, a0 + (a1 - a0) * (i + 1) / count
        block(p + 0.008, q - 0.008, y - 0.14, y + 0.86, 0.025, shade(HONEY, kit.random.uniform(0.82, 1.0)))
    block(a0, a1, y - 0.12, y + 0.86, 0.012, shade(BROWN, 0.6))
    for h in (y + 0.1, y + 0.6):
        block(a0, a1, h, h + 0.09, 0.055, shade(BROWN, 0.9))
    block(a0, a1, y + 0.86, y + 0.95, 0.1, DARK_WOOD)
    for a in np.linspace(a0 + 0.06, a1 - 0.06, max(2, round((a1 - a0) / 2.6) + 1)):
        block(a - 0.06, a + 0.06, y - 0.14, y + 0.92, 0.08, DARK_WOOD)


def deck(x0, z0, x1, z1, y, along):
    plan.solid((x0, y - 0.25, z0), (x1, y, z1), TIMBER, shade(HONEY, 0.86), 0, 2.0, "base:platform")
    beams(x0, z0, x1, z1, y - 0.25, along, 1.3, 0.14, 0.13)


def ceiling(x0, z0, x1, z1, y, along, tint=WARM, gap=2.4):
    plan.hidden((x0, y, z0), (x1, y + 0.3, z1), "canopy")
    mesh.box((x0 + 0.05, y, z0 + 0.05), (x1 - 0.05, y + 0.18, z1 - 0.05), TIMBER, tint, 0, 2.4, ("+y",))
    beams(x0, z0, x1, z1, y, along, gap)


def hotel():
    """Target A: a hall with an open fire, two storeys high, and a gallery along two of its walls."""
    x0, z0, x1, z1 = HOTEL
    # The gallery has the plaster of the upper storey behind it
    inside = [*ROOM, (2.8, 4.0, TIMBER, HONEY)]
    shell(plan, x0, z0, x1, z0 + 0.4, 2, 9, [(-24.6, -22.8, 0, 2.3), (-18.6, -16.6, 2.8, 5.2)], {"-z": WALLS, "+z": inside}, closed=[(-23.6, -21.2, 3.9, 5.4), (-14.8, -12.4, 3.9, 5.4), (-10.6, -8.2, 3.9, 5.4)], snow=False)
    shell(plan, x0, z1 - 0.4, x1, z1, 2, 9, [(-18, -15.6, 0, 2.4), (-23.6, -21.8, 0.95, 2.1)], {"+z": WALLS, "-z": ROOM}, closed=[(-18.4, -15.2, 3.9, 5.4)], snow=False)
    shell(plan, x0, z0 + 0.4, x0 + 0.4, z1 - 0.4, 2, 9, [(-1.4, 1, 0, 2.4), (5, 6.8, 0.95, 2.1)], {"-x": WALLS, "+x": ROOM}, closed=[(-8.8, -6.4, 3.9, 5.4), (-4.6, -2.2, 3.9, 5.4), (1.8, 4.2, 3.9, 5.4), (5.8, 8.2, 3.9, 5.4)], snow=False)
    shell(plan, x1 - 0.4, z0 + 0.4, x1, z1 - 0.4, 2, 9, [(-3.6, -1.4, 0, 2.4), (-7.4, -5.4, 3.75, 5)], {"+x": WALLS, "-x": inside}, closed=[(-10.6, -8.6, 3.75, 5), (1.2, 3.6, 3.9, 5.4), (5.0, 7.4, 3.9, 5.4)], snow=False)
    ceiling(x0 + 0.4, z0 + 0.4, x1 - 0.4, z1 - 0.4, 8.8, "x")
    # Somebody who jumps on the railing of the gallery reaches this beam
    plan.hidden((-19.6, 8.5, -8.3), (-9.4, 8.8, -7.9), "canopy")
    ridge = snow_roof(x0, z0, x1, z1, 9.0, "z", 0.36, 1.0, 0.4)
    chimney(-20.7, -3.8, 10, ridge + 0.6)
    deck(-19.6, z0 + 0.4, x1 - 0.4, -8, TOP, "z")
    deck(-9.4, -8, x1 - 0.4, 0.4, TOP, "x")
    plan.stairs(-9.4, 0.4, -7.4, 6, 2, TOP, "-z", **WOODEN)
    plan.stairs(-24.4, -11.6, -19.6, -9.6, 2, TOP, "+x", **WOODEN)
    parapet(-19.6, -8.2, -12, -8, TOP)
    parapet(-9.6, -8, -9.4, -2.6, TOP)
    fireplace(-21.6, -4.6, -19.8, -3)
    reception(-15.4, 4.4, -12.4, 5.4)
    bench(plan, -12.2, -6.4, -11.2, -4, 2, snowy=False, cushions=(150, 52, 44))
    bench(plan, -23.4, 4, -21.4, 4.8, 2, snowy=False, cushions=(72, 98, 84))
    lift(-13.6, 7, -9.8, 9.6)
    balcony(Face(np.array((x0, 2.0, z0)), np.array((x1, 9.0, z1)), "-x"), -9.6, 9.0, 5.4)


def fireplace(x0, z0, x1, z1):
    """Open on two sides, with a chimney of field stone up to the ceiling."""
    plan.hidden((x0, 2, z0), (x1, 8.8, z1), "canopy")
    middle = (z0 + z1) / 2
    mesh.box((x0 - 0.0, 2, z0), (x1, 2.45, z1), RUBBLE, STONE, 0.01, None, ("-y",))
    for a, b in ((z0, z0 + 0.3), (z1 - 0.3, z1)):
        mesh.box((x0, 2.45, a), (x1, 3.35, b), RUBBLE, STONE, 0, None)
    mesh.box((x0, 3.35, z0), (x1, 4.4, z1), RUBBLE, STONE, 0, 1.2)
    mesh.box((x0 - 0.06, 3.3, z0 - 0.06), (x1 + 0.06, 3.46, z1 + 0.06), TIMBER, DARK_WOOD, 0.01)
    mesh.box((x0 + 0.06, 4.4, z0 + 0.06), (x1 - 0.06, 8.8, z1 - 0.06), RUBBLE, STONE, 0, 1.6)
    mesh.box(((x0 + x1) / 2 - 0.05, 2.45, z0 + 0.3), ((x0 + x1) / 2 + 0.05, 3.35, z1 - 0.3), CONCRETE, (54, 50, 48), 0)
    for s in (-1, 1):
        # Glowing logs behind a low grate
        x = (x0 + x1) / 2 + s * 0.45
        for k, (dz, turn) in enumerate(((-0.22, 0.2), (0.2, -0.25), (0.0, 0.5))):
            way = np.array((math.sin(turn) * 0.3, 0.02 * k, math.cos(turn) * 0.3))
            place = np.array((x, 2.55 + 0.1 * (k == 2), middle + dz * 0.5))
            mesh.rod(place - way, place + way, 0.06, BARE, (70, 52, 42), 7)
        # The flames above it are in "fires" of the light of the map
        mesh.box((x - 0.24, 2.46, middle - 0.42), (x + 0.24, 2.49, middle + 0.42), BARE, (34, 28, 26), 0)
        front = x1 - 0.05 if s > 0 else x0 + 0.05
        for z in np.linspace(z0 + 0.38, z1 - 0.38, 7):
            mesh.rod((front, 2.45, z), (front, 2.75, z), 0.012, METAL, DARK, 5, False)
        mesh.rod((front, 2.75, z0 + 0.32), (front, 2.75, z1 - 0.32), 0.014, METAL, DARK, 5, False)


def reception(x0, z0, x1, z1):
    """Desk with a panelled front. Behind it is the way to the lift."""
    low, high = plan.hidden((x0, 2, z0), (x1, 3.1, z1), TIMBER)
    mesh.box(low + (0.05, 0, 0.05), high - (0.05, 0.07, 0.05), TIMBER, BROWN, 0, 1.5, ("-y",))
    mesh.box((x0 - 0.04, 3.03, z0 - 0.04), (x1 + 0.04, 3.1, z1 + 0.04), TIMBER, DARK_WOOD, 0.012)
    for face in around(low + (0.05, 0, 0.05), high - (0.05, 0.07, 0.05)):
        count = max(1, round((face.end - face.start) / 0.75))
        for i in range(count):
            a, b = (face.start + (face.end - face.start) * k / count for k in (i, i + 1))
            for p, q, c, d in ((a, a + 0.07, 2.0, 3.03), (b - 0.07, b, 2.0, 3.03), (a + 0.07, b - 0.07, 2.94, 3.03), (a + 0.07, b - 0.07, 2.0, 2.14)):
                face.box(p, c, q, d, 0, 0.03, TIMBER, HONEY, 0)


def lift(x0, z0, x1, z1):
    """The block with the lift and the rooms of the staff."""
    low, high = plan.hidden((x0, 2, z0), (x1, 8.8, z1), STUCCO)
    mesh.box(low, high, STUCCO, CREAM, 0, 2.0, ("-y", "+y"))
    for face in around(low, high):
        face.box(face.start, 2, face.end, 3.25, 0, 0.02, TIMBER, HONEY, 0, 2.0)
        face.box(face.start, 3.25, face.end, 3.31, 0, 0.04, TIMBER, DARK_WOOD, 0)
    front = Face(low, high, "-z")
    for a in (x0 + 1.0, x1 - 1.0):
        front.box(a - 0.66, 2, a + 0.66, 4.3, 0.02, 0.06, METAL, (120, 104, 76), 0)
        for s in (-1, 1):
            front.box(a + min(0, s * 0.55) + 0.006, 2.02, a + max(0, s * 0.55) - 0.006, 4.2, 0.03, 0.075, METAL, (186, 184, 178), 0)
        front.box(a - 0.16, 4.36, a + 0.16, 4.5, 0.02, 0.05, METAL, DARK, 0)
        front.box(a - 0.05, 4.4, a + 0.05, 4.46, 0.05, 0.055, "led", WHITE, 0)
    entrance(Face(low, high, "-x"), 8.3, 2, BROWN, 0.95)


def courtyard():
    """Behind the hotel. The bridge leads from the top station right onto the gallery."""
    deck(-18.8, -22, -16.4, -12, TOP, "x")
    for x in (-18.8, -16.52):
        mesh.box((x, TOP - 0.3, -22), (x + 0.12, TOP + 0.12, -12), TIMBER, DARK_WOOD, 0, 2.4)
        cushion(x, -22, x + 0.12, -12.05, TOP + 0.11, 0.03, 0.0, 1.5)
    plan.stairs(-6.6, -22, -3, -14, 2, TOP, "-z", **STONES)
    low_wall(-28.6, -22.4, -18.8, -22, TOP, 5.8)
    low_wall(-16.4, -22.4, -6.6, -22, TOP, 5.8)
    firewood(plan, -13, -18.6, -10.6, -17, 2, 2.4)
    firewood(plan, -26, -16.4, -24, -15.4, 2, 1.1)
    chalet(plan, -2, -22, 13, -14.6, 2, 9, {"+z": 2, "-x": 2, "-z": TOP}, BLUE, tint=WARM, doors=[("+z", 2.6)], icicles=False, balconies=[("+z", 4.6, 11.8, 5.4)])


def station():
    """The cable car in the middle: a cabin stands ready in the hall."""
    outer = [(1.0, 5.0, TIMBER, (232, 206, 176))]
    inner = [(0.0, 1.4, STUCCO, (186, 204, 206))]
    shell(plan, -2, -8, -1.6, 6, 2, 7, [(-5.4, -3, 0, 2.4), (2.6, 4.4, 0.95, 2.1)], {"-x": outer, "+x": inner}, closed=[(-1.6, 1.4, 3.0, 4.2)], snow=False)
    shell(plan, 7.6, -8, 8, 6, 2, 7, [(1.6, 4, 0, 2.4)], {"+x": outer, "-x": inner}, closed=[(-6, -3.4, 3.0, 4.2), (-2.4, 0.2, 3.0, 4.2)], snow=False)
    shell(plan, -1.6, -8, 7.6, -7.6, 2, 7, [(3.4, 6.4, 0, 2.6)], {"-z": outer, "+z": inner}, closed=[(-0.8, 2.0, 3.0, 4.2)], snow=False)
    shell(plan, -1.6, 5.6, 7.6, 6, 2, 7, [(-0.8, 2, 0, 2.6)], {"+z": outer, "-z": inner}, closed=[(3.4, 6.4, 3.0, 4.2)], snow=False)
    ceiling(-1.6, -7.6, 7.6, 5.6, 6.8, "x", GREY_WOOD, 3)
    snow_roof(-2, -8, 8, 6, 7, "z", 0.34, 0.8, 0.36)
    plan.hidden((1.4, 2, -3.4), (4.6, 4.4, 1.2), "canopy")
    mesh.box((1.5, 2, -3.3), (4.5, 2.3, 1.1), CONCRETE, (120, 122, 124), 0)
    cabin(3.0, 2.28, -1.1, 1.5, 2.2, 2.08, RED)
    hanger(3.0, 4.35, -1.1, 6.0)
    plan.hidden((2.85, 4.4, -1.85), (3.15, 6.0, -0.35), "canopy")
    mesh.lathe((3.0, 6.05, 2.6), (0, 1, 0), [(0, 1.55), (0.06, 1.62), (0.12, 1.5), (0.2, 1.5), (0.26, 1.62), (0.32, 1.55), (0.32, 0.25), (0, 0.25)], METAL, (214, 168, 48), 32)
    mesh.rod((3.0, 5.7, 2.6), (3.0, 6.8, 2.6), 0.2, METAL, DARK, 14)
    for s in (-1.55, 1.55):
        mesh.rod((3.0 + s, 6.2, 2.6), (3.0 + max(s, 0), 6.2, -7.6), 0.022, METAL, (54, 54, 56), 5, False)
    kit.frame_lines(1.0, -3.8, 5.0, 1.6, 0.12, kit.MARK_YELLOW, 2)
    # Portal on the roof, where the rope leaves for the mountain
    for x in (1.6, 4.4):
        mesh.beam((x, 7.6, -5.6), (x, 11.0, -7.6), 0.28, 0.28, METAL, GALVANIZED)
        mesh.beam((x, 7.4, -7.7), (x, 11.0, -7.6), 0.28, 0.28, METAL, GALVANIZED)
        mesh.lathe((x - 0.1, 10.9, -7.7), (1, 0, 0), [(0, 0.45), (0.05, 0.36), (0.15, 0.36), (0.2, 0.45)], METAL, (214, 168, 48), 18)
    mesh.beam((1.4, 10.6, -7.6), (4.6, 10.6, -7.6), 0.24, 0.24, METAL, GALVANIZED)
    bench(plan, -5, -0.6, -3.4, 0.4, 2)
    bank(plan, -5.4, -10.4, -3.2, -9.6, 2, 1.1)
    ski_wall(plan, 9.2, -8.6, 10.2, -5, 2)
    firewood(plan, 9.4, 7.6, 11.6, 8.6, 2, 1.1)


def lockers(x0, z0, x1, z1, high):
    """Row of lockers with doors on both sides."""
    low, top = plan.hidden((x0, 2, z0), (x1, 2 + high, z1), "base:metal")
    mesh.box(low + (0.01, 0.06, 0.01), top - (0.01, 0, 0.01), METAL, (206, 208, 206), 0, 1.2)
    mesh.box(low + (0.05, 0, 0.05), (x1 - 0.05, 2.08, z1 - 0.05), METAL, DARK, 0)
    count = round((x1 - x0) / 0.4)
    rows = 2 if high > 2 else 1
    for side in ("-z", "+z"):
        face = Face(low, top, side)
        for i in range(count):
            for j in range(rows):
                a, b = (x0 + (x1 - x0) * k / count for k in (i, i + 1))
                c, d = 2.1 + (high - 0.12) * j / rows, 2.1 + (high - 0.12) * (j + 1) / rows - 0.02
                tone = shade(((88, 146, 158), (214, 166, 92))[(i + j) % 5 == 0], kit.random.uniform(0.94, 1.04))
                face.box(a + 0.012, c, b - 0.012, d, -0.01, 0.012, METAL, tone, 0)
                face.box(b - 0.07, (c + d) / 2 - 0.05, b - 0.045, (c + d) / 2 + 0.05, 0.012, 0.03, METAL, DARK, 0)
                for k in range(3):
                    face.flat(a + 0.12, d - 0.12 - k * 0.04, b - 0.12, d - 0.105 - k * 0.04, 0.0135, METAL, (40, 60, 66))


def changing_rooms():
    """Covered way from the top station down into the bath."""
    outer, inner = [(0.0, 0.8, RUBBLE, STONE), (0.8, 6.6, TIMBER, (240, 212, 180))], [(0.0, 2.3, TILES, (178, 214, 214))]
    plan.stairs(13.4, -22, 17, -15.6, 2, TOP, "-z", **STONES)
    shell(plan, 13, -22, 13.4, -9, 2, 8.6, [(-12.4, -10.4, 0, 2.4)], {"-x": outer, "+x": inner}, snow=False)
    shell(plan, 27, -22, 27.4, -9, 2, 8.6, (), {"-x": inner}, snow=False)
    shell(plan, 13.4, -22.4, 27, -22, TOP, 8.6, [(13.8, 17, 0, 2.4)], {"-z": [(0.0, 3.8, TIMBER, (240, 212, 180))]}, closed=[(18.4, 20.8, 1.2, 2.2), (22.6, 25, 1.2, 2.2)], snow=False)
    shell(plan, 13.4, -9.4, 27, -9, 2, 8.6, [(22.6, 25, 0, 2.4), (15.6, 17.6, 0.95, 2.1)], {"+z": outer, "-z": inner}, closed=[(18.6, 21.4, 3.2, 4.4)], snow=False)
    shell(plan, 18.6, -22, 19, -13, 2, 8, (), {"-x": inner, "+x": inner}, snow=False)
    ceiling(13.4, -22, 27, -9.4, 7.8, "z", (226, 220, 206), 2.8)
    snow_roof(13, -22.4, 27.4, -9, 8.6, "x", 0.34, 0.5, 0.36, icicles=False)
    lockers(20.4, -14.6, 24, -13.8, 1.8)
    lockers(19, -18.8, 23.4, -18, 2.4)


def tiled(x0, z0, x1, z1, y, high, tint=TURQUOISE, bench_=False):
    """Block with tiles, warm to sit on."""
    plan.solid((x0, y, z0), (x1, y + high - 0.06, z1), TILES, tint, 0.02, 1.0, "base:tiles")
    plan.boxes[-1] = (np.array((x0, y, z0), dtype=float), np.array((x1, y + high, z1), dtype=float), "base:tiles")
    mesh.box((x0 - 0.03, y + high - 0.06, z0 - 0.03), (x1 + 0.03, y + high, z1 + 0.03), TIMBER if bench_ else CONCRETE, HONEY if bench_ else (222, 220, 214), 0.012)


def bath():
    """Target B: hot water under the open sky, 80 cm below the floor around it."""
    outer = [(0.0, 1.0, RUBBLE, STONE), (1.0, 4.6, TIMBER, (240, 212, 180))]
    inner = [(0.0, 1.3, TILES, (150, 198, 202)), (3.4, 4.6, TIMBER, (240, 212, 180))]
    shell(plan, 12, -9, 12.4, 10, 2, 7, [(6, 8.6, 0, 3), (-7.4, -5.6, 0, 3)], {"-x": outer, "+x": inner})
    shell(plan, 12.4, 9.6, 34.4, 10, 2, 7, [(22, 25, 0, 3)], {"-z": inner, "+z": outer})
    shell(plan, 34, -9, 34.4, 9.6, 2, 7, [(6.2, 8.4, 0, 3), (-5, -2.4, 0.95, 2.4)], {"+x": outer, "-x": inner})
    shell(plan, 27.4, -9.4, 34, -9, 2, 5, (), {"+z": [(0.0, 1.3, TILES, (150, 198, 202))]})
    plan.stairs(19.4, -2, 21, 1, BASIN, 2, "+x", material=TILES, tint=SAND)
    plan.stairs(26, 0.4, 27.6, 3, BASIN, 2, "-x", material=TILES, tint=SAND)
    tiled(18.6, -6.6, 21.2, -5.8, 2, 1.1, bench_=True)
    tiled(22, 5.4, 23, 7.4, 2, 1.1)
    tiled(14, 6.2, 15.2, 7.4, 2, 1.1)
    tiled(29, -7.2, 31.4, -6.2, 2, 1.1, bench_=True)
    tiled(24.2, 3.6, 25.4, 5.2, 2, 2.4)
    tiled(15.8, -0.8, 17.4, 0.8, BASIN, 3)
    fountain()
    for x0, z0, x1, z1 in ((13, -4.6, 21, 4.6), (26, -3, 32.4, 5.6)):
        water(x0, z0, x1, z1, 1.64)
        # Rim of light stone, and lamps below the water
        for a, b, c, d in ((x0 - 0.3, z0 - 0.3, x1 + 0.3, z0), (x0 - 0.3, z1, x1 + 0.3, z1 + 0.3), (x0 - 0.3, z0, x0, z1), (x1, z0, x1 + 0.3, z1)):
            mesh.sheet((a, 2.006, d), (1, 0, 0), (0, 0, -1), c - a, d - b, CONCRETE, (226, 224, 216), 2.0)
        for x in np.arange(x0 + 1.2, x1 - 0.5, 2.2):
            for z, s in ((z0, 1), (z1, -1)):
                mesh.lathe((x, 1.42, z + s * 0.003), (0, 0, s), [(0, 0.11), (0.015, 0.1), (0.016, 0.001)], "lamp", (190, 235, 255), 14, False)


def fountain():
    """Water runs from bronze pipes in the pillar of the pool."""
    for x, z, way in ((15.8, 0, (-1, 0)), (17.4, 0, (1, 0)), (16.6, -0.8, (0, -1)), (16.6, 0.8, (0, 1))):
        start = np.array((x, 3.3, z))
        out = np.array((way[0], 0, way[1]), dtype=float)
        mesh.rod(start - out * 0.05, start + out * 0.08, 0.05, METAL, (150, 112, 62), 10)
        side = np.cross(out, (0, 1, 0)) * 0.12
        rows = [(start + out * (0.05 + 0.09 * t) - np.array((0, 1.66 * t * t, 0))) for t in np.linspace(0, 1, 7)]
        for sign in (1, -1):
            points = np.array([[p - side * (1 - 0.3 * i / 6), p + side * (1 - 0.3 * i / 6)] for i, p in enumerate(rows)]).reshape(-1, 3)
            mesh.add("water", points, np.tile(out * sign, (len(points), 1)), quads(np.arange(14).reshape(7, 2)), (230, 245, 250))


def forest_path():
    """The way in the east, between the bath and the trees."""
    slope(plan, 34.4, -22, 40, -13.6, MIDDLE, TOP, "-z")
    slope(plan, 35.6, 10, 40, 14, VALLEY, MIDDLE, "-z", TRODDEN)
    shell(plan, 34, -22, 34.4, -9, 2, 8.6, (), {"+x": [(0.0, 1.0, RUBBLE, STONE), (3.2, 6.6, TIMBER, BROWN)]}, snow=False)
    chalet(plan, 27.4, -22, 34, -9.4, 2, 8.6, {"-z": TOP}, GREEN, icicles=False)
    boulder(plan, 37.3, -6.8, 39.7, -4.4, 2, 2.6)
    logs(plan, 35, 1.6, 37, 2.4, 2, 1.1)
    low_wall(34.4, 10, 35.6, 14, VALLEY, 5)


def valley():
    """Start of the defenders: the village street."""
    for x0, x1 in ((-20, -14), (3, 8.6), (20.6, 26.4)):
        plan.stairs(x0, 10, x1, 14, VALLEY, MIDDLE, "-z", **STONES)
    chalet(plan, -28.6, 10, -20, 14, 0, 7, {"+z": 0, "+x": 2, "-z": 2}, RED, doors=[("+z", -23.2)])
    chalet(plan, -14, 10, -2.6, 14, 0, 7, {"+z": 0, "-x": 2, "-z": 2}, GREEN, tint=WARM, doors=[("+z", -5.2)], balconies=[("+z", -10.2, -3.4, 3.6)], roof=False)
    chalet(plan, -2.6, 10, 3, 14, 0, 7, {"+z": 0, "+x": 2, "-z": 2}, RED, tint=CREAM, doors=[("+z", 1.6)], roof=False)
    snow_roof(-14, 10, 3, 14, 7, "x")
    chalet(plan, 8.6, 10, 20.6, 14, 0, 7, {"+z": 0, "-x": 2, "+x": 2, "-z": 2}, BLUE, tint=(224, 208, 190), doors=[("+z", 17.8)], balconies=[("+z", 13.4, 20.2, 3.6)])
    chalet(plan, 26.4, 10, 34.4, 14, 0, 7, {"+z": 0, "-x": 2}, RED, tint=WARM, doors=[("+z", 28.6)])
    chalet(plan, -24, 21, -17.6, 34, 0, 7, {"-z": 0, "+x": 0, "-x": 0}, BLUE, look="wood", doors=[("+x", 25.2)], stone=1.0, balconies=[("+x", 27.4, 33, 3.6)])
    chalet(plan, -14, 14, -10.6, 18.6, 0, 7, {"+z": 0, "+x": 0, "-x": 0}, RED, look="wood", stone=1.0, boards=(200, 166, 138))
    chalet(plan, 9.6, 14, 13, 22.4, 0, 7, {"+z": 0, "+x": 0, "-x": 0}, GREEN, tint=CREAM, doors=[("-x", 18.4)])
    chalet(plan, 16, 20, 20.4, 34, 0, 7, {"-z": 0, "+x": 0, "-x": 0}, GREEN, look="wood", stone=1.0, doors=[("-x", 25.6)])
    bank(plan, -5, 17, -2, 18, 0, 1.1)
    ticket_hut(29, 20, 31.4, 22, 0, 2.4, "-x")
    firewood(plan, -29, 24, -26.6, 25, 0, 1.1)


def summit():
    """Start of the attackers at the top station."""
    boards = (196, 168, 144)
    chalet(plan, -21, -34, -16, -26.4, TOP, 11, {"+z": TOP, "+x": TOP, "-x": TOP}, RED, doors=[("+z", -18.5)], boards=boards)
    chalet(plan, -27, -28.4, -23.6, -22, TOP, 11, {"-z": TOP, "+x": TOP, "-x": TOP, "+z": TOP}, GREEN, look="wood", stone=1.0, boards=boards)
    chalet(plan, 18.6, -34, 23, -26.4, TOP, 11, {"+z": TOP, "+x": TOP, "-x": TOP}, BLUE, tint=WARM, doors=[("-x", -28)])
    chalet(plan, 25.6, -28.4, 29, -22.4, TOP, 11, {"-z": TOP, "+x": TOP, "-x": TOP, "+z": TOP}, RED, look="wood", stone=1.0)
    bench(plan, -6.4, -25.4, -4, -24.6, TOP)
    # Behind the low house in the east, out of sight from the start
    logs(plan, 30.4, -26.6, 32.6, -25.6, TOP, 1.1)
    ticket_hut(33, -30, 35, -28, TOP, 2.4, "-x")


def marks():
    plan.zone("site_a", (-16.4, 3.1, -0.4), (8, 2.2, 8))
    plan.zone("site_b", (23.6, 3.1, 0.8), (7, 2.2, 8))
    plan.zone("buy_attack", (-1, 6.3, -29.4), (24, 3, 9))
    plan.zone("buy_defend", (-1, 1.5, 28), (26, 3, 11))
    kit.ground("a", -16.4, -0.4, 2.4, 2.4, 180, 2, sheet="markings", tint=(214, 60, 44), alpha=0.75)
    kit.ground("b", 23.6, 0.8, 2.4, 2.4, 180, 2, sheet="markings", tint=(214, 60, 44), alpha=0.75)
    for i in range(6):
        for k in range(3):
            plan.spawn(-4.6 + i * 1.7, -32.4 + k * 2, 180, "attack")
            plan.spawn(-6.6 + i * 1.7, 21.4 + k * 2, 0, "defend")
    for x, z in ((-36, -28), (30, -31), (-34, 26), (32, 29), (-37, -1), (37.4, 6), (-24, -17), (10, -3), (-4, 7), (24, -11.6), (8, -12.4), (31, 7.6), (-10, -2.6)):
        plan.spawn(x, z, int(round(math.degrees(math.atan2(x, z)))) % 360)


def main():
    folder = sys.argv[1]
    samples = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    mesh.weld = True
    for part in (land, piste, hotel, courtyard, station, changing_rooms, bath, forest_path, valley, summit, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    import skigebiet_look
    skigebiet_look.dress(plan)
    plan.finish(folder, samples, large=2.4, narrow=5.0, amount=0.012, high=0.0)


if __name__ == "__main__":
    main()
