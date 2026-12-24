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

import map_kit as kit
from map_kit import CONCRETE, WOOD, ground, mesh, shade
from map_plan import Plan
from map_scenery import PAVING, RUBBLE, SAND, STUCCO

WHITE, OCHRE, STONE, SANDY = (246, 240, 226), (232, 206, 160), (238, 226, 202), (232, 218, 196)
RIVER, CELLAR, TERRACE, GALLERY, LEDGE = -1.2, -1.8, 1.2, 2.8, 3.2
A, B = (14.2, 13.6), (13.4, -20.2)
plan = Plan("wadi", 38, 34, 14)


def land():
    bank = (STUCCO, shade(OCHRE, 0.9))
    vault = (STUCCO, shade(WHITE, 0.8))
    dark = shade(STONE, 0.8)
    plan.ground([
        (-38, -34, 38, 34, 0, SAND, SANDY, bank),
        (-29, -6.5, 29, 5.5, 0, PAVING, STONE), (3, -13, 12, -6.5, 0, PAVING, STONE), (1, 5.5, 8, 20, 0, PAVING, STONE), (6.5, -28, 21, -13, 0, PAVING, shade(STONE, 0.96)),
        (1, -26, 6.5, -19, 0, PAVING, shade(STONE, 0.9)), (20.4, 8.9, 29, 20, 0, PAVING, STONE),
        (-38, 20, 27, 34, RIVER, SAND, shade(SANDY, 0.95), bank),
        (-27, -25, 1, -22, CELLAR, PAVING, dark, vault), (-17.5, -27, -13, -20.4, CELLAR, PAVING, dark, vault), (-12, -22, -9, -18.4, CELLAR, PAVING, dark, vault),
        (8, 8.9, 20.4, 18.4, TERRACE, PAVING, STONE, (RUBBLE, STONE)),
    ])
    # Down to the river
    plan.stairs(-37, 20, -31, 22.1, RIVER, 0, "-z", PAVING, STONE)
    plan.stairs(-15, 20, -12.4, 22.1, RIVER, 0, "-z", PAVING, STONE)
    plan.stairs(1, 20, 4.6, 22.1, RIVER, 0, "-z", PAVING, STONE)
    plan.stairs(24.9, 20.6, 27, 27, RIVER, 0, "+x", PAVING, STONE)
    # Terrace
    plan.stairs(6.2, 11, 8, 15.4, 0, TERRACE, "+x", PAVING, STONE)
    plan.stairs(20.4, 11, 22.2, 15.4, 0, TERRACE, "-x", PAVING, STONE)
    plan.stairs(11.6, 18.4, 15, 20, 0, TERRACE, "-z", PAVING, STONE, rise=0.24)
    plan.stairs(11.6, 20, 15, 22.1, RIVER, 0, "-z", PAVING, STONE)
    # Cellar: entrance in the west, way out to the alley, end below the store room
    plan.stairs(-27, -25, -23.4, -22, CELLAR, 0, "-x", PAVING, shade(STONE, 0.86))
    plan.stairs(-12, -22, -9, -18.4, CELLAR, 0, "+z", PAVING, shade(STONE, 0.86))
    plan.stairs(-2.6, -25, 1, -22, CELLAR, 0, "+x", PAVING, shade(STONE, 0.86))


def house(x0, z0, x1, z1, height, tint=WHITE, foot=0.0):
    """Closed house. foot: how far it goes down if it stands at the river."""
    plan.solid((x0, foot, z0), (x1, height, z1), STUCCO, tint, 0.05, 0.95, skip=("-y",))


def low_wall(x0, z0, x1, z1, height, base=0.0, tint=WHITE):
    plan.solid((x0, base, z0), (x1, base + height, z1), STUCCO, tint, 0.06, 0.6, skip=("-y",))


def crate(x, z, size, base=0.0, tone=1.0):
    half = size / 2
    low, high = np.array((x - half, base, z - half)), np.array((x + half, base + size, z + half))
    plan.hidden(low, high, WOOD)
    kit.wooden_crate(low, high, shade((236, 214, 186), tone), braces=size > 1)


# ---------- North: cellar and courtyard ----------

