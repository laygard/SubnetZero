"""Builds the map "Borgo": a small town of stone and warm plaster that climbs a hill in three steps.

Usage: python borgo.py <mods/base> [rays] [--plan picture.png]
Layout: attackers start at the southern foot of the town, defenders in the upper street in the north. In the west the market street
leads with a bend up to the church square (A) with its loggia, in the middle a flight of steps to the square with the well, in the
east a wine cellar into the courtyard of the palace (B), or inside of it up to the parlour and out onto the gallery. A vaulted
passage joins all three ways, two more lead from the well to both targets.
"""
import sys

import numpy as np

import fischerdorf as harbour
import houses as surroundings
import map_edges as edges
import map_kit as kit
import scars
import wadi
from borgo_parts import (BEAM, BROWN, CREAM, GREEN, HONEY, OCHRE, OLIVE, PALE, ROSE, STONE, TERRACOTTA, Town, barrels, clear_view, column, pitched, trough)
from map_kit import WOOD, ground, mesh, random, shade
from map_plan import Plan
from map_scenery import PAVING, RUBBLE, SETTS, STUCCO, arch
from wadi_parts import lay_face

surroundings.CHIMNEY = STUCCO

LOW, MIDDLE, HIGH = 0.0, 1.6, 3.2
GALLERY, LOGGIA = 4.8, 6.4
A, B = (-22.5, -12), (22.5, -12.2)
plan = Plan("borgo", 36, 32, 20)
# Both modules build with the plan that their own names point to.
harbour.plan = wadi.plan = plan
town = Town(plan)


def land():
    rock = (RUBBLE, shade(STONE, 0.86))
    lane, square = shade(STONE, 0.94), shade(STONE, 1.0)
    plan.ground([
        (-36, -32, 36, 32, LOW, SETTS, lane, rock),
        (-36, -32, 36, 12.8, MIDDLE, SETTS, lane, rock),
        (-36, -32, 36, -24, HIGH, SETTS, lane, rock),
        (-36, -24, 0, -4.5, HIGH, SETTS, lane, rock),
        (0, -24, 4, -8.25, HIGH, SETTS, lane, rock),
        (28, -24, 31, -20, HIGH, SETTS, lane, rock),
        (-31, -22, -14, -4.5, HIGH, PAVING, square, rock),
        (-5, 11.5, 0, 12.8, LOW, SETTS, lane, rock),
        (20, 2, 33.6, 13.6, LOW, PAVING, shade(STONE, 0.86), rock),
        (-5, -5, 9, 4, MIDDLE, PAVING, square, rock),
        (15, -20, 33.6, 2, MIDDLE, PAVING, square, rock),
    ], step=1.9)
    for args in ((-33, 12.8, -26, 16, LOW, MIDDLE, "-z"), (-4.5, 11.5, -0.5, 14.7, LOW, MIDDLE, "-z"), (-24, -4.5, -19.5, -1.3, MIDDLE, HIGH, "-z"), (-14, -4.5, -10.5, -1.3, MIDDLE, HIGH, "-z"),
                 (0, -8.25, 4, -5, MIDDLE, HIGH, "-z"), (17, -24, 21, -20.8, MIDDLE, HIGH, "-z"), (28, -24, 31, -21.4, HIGH, GALLERY, "+z"), (20, 2.6, 23.2, 5.4, LOW, MIDDLE, "-x"),
                 (15, -16.85, 17, -12.1, MIDDLE, GALLERY, "-z"), (-15.8, -21.45, -14, -16.65, HIGH, LOGGIA, "+z"), (-12.25, -10.8, -10.5, -6, HIGH, LOGGIA, "-z"), (17.6, 11.7, 22.4, 13.6, MIDDLE, GALLERY, "+x")):
        plan.stairs(*args, harbour.CONCRETE, STONE)


