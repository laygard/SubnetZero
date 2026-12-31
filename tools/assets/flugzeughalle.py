"""Builds the map "Aircraft hangar": the hall of a factory in which an airliner is being put together.

Usage: python flugzeughalle.py <mods/base> [rays] [--plan picture.png]
Attackers start in the west, defenders in the east. One can walk below the aircraft, through its cabin and over its wing.
The wing in the north is target A, 2.8 m up. The workshop for engines in the south is target B.
"""
import math
import sys

import numpy as np

import map_kit as kit
import scars
from flugzeughalle_parts import (closed_door, leg, stencil, wheel, FILM, JIG, PLATFORM, STEEL_WHITE, bay_lamp, cabin_floor, cart_of_tools, crane, end_wall, engine, guard, hangar_door, hull, jig, nose, outer_wall, partition, pane,
                                 platform, roof, stair_side, tail, wing, workbench)
import map_edges as edges
from freight_yard_parts import load, shelf, tube_lamp
from map_kit import CONCRETE, DARK, FLOOR, GALVANIZED, METAL, PLASTER, WHITE, YELLOW, Face, mesh, shade
from map_finish import Weather
from map_plan import Plan
from plants import own_numbers
from power_plant import cabinet_row, liquid_tank

WIDE, DEEP, HIGH = 30, 22, 12.0
UP = 2.8
EPOXY, GREEN_EPOXY, BARE_FLOOR, LIGHT_FLOOR = (212, 216, 216), (150, 172, 158), (200, 198, 192), (228, 230, 228)
STEP = {"material": METAL, "tint": (150, 154, 156), "nose": YELLOW}
WHITE_WALL, BLOCKS, BLUE_LINE = (228, 230, 226), (214, 212, 204), (70, 104, 150)
plan = Plan("flugzeughalle", WIDE, DEEP, 19)


def land():
    plan.ground([(-WIDE, -DEEP, WIDE, DEEP, 0, FLOOR, EPOXY), (-14, -22, 14, -16.2, 0, CONCRETE, BARE_FLOOR), (-6.2, 9.6, 14.8, 22, 0, FLOOR, GREEN_EPOXY), (-20.6, 8.2, -10.2, 22, 0, FLOOR, LIGHT_FLOOR)], step=2.0)


def walls():
    """Three halls in a row: the aircraft stands in the middle one."""
    skin = {"all": [(0.12, 1.3, PLASTER, (122, 146, 170))]}
    partition(plan, -21, -22, -20.6, 22, HIGH, [(-16.4, -14, 0, 2.6), (-1, 2.4, 0, 3.2), (12.6, 15.6, 0, 3)], [(-12.6, -3, 5.6, 9.2), (4.4, 11.6, 5.6, 9.2)], skins=skin)
    partition(plan, 20.6, -22, 21, 22, HIGH, [(-9.4, -7, 0, 2.6), (3.4, 6.4, 0, 3.2), (15.4, 18, 0, 3)], [(-19.6, -10.6, 5.6, 9.2), (-5.6, 2.4, 5.6, 9.2)], skins=skin)
    # Workshop for engines, target B
    brick = {"all": [(0.12, 1.4, PLASTER, (150, 168, 154))]}
    partition(plan, -6.4, 9.4, -6, 22, 5, [(11.6, 14, 0, 2.4), (17.6, 19.4, 0.95, 2.1)], tint=BLOCKS, skins=brick)
    partition(plan, -6, 9.4, 3, 9.8, 5, [(-4.4, -2.2, 0, 2.4)], tint=BLOCKS, skins=brick)
    partition(plan, 9.4, 9.4, 12, 9.8, 5, tint=BLOCKS, skins=brick)
    partition(plan, 14.6, 8.4, 15, 17.6, 5, [(10.4, 12.4, 0, 2.4)], tint=BLOCKS, skins=brick)
    # Store of parts with a low ceiling
    partition(plan, -14, -16.4, 14, -16, 5, [(-10.6, -8.4, 0, 2.4), (8, 10.2, 0, 2.4), (-0.6, 1.4, 0.95, 2.1)], tint=WHITE_WALL, skins=skin)
    plan.solid((-14, 4.8, -22), (14, 5.0, -16.4), PLASTER, (206, 208, 204), 0, 2.0, "canopy")
    for x in np.arange(-13, 14, 2.6):
        mesh.box((x - 0.05, 4.6, -22), (x + 0.05, 4.8, -16.4), METAL, STEEL_WHITE, 0)
    for x in (-14, 13.8):
        # Ends of the ceiling, open below
        mesh.box((x, 4.5, -22), (x + 0.2, 5.0, -16.4), METAL, STEEL_WHITE, 0)
    partition(plan, 13.6, -16, 14, -10.6, 5, tint=WHITE_WALL, skins=skin)
    # Booth for the paint
    white = {"all": [(0.12, 4.9, METAL, (232, 235, 236))]}
    partition(plan, -18, 8, -10, 8.4, 5, [(-16.6, -14.2, 0, 2.4)], tint=WHITE_WALL, skins=white)
    partition(plan, -10.4, 8.4, -10, 17, 5, [(9.4, 11.2, 0, 2.3)], tint=WHITE_WALL, skins=white)
    partition(plan, -14.4, 3.6, -14, 8, 5, tint=WHITE_WALL, skins=white)
    office()


