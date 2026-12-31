"""Builds the map "U-Boot": a missile submarine, larger inside than any real one.

Usage: python uboot.py <mods/base> [rays] [--plan picture.png]
The bow lies in the west. Lower deck 0 m, main deck 3.2 m, upper deck 6.4 m, tower 9.6 m, and three crawlways that are 1.4 m high.
Attackers start in the torpedo room, defenders in the engine room. The control room on the main deck is target A, the reactor below it target B.
"""
import json
import math
import re
import sys

import numpy as np

import map_finish
import map_kit as kit
import uboot_command as command
import uboot_lines as lines
import uboot_look as look
import uboot_parts as parts
import uboot_torpedo as torpedoes
from geometry import linear
from map_kit import METAL, WHITE, Face, mesh, shade
from map_plan import Plan
from uboot_look import SEA, STYLES  # noqa: F401
from uboot_parts import CHROME, GRAPHITE, HULL as BLACK_HULL, IVORY, OLIVE, SCARLET

H, TOP, HULL, ROOF, LOWDUCT = 3.2, 6.4, 9.6, 12.2, 1.4
TUBES = [(x, z) for x in (-26.4, -22.4, -18.4, -12, -8, -4) for z in (-3.4, 3.4)]
# Places where a blast opens the wall: (middle, width along the wall, axis through it)
BREACHES = [((-21.6, H + 1.2, -8), 1.8, 2), ((-8.4, 1.2, 8), 2.0, 2), ((9.2, H + 1.2, -8), 2.0, 2), ((24, 1.2, -0.9), 2.2, 0), ((1, 1.2, -1.1), 2.2, 0), ((5.9, TOP + 1.2, 0), 2.0, 2), ((-35, 1.2, 5.9), 1.9, 0)]
KEEL = [(-7.4, -2.1, 3.2, -0.9), (2, -7.7, 3.2, -0.9), (3.2, -7.7, 8.8, -6.5)]
# Rooms: (x0, z0, x1, z1, from, to, style)
ROOMS = [
    (-45, -8, -35.2, 8, 0, TOP, "torpedo"), (-34.8, -13, -29.2, 13, 0, H - 0.25, "torpedo"), (-34.8, -13, -29.2, 0, H - 0.25, TOP, "torpedo"),
    (-28.8, -7.8, 0.8, 7.8, 0, HULL, "missile"),
    (-28.8, -13, -17.6, -8.2, H, TOP, "wood"), (-17.2, -13, -6.4, -8.2, H - 0.25, TOP, "tiles"), (-6, -13, 3.8, -8.2, H, TOP, "wood"),
    (-19, -13, -3, -8.2, 0, H - 0.25, "engine"), (-28.8, 8.2, -15.2, 13, 0, H - 0.25, "crew"), (-14.8, 8.2, -4.2, 13, 0, H - 0.25, "crew"), (-3.8, 8.2, 3.8, 13, 0, H - 0.25, "engine"),
    (-19, 8.2, -4.2, 13, H, TOP, "pool"), (-3.8, 8.2, 3.8, 13, H, TOP, "crew"),
    (1.2, -7.8, 3.8, 7.8, 0, TOP - 0.25, "dark"),
    (4.2, -7.8, 17.8, 7.8, H, TOP, "control"), (4.2, -13, 17.8, -8.2, H, TOP, "control"), (4.2, 8.2, 17.8, 13, H - 0.25, TOP, "control"),
    (4.2, -8, 23.8, 13, 0, H - 0.25, "reactor"), (18.2, -7.8, 23.8, 13, H - 0.25, TOP, "reactor"), (18.2, -13, 23.8, -8.2, H, TOP, "engine"),
    (24.2, -13, 34.8, 13, 0, TOP, "engine"), (35.2, -8, 45, 8, H, TOP, "engine"),
    (1.2, 0.2, 11.8, 7.8, TOP, HULL, "wood"), (1.2, -7.8, 11.8, -0.2, TOP, HULL, "wood"), (12.2, -7.8, 23.8, 7.8, TOP - 0.25, HULL, "control"),
    (6.8, -3.2, 22.8, 3.2, HULL - 0.25, ROOF, "dark"),
]


def upper(a, b):
    """Door on the main deck in a wall that begins on the lower one."""
    return a, b, H, H + 2.3


def third(a, b):
    return a, b, TOP, TOP + 2.3


def lower(a, b):
    return a, b, 0, 2.3


def hatch(a, b, y=0):
    """Way into a crawlway."""
    return a, b, y, y + LOWDUCT


def pane(a, b):
    return a, b, 0.95, 2.1


class Submarine(Plan):
    """All walls and decks are plain boxes here. Their surfaces come at the end, see uboot_look.skin."""

    def __init__(self, *size):
        super().__init__(*size)
        self.structure, self.rails = [], []
        self.lights = look.Lights()

    def shape(self, x0, y0, z0, x1, y1, z1, kind="wall"):
        low, high = self.hidden((x0, y0, z0), (x1, y1, z1), {"wall": "base:metal", "deck": "base:tread"}.get(kind, kind))
        self.structure.append((low, high, kind))
        return low, high

    def bulkhead(self, x0, z0, x1, z1, y0, y1, *openings):
        """Wall with openings: (from, to, bottom, top), heights from y0."""
        before = len(self.bodies)
        pieces = len(mesh.pieces)
        self.wall(x0, z0, x1, z1, y0, y1, "base:metal", openings=list(openings))
        del mesh.pieces[pieces:]
        self.structure += [(low, high, "wall") for low, high, _, _ in self.bodies[before:]]
        del self.bodies[before:]

    def block(self, y0, y1, *rows):
        for x0, z0, x1, z1 in rows:
            self.shape(x0, y0, z0, x1, y1, z1)

    def deck(self, *rows, y=H):
        for x0, z0, x1, z1 in rows:
            self.shape(x0, y - 0.25, z0, x1, y, z1, "deck")

    def rail(self, *rows, y=H):
        for x0, z0, x1, z1 in rows:
            self.rails.append(self.hidden((x0, y, z0), (x1, y + 1, z1), "base:metal"))

    def flight(self, x0, z0, x1, z1, way, y0=0.0, y1=H):
        self.stairs(x0, z0, x1, z1, y0, y1, way, METAL, (128, 134, 140), (206, 164, 48))
        # Nobody looks through the joints between two steps.
        count = math.ceil((y1 - y0) / 0.2 - 0.001)
        axis, sign = {"x": 0, "z": 2}[way[1]], 1 if way[0] == "+" else -1
        low, high = np.array((x0, y0, z0), dtype=float), np.array((x1, y1, z1), dtype=float)
        run = (high[axis] - low[axis]) / count
        for i in range(1, count):
            a, b, y = low.copy(), high.copy(), y0 + (y1 - y0) * i / count
            place = low[axis] + run * i if sign > 0 else high[axis] - run * i
            a[axis], b[axis], a[1], b[1] = place - 0.04, place + 0.04, y - 0.06, y - 0.004
            mesh.box(a, b, METAL, (128, 134, 140), 0, None, ("-y",))
            kit.keep(hidden=True)

    def at(self, x0, z0, x1, z1, y, tall=1.1):
        return np.array((x0, y, z0), dtype=float), np.array((x1, y + tall, z1), dtype=float)