def houses():
    """All closed houses. Neighbours differ in height and color, their feet stand on the lowest street around them."""
    h = town.house
    # West, from north to south
    h(-36, -32, -29, -22, HIGH, 9.2, OCHRE, GREEN)
    h(-29, -32, -22, -22, HIGH, 8.6, ROSE, BROWN)
    h(-36, -4.5, -30, 2.4, MIDDLE, 8.4, HONEY, GREEN)
    h(-30, -4.5, -24, -1.3, MIDDLE, 8.0, PALE, OLIVE)
    h(-30, -1.3, -26, 9, MIDDLE, 7.4, TERRACOTTA, GREEN)
    h(-36, 2.4, -30, 9, MIDDLE, 7.0, CREAM, BROWN)
    h(-36, 9, -33, 22, LOW, 6.6, ROSE, GREEN)
    # Between church square and well
    h(-14, -32, -11, -27.4, HIGH, 7.4, STONE, BROWN, RUBBLE)
    h(-14, -24, -8.6, -13, HIGH, 9.6, CREAM, GREEN)
    h(-8.6, -24, -4, -13, HIGH, 8.8, TERRACOTTA, OLIVE)
    h(-10.5, -13, 0, -5, MIDDLE, 9.2, HONEY, BROWN)
    h(-10.5, -5, -5, -1.5, MIDDLE, 7.2, STONE, GREEN, RUBBLE)
    h(-19.5, -4.5, -14, 2, MIDDLE, 9.6, OCHRE, GREEN)
    h(-19, 2, -11.4, 8, MIDDLE, 7.2, PALE, BROWN)
    h(-11.4, 2, -5, 8, MIDDLE, 7.8, ROSE, GREEN)
    h(-5, 4, 3, 8, MIDDLE, 6.6, HONEY, OLIVE)
    # Between well and palace
    h(0, -24, 7, -17, HIGH, 8.2, OCHRE, BROWN)
    h(7, -24, 15, -17, MIDDLE, 8.8, STONE, GREEN, RUBBLE)
    h(13, -29, 16, -24, HIGH, 7.6, ROSE, GREEN)
    h(15, -24, 17, -20, MIDDLE, 7.8, STONE, BROWN, RUBBLE)
    h(21, -24, 28, -20, MIDDLE, 8.0, CREAM, GREEN)
    h(4, -17, 14, -5, MIDDLE, 8.0, PALE, GREEN)
    h(9, -5, 14, -3, MIDDLE, 7.4, TERRACOTTA, BROWN)
    h(9, 1, 16, 4, MIDDLE, 7.8, OCHRE, OLIVE)
    h(7, 4, 16, 8, MIDDLE, 7.4, CREAM, GREEN)
    # South of the vaulted passage
    h(-26, 12.8, -18, 22, LOW, 6.8, CREAM, BROWN)
    h(-19, 11.5, -11, 12.8, MIDDLE, 6.8, CREAM, BROWN)
    h(-18, 12.8, -11, 22, LOW, 7.6, TERRACOTTA, GREEN)
    h(-11, 11.5, -4.5, 22, LOW, 6.6, STONE, GREEN, RUBBLE)
    h(-0.5, 11.5, 8, 22, LOW, 7.2, OCHRE, GREEN)
    h(8, 11.5, 16, 22, LOW, 6.6, ROSE, OLIVE)
    h(16, 14, 27, 22, LOW, 7.4, HONEY, BROWN)
    h(32, 14, 36, 22, LOW, 6.6, PALE, GREEN)
    # Houses that stand in the lower street and break the view along it
    h(-20.5, 22, -17, 26.6, LOW, 5.6, STONE, BROWN, RUBBLE)
    h(-14, 25.5, -9, 32, LOW, 5.8, PALE, GREEN)
    h(18, 22, 23, 28.6, LOW, 6.0, TERRACOTTA, GREEN)
    # East
    h(33, -32, 36, -24, HIGH, 7.8, OCHRE, BROWN)
    h(31, -24, 36, -20, MIDDLE, 8.4, ROSE, GREEN)
    h(33.6, -20, 36, -6, MIDDLE, 8.0, HONEY, GREEN)
    h(33.6, -6, 36, 14, LOW, 8.4, CREAM, BROWN)