def office():
    """Offices of the foremen, one above the other. Closed."""
    x0, z0, x1, z1 = 17.4, 7.6, 20.6, 10.4
    low, top = plan.hidden((x0, 0, z0), (x1, 9, z1), "base:wall")
    mesh.box(low, top, PLASTER, (222, 224, 218), 0, 1.6, ("-y", "+x"))
    for side in ("-x", "-z", "+z"):
        face = Face(low, top, side)
        a, b = face.start, face.end
        for y in (3.0, 6.0, 8.9):
            face.box(a, y - 0.08, b, y + 0.08, 0, 0.05, METAL, BLUE_LINE, 0)
        face.box(a, 0, b, 0.14, 0, 0.03, METAL, DARK, 0)
        for y in (3.9, 6.8):
            face.box(a + 0.3, y - 0.08, b - 0.3, y + 1.3, 0.0, 0.04, METAL, (98, 106, 112), 0)
            face.flat(a + 0.38, y, b - 0.38, y + 1.22, 0.045, "lamp", (150, 146, 128))
            for x in np.linspace(a + 0.38, b - 0.38, 4)[1:-1]:
                face.box(x - 0.025, y, x + 0.025, y + 1.22, 0.04, 0.06, METAL, (98, 106, 112), 0)
    front = Face(low, top, "-z")
    kit.door(front, 19.0, tint=(92, 112, 132))
    side = Face(low, top, "-x")
    side.decal("panel", 9.7, 1.6, 0.6, 0.6)
    side.decal("extinguisher", 8.3, 1.9, 0.3, 0.3)


def hall():
    """The outer shell. It stands behind the border, nobody touches it."""
    low, top = np.array((-WIDE, 0.0, -DEEP)), np.array((WIDE, HIGH, DEEP))

    def inner(side):
        # The same functions as for every other wall, seen from inside
        reach = {"+x": (-WIDE - 1, -WIDE), "-x": (WIDE, WIDE + 1), "+z": (-DEEP - 1, -DEEP), "-z": (DEEP, DEEP + 1)}[side]
        a, b = low.copy(), top.copy()
        axis = "xz".index(side[1]) * 2
        a[axis], b[axis] = reach
        return Face(a, b, side)

    outer_wall(inner("+z"), HIGH)
    outer_wall(inner("-z"), HIGH)
    for side in ("+x", "-x"):
        outer_wall(inner(side), HIGH, holes=[(-15, 15)])
        hangar_door(inner(side), -15, 15, leaves=5)
    roof(-WIDE, -DEEP, WIDE, DEEP, 10.7, HIGH, [(-27, -24), (-12, -8), (-2, 2), (8, 12), (24, 27)])
    crane(-0.6, -21.6, 21.6, 9.9, -5.4, 6.5)
    for x in np.linspace(-26, 26, 7):
        for z in (-14.6, -5, 5, 14.6):
            bay_lamp(x, 9.7, z)
    # Rails of the crane, and pipes along the walls
    for z in (-21.4, 21.4):
        mesh.box((-20.5, 9.5, z - 0.14), (20.5, 9.9, z + 0.14), METAL, (150, 156, 160), 0, 2.4)
    for z, s in ((-21.75, 1), (21.75, -1)):
        for k, (r, tint) in enumerate(((0.09, (206, 176, 84)), (0.07, (84, 128, 168)), (0.12, GALVANIZED))):
            mesh.rod((-29.6, 5.5 + 0.3 * k, z), (29.6, 5.5 + 0.3 * k, z), r, METAL, tint, 10, False)
    # Air ducts of thin metal
    for z in (-10.0, 11.5):
        mesh.rod((-20.4, 10.1, z), (20.4, 10.1, z), 0.38, METAL, (206, 210, 212), 20, False)
        for x in np.arange(-18, 20, 3.0):
            mesh.lathe((x, 10.1, z), (1, 0, 0), [(-0.03, 0.4), (0.03, 0.4)], METAL, (180, 184, 188), 20)