plan = Submarine("uboot", 45.4, 13.4, 17)


# ---------- Hull, bulkheads and decks ----------

def hull():
    p = plan
    before = len(mesh.pieces)
    p.ground([(-45.4, -13.4, 45.4, 13.4, 0, METAL, WHITE), (35, -8, 45, 8, H, METAL, WHITE)] + [(*q, -1.6, METAL, WHITE) for q in KEEL])
    del mesh.pieces[before:]
    p.structure += [box for box in p.boxes if box[2] == "ground"]
    p.block(0, TOP, (-45.4, -13.4, 45.4, -13), (-45.4, 13, 45.4, 13.4), (-45.4, -13, -45, 13), (45, -13, 45.4, 13))
    for x0, x1 in ((-45, -35), (35, 45)):
        p.block(0, TOP, (x0, -13, x1, -8), (x0, 8, x1, 13))
    for x0, z0, x1, z1, y in ((-45, -8, -29, 8, TOP), (-29, -8, 6.8, 8, HULL), (23, -8, 24, 8, HULL), (6.8, -8, 23, -3.4, HULL), (6.8, 3.4, 23, 8, HULL), (6.8, -3.4, 23, 3.4, ROOF),
                              (24, -8, 45, 8, TOP), (-35, -13, 35, -8, TOP), (-35, 8, 35, 13, TOP)):
        p.shape(x0, y, z0, x1, y + 0.3, z1, "canopy")


def bow():
    p = plan
    p.bulkhead(-35.2, -8, -34.8, 8, 0, TOP, lower(-7.8, -5.7), lower(1.4, 3.8))
    p.flight(-34.8, -5.5, -32.3, -0.1, "-z")
    p.deck((-35, -13, -29, -5.5), (-32.3, -5.5, -29, 0), (-35, 0, -29, 13))
    p.block(H, TOP, (-35, 0, -30.8, 13), (-29.6, 0, -29.2, 9.8), (-30.8, 11, -29.2, 13))
    p.block(H + LOWDUCT, TOP, (-30.8, 0, -29.2, 11))
    p.bulkhead(-29.2, -13, -28.8, 13, 0, HULL, lower(-1.1, 1.3), lower(5.2, 7.3), lower(10.7, 12.8), upper(-7.4, -5.2), upper(-12, -10), hatch(9.8, 11, H))


def missile_hall():
    p = plan
    p.bulkhead(-28.8, -8.2, 1, -7.8, 0, HULL, lower(-8.6, -6.4), upper(-16.4, -14.2))
    p.bulkhead(-28.8, 7.8, 1, 8.2, 0, HULL, lower(-12.4, -10.2), upper(-16.4, -14.2))
    p.deck((-28.8, -7.8, -17.2, -4.7), (-17.2, -7.8, -13.2, 7.8), (-13.2, -2.1, 0.8, 2.1))
    p.rail((-28.8, -4.8, -17.2, -4.7), (-17.2, -4.7, -17.1, 4.9), (-13.3, -7.8, -13.2, -2.1), (-13.3, 2.1, -13.2, 5.2), (-13.2, -2.1, 0.8, -2), (-13.2, 2, 0.8, 2.1))
    p.flight(-22.8, 5.2, -17.2, 7.4, "+x")
    p.flight(-13.2, 5.2, -7.6, 7.4, "+x", H, TOP)
    p.deck((-7.6, 4.7, 0.8, 7.8), y=TOP)
    p.rail((-7.6, 4.7, 0.8, 4.8), (-7.7, 4.7, -7.6, 5.2), y=TOP)


def starboard():
    """Mess, galley and officers above, batteries and a crawlway below."""
    p = plan
    p.deck((-29, -13, -13.2, -8), (-13.2, -10.8, -7.6, -8), (-7.6, -13, 4, -8))
    p.bulkhead(-17.6, -13, -17.2, -8.2, H, TOP, lower(-12.6, -10.8))
    p.bulkhead(-6.4, -13, -6, -8.2, H, TOP, lower(-10.2, -8.4))
    p.rail((-13.2, -11, -7.6, -10.9))
    p.block(0, H - 0.25, (-29, -13, -19, -8.2))
    p.block(0, LOWDUCT, (-3, -13, 3.8, -12.2), (4.2, -13, 24, -12.2), (-3, -11, 3.8, -8), (4.2, -11, 6, -8), (7.2, -12.2, 24, -9.6), (6, -8.4, 12, -8), (13.2, -8.4, 24, -8))
    p.block(LOWDUCT, H - 0.25, (-3, -13, 3.8, -8), (4.2, -13, 24, -8))
    p.flight(-13.2, -13, -7.6, -11, "-x")


def port():
    """Bunks and stores below, pool and gym above."""
    p = plan
    p.bulkhead(-15.2, 8.2, -14.8, 13, 0, H - 0.25, lower(8.4, 10.2))
    p.bulkhead(-4.2, 8.2, -3.8, 13, 0, H - 0.25, lower(11, 12.9))
    p.deck((-29, 8, 4, 13))
    p.block(H, TOP, (-28.8, 8.2, -19, 9.8), (-28.8, 11, -19, 13))
    p.block(H + LOWDUCT, TOP, (-28.8, 9.8, -19, 11))
    p.bulkhead(-4.2, 8.2, -3.8, 13, H, TOP, lower(8.4, 10.1))


def middle():
    """Lock, control room with sonar and radio, reactor below."""
    p = plan
    p.bulkhead(0.8, -7.8, 1.2, 7.8, 0, HULL, lower(-6.2, -4), lower(2.6, 4.8), upper(-1.1, 1.1), third(5, 7))
    p.bulkhead(3.8, -13, 4.2, 13, 0, TOP, lower(-2.4, -0.2), lower(8.3, 10.3), hatch(-12.2, -11), upper(-4.6, -2.4), upper(3.4, 5.4), upper(-12.4, -10.4), upper(11, 12.9))
    p.deck((1, -8, 4, 8))
    p.bulkhead(1.2, -8.2, 3.8, -7.8, 0, TOP)
    p.bulkhead(1.2, 7.8, 3.8, 8.2, 0, TOP)
    p.deck((4, -8, 18, 8), (4, -13, 35, -8), (4, 8, 18, 10.9), (4, 10.9, 9.6, 13), (15.2, 10.9, 18, 13))
    p.bulkhead(4.2, -8.2, 18, -7.8, H, TOP, lower(13.2, 15.4), lower(5, 6.8))
    p.bulkhead(4.2, 7.8, 18, 8.2, H, TOP, lower(9, 11))
    p.bulkhead(17.8, -13, 18.2, 13, H, TOP, lower(0.1, 2.1), lower(-10.4, -8.6), lower(8.4, 10.2), pane(3.4, 6))
    p.flight(9.6, 11.1, 15.2, 13, "-x")
    p.rail((9.6, 10.8, 15.2, 10.9))
    p.bulkhead(23.8, -8, 24.2, 13, 0, H - 0.25, lower(-6.4, -4.2), lower(2.6, 5))
    p.deck((18, -8, 24, 2.4), (18, 9.6, 24, 13), (18, 8, 19.4, 9.6), (22.4, 8, 24, 9.6))
    p.rail((18.2, 2.3, 24, 2.4))
    p.bulkhead(18.2, -8.2, 24, -7.8, H, TOP, lower(20.4, 22.4))
    p.bulkhead(23.8, -13, 24.2, 13, H, TOP, lower(-4.8, -2.6), lower(-12.6, -10.6), lower(10.9, 12.9))
    p.bulkhead(18.2, 7.8, 30, 8.2, H, TOP, (24.8, 26.8, 0.95, 2.1))