def cellar():
    """Vaulted cellar below two houses. Only its ways in are open to the sky."""
    wall, ceiling = shade(WHITE, 0.86), 0.75
    x0, x1, z0, z1, top = -27, 1, -28, -19, 4.4
    for a, b, c, d in ((x0, z0, -17.5, -25), (-13, z0, x1, -25), (-17.5, z0, -13, -27), (x0, -22, -17.5, z1), (-13, -22, -12, z1), (-9, -22, x1, z1), (-17.5, -20.4, -13, z1)):
        plan.solid((a, 0, b), (c, top, d), STUCCO, WHITE, 0.03, skip=("-y",))
    for a, b, c, d, y in ((-27, -25, -23.4, -22, 2.4), (-23.4, -25, -17.5, -22, ceiling), (-17.5, -27, -13, -20.4, ceiling), (-13, -25, -2.6, -22, ceiling), (-2.6, -25, x1, -22, 2.4), (-12, -22, -9, z1, 2.4)):
        plan.solid((a, y, b), (c, top, d), STUCCO, wall, 0)
    # A pillar in the wide part, so that nobody sees from one end to the other
    plan.solid((-16, CELLAR, -24.6), (-14.6, ceiling, -23.2), STUCCO, wall, 0.05)
    crate(-20.6, -22.7, 1.0, CELLAR)
    crate(-6.4, -24.4, 1.1, CELLAR)
    # Store room between the cellar and the courtyard
    plan.wall(1, -26.4, 6.5, -26, 0, 3.2, STUCCO, WHITE)
    plan.wall(1, -19.4, 6.5, -19, 0, 3.2, STUCCO, WHITE)
    plan.solid((1, 3.2, -26.4), (6.5, 3.5, -19), STUCCO, wall, 0.02)
    crate(2.1, -20.2, 1.2)
    crate(5.4, -25.3, 0.9)


def courtyard():
    """Target B: high walls, a gallery on pillars along the northern side."""
    top = 4.0
    plan.wall(6.5, -28, 7, -13, 0, top, STUCCO, WHITE, [(-24.6, -22.4, 0, 2.5), (-20.9, -19.9, 1.2, 2.1)], 0.02)
    plan.wall(7, -13.5, 21.5, -13, 0, top, STUCCO, WHITE, [(8, 10.6, 0, 2.7)], 0.02)
    plan.wall(21, -28, 21.5, -13.5, 0, top, STUCCO, WHITE, [(-17.6, -15, 0, 2.7)], 0.02)
    house(1, -34, 21.5, -28, 5.4)
    # Gallery
    plan.solid((10, GALLERY - 0.3, -28), (21, GALLERY, -25), WOOD, (214, 186, 152), 0.02, 1.0)
    for x in (10.3, 13.7, 17.1):
        plan.solid((x - 0.2, 0, -25.4), (x + 0.2, GALLERY - 0.3, -25), STUCCO, WHITE, 0.05)
    low_wall(10, -25.25, 12.2, -25, 0.95, GALLERY)
    low_wall(13.6, -25.25, 19.2, -25, 0.95, GALLERY)
    low_wall(10, -28, 10.25, -25.25, 0.95, GALLERY)
    plan.stairs(19.2, -25, 21, -19.4, 0, GALLERY, "-z", PAVING, STONE)
    # Cover: a dry fountain, a low wall, crates
    for i in range(8):
        t = math.pi / 2 * (i + 0.5) / 8
        a, b = 1.15 * math.cos(t), 1.15 * math.sin(t)
        plan.hidden((B[0] - a, 0, B[1] - b), (B[0] + a, 0.8, B[1] + b), "round")
    mesh.lathe((B[0], 0, B[1]), (0, 1, 0), [(0, 1.15), (0.8, 1.15), (0.8, 0.9), (0.3, 0.9)], CONCRETE, STONE, 48, False)
    low_wall(8.4, -18.4, 8.9, -15.8, 1.1)
    crate(17.6, -23.2, 1.2)
    crate(16.4, -14.4, 1.2)
    crate(17.5, -14.3, 0.9)
    crate(11.4, -26.6, 1.2)


def northern_houses():
    house(-38, -34, -27, -30.5, 4.2, OCHRE)
    house(-27, -34, 1, -28, 5.2, OCHRE)
    house(-29, -19, -12, -6.5, 4.8)
    house(-9, -19, 3, -6.5, 4.4, OCHRE)
    house(3, -19, 6.5, -13, 3.6)
    house(6.5, -10, 29, -6.5, 4.2)
    house(12, -13, 29, -10, 5.0)
    house(21.5, -34, 38, -20.6, 4.6, OCHRE)


# ---------- Middle ----------