def aircraft():
    x0, x1 = -15.0, 15.0
    # Doors reach down to the floor. The other openings wait for their sheets.
    openings = [(-1, -13.6, -12, UP, UP + 2.1), (-1, -1.6, 0.4, UP, UP + 2.1), (-1, 5.4, 6.6, UP + 1, UP + 1.7), (-1, -7.6, -6.4, UP + 1, UP + 1.7),
                (1, 3, 5, UP, UP + 2.1), (1, 12, 13.6, UP, UP + 2.1), (1, -4.6, -3.4, UP + 1, UP + 1.7), (1, -10.6, -9.4, UP + 1, UP + 1.7)]
    # Emergency exits above the wings and doors that are in their place already
    doors = ((-1, 2.2, 2.9, 3.35, 4.55), (1, 6.0, 6.7, 3.35, 4.55), (1, -1.9, -1.2, 3.35, 4.55), (-1, 9.2, 10.3, 2.95, 4.95), (1, -8.4, -7.3, 2.95, 4.95))
    hull(x0, x1, openings, doors=doors)
    cabin_floor(x0, x1)
    for side, a, b, c, d in doors:
        closed_door(a, b, c, d, side)
    for side, x in ((-1, 14.4), (1, 9.4), (1, -13.6), (-1, -9.0)):
        stencil("4862", x, 3.0, 0.42, side)
    plan.hidden((x0, UP - 0.4, -2.2), (x1, UP, 2.2), "round")
    for side, z0, z1 in ((-1, -2.32, -1.9), (1, 1.9, 2.32)):
        holes = [(a, b, c, d) for s, a, b, c, d in openings if s == side]
        marks = sorted({x0, x1, *(v for h in holes for v in h[:2])})
        for a, b in zip(marks, marks[1:]):
            level = UP
            for _, _, c, d in [h for h in holes if h[0] < (a + b) / 2 < h[1]]:
                if c - level > 0.01:
                    plan.hidden((a, level, z0), (b, c, z1), "round")
                level = d
            plan.hidden((a, level, z0), (b, UP + 2.6, z1), "round")
    for x, way in ((-15.15, 1), (15.15, -1)):
        plan.hidden((x - 0.15, UP - 0.4, -2.2), (x + 0.15, UP + 2.6, 2.2), "round")
        end_wall(x + way * 0.1, way)
    plan.hidden((-15.3, UP + 2.6, -2.2), (15.3, UP + 2.9, 2.2), "canopy")
    # Fills the round roof, so that nothing vanishes into it from a seat or from above
    plan.hidden((-15.3, UP + 2.9, -1.3), (15.3, UP + 3.4, 1.3), "canopy")
    # Lockers above the seats
    for side in (-1, 1):
        plan.hidden((3.6, 5.05, side * 0.95), (9.2, 5.4, side * 1.9), "round")
    nose(plan, 15.3, 19.9)
    tail(plan, -20.1, -15.3)
    # In the cabin: a galley that waits for its place, and seats still in their foil
    load(plan, -9, -1.8, -8, -0.3, UP, 1.1, "wood")
    galley(8.6, 0.3, 9.6, 1.8)
    for x in (4.5, 5.4, 7.5, 8.4):
        seats(x, -1.86, -0.38)
    # Stands below the body
    for low, high in (((-11.6, -1.4), (-9.4, 1.4)), ((9.6, -1.4), (11.8, 1.4)), ((-5.4, -1.2), (-3.6, 1.2)), ((5, -1.2), (6.8, 1.2))):
        jig(plan, low[0], low[1], high[0], high[1], 2.4)
    undercarriage(-1.6, -1.6, 2.4, 1.6)