def keel():
    """Crawlway below the deck, from the missile hall to the reactor."""
    p = plan
    p.flight(-7.4, -2.1, -4.6, -0.9, "-x", -1.6, 0)
    p.flight(6, -7.7, 8.8, -6.5, "+x", -1.6, 0)
    # The openings are longer than the stairs, because nobody fits below the deck with one foot on the first step.
    for x0, z0, x1, z1 in ((-3.7, -2.1, 3.2, -0.9), (2, -7.7, 3.2, -2.1), (3.2, -7.7, 5.1, -6.5)):
        p.shape(x0, -0.2, z0, x1, 0, z1, "deck")


def upper_deck():
    p = plan
    p.deck((1, -8, 14, 8), (14, -8, 16.4, 3), (14, 5.4, 16.4, 8), (16.4, -8, 18.3, 8), (18.3, -8, 20.3, -6.5), (18.3, -1, 20.3, 8), (20.3, -8, 24, 8), y=TOP)
    p.flight(18.3, -6.5, 20.3, -1, "+z", H, TOP)
    p.rail((18.2, -6.6, 20.4, -6.5), (18.2, -6.5, 18.3, -1), (20.3, -6.5, 20.4, -1), y=TOP)
    p.bulkhead(1.2, -8.2, 24, -7.8, TOP, HULL)
    p.bulkhead(1.2, 7.8, 24, 8.2, TOP, HULL)
    p.bulkhead(23.8, -7.8, 24.2, 7.8, TOP, HULL)
    p.bulkhead(11.8, -7.8, 12.2, 7.8, TOP, HULL, lower(-4, -1.8))
    p.bulkhead(1.2, -0.2, 11.8, 0.2, TOP, HULL, lower(8.2, 10.2))
    # Tower: stairs from the periscope room, a shaft down to the captain
    p.flight(16.8, 1.2, 22.4, 3, "-x", TOP, HULL)
    p.deck((7, -3.2, 8, 3.2), (8, -1, 9.8, 3.2), (8, -3.2, 9.8, -2.8), (9.8, -3.2, 16.8, 3.2), (16.8, -3.2, 22.8, 1.2), y=HULL)
    p.block(HULL, ROOF, (6.8, -3.4, 23, -3.2), (6.8, 3.2, 23, 3.4), (6.8, -3.2, 7, 3.2), (22.8, -3.2, 23, 3.2))
    p.rail((16.8, 1.1, 22.8, 1.2), (16.7, 3, 22.8, 3.1), y=HULL)


def stern():
    p = plan
    p.deck((24, 8, 35, 13), (30, 4.4, 35, 8), (24, -8, 35, -4.6), (24, -4.6, 28, -1.7))
    p.flight(29.4, -1.5, 34.8, 1.5, "+x")
    p.rail((30, 4.4, 35, 4.5), (28, -4.7, 34.8, -4.6), (24.2, -1.8, 28, -1.7), (27.9, -4.6, 28, -1.7), (30, 4.4, 30.1, 7.8))
    p.bulkhead(34.8, -13, 35.2, 13, 0, TOP, upper(-7.4, -5.2), upper(-1.3, 1.3), upper(5.2, 7.4))


# ---------- What stands in the rooms ----------