def bridge(x0, x1, tint, shutters, top=7.4, closed=False):
    """House over the vaulted passage. Two arches carry it, between them one walks below its beams.

    closed: the eastern end touches a wall that has its own door, so there is no arch."""
    under = MIDDLE + 3.0
    town.solid(x0, under, 7.98, x1, top, 11.52, STUCCO, tint)
    for d0, d1 in ((x0, x0 + 0.5), (x1 - 0.5, x1))[:1 if closed else 2]:
        # It stands on a pillar at each side, with a stone below its foot and one on the ground.
        for z0, z1 in ((8, 8.25), (11.25, 11.5)):
            plan.solid((d0, MIDDLE, z0), (d1, under, z1), STUCCO, tint, 0, 1.0, skip=("-y", "+y"))
            for y, high in ((MIDDLE, 0.4), (MIDDLE + 1.94, 0.16)):
                mesh.box((d0 - 0.05, y, z0 - 0.05), (d1 + 0.05, y + high, z1 + 0.05), STUCCO, shade(STONE, 0.98), 0.02, 1.0)
        arch(plan, 2, 8.25, 11.25, MIDDLE + 2.1, under, d0, d1, STUCCO, tint)
    for x in np.arange(x0 + 0.9, x1 - 0.6, 0.75):
        mesh.rod((x, under - 0.05, 8), (x, under - 0.05, 11.5), 0.08, WOOD, shade(BEAM, random.uniform(0.7, 0.95)), 10, False)
    # Its roof ends at the wall of the palace, otherwise it would stick out into the parlour behind it.
    pitched(x0, 7.8, x1 - (0.42 if closed else 0), 11.7, top, (250, 240, 228), tint)
    town.lamp((x0 + x1) / 2, under - 0.12, 9.75)


def passage():
    for x0, z0, x1, z1 in ((-13, 8, -11.5, 9.7), (-9, 9.75, -7.5, 11.5), (11.5, 9.75, 13, 11.5)):
        # Thick pillars carry the house above, that is why they have a foot and a head of smooth stone. They break the view through the passage.
        plan.solid((x0, MIDDLE, z0), (x1, MIDDLE + 3.0, z1), RUBBLE, shade(STONE, 0.96), 0.03, skip=("-y",))
        for y, high, out in ((MIDDLE, 0.32, 0.06), (MIDDLE + 2.62, 0.14, 0.05), (MIDDLE + 2.76, 0.24, 0.1)):
            mesh.box((x0 - out, y, z0 - out), (x1 + out, y + high, z1 + out), STUCCO, shade(STONE, 0.98), 0.02, 1.0)
    bridge(-13.6, -7.0, HONEY, GREEN)
    bridge(10.6, 16.2, PALE, BROWN, 7.0, True)