def galley(x0, z0, x1, z1):
    """Kitchen of an aircraft: a block of steel with doors for its trolleys."""
    low, top = plan.hidden((x0, UP, z0), (x1, UP + 1.1, z1), "base:metal")
    mesh.box(low, top, METAL, (206, 210, 212), 0.015, 0.9, ("-y",))
    for side in ("-x", "+x"):
        face = Face(low, top, side)
        for i in range(3):
            a = z0 + 0.04 + (z1 - z0 - 0.08) * i / 3
            face.box(a + 0.015, UP + 0.06, a + (z1 - z0 - 0.08) / 3 - 0.015, UP + 1.0, 0, 0.014, METAL, (186, 192, 196), 0.006)
            face.box(a + 0.15, UP + 0.86, a + 0.34, UP + 0.9, 0.014, 0.035, METAL, (172, 74, 58), 0.004)


def seats(x, z0, z1, wide=3):
    """Row of seats for passengers, facing the nose: bent cushions on two legs, arm rests, belts and folded tables behind."""
    plan.hidden((x - 0.12, UP, z0), (x + 0.5, UP + 0.5, z1), "bench")
    plan.hidden((x - 0.3, UP, z0), (x - 0.04, UP + 1.16, z1), "bench")
    cloth, hard = (58, 84, 128), (176, 180, 184)
    place = (z1 - z0) / wide
    for i in range(wide):
        a, b = z0 + place * i + 0.035, z0 + place * (i + 1) - 0.035
        mesh.box((x - 0.06, UP + 0.33, a), (x + 0.46, UP + 0.47, b), "cloth", cloth, 0.04, 0.3)
        mesh.beam((x - 0.08, UP + 0.42, (a + b) / 2), (x - 0.18, UP + 0.92, (a + b) / 2), b - a, 0.11, "cloth", cloth)
        mesh.box((x - 0.255, UP + 0.88, a + 0.02), (x - 0.13, UP + 1.15, b - 0.02), "cloth", (214, 216, 218), 0.035)
        mesh.box((x - 0.215, UP + 0.62, a + 0.05), (x - 0.19, UP + 0.86, b - 0.05), METAL, hard, 0.006)
        mesh.box((x - 0.2, UP + 0.46, a + 0.04), (x - 0.165, UP + 0.6, b - 0.04), "cloth", (40, 46, 58), 0.01)
        for z in (a + 0.09, b - 0.09):
            mesh.beam((x + 0.0, UP + 0.482, z), (x + 0.26, UP + 0.482, (a + b) / 2), 0.045, 0.008, "cloth", (150, 154, 160))
        mesh.box((x + 0.22, UP + 0.478, (a + b) / 2 - 0.035), (x + 0.3, UP + 0.495, (a + b) / 2 + 0.035), METAL, (206, 210, 214), 0.004)
    for i in range(wide + 1):
        z = min(max(z0 + place * i, z0 + 0.025), z1 - 0.025)
        mesh.box((x - 0.12, UP + 0.6, z - 0.025), (x + 0.3, UP + 0.65, z + 0.025), METAL, (52, 56, 62), 0.012)
        mesh.box((x - 0.08, UP + 0.32, z - 0.012), (x - 0.02, UP + 0.61, z + 0.012), METAL, hard, 0)
    for z in (z0 + place * 0.6, z1 - place * 0.6):
        for p in (x - 0.04, x + 0.36):
            mesh.beam((p, UP, z), (p + (0.05 if p > x else -0.03), UP + 0.33, z), 0.03, 0.04, METAL, hard)
        mesh.box((x - 0.14, UP + 0.008, z - 0.025), (x + 0.44, UP + 0.03, z + 0.025), METAL, hard, 0)