def furnish():
    import pegelturm as tower
    tower.plan = plan
    p, at = plan, plan.at
    # Bow
    parts.torpedo_doors(-45)
    for z in (-3.9, 0.9):
        torpedoes.rack(p, *at(-43.6, z, -37.4, z + 3.0, 0, 4.2))
    for z in (-7.9, 5.6):
        torpedoes.rack(p, *at(-43.6, z, -37.8, z + 2.3, 0, 3.4))
    tower.cabinets(*at(-31.4, 1.6, -30.4, 3.6, 0, 2.4), (150, 164, 160))
    tower.cabinets(*at(-34, 8, -31.6, 9.4, 0, 2.4), (150, 164, 160))
    parts.tanks(p, *at(-31.2, -10.4, -29.4, -8.6, 0, 2.4))
    kit.steel_crate(*crate(-32.2, -10, -31, -9, H, 1.1), OLIVE)
    # Missile hall
    for i, (x, z) in enumerate(TUBES):
        parts.tube(p, x, z, (10 if z < 0 else 20) + i // 2 + 1, HULL)
        lines.tube_lines(x, z, 1 if z < 0 else -1, [(0, H), (H, H), (TOP, 2.72)])
    kit.steel_crate(*crate(-25.4, -0.6, -23.6, 0.5, 0, 1.1), OLIVE)
    tower.cabinets(*at(-16.4, -1.4, -14.4, 0.6, 0, 2.4), (96, 104, 114))
    kit.steel_crate(*crate(-10.6, 0.6, -8.6, 1.8, 0, 1.1), (116, 66, 48))
    parts.pump(p, *at(-21, -7.6, -19.6, -6, 0))
    tower.cabinets(*at(-3.2, -7.6, -1.6, -6, 0, 2.4), (96, 104, 114))
    parts.pump(p, *at(-6.8, 6, -5.2, 7.4, 0))
    kit.steel_crate(*crate(-2.6, -1.8, -1.2, -0.6, 0, 1.1), OLIVE)
    kit.steel_crate(*crate(-24, -7.8, -22.6, -6.9, H, 1.1), (116, 66, 48))
    parts.console(p, *at(-16, -0.8, -14.6, 0.6, H, 1.2), "-x")
    kit.steel_crate(*crate(-7.4, 0.9, -6, 2, H, 1.1), OLIVE)
    # Mess and galley
    parts.mess_table(p, *at(-26.6, -10.8 - 0.35, -24, -9.9 + 0.35, H, 0.8))
    parts.mess_table(p, *at(-22.4, -12.8, -19.8, -11.8 + 0.4, H, 0.8))
    parts.wood_cabinet(p, *at(-20, -9.4, -18.6, -8.2, H, 2.4), "-z")
    parts.galley(p, *at(-12.4, -8.9, -9.4, -8.2, H, 0.9), "-z")
    parts.table(p, *at(-3.4, -12.8, -1, -11.4, H, 0.8))
    parts.wood_cabinet(p, *at(-2, -9.4, -0.2, -8.2, H, 2.4), "-z")
    # Batteries
    for box in (at(-17.6, -12.8, -14, -11.6, 0, 2.4), at(-17.6, -9.6, -14, -8.4, 0, 2.4), at(-12.6, -9.4, -10, -8.2, 0, 2.4)):
        parts.battery(p, *box)
    # Bunks and stores
    parts.bunks(p, *at(-26.6, 8.2, -23.4, 9.8, 0, 2.4), "+z")
    parts.bunks(p, *at(-22, 11.4, -18.6, 13, 0, 2.4), "-z")
    parts.bunks(p, *at(-13, 11.8, -9.4, 13, 0, 2.4), "-z")
    parts.pump(p, *at(-7.6, 8.2, -5.6, 9.6, 0))
    tower.cabinets(*at(-2.4, 8.2, 0.4, 9.2, 0, 2.4), (150, 164, 160))
    parts.pump(p, *at(0, 11.8, 2, 13, 0), (92, 116, 140))
    pool(-13.4, 10.2, -6, 12.8)
    parts.sauna(p, *at(-18.6, 11.4, -17, 13, H))
    tower.cabinets(*at(-1.6, 8.2, 0.6, 9.2, H, 2.0), (92, 118, 140))
    parts.bench_press(p, *at(-2.6, 11.8, -0.6, 12.8, H))
    # Control room
    for x in (9, 12.2):
        parts.periscope(p, *at(x, -1.1, x + 0.8, -0.3, H + 0.16, 2.3), TOP - 0.25)
    parts.table(p, *at(9.6, 2, 12.4, 3.6, H), parts.WOOD, (196, 156, 122))
    command.periscope_stand(p, 8.7, -2.1, 13.3, 0.5, H, [(9.4, -0.7), (12.6, -0.7)], TOP - 0.25)
    command.helm(p, *at(6.3, -2, 7.2, 0.8, H, 1.3), "+x")
    for z in (-1.3, 0.1):
        command.seat(p, 7.86, z, H, "-x")
    parts.console(p, *at(6.4, 1.9, 8.8, 2.75, H, 1.2), "+z")
    parts.console(p, *at(13.4, 1.9, 14.25, 4.5, H, 1.2), "+x")
    for x, z in ((7.0, 3.1), (8.2, 3.1), (14.62, 2.5), (14.62, 3.7)):
        command.stool(p, x, z, H)
    command.plot_table(p, 10.25, 5.3, H)
    command.ballast_valves(p, *at(4.25, -7.7, 4.62, -4.9, H, 2.3), "+x")
    parts.console(p, *at(9.4, -5.8, 12, -4.9, H, 1.2), "+z")
    parts.console(p, *at(16.7, 2.4, 17.7, 5.4, H, 1.2), "-x")
    tower.cabinets(*at(4.4, 6.6, 5.7, 7.7, H, 2.0), (82, 90, 102))
    tower.cabinets(*at(16.2, -7.6, 17.6, -5.6, H, 2.0), (82, 90, 102))
    parts.console(p, *at(8, -12.8, 11, -11.8, H, 1.2), "+z")
    tower.cabinets(*at(12.2, -13, 14, -11.8, H, 2.0), (82, 90, 102))
    parts.console(p, *at(12, 8.2, 14, 9, H, 1.2), "+z")
    cream = parts.CREAM
    parts.panels(p, *at(10.7, -7.75, 13.0, -7.2, H, 2.25), "+z", cream)
    parts.panels(p, *at(11.4, 7.2, 17.6, 7.75, H, 2.25), "-z", cream)
    parts.panels(p, *at(4.25, -2.1, 4.8, 3.1, H, 2.25), "+x", cream)
    parts.panels(p, *at(17.2, -5.4, 17.75, -0.3, H, 2.25), "-x", cream)
    parts.panels(p, *at(4.25, 2.5, 4.8, 5.4, 0, 2.25), "+x")
    parts.panels(p, *at(44.4, -1.2, 44.95, 1.2, H, 2.25), "-x")
    # Islands of cabinets, so that the room has aisles instead of an open floor
    for x0, x1, z in ((7.9, 13.0, -3.3), (11.9, 15.5, 4.5), (6.5, 8.6, 4.5)):
        parts.panels(p, *at(x0, z, x1, z + 0.55, H, 2.25), "-z", cream)
        parts.panels(p, *at(x0, z + 0.55, x1, z + 1.1, H, 2.25), "+z", cream)
    parts.panels(p, *at(14.5, -4.6, 15.05, -0.5, H, 2.25), "-x", cream)
    parts.panels(p, *at(15.05, -4.6, 15.6, -0.5, H, 2.25), "+x", cream)
    # Reactor
    parts.reactor(p, *at(17.6, -5.2, 21, -1.8, 0, 2.9))
    parts.reactor(p, *at(19.4, 6.6, 22.4, 9.6, 0, 5.0))
    lines.valve_wall(p, *at(6.6, -6, 9, -4.4, 0, 2.4))
    parts.console(p, *at(7, 1, 8, 3.6, 0), "+x")
    parts.exchanger(p, *at(10.4, -5.7, 14.6, -3.7, 0, 2.3))
    parts.pump(p, *at(10.4, -2.3, 14.6, -0.5, 0, 2.2))
    parts.exchanger(p, *at(16.0, 0.4, 17.7, 4.6, 0, 2.3), (92, 116, 140))
    parts.exchanger(p, *at(19.4, 0.2, 23.0, 1.9, 0, 2.3), (170, 112, 60))
    parts.pump(p, *at(9.6, 4.9, 14.6, 6.5, 0, 2.2), (92, 116, 140))
    parts.panels(p, *at(9.0, 7.75, 14.6, 8.3, 0, 2.25), "-z")
    parts.pump(p, *at(9.2, 8.35, 11.8, 9.75, 0, 2.0))
    parts.pump(p, *at(12.0, 8.35, 14.6, 9.75, 0, 2.0), (150, 60, 44))
    tower.cabinets(*at(5.6, 6, 7, 7.6, 0, 2.4), (168, 176, 168))
    parts.workbench(p, *at(19, -12.8, 21.4, -11.9, H), "+z")
    # Upper deck
    parts.table(p, *at(4.4, 3, 7, 4.6, TOP, 0.9), parts.WOOD, (204, 164, 128))
    parts.wood_cabinet(p, *at(3, 6.8, 5, 7.8, TOP, 2.0), "-z")
    parts.bed(p, *at(2, -7.6, 4.2, -5.4, TOP, 0.6))
    parts.table(p, *at(4.8, -3.4, 6.6, -2.2, TOP, 0.8), parts.WOOD, (190, 146, 112))
    parts.wood_cabinet(p, *at(8.6, -7.8, 10.6, -7, TOP, 2.0), "+z")
    parts.periscope(p, *at(12.6, -1.1, 13.4, -0.3, TOP, 2.4), HULL - 0.25)
    parts.console(p, *at(20.8, 4.6, 21.8, 6.8, TOP), "-x")
    kit.steel_crate(*crate(14.6, -6.4, 16.4, -5.4, TOP, 1.1), OLIVE)
    parts.console(p, *at(17, 6.6, 19.4, 7.7, TOP), "-z")
    parts.periscope(p, *at(12.6, -1.1, 13.4, -0.3, HULL, 2.4), ROOF)
    parts.console(p, *at(14.6, -3.2, 16.6, -2.4, HULL), "+z")
    # Stern
    lines.valve_wall(p, *at(26.78, -1.5, 27.22, 3.4, 0, 5.0))
    parts.turbine(p, *at(25.9, 2.95, 29.9, 7.6, 0, 5.1))
    parts.pump(p, *at(30.2, 4.5, 34.2, 7.4, 0, 2.7))
    parts.turbine(p, *at(26.6, -9.6, 33, -6.4, 0, 2.6))
    parts.pump(p, *at(26.6, -12.9, 29.6, -11.2, 0, 2.2), (92, 116, 140))
    parts.pump(p, *at(29.9, -12.9, 32.9, -11.2, 0, 2.2))
    parts.pump(p, *at(29.4, -4.2, 33.8, -2.0, 0, 2.4), (150, 60, 44))
    parts.diesel(p, *at(26, 9.1, 32.3, 12.0, 0), ceiling=H - 0.25)
    parts.pump(p, *at(26, -9.6, 29.4, -7.2, H, 2.4), (150, 164, 150))
    tower.cabinets(*at(28, 11.8, 31.2, 12.9, H, 2.2), (150, 164, 150))
    parts.workbench(p, *at(26, -12.8, 28.6, -11.8, H), "+z")
    tower.cabinets(*at(30, -9.8, 33.4, -8.2, H, 2.4), (150, 164, 150))
    parts.console(p, *at(27.4, 8.4, 29.6, 9.3, H), "+z")
    parts.tanks(p, *at(31.6, 11.4, 33.6, 13, H, 2.4), (150, 60, 44))
    parts.steam(p, [(27.4, 5.0, 4.6), (27.4, 5.75, 4.6), (34.8, 5.75, 4.6)])
    parts.steam(p, [(28.6, 5.0, 6.2), (28.6, 5.75, 6.2), (28.6, 5.75, 7.6), (28.6, TOP - 0.1, 7.6)], 0.26)
    parts.steam(p, [(24.2, 5.75, 3.6), (26.4, 5.75, 3.6), (26.4, TOP - 0.1, 3.6)], 0.26)
    parts.steam(p, [(24.2, 5.72, -5.6), (34.8, 5.72, -5.6)], 0.24)
    parts.steam(p, [(24.2, 5.6, -7.0), (34.8, 5.6, -7.0)], 0.32, (150, 164, 156))
    parts.steam(p, [(33.9, 0, -3.9), (33.9, 5.72, -3.9), (33.9, 5.72, -5.6)], 0.24)
    # Reactor: coolant pipes from the vessels through the room
    parts.steam(p, [(4.2, 2.58, -3.4), (17.9, 2.58, -3.4)], 0.2)
    parts.steam(p, [(4.2, 2.6, 5.9), (17.0, 2.6, 5.9), (17.0, H - 0.1, 5.9)], 0.18, (150, 60, 44))
    parts.steam(p, [(8.4, 2.6, -8), (8.4, 2.6, 13)], 0.16, (92, 116, 140))
    parts.steam(p, [(14.8, 2.6, -8), (14.8, 2.6, 10.4), (14.8, H - 0.1, 10.4)], 0.16)
    parts.pump(p, *at(17.0, 10.6, 19.6, 12.0, 0, 2.2), (150, 60, 44))
    parts.pump(p, *at(20.2, -7.8, 23.2, -6.5, 0, 2.2), (92, 116, 140))
    # Missile hall: air and hydraulics along the hull and across below the ceiling
    for z in (-6.9, 6.9):
        end = 0.8 if z < 0 else -14.6  # above the stairs heads need the room
        parts.steam(p, [(-28.8, 8.2, z), (end, 8.2, z)] + ([(end, 8.2, 7.95)] if z > 0 else []), 0.24, (74, 96, 116))
        parts.steam(p, [(-28.8, 8.75, z * 0.86), (end, 8.75, z * 0.86)] + ([(end, 8.75, 7.95)] if z > 0 else []), 0.16, (150, 60, 44))
    for x in (-26.4, -20.4, -15.4):
        parts.steam(p, [(x, 7.2, -7.8), (x, 9.15, -7.0), (x, 9.15, 7.0), (x, 7.2, 7.8)], 0.17, (170, 176, 178))
    parts.panels(p, *at(24.7, -2.4, 27.8, -1.85, H, 2.25), "-z")
    parts.panels(p, *at(28.3, -5.3, 33.7, -4.75, H, 2.25), "-z")
    parts.exchanger(p, *at(29.6, 8.6, 33.8, 10.2, H, 2.2), (170, 112, 60))
    # Engine room: two diesel generators, narrow ways between them, machines up to the hull
    parts.diesel(p, *at(36.6, -3.7, 42.9, -0.8, H))
    parts.diesel(p, *at(36.6, 0.8, 42.9, 3.7, H))
    parts.tanks(p, *at(37, 5.3, 39.8, 7.75, H, 2.3))
    parts.tanks(p, *at(40, 5.3, 42.8, 7.75, H, 2.3), (150, 60, 44))
    tower.cabinets(*at(40.4, -7.8, 43.2, -5.3, H, 2.3), (120, 144, 132))
    parts.exchanger(p, *at(37, -7.7, 40.2, -5.3, H, 2.6), (92, 116, 140))
    parts.console(p, *at(43.95, -3.4, 44.95, -1.4, H), "-x")
    parts.console(p, *at(43.95, 1.4, 44.95, 3.4, H), "-x")


def crate(x0, z0, x1, z1, y, tall):
    low, high = plan.at(x0, z0, x1, z1, y, tall)
    plan.boxes.append((low, high, "base:metal"))
    return low, high


def pool(x0, z0, x1, z1):
    """Raised basin: one can climb in. The water stands knee-deep."""
    rim, y = 0.3, H
    for box in ((x0, z0, x1, z0 + rim), (x0, z1 - rim, x1, z1), (x0, z0 + rim, x0 + rim, z1 - rim), (x1 - rim, z0 + rim, x1, z1 - rim)):
        plan.solid((box[0], y, box[1]), (box[2], y + 0.5, box[3]), "base:tiles", (228, 236, 236), 0.02, 0.95)
    mesh.sheet((x0 + rim, y + 0.012, z1 - rim), (1, 0, 0), (0, 0, -1), x1 - x0 - 2 * rim, z1 - z0 - 2 * rim, "base:tiles", (96, 170, 186), 0.95)
    mesh.sheet((x0 + rim, y + 0.4, z1 - rim), (1, 0, 0), (0, 0, -1), x1 - x0 - 2 * rim, z1 - z0 - 2 * rim, "water", WHITE, 0.6)
    for z in (z0 + 0.7, z0 + 1.2):
        mesh.tube([(x1 - rim - 0.1, y, z), (x1 - rim - 0.1, y + 0.62, z), (x1 - 0.12, y + 0.62, z), (x1 - 0.12, y + 0.5, z)], 0.022, METAL, CHROME, 12)


# ---------- Ceilings, pipes and light ----------

def ceilings():
    def c(*a):
        look.cove(*a, plan=plan)

    dark, pale, green = shade(STYLES["missile"][2][1], 1.1), (158, 166, 160), (154, 164, 154)
    for z in (-7.8, 7.8):
        c(-28.8, 0.8, z, 7.3, HULL, 2.2, dark)
        c(35.2, 45, 8 if z > 0 else -8, H + 2.2, TOP, 1.4, green)
        c(4.2, 17.8, z, H + 2.45, TOP - 0.25, 0.7, shade(STYLES["control"][2][1], 1.15), 1.7)
        c(1.2, 11.8, z, TOP + 2.2, HULL, 1.0, (206, 196, 170), 0)
        c(12.2, 23.8, z, TOP + 2.2, HULL, 1.0, shade(STYLES["control"][2][1], 1.15), 1.9)
        c(-45, -35.2, 8 if z > 0 else -8, 3.6, TOP, 2.8, pale)
        c(24.2, 34.8, 13 if z > 0 else -13, H + 2.2, TOP, 1.4, green, 2.1)
        c(7, 22.8, 3.2 if z > 0 else -3.2, HULL + 2.0, ROOF, 0.6, shade(BLACK_HULL, 0.95), 1.6)
    c(-28.8, -17.6, -13, H + 2.2, TOP, 1.2, (206, 196, 170), 0)
    c(-17.2, -6.4, -13, H + 2.2, TOP, 1.2, (210, 216, 214), 0)
    c(-6, 3.8, -13, H + 2.2, TOP, 1.2, (206, 196, 170), 0)
    c(-19, -4.2, 13, H + 2.2, TOP, 1.2, (206, 216, 216), 2.4)
    c(-3.8, 3.8, 13, H + 2.2, TOP, 1.2, (206, 204, 190), 2.4)
    c(4.2, 17.8, -13, H + 2.2, TOP, 1.2, shade(STYLES["control"][2][1], 1.15), 1.7)
    c(18.2, 23.8, -13, H + 2.2, TOP, 1.2, green, 1.7)
    c(18.2, 23.8, 13, H + 2.2, TOP, 1.2, (180, 184, 176), 1.7)
    # Frames of the hull in the missile hall, between the doors
    for z, side in ((-7.8, "+z"), (7.8, "-z")):
        face = Face((-28.8, 0, z), (0.8, HULL, z), side)
        for a in np.arange(-27.6, 0.5, 2.4):
            busy = [(-8.6, -6.4, 0), (-16.4, -14.2, H)] if z < 0 else [(-12.4, -10.2, 0), (-16.4, -14.2, H)]
            for y0, y1, deck in ((0, H - 0.25, 0), (H, 7.3, H)):
                broken = any(axis == 2 and abs(middle[2] - z) < 0.3 and abs(middle[0] - a) < wide / 2 + 0.2 and deck <= middle[1] < deck + H for middle, wide, axis in BREACHES)
                if not broken and not any(p - 0.3 < a < q + 0.3 and level == deck for p, q, level in busy):
                    look.rib(face, a, y0, y1, shade(BLACK_HULL, 1.2))


    # In the engine room on the main deck one could jump against the pipes.
    plan.hidden((35.2, TOP - 0.25, -1.25), (45, TOP, -0.5), "canopy")
    for z in (-3.4, 6.4):
        plan.hidden((24.2, TOP - 0.34, z), (34.8, TOP, z + 0.32), "canopy")


def lamps():
    """All lamps. Decks are full of corners, therefore every lamp reaches farther than one would think."""
    t = plan.lights.tube
    for x in (-24.4, -15.2, -6):
        for z in (-1.6, 1.6):
            t(x, HULL, z, "blue", 1.6, 0)
        plan.lights.lamps.append({"position": [x, HULL - 1.0, 0], "color": "#5f93ff", "range": 12, "energy": 2.6})
    hall = [Face((-28.8, 0, z), (0.8, HULL, z), side) for z, side in ((-7.8, "+z"), (7.8, "-z"))]
    for face in hall:
        for a in (-25.2, -19.8, -3.6):
            plan.lights.bulkhead(face, a, 2.3, "red", (7, 2.4) if a != -19.8 else None)
        for a in (-20.6, -9.6, -1.6):
            plan.lights.bulkhead(face, a, 5.5, "white", (7, 1.7) if a != -1.6 else None)
    rooms = [(-40, TOP, 0, "white", 12, 2.6), (-38, TOP, 0, "white", 0, 0), (-32, H - 0.25, 6, "white", 7, 1.6), (-32, H - 0.25, -9.4, "red", 7, 1.8), (-30.8, TOP, -4, "white", 7, 1.8),
             (-25, TOP, -10.2, "warm", 7, 1.9), (-20.4, TOP, -10.8, "warm", 7, 1.8), (-12, TOP, -10, "white", 7, 1.9), (-1.2, TOP, -10.6, "warm", 7, 1.9),
             (-11.4, H - 0.25, -10.4, "white", 7, 1.5), (-16, H - 0.25, -10.6, "red", 6, 1.6), (-25, H - 0.25, 10.8, "blue", 7, 2.2), (-18, H - 0.25, 10.2, "warm", 6, 1.4), (-9.6, H - 0.25, 10.4, "white", 7, 1.6), (0, H - 0.25, 10.6, "white", 7, 1.6),
             (-14, TOP, 11, "white", 8, 2.0), (-8, TOP, 11, "white", 7, 1.8), (0, TOP, 10.6, "white", 7, 1.8),
             (2.5, H - 0.25, 0, "red", 7, 2.0), (2.5, TOP - 0.25, 0, "red", 6, 1.8), (2.5, H - 0.25, 5.6, "red", 0, 0),
             (7.4, TOP - 0.25, -3.4, "blue", 7, 2.4), (14, TOP - 0.25, -3.4, "blue", 7, 2.4), (7.4, TOP - 0.25, 3.6, "blue", 7, 2.4), (12.4, TOP - 0.25, 3.6, "blue", 7, 2.4), (9.5, TOP, -10.4, "blue", 7, 2.2), (15, TOP, -10.2, "blue", 6, 1.8), (8, TOP, 10.4, "white", 7, 1.6), (15.6, TOP, 9.6, "red", 0, 0),
             (8.4, H - 0.25, 4.6, "white", 7, 1.7), (14.6, H - 0.25, 5.4, "white", 7, 1.7), (10.4, H - 0.25, -3.2, "white", 7, 1.7), (15.4, H - 0.25, -4, "red", 6, 1.7), (14.6, H - 0.25, 10, "white", 6, 1.4), (21.2, TOP, 5, "white", 9, 2.0), (21, TOP - 0.25, -5, "white", 6, 1.4), (21, TOP, -10.4, "white", 6, 1.7),
             (6.4, HULL, 3.8, "warm", 8, 2.0), (4.4, HULL, -3.8, "warm", 7, 1.9), (9.6, HULL, -5, "warm", 5, 1.2), (14.4, HULL, -5.2, "blue", 7, 2.0), (21.8, HULL, -4.4, "blue", 7, 2.0), (17, HULL, 5.6, "blue", 7, 2.0),
             (11.4, ROOF, 0, "red", 7, 2.2), (19, ROOF, -1, "red", 7, 2.2),
             (29.6, TOP, 1.4, "white", 12, 2.6), (29.6, TOP, 10.6, "white", 7, 1.6), (29.6, TOP, -8.6, "white", 8, 1.9), (28, H - 0.25, -5.6, "white", 7, 1.6), (29.6, H - 0.25, 10.6, "white", 7, 1.5), (40, TOP, -3.6, "white", 9, 2.1), (40, TOP, 3.6, "white", 9, 2.1)]
    for x, y, z, color, reach, energy in rooms:
        low = y in (H - 0.25,)
        if low:
            # Flat against the deck above, so that nobody bumps into it
            material, tone = plan.lights.COLORS[color]
            mesh.box((x - 0.6, y - 0.05, z - 0.12), (x + 0.6, y, z + 0.12), METAL, GRAPHITE, 0.008)
            mesh.box((x - 0.55, y - 0.075, z - 0.08), (x + 0.55, y - 0.045, z + 0.08), material, WHITE, 0.01)
            if reach:
                plan.lights.lamps.append({"position": [x, round(y - 0.4, 2), z], "color": tone, "range": reach, "energy": energy})
        else:
            t(x, y, z, color, 1.3, 0, (reach, energy) if reach else None)


    # Dim lamps in the crawlways
    for x, y, z in ((2.6, -0.5, -4.4), (0, LOWDUCT - 0.35, -11.6), (15, LOWDUCT - 0.35, -9), (-25, H + LOWDUCT - 0.35, 10.4)):
        plan.lights.lamps.append({"position": [x, round(y, 2), z], "color": "#ffb060", "range": 6, "energy": 1.1})
    for lamp in plan.lights.lamps:
        lamp["range"] = round(lamp["range"] * 1.25, 1)
        lamp["energy"] = min(4.0, round(lamp["energy"] * (1.5 if lamp["color"] == "#ff3a26" else 1.9), 2))


def breaches(path):
    """Writes the places where walls break into the file of the map."""
    rows = []
    for middle, wide, axis in BREACHES:
        size = [wide, 2.4, wide]
        size[axis] = 0.4
        rows.append(f'    {{ "kind": "sheet", "center": {json.dumps([round(v, 2) for v in middle])}, "size": {json.dumps(size)} }}')
    with open(path, encoding="utf-8") as file:
        text = re.sub(r',\n  "breaches": \[.*?\n  \]', "", file.read(), flags=re.DOTALL).rstrip().removesuffix("}").rstrip()
    if '"pools"' not in text:
        text += ',\n  "pools": [\n    {"center": [-9.7, 3.39, 11.5], "size": [6.8, 0.42, 2.0]}\n  ]'
    text += ',\n  "breaches": [\n' + ",\n".join(rows) + "\n  ]\n}\n"
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


# Control room: what hangs between the pipes, see uboot_command.crowded_ceiling
CEILING = [(5.4, -3.9, "boxes", True), (5.9, -0.4, "cables", True), (7.4, -0.5, "air", True), (5.5, 2.5, "boxes", True), (7.7, 2.6, "air", False), (9.9, 2.3, "boxes", False), (11.0, -0.5, "cables", True), (14.2, 0.0, "boxes", True), (15.78, -0.6, "cables", True),
           (12.2, 2.5, "cables", False), (14.6, 2.6, "air", False), (16.6, 2.6, "boxes", False), (9.4, -4.0, "boxes", False), (11.7, -4.1, "air", False), (12.4, -2.6, "cables", False), (9.3, -2.6, "cables", False), (16.4, -3.6, "air", True), (16.4, -6.4, "boxes", False),
           (6.2, -6.5, "cables", False), (8.6, -6.4, "air", False), (11.0, -6.5, "boxes", False), (13.6, -6.4, "cables", False), (6.6, 4.8, "cables", False), (10.2, 4.8, "boxes", False), (13.4, 4.8, "air", False), (15.8, 4.8, "cables", False)]


def service():
    """Pipes and cables below the ceilings."""
    command.crowded_ceiling(CEILING, TOP - 0.25)
    a = look.pipes
    red, steel, brass, blue = (0.09, SCARLET), (0.06, CHROME), (0.035, (196, 158, 84)), (0.075, (74, 110, 150))
    black, green = (0.03, (40, 42, 46)), (0.08, (92, 124, 104))
    a((-45, TOP, -1.5), (-35.2, TOP, -1.5), 0.05, [green, steel, brass, blue, black, black])
    a((-28.8, HULL, -5.4), (0.8, HULL, -5.4), 0.05, [blue, steel, brass, black, black])
    a((-28.8, HULL, 4.8), (0.8, HULL, 4.8), 0.05, [green, steel, red, black])
    a((-28.8, TOP, -9.2), (3.8, TOP, -9.2), 0.03, [steel, (0.05, IVORY), brass])
    a((-19, TOP, 8.4), (3.8, TOP, 8.4), 0.03, [blue, steel, (0.05, IVORY)])
    a((4.2, TOP - 0.25, -1.9), (17.8, TOP - 0.25, -1.9), 0.02, [(0.05, GRAPHITE), brass, black, black, steel])
    a((4.2, TOP - 0.25, 5.4), (17.8, TOP - 0.25, 5.4), 0.02, [steel, (0.05, GRAPHITE), black, brass])
    a((4.2, TOP, -8.9), (34.8, TOP, -8.9), 0.03, [steel, brass, black, black])
    a((18.2, TOP, 8.6), (34.8, TOP, 8.6), 0.03, [red, steel, blue])
    a((24.2, TOP, -3.4), (34.8, TOP, -3.4), 0.05, [(0.16, IVORY), red, steel, blue])
    a((24.2, TOP, 6.4), (34.8, TOP, 6.4), 0.05, [(0.16, IVORY), green, steel])
    a((35.2, TOP, -1.2), (45, TOP, -1.2), 0.03, [red, steel, green, blue, black])
    # Low bundles over the ways, as tight as in a real boat
    for x0, x1, z, top, rows in ((35.2, 45, -4.9, TOP, [(0.13, (188, 182, 168)), blue, steel, black, black, black]), (35.2, 45, 4.1, TOP, [(0.13, (188, 182, 168)), red, green, steel, black, black]), (35.2, 45, -7.3, TOP, [green, steel, steel, brass]), (35.2, 45, 6.6, TOP, [blue, steel, red, brass]),
                                 (4.2, 17.8, -5.4, TOP - 0.25, [(0.1, (170, 166, 150)), steel, brass, black, black, black, blue]), (4.2, 17.8, 1.0, TOP - 0.25, [(0.1, (170, 166, 150)), steel, black, black, brass]), (4.2, 17.8, 3.6, TOP - 0.25, [black, black, black, steel, blue, brass]),
                                 (4.2, 17.8, -7.6, TOP - 0.25, [steel, steel, green, red]), (4.2, 17.8, 6.3, TOP - 0.25, [red, steel, steel, green])):
        a((x0, top, z), (x1, top, z), 0.05 if top == TOP else 0.02, rows)
        wide, thick = sum(2 * r + 0.025 for r, _ in rows), max(r for r, _ in rows) * 2
        plan.hidden((x0, top - thick - 0.07, z), (x1, top, z + wide), "canopy")
    a((1.2, HULL, -6), (23.8, HULL, -6), 0.03, [steel, brass, black])
    a((7, ROOF, 1.6), (22.8, ROOF, 1.6), 0.02, [steel, brass, black])


def alarms():
    """One button for the red alarm in every large room, at the first free place of the wall beside the middle given here."""
    for low, high, side, wish in (((35.2, H, -8), (35.2, TOP, 8), "+x", 3.4), ((-35.2, 0, -8), (-35.2, TOP, 8), "-x", 2.6), ((-28.8, 0, -7.8), (0.8, HULL, -7.8), "+z", -12), ((-28.8, H, 7.8), (0.8, HULL, 7.8), "-z", -10),
                                  ((4.2, H, -7.8), (17.8, TOP, -7.8), "+z", 9), ((4.2, H, -7.8), (4.2, TOP, 7.8), "+x", 4), ((4.2, 0, -8), (4.2, H - 0.25, 13), "+x", 4), ((24.2, 0, -13), (24.2, TOP, 13), "+x", 4)):
        face, y = Face(low, high, side), low[1] + 1.3
        start, end = sorted((face.start, face.end))
        spots = [a for a in np.arange(start + 0.5, end - 0.5, 0.1) if look.free(plan, face, a, y, 0.25, 0.9)]
        if not spots:
            print("no room for an alarm button at", low, side)
            continue
        a = min(spots, key=lambda a: abs(face.point(a, 0, 0)[0 if side[1] == "z" else 2] - wish))
        look.alarm_button(face, a, y)
        place = face.point(a, y, 0.1)
        plan.alarm_buttons.append([round(float(v), 2) for v in place])
        plan.weak.append((face.point(a, y, 0), 0.3))


# ---------- Marks for the game ----------

def marks():
    p = plan
    p.zone("site_a", (10, H + 1.1, 0), (8, 2.2, 8))
    p.zone("site_b", (11, 1.1, 3.6), (8, 2.2, 8))
    p.zone("buy_attack", (-40, 1.5, 0), (9.6, 3, 15))
    p.zone("buy_defend", (40, H + 1.5, 0), (9.6, 3, 15))
    p.floors = [0, H, TOP, HULL]
    p.crawlways = True
    for i in range(3):
        for k in range(6):
            p.spawn(-43.6 + k * 1.35, (i - 1) * 4.75, 270, "attack", 0)
            p.spawn(37.2 + k * 1.3, (i - 1) * 4.45, 90, "defend", H)
    for x, y, z in ((-30.5, 0, 11), (-30.6, H, -3), (-27.6, 0, 11.6), (-24.6, H, -12), (-15, H, 5), (-1.4, 0, 0), (-10.6, H, 9), (-16, 0, -10.6), (2.5, H, 5), (16.4, 0, 9.6), (7, H, -11), (16.6, H, 10),
                    (26, 0, 0), (29, H, 11), (5, TOP, -4), (22, TOP, -5)):
        p.spawn(x, z, int(math.degrees(math.atan2(x, z))) % 360, None, y)
    for name, x, y, z in (("a", 10.9, H, 0.7), ("b", 11.4, 0, 3.6)):
        kit.ground(name, x, z, 1.7, 1.7, 90, y, sheet="markings", tint=(214, 60, 44), alpha=0.85)


def light(path):
    """Writes the light of the map into its file, where map_plan.save keeps it."""
    values = {"skyLight": 0.45, "indoors": True, "redAlert": True, "hasWeather": False, "sunEnergy": 0, "ambient": 1.25, "zenithColor": "#1c2a38", "horizonColor": "#2a3642", "clouds": 1,
              "hazeColor": "#5a6a80", "haze": 0.6, "night": {"autoLamps": False, "ambient": 0.6, "stars": 0}, "lamps": plan.lights.lamps}
    with open(path, encoding="utf-8") as file:
        text = file.read()
    line = '  "light": ' + json.dumps(values)
    text = re.sub(r'^  "light": \{.*?\},?\n', "", text, flags=re.MULTILINE)
    text = text.replace('"assets/maps/uboot.glb",\n', f'"assets/maps/uboot.glb",\n{line},\n', 1)
    if '"looks"' not in text:
        looks = {"base:metal": "base:metal_photo", "base:floor": "base:floor_photo", "base:crate": "base:planks_photo", "base:tread": "base:deck_plate", "wear": "base:wear_photo"}
        text = text.replace(f"{line},\n", f'{line},\n  "looks": {json.dumps(looks)},\n', 1)
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    print(f"   {len(plan.lights.lamps)} lamps")


def glowing(color, strength):
    return {"pbrMetallicRoughness": {"baseColorFactor": [*color, 1], "metallicFactor": 0, "roughnessFactor": 0.4}, "emissiveFactor": color, "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": strength}}}