def cellar():
    """Wine cellar with the parlour of the palace above it. Inside, stairs lead from the level of the passage up to the parlour."""
    wall, inner = OCHRE, shade(CREAM, 0.95)
    top = 7.9
    plan.wall(15, 2, 33.6, 2.4, LOW, top, STUCCO, wall, [(17, 19, MIDDLE, MIDDLE + 2.4), (23.4, 24.8, GALLERY, GALLERY + 2.3), (31, 32.6, GALLERY, GALLERY + 2.3), (27.6, 28.8, GALLERY + 1.0, GALLERY + 2.2)], 0.02)
    plan.wall(16, 13.6, 33.6, 14, LOW, top, STUCCO, wall, [(28.4, 30.6, 0, 2.6), (28.9, 30.1, GALLERY + 1.0, GALLERY + 2.2)], 0.02)
    plan.wall(16, 2.4, 16.4, 13.6, LOW, top, STUCCO, wall, [(9.5, 11.3, MIDDLE, MIDDLE + 2.4)], 0.02)
    plan.solid((33.3, LOW, 2.4), (33.6, top, 13.6), STUCCO, inner, 0, skip=("-y",))
    # Arches of hewn stone in the doors
    for axis, a0, a1, base, high, d0, d1 in ((0, 17, 19, MIDDLE, 2.4, 2, 2.4), (0, 28.4, 30.6, 0, 2.6, 13.6, 14), (2, 9.5, 11.3, MIDDLE, 2.4, 16, 16.4)):
        town.portal(axis, a0, a1, base, base + high, d0, d1, wall)
    # Floor of the parlour with the hole for the stairs, then its ceiling
    slab = GALLERY - 0.3
    for x0, z0, x1, z1 in ((16.4, 2.4, 33.3, 11.7), (22.4, 11.7, 33.3, 13.6), (16.4, 11.7, 17.6, 13.6)):
        plan.solid((x0, slab, z0), (x1, GALLERY, z1), WOOD, (226, 196, 164), 0, 1.0)
    plan.solid((16.4, top - 0.2, 2.4), (33.3, top, 13.6), STUCCO, inner, 0, 1.2)
    for x in np.arange(17.0, 33.0, 0.8):
        ends = (2.4, 11.7) if 17.4 < x < 22.6 else (2.4, 13.6)
        mesh.box((x - 0.07, slab - 0.14, ends[0]), (x + 0.07, slab, ends[1]), WOOD, shade(BEAM, random.uniform(0.6, 0.8)), 0)
        mesh.box((x - 0.07, top - 0.34, 2.4), (x + 0.07, top - 0.2, 13.6), WOOD, shade(BEAM, random.uniform(0.75, 0.95)), 0)
    plan.solid((20, LOW, 11.7), (22.4, MIDDLE, 13.6), RUBBLE, shade(STONE, 0.9), 0, skip=("-y",))
    for low, high in (((17.6, GALLERY, 11.5), (22.4, GALLERY + 0.95, 11.7)), ((17.4, GALLERY, 11.5), (17.6, GALLERY + 0.95, 13.6))):
        plan.solid(low, high, WOOD, shade(BEAM, 1.25), 0.015)
    # A low wall secures the edge of the upper part of the cellar
    plan.solid((19.7, MIDDLE, 5.4), (20, MIDDLE + 0.9, 11.7), RUBBLE, STONE, 0.03, skip=("-y",))
    for x in (24.4, 28.6):
        plan.solid((x - 0.35, LOW, 7.55), (x + 0.35, slab, 8.25), RUBBLE, STONE, 0.03, skip=("-y", "+y"))
        for y in (LOW, slab - 0.3):
            mesh.box((x - 0.45, y, 7.45), (x + 0.45, y + 0.3, 8.35), harbour.CONCRETE, STONE, 0.04)
    barrels(plan, 25.62, 2.45, 31.96, 3.96, LOW)
    barrels(plan, 31.65, 6.46, 33.3, 10.96, LOW)
    for x, z in ((18.2, 7.4), (24.4, 5.2), (30.0, 7.9), (26.4, 11.4)):
        town.lamp(x, slab - 0.14, z)
    for x, z in ((20.0, 8.0), (28.0, 8.0)):
        town.lamp(x, top - 0.34, z)
    pitched(15.9, 2, 33.7, 14, top, (252, 240, 228), wall)
    # The eaves are within reach from the parapet of the balcony and of the gallery.
    plan.hidden((15.6, top - 0.2, 1.64), (34, top + 0.25, 2), "canopy")
    plan.hidden((16, top, 2), (33.6, top + 0.9, 14), "canopy")
    # Table and chests of the parlour
    plan.solid((25.2, GALLERY, 8.6), (28.4, GALLERY + 0.9, 9.8), WOOD, shade(BEAM, 0.85), 0.03)
    plan.solid((20.4, GALLERY, 4.2), (21.6, GALLERY + 1.1, 5.4), WOOD, shade(BEAM, 0.75), 0.03)
    # Balcony over the courtyard
    plan.solid((21.1, GALLERY - 0.3, 0.7), (27, GALLERY, 2), STUCCO, STONE, 0.02)
    for x in (21.6, 24.05, 26.5):
        mesh.box((x - 0.12, GALLERY - 0.75, 0.95), (x + 0.12, GALLERY - 0.29, 2.02), harbour.CONCRETE, STONE, 0.05)
        plan.hidden((x - 0.12, GALLERY - 0.75, 0.95), (x + 0.12, GALLERY - 0.3, 2), "round")
    town.balustrade(21.1, 0.7, 27, 0.92, GALLERY)
    town.balustrade(21.1, 0.92, 21.32, 2, GALLERY)
    town.balustrade(26.78, 0.92, 27, 2, GALLERY)