def undercarriage(x0, z0, x1, z1):
    """Both legs of the main landing gear on the frame they are delivered in, with the box for their hydraulics in the middle."""
    plan.hidden((x0, 0, z0), (x1, 2.4, z1), "round")
    mesh.box((x0 + 0.5, 0.5, z0 + 0.75), (x1 - 0.5, 2.3, z1 - 0.75), METAL, (150, 160, 158), 0.02, 0.9)
    x = (x0 + x1) / 2
    for z, s in ((z0, 1), (z1, -1)):
        for w in (-0.95, 0.95):
            leg(x + w, z + s * 0.52, 0.7, 2.3, 0.13, 1.0 if w > 0 else -1.0)
            mesh.rod((x + w, 0.7, z + s * 0.2), (x + w, 0.7, z + s * 0.9), 0.09, METAL, (200, 204, 206), 14)
            wheel(x + w, 0.7, z + s * 0.22, -s, 0.69, 0.4)
    for z in (z0 + 0.06, z1 - 0.2):
        mesh.box((x0, 2.24, z), (x1, 2.4, z + 0.14), METAL, JIG, 0.01, 0.9)
        for x in (x0, x1 - 0.14):
            mesh.box((x, 0, z), (x + 0.14, 2.4, z + 0.14), METAL, JIG, 0.01, 0.9)
    for x in (x0, x1 - 0.14):
        mesh.box((x, 2.24, z0 + 0.2), (x + 0.14, 2.4, z1 - 0.2), METAL, JIG, 0.01, 0.9)
        mesh.box((x + 0.03, 0.3, z0 + 0.2), (x + 0.11, 2.22, z1 - 0.2), METAL, (150, 156, 158), 0, 0.9)


def wing_north():
    """Target A on top of the wing, with stairs from both sides."""
    wing(plan, -9, 7, -13, -2.2, UP, -1)
    plan.stairs(-15, -12.6, -9, -10.4, 0, UP, "+x", **STEP)
    stair_side(plan, -15, -9, -12.75, -12.6, 0, UP)
    stair_side(plan, -15, -9, -10.4, -10.25, 0, UP)
    plan.stairs(7, -7, 13, -4.8, 0, UP, "-x", **STEP)
    platform(plan, -15, -4.2, -9, -2.2, UP, [(-14.9, -4.1), (-12, -4.1), (-9.1, -4.1), (-14.9, -2.3)])
    guard(plan, -9, -13, 7, -12.85, UP)
    # Crates and tools on the wing
    load(plan, -7.6, -6.4, -6.6, -4.2, UP, 1.1, "wood")
    workbench(plan, 3.2, -11.8, 5.6, -10.8, UP)
    load(plan, -4.6, -11.8, -3.4, -10, UP, 1.1, "steel")
    cart_of_tools(plan, 5.5, -4.6, 6.5, -2.6, UP)
    for x in (-8.6, -1.2, 6.2):
        prop(x + 0.25, -12.55)
    low, high = (-6, 0, -9.4), (-2.8, 2.28, -7.4)
    plan.hidden(low, high, "round")
    engine(low, high, bare=True)
    pylon(-5.2, -3.4, -8.4)
    workbench(plan, 2, -9, 4.4, -8)


def pylon(x0, x1, z):
    """Holds the engine below the wing."""
    mesh.box((x0, 2.1, z - 0.12), (x1, 2.4, z + 0.12), METAL, (176, 184, 160), 0.03)