def lacquer(pieces):
    """Paint inside a boat is smooth and clean. What is chrome is bare metal."""
    for piece in pieces:
        if piece["material"] == METAL:
            piece["material"] = "base:bright" if np.allclose(piece["tint"][0], linear(parts.CHROME)) else "base:enamel"


def main():
    folder = sys.argv[1]
    rays = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 32
    mesh.weld = True
    # What glows gets no shade.
    map_finish.PLAIN += ("lamp_white", "lamp_blue", "lamp_red", "lamp_warm", "screen", "scope")
    plan.materials |= {"lamp_white": glowing([0.86, 0.94, 1.0], 3.0), "lamp_blue": glowing([0.16, 0.42, 1.0], 3.2), "lamp_red": glowing([1.0, 0.1, 0.05], 3.0), "lamp_warm": glowing([1.0, 0.76, 0.48], 2.6),
                       "screen": glowing([0.1, 0.55, 0.32], 0.8), "scope": glowing([0.75, 0.42, 0.06], 0.8)}
    for part in (hull, bow, missile_hall, starboard, port, middle, keel, upper_deck, stern, furnish, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 14)
        return
    look.skin(plan.structure, ROOMS)
    look.frames(plan.openings)
    for low, high in plan.rails:
        look.rail(low, high)
    plan.weak = [(np.array(middle), wide) for middle, wide, _ in BREACHES]
    ceilings()
    alarms()
    lamps()
    service()
    look.fittings(plan, ROOMS)
    look.overhead(plan, ROOMS + [(-28.8, -7.8, 0.8, 7.8, 0, H - 0.25, "missile"), (-7.6, 4.7, 0.8, 7.8, H, TOP - 0.25, "missile")])
    if "--ends" in sys.argv:
        import loose_ends
        loose_ends.report(mesh, parts.every)
        return
    lacquer(mesh.pieces)
    plan.finish(folder, rays, large=4.0, narrow=8.0, amount=0.0, high=0.0, dark=0.62)
    light(f"{folder}/maps/uboot.json")
    breaches(f"{folder}/maps/uboot.json")
    lacquer(parts.fine_mesh.pieces)
    parts.write_fine(folder, {**kit.materials(), **plan.materials})


if __name__ == "__main__":
    main()