def palace():
    """Target B: a courtyard with a gallery on columns along two of its sides."""
    slab = GALLERY - 0.3
    plan.wall(14, -17, 15, 1, MIDDLE - 0.05, 7.4, STUCCO, OCHRE, [(-2.7, 0.7, 0.05, 2.75)], 0.02)
    town.portal(2, -2.7, 0.7, MIDDLE, MIDDLE + 2.7, 14, 15, OCHRE)
    # The wall goes on below its openings: the pavement covers its plaster there.
    for x0, z0, x1, z1 in ((14, -2.7, 15, 0.7), (17, 2, 19, 2.4), (16, 9.5, 16.4, 11.3)):
        edges.patch(x0, z0, x1, z1, MIDDLE + 0.012, PAVING, shade(STONE, 0.94))
    town.coping(13.95, -17, 15.05, 1, 7.4)
    # The lane in front of it, between two houses
    for low, high in (((15, slab, -20), (33.6, GALLERY, -16.85)), ((30.3, slab, -16.85), (33.6, GALLERY, 2))):
        plan.solid(low, high, STUCCO, STONE, 0, 1.0)
    plan.solid((28, HIGH, -21.4), (31, GALLERY, -20), RUBBLE, STONE, 0, skip=("-y",))
    # The stone stands a little in front of the stairs, whose sides end in the same place.
    plan.hidden((15, MIDDLE, -16.85), (17, GALLERY - 0.3, -16.55), RUBBLE)
    mesh.box((15, MIDDLE, -16.88), (17.03, GALLERY - 0.3, -16.55), RUBBLE, STONE, 0, 0.95, ("-y",))
    corners = [(x, -17.05) for x in (17.25, 20.5, 23.75, 27.0)] + [(30.46, z) for z in (-17.05, -13.4, -9.7, -6.0, -2.3, 1.4)]
    for x, z in corners:
        column(plan, x, z, MIDDLE, slab, 0.2)
    for (x0, z0), (x1, z1) in zip(corners, corners[1:]):
        # Shallow arches from column to column, only drawn
        if abs(x1 - x0) > 1:
            town.arcade(0, x0, x1, slab, -17.2, -16.9)
        else:
            town.arcade(2, z0, z1, slab, 30.31, 30.61)
    town.balustrade(17.02, -17.08, 30.3, -16.86, GALLERY)
    town.balustrade(30.31, -16.86, 30.53, 2, GALLERY)
    # Above the stairs in the lane
    town.balustrade(17, -20, 21, -19.78, GALLERY)
    # Somebody who jumps up from it touches the eaves of both houses.
    plan.hidden((16.9, 7.6, -20.3), (17.6, 8.4, -19.4), "canopy")
    plan.hidden((20.5, 7.6, -20.3), (22.2, 8.4, -19.4), "canopy")
    for x in (19, 25.4):
        town.lamp(x, slab, -18.5)
    for z in (-11.5, -4.2):
        town.lamp(32, slab, z)
    trough(plan, 18.5, -13.9, 19.7, -12.0, MIDDLE)
    trough(plan, 25.4, -12.96, 27.2, -11.62, MIDDLE)
    trough(plan, 18.46, -6.46, 19.75, -4.62, MIDDLE)
    trough(plan, 21.62, -2.54, 23.96, -1.62, MIDDLE)
    town.crate(26.25, -5.54, 27.75, -4.04, MIDDLE, 1.25)