def prop(x, z):
    """Jack that holds the end of the wing."""
    plan.hidden((x - 0.25, 0, z - 0.25), (x + 0.25, 2.4, z + 0.25), "round")
    mesh.lathe((x, 0, z), (0, 1, 0), [(0, 0.25), (0.05, 0.25), (0.06, 0.16), (1.35, 0.13), (1.36, 0.085), (2.2, 0.085), (2.21, 0.15), (2.34, 0.15)], METAL, YELLOW, 20)
    for k in range(3):
        t = 2 * math.pi * k / 3 + 0.5
        foot = np.array((x + math.cos(t) * 0.24, 0.05, z + math.sin(t) * 0.24))
        mesh.beam(foot, (x + math.cos(t) * 0.1, 1.1, z + math.sin(t) * 0.1), 0.05, 0.05, METAL, shade(YELLOW, 0.85))


def wing_south():
    """The short start of the other wing, and the stairs to the front door."""
    wing(plan, 1, 7, 2.2, 7.4, UP, 1)
    for x in (1.35, 6.4):
        prop(x + 0.1, 7.05)
    plan.stairs(-5, 5.2, 1, 7.4, 0, UP, "+x", **STEP)
    platform(plan, 12, 2.2, 14.2, 5, UP, [(12.1, 2.35), (14.1, 2.35)])
    plan.stairs(12, 5, 14.2, 10.6, 0, UP, "-z", **STEP)


def workshop():
    """Target B between engines and benches."""
    workbench(plan, 6.6, 9.4, 9.4, 10.4)
    low, high = (-3.6, 0, 13.9), (-0.8, 2.9, 17.3)
    plan.hidden(low, high, "round")
    engine(low, high, 2)
    load(plan, 9.6, 12.4, 10.8, 14.8, 0, 1.1, "steel")
    workbench(plan, 2, 19.4, 5, 20.4)
    shelf(plan, 12.6, 19.6, 15, 21.4)
    cart_of_tools(plan, 17.4, 13.4, 18.6, 15.2)


def store():
    """Racks with parts in the north."""
    shelf(plan, -6, -19.4, -1, -18.4)
    shelf(plan, 2.6, -20, 7, -19)
    load(plan, -12.6, -21.6, -10.6, -20.6, 0, 1.1, "wood")


def paint_shop():
    workbench(plan, -15.6, 11.6, -13, 12.6, tint=(206, 210, 212))
    for x in (-17.6, -16.3):
        low, high = plan.hidden((x, 0, 17.6), (x + 1.3, 2.4, 19.6), "base:metal")
        liquid_tank(low, high)
    # Curtain of foil and extractors at the ceiling
    for z in (12, 16):
        mesh.box((-20, 4.6, z - 0.4), (-11, 4.9, z + 0.4), METAL, (206, 210, 212), 0.01, 2.4)
    for x in (-18.6, -15.4, -12.4):
        tube_lamp(x, 4.4, 10, 0)
        tube_lamp(x, 4.4, 14, 0)


def cover():
    """Everything else that stands in the hall."""
    load(plan, -23.8, -6, -22.8, -3, 0, 1.2, "steel")
    load(plan, 23.4, 3, 24.4, 6.4, 0, 1.2, "wood")
    load(plan, -28, 13, -25.4, 15.4, 0, 2.4, "wood")
    load(plan, 25.4, -16, 28, -13.6, 0, 2.4)
    low, high = plan.hidden((-18.8, 0, -11.6), (-16.8, 2.4, -9), "base:metal")
    cabinet_row(low, high, (186, 192, 196))
    load(plan, -18.6, 3, -17.6, 5.4, 0, 1.1, "steel")
    jig(plan, 15.4, -13, 17.4, -10.4)
    jig(plan, -14.4, -8.2, -12, -5.8)
    load(plan, 15.4, 2.6, 17.4, 5.4, 0, 2.4, "wood")
    cart_of_tools(plan, 17.8, -3.4, 18.8, -1)
    load(plan, -7.8, 4, -6.8, 6, 0, 1.1, "cartons")