def street():
    """Market street. The water tank stands in the middle, one passes it on both sides."""
    x, z = -4, -0.6
    for i in range(9):
        t = math.pi / 2 * (i + 0.5) / 9
        a, b = 3.3 * math.cos(t), 3.3 * math.sin(t)
        plan.hidden((x - a, 0, z - b), (x + a, 5.2, z + b), "round")
    mesh.lathe((x, 0, z), (0, 1, 0), [(0, 3.3), (5.2, 3.3), (5.2, 0.1)], STUCCO, WHITE, 64, False)
    # The gates of both yards do not lie on one line.
    plan.wall(-29.5, -6.5, -29, 5.5, 0, 4.0, STUCCO, OCHRE, [(-3.6, -0.6, 0, 3.0)], 0.04)
    plan.wall(29, -6.5, 29.5, 5.5, 0, 4.0, STUCCO, OCHRE, [(2.8, 5.3, 0, 3.0)], 0.04)
    # Two houses step into the street and close the views past the tank.
    house(-20.6, 0.6, -15.2, 5.5, 3.6)
    house(12.4, -6.5, 17.4, -2.4, 3.8)
    # Tables of the market
    for a, b, c, d in ((-24.4, -6.5, -21.6, -5.4), (8.6, -6.5, 11.4, -5.4), (20.4, -1.4, 23.2, -0.3)):
        plan.solid((a, 0, b), (c, 1.0, d), WOOD, (206, 176, 142), 0.012)
    crate(-12.3, 0.9, 1.2)
    crate(-11.1, 0.5, 0.9)
    crate(6.6, 4.6, 1.2)
    crate(24.4, -5.6, 1.8)
    low_wall(20.6, 1.6, 21.1, 3.4, 1.1)


# ---------- South: river and terrace ----------

def southern_houses():
    house(-29, 5.5, -15, 20, 4.4, foot=RIVER)
    house(-12.4, 5.5, 1, 20, 4.8, OCHRE, RIVER)
    house(29, 20, 38, 34, 4.2, OCHRE, RIVER)
    house(-31, 14, -29, 20, 3.4, OCHRE, RIVER)


def terrace():
    """Target A: a terrace above the river, below a ledge that one reaches from both ends."""
    plan.solid((4.6, 0, 5.5), (22.6, LEDGE + 2.4, 5.9), STUCCO, WHITE, 0.03, skip=("-y",))
    plan.stairs(4.6, 5.9, 10.6, 7.3, 0, LEDGE, "+x", PAVING, STONE)
    plan.stairs(16.6, 5.9, 22.6, 7.3, 0, LEDGE, "-x", PAVING, STONE)
    plan.solid((10.6, 0, 5.9), (16.6, LEDGE, 7.3), STUCCO, WHITE, 0.03, skip=("-y",))
    plan.solid((6.6, 0, 7.3), (20.6, LEDGE, 8.9), STUCCO, WHITE, 0.03, skip=("-y",))
    for a, b in ((6.6, 9.4), (10.8, 13.2), (15.2, 17.6), (19.0, 20.6)):
        low_wall(a, 8.65, b, 8.9, 0.95, LEDGE)
    low_wall(6.6, 7.3, 6.85, 8.65, 0.95, LEDGE)
    low_wall(20.35, 7.3, 20.6, 8.65, 0.95, LEDGE)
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


def river():
    """Long open bed. Two broken bridge piers close the view in the west, rocks give the only cover."""
    y = RIVER
    plan.solid((-23.4, y, 20), (-19.4, 2.2, 27.4), RUBBLE, STONE, 0.1, skip=("-y",))
    plan.solid((-29.8, y, 26.4), (-26.6, 2.0, 34), RUBBLE, STONE, 0.1, skip=("-y",))
    # Southern bank, too high to climb
    plan.solid((-38, y, 32), (27, 0.6, 34), STUCCO, OCHRE, 0.1, skip=("-y",))
    house(27, 27, 29, 34, 3.0, OCHRE, y)
    for x, z, w, d, h in ((-35.2, 28.6, 2.0, 1.6, 1.3), (-13.6, 29, 2.2, 1.8, 1.4), (-6.4, 23.4, 1.8, 1.4, 1.2), (3.4, 28.6, 2.2, 2.0, 2.6), (9.6, 24.0, 2.4, 1.9, 2.7), (19.6, 28.4, 2.1, 1.7, 1.4), (20.4, 22.4, 1.5, 1.2, 1.0)):
        plan.solid((x - w / 2, y, z - d / 2), (x + w / 2, y + h, z + d / 2), STUCCO, SANDY, 0.2, kind="round")


# ---------- Yards ----------

def yards():
    for z, spans in ((-12.5, ((-38, -36.2), (-31.2, -29), (29, 34), (37, 38))), (10, ((-38, -37.6), (-34.4, -29), (29, 34), (37, 38)))):
        for a, b in spans:
            plan.solid((a, 0, z), (b, 3.0, z + 0.5), STUCCO, OCHRE, 0.04, skip=("-y",))
    # A piece of wall closes the view along the whole western side.
    low_wall(-36.2, -18, -30.8, -17.5, 2.6)
    crate(-30, -14, 1.2)
    crate(-28.2, -28.6, 1.8)
    crate(-34.6, 14.4, 1.2)
    house(22.6, 5.5, 29, 9, 3.8)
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


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    for part in (land, cellar, courtyard, northern_houses, street, southern_houses, terrace, river, yards, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 14)
        return
    plan.finish(folder, rays, large=1.36, amount=0.018, high=0.03)


if __name__ == "__main__":
    main()