def church_square():
    """Target A: the front of the church in the west, a loggia over arcades in the east."""
    town.church(-36, -22, -31, -9, HIGH)
    town.bell_tower(-36, -9, -31.6, -4.5, HIGH)
    floor, slab = LOGGIA, LOGGIA - 0.32
    plan.solid((-17.75, slab, -16.65), (-14.3, floor, -4.5), STUCCO, STONE, 0, 1.0)
    plan.solid((-17.75, slab, -22), (-15.86, floor, -16.65), STUCCO, STONE, 0, 1.0)
    plan.wall(-14.3, -16.65, -14, -4.5, HIGH, 9.3, STUCCO, CREAM, [(-8.8, -6, 0, 2.6), (-12.9, -10.9, LOGGIA - HIGH, LOGGIA - HIGH + 2.4)], 0.02)
    town.portal(2, -8.8, -6, HIGH, HIGH + 2.6, -14.3, -14, CREAM)
    # Wall between the arcade and its stairs
    plan.solid((-15.95, HIGH, -21.78), (-15.8, floor + 0.95, -16.65), STUCCO, CREAM, 0, skip=("-y",))
    places = (-21.7, -18.3, -15.02, -11.56, -8.19, -4.8)
    for z in places:
        column(plan, -17.5, z, HIGH, slab, 0.24)
        column(plan, -17.6, z, floor + 0.95, 9.0, 0.13)
    for z0, z1 in zip(places, places[1:]):
        town.arcade(2, z0, z1, slab, -17.7, -17.3)
    # Closed all around: who wants to get down to the square jumps over it.
    town.balustrade(-17.75, -22, -17.45, -4.5, floor)
    town.balustrade(-17.45, -22, -15.8, -21.78, floor)
    plan.solid((-17.9, 9.0, -22), (-14, 9.3, -4.5), WOOD, (214, 184, 150), 0, 1.0)
    pitched(-17.9, -22, -14, -4.5, 9.3, (252, 240, 228), CREAM)
    plan.hidden((-14, 9.1, -22.3), (-13.6, 9.65, -4.2), "canopy")
    plan.hidden((-18.3, 9.1, -22.3), (-17.9, 9.65, -4.2), "canopy")
    for z in (-19, -10, -6.5):
        town.lamp(-16.6, slab, z)
    town.lamp(-16.0, 9.0, -11.6)
    # Stairs from the lane behind it, with their landing
    plan.solid((-14, HIGH, -13), (-10.5, LOGGIA, -10.8), RUBBLE, STONE, 0, skip=("-y",))
    town.balustrade(-14, -11.0, -12.25, -10.8, LOGGIA)
    trough(plan, -28.75, -18.17, -27.04, -16.46, HIGH)
    town.crate(-21.38, -17.54, -19.46, -16.46, HIGH, 1.2)
    trough(plan, -28.54, -10.54, -26.62, -9.46, HIGH)
    town.crate(-19.7, -11.4, -18.6, -9.5, HIGH, 1.15)
    trough(plan, -23.67, -7.0, -21.33, -5.4, HIGH)
    town.crate(-19.17, -27.75, -17.46, -26.04, HIGH, 1.3)


def well_square():
    """The middle of the town, where three lanes and the passage meet."""
    harbour.fountain(2.6, -0.7, MIDDLE)
    town.crate(2.7, -16.9, 3.95, -15.75, HIGH, 1.2)
    town.crate(6.62, -4.95, 8.88, -3.75, MIDDLE, 1.2)
    trough(plan, -4.95, 2.25, -3.54, 3.95, MIDDLE)