def marks():
    plan.zone("site_a", (1, UP + 1.1, -7.8), (8, 2.2, 8))
    plan.zone("site_b", (5, 1.1, 14.8), (8, 2.2, 7))
    plan.zone("buy_attack", (-25.5, 1.5, -1), (8, 3, 18))
    plan.zone("buy_defend", (25.5, 1.5, 1), (8, 3, 18))
    kit.ground("a", 1, -7.8, 2.4, 2.4, 180, UP, sheet="markings", tint=(214, 60, 44), alpha=0.8)
    kit.ground("b", 5, 14.8, 2.4, 2.4, 180, 0, sheet="markings", tint=(214, 60, 44), alpha=0.8)
    for i in range(3):
        for k in range(6):
            plan.spawn(-29 + i * 1.7, -6.6 + k * 1.9, 270, "attack")
            plan.spawn(25.6 + i * 1.7, -4.6 + k * 1.9, 90, "defend")
    for x, z in ((-26, -19), (26, 19), (-26, 19), (26, -19), (-8, -20), (10, -19), (-14, 14.4), (12, 16.4), (-17, 0), (18.8, 3.6), (-12, -7 + 4.8 - 7), (12, -9), (-8.4, 12), (0, 12)):
        plan.spawn(x, z, int(round(math.degrees(math.atan2(x, z)))) % 360)


def paint():
    """Lines on the ground: ways for people, the place of the aircraft, and stripes where something moves."""
    yellow, white, red = (232, 180, 40), (230, 230, 224), (190, 60, 48)
    for z in (-14.6, 8.9 - 1.0):
        kit.line((-20.4, z), (-14.6 if z > 0 else 20.4, z), 0.1, yellow)
    for x in (-19.6, 19.6):
        kit.line((x, -21.6), (x, 7.4 if x > 0 else 7.8), 0.1, yellow)
    kit.line((-20.4, 0), (20.4, 0), 0.08, red)
    for x in np.arange(-14, 15, 4.0):
        kit.line((x, -0.5), (x, 0.5), 0.06, red)
    for a, b in (((-15.4, -13.2), (-15.4, -9.8)), ((13.4, -7.4), (13.4, -4.4)), ((-5.4, 4.9), (-5.4, 7.7)), ((11.7, 11.0), (14.5, 11.0))):
        kit.hazard_ground(a, b, 0.3)
    for x in (-24, 24):
        kit.line((x, -21.5), (x, 21.5), 0.1, white)
    kit.frame_lines(-5.6, 13.6, -0.6, 17.8, 0.1, yellow)
    for x, z, w, d, turn in ((-12, 2.8, 2.4, 1.6, 20), (3, 11.4, 1.8, 1.4, 80), (-23, 9, 2.6, 1.8, 0), (24, -9, 2.2, 1.6, 40), (-8, -14.8, 2, 1.4, 10), (17, 12, 1.8, 1.5, 60), (0.8, 18.2, 2, 1.6, 130)):
        kit.ground("oil", x, z, w, d, turn, 0, alpha=0.4)
    for x, z, turn in ((-23.4, 1.0, 90), (22.8, 4.9, 90), (-22, 14, 90), (17.5, 6.5, 0)):
        kit.ground("tyres", x, z, 4.5, 1.1, turn, 0, alpha=0.45)
    # Splashes in the booth for the paint
    for k in range(14):
        x, z = kit.random.uniform(-19.5, -11.5), kit.random.uniform(9.4, 20)
        kit.ground("oil", x, z, *kit.random.uniform(0.4, 1.4, 2), kit.random.uniform(0, 360), 0, ((70, 110, 170), (232, 236, 240), (180, 190, 90))[k % 3], 0.5)


def outside():
    """What the windows show: the apron, grass, other hangars and the tower."""
    mesh.group = "far"
    for x0, z0, x1, z1, material, tint in ((-90, -60, 90, 60, CONCRETE, (196, 198, 194)), (-420, -400, 420, -60, "base:grass", (196, 206, 172)), (-420, 60, 420, 400, "base:grass", (196, 206, 172)),
                                           (-420, -60, -90, 60, "base:grass", (196, 206, 172)), (90, -60, 420, 60, "base:grass", (196, 206, 172))):
        mesh.sheet((x0, -0.05, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, material, tint, 30)
    for x, z, w, d, high in ((-88, -34, 34, 44, 15), (-92, 26, 38, 40, 13), (86, -30, 36, 46, 14), (94, 30, 30, 36, 17), (-20, -110, 70, 34, 16), (52, 112, 60, 30, 15)):
        mesh.box((x - w / 2, 0, z - d / 2), (x + w / 2, high, z + d / 2), kit.CLADDING, (206, 212, 214), 0, 6)
        mesh.box((x - w / 2 - 0.3, high, z - d / 2 - 0.3), (x + w / 2 + 0.3, high + 0.8, z + d / 2 + 0.3), METAL, BLUE_LINE, 0, 6)
        side = Face(np.array((x - w / 2, 0, z - d / 2)), np.array((x + w / 2, high, z + d / 2)), "+x" if x < 0 else "-x")
        for i in range(5):
            a, b = side.start + (side.end - side.start) * (0.1 + 0.16 * i), side.start + (side.end - side.start) * (0.1 + 0.16 * (i + 1))
            side.box(a, 0, b - 0.3, high * 0.72, 0, 0.25, kit.CLADDING, (150, 164, 176), 0, 4)
    mesh.lathe((70, 0, -78), (0, 1, 0), [(0, 3.4), (24, 2.6), (24.2, 5.2), (25, 5.4)], CONCRETE, (222, 224, 220), 20)
    mesh.lathe((70, 25, -78), (0, 1, 0), [(0, 5.0), (3.4, 6.0)], METAL, (46, 62, 72), 12)
    mesh.lathe((70, 28.4, -78), (0, 1, 0), [(0, 6.4), (0.9, 6.0), (1.0, 0.1)], METAL, (206, 210, 212), 12)
    mesh.group = "map"


def weather():
    """Dust, scratches and places for loose things."""
    time = Weather(plan.boxes, plan.size)
    time.scatter("scuffs", 26, (0.8, 1.8), alpha=0.35, sheet="decals")
    time.scatter("blotch", 16, (1.2, 2.6), (150, 152, 150), 0.22)
    harm = edges.Damage(time)
    faces = [face for low, high, kind in plan.boxes if kind == PLASTER and high[1] - low[1] > 1.3 and max(high[0] - low[0], high[2] - low[2]) > 1.1 and low[1] < 0.6
             for face in kit.around(low, high) if face.end - face.start > 1.1 and abs(face.plane) < plan.size[face.axis // 2] - 0.2]
    harm.walls(faces, ("streak_1", "streak_2"), 0.05, (0.4, 0.8), (1.2, 2.0), (1.8, 4.0), (190, 192, 188), (0.2, 0.4), 0.0175, "wear")
    harm.walls(faces, ("chip",), 0.12, (0.1, 0.2), 1.0, (0.3, 2.2), (206, 206, 200), out=0.019)
    rng = own_numbers(6, 2, 9)
    for face, a, b, y, box in time.feet(2.4, 0.9):
        p = face.point((a + b) / 2, y, 0.45)
        if box[2] == "round" or abs(p[0]) > WIDE - 0.7 or abs(p[2]) > DEEP - 0.7 or y > 1 or rng.random() < 0.3:
            continue
        plan.decor(p[0], y, p[2], 0, "toolbox", "canister", "carton")
    for x in np.arange(-28, 29, 3.1):
        for z, yaw in ((-DEEP + 0.45, 180), (DEEP - 0.45, 0)):
            plan.decor(x, 0, z, yaw, "toolbox", "canister", "carton")
    for z in np.arange(-20, 21, 3.3):
        for x, yaw in ((-WIDE + 0.45, -90), (WIDE - 0.45, 90)):
            plan.decor(x, 0, z, yaw, "toolbox", "canister", "carton")


def main():
    folder = sys.argv[1]
    samples = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    mesh.weld = True
    for part in (land, walls, hall, aircraft, wing_north, wing_south, workshop, store, paint_shop, cover, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    paint()
    plan.joints()
    weather()
    outside()
    plan.finish(folder, samples, large=2.4, narrow=5.0, amount=0.0, high=0.0)


if __name__ == "__main__":
    main()