def streets():
    """Cover in the streets: stalls, chests, carts of wine and troughs with flowers."""
    for x0, z0, x1, z1, y, kind, i in ((-32.9, 10.25, -31.25, 12.4, MIDDLE, "stall", 0), (-32.9, 18.0, -31.25, 20.5, LOW, "stall", 1), (-27.96, 18.8, -26.05, 21.17, LOW, "stall", 2),
                                       (-20.96, 5.46, -19.1, 7.54, MIDDLE, "stall", 1), (-25.95, 2.46, -24.05, 5.17, MIDDLE, "high", 0), (-25.95, 6.62, -24.25, 8.88, MIDDLE, "high", 0), (-22.75, 0.62, -21.25, 2.17, MIDDLE, "trough", 0),
                                       (6.54, 22.02, 9.46, 23.17, LOW, "low", 0), (-8.88, 24.46, -7.75, 26.75, LOW, "trough", 0), (-30.54, 26.83, -28.83, 28.54, LOW, "low", 0), (-24.54, 29.46, -22.25, 31.17, LOW, "trough", 0), (25.62, 28.46, 27.75, 30.38, LOW, "high", 0),
                                       (-13.38, -25.17, -11.04, -24.02, HIGH, "low", 0), (4.04, -25.17, 6.38, -24.02, HIGH, "trough", 0), (1.7, -29, 3.5, -27.4, HIGH, "low", 0), (23.04, -31.88, 25.38, -30.46, HIGH, "low", 0)):
        if kind == "stall":
            town.stall(x0, z0, x1, z1, y, i)
        elif kind == "trough":
            trough(plan, x0, z0, x1, z1, y)
        else:
            town.crate(x0, z0, x1, z1, y, 2.3 if kind == "high" else 1.2)


def marks():
    for (x, z), y, letter in ((A, HIGH, "a"), (B, MIDDLE, "b")):
        plan.zone(f"site_{letter}", (x, y + 1, z), (8, 2.2, 8))
        kit.frame_lines(x - 4, z - 4, x + 4, z + 4, 0.14, (176, 74, 48), y)
        ground(letter, x, z, 1.9, 1.9, 0, y, (176, 74, 48), 0.95, "markings")
    plan.zone("buy_attack", (3.3, 1.5, 27.3), (17.8, 3, 6.8))
    plan.zone("buy_defend", (2.4, HIGH + 1.5, -28.4), (17.2, 3, 6.2))
    for i in range(8):
        for k in range(3):
            plan.spawn(round(-3.9 + i * 2.05, 2), round(25.2 + k * 2.0, 2), 0, "attack")
    # The cover in the middle of the upper street keeps its place.
    for x in (-5.0, -3.0, -1.0, 0.8, 4.4, 6.4, 8.4, 10.4):
        for z in (-26.2, -28.2, -30.4):
            plan.spawn(x, z, 180, "defend")
    for x, z in ((-33.6, 24.5), (-26, 24.5), (-34, 30.4), (15.4, 30.4), (33.6, 24.4), (33.4, 30.4), (-29.6, 17.4), (-22.4, 10.6), (-22.4, 3.8), (-16.8, 9.8), (4.4, 9.8), (-2.4, 17.6), (6.4, 2.4), (-3.4,
              -2.6), (29.6, 17.8), (24.6, 10.4), (30.6, 4.9), (28.6, -1.4), (17.4, -8.4), (27.8, -14.8), (-29.4, -20.2), (-25.4, -7.2), (-19.4, -20.4), (-19.4, -30.6), (28.8, -27.8), (18.4, -28.2), (-2.2,
              -20.4), (1.8, -11.8), (-12.4, 0.4)):
        plan.spawn(x, z, clear_view(plan, x, z))


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    mesh.weld = True
    for part in (land, houses, passage, cellar, palace, church_square, well_square, streets, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    import borgo_look
    borgo_look.dress(plan, town)
    plan.finish(folder, rays, large=2.4, narrow=5.0, amount=0.018, high=0.03)


if __name__ == "__main__":
    main()
