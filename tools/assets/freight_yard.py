"""Builds the map "Freight yard": a depot between railway tracks, with a store, a packing hall, a signal box and a loading platform.

Usage: python freight_yard.py <mods/base> [rays] [--plan picture.png]
Attackers start in the south, defenders in the north. West: a narrow way through the packing hall into the store (B).
Middle: a yard with the signal box, whose upper floor looks down on it. East: long tracks up to the loading platform (A).
"""
import sys

import numpy as np

import map_kit as kit
import scars
from borgo_parts import clear_view
from freight_yard_parts import (FRAME, HIGH, LIME, OLD_GREEN, RED_BRICK, RUST, SLAB, box_wagon, buffer_stop, drum, hall_roof, hall_wall, hut, load, platform,
                                rails, shelf, signal_box, tank_wagon, tube_lamp)
from map_kit import ASPHALT, BRICK, CONCRETE, DARK, FLOOR, GALVANIZED, METAL, PLASTER, WHITE, Face, around, mesh, random, shade
from map_plan import Plan
from map_scenery import SETTS
from power_plant import concrete_barrier, freight_container

WIDE, DEEP = 38, 32
plan = Plan("freight_yard", WIDE, DEEP, 15)
GRAVEL, STONES = "base:ballast", (236, 234, 230)
TRACK_A, TRACK_B = 29.6, 36.0
SITES = {"a": (28, 1.0, -13.5), "b": (-26, 0.0, -11.5)}
STEPS = {"material": CONCRETE, "tint": (228, 222, 212), "nose": (206, 164, 50)}


def barrier(x0, z0, x1, z1, high):
    concrete_barrier(*plan.hidden((x0, 0, z0), (x1, high, z1), "base:cover"))


def container(x0, z0, x1, z1, tint, number, high=2.6):
    freight_container(*plan.hidden((x0, 0, z0), (x1, high, z1), "base:cover"), tint, number)


def sliding_door(face, a, b, high, tint):
    """Leaf of a large door, pushed aside on its rail."""
    face.box(a, 0.06, b, high, 0.05, 0.11, METAL, tint, 0.01, 2.4)
    for p in np.linspace(a + 0.05, b - 0.05, max(2, round((b - a) / 0.55)) + 1):
        face.box(p - 0.03, 0.08, p + 0.03, high - 0.02, 0.1, 0.135, METAL, shade(tint, 0.82), 0)
    face.box(a, 1.2, b, 1.3, 0.1, 0.14, METAL, shade(tint, 0.82), 0)
    face.box(a - 0.1, high, b + 0.1, high + 0.1, 0.0, 0.14, METAL, DARK, 0)
    for _ in range(3):
        face.decal(str(random.choice(["rust_1", "rust_2"])), random.uniform(a + 0.4, b - 0.4), random.uniform(0.7, high - 0.7), 0.8, 1.2, alpha=0.8, out=0.142)


def land():
    paving, floor, slab = (206, 200, 192), (214, 212, 204), (216, 210, 200)
    plan.ground([(-WIDE, -DEEP, WIDE, DEEP, 0.0, ASPHALT, (226, 224, 220)), (-16.6, -20, 12, 20.6, 0.0, SETTS, paving), (-38, -1, -16.6, 3, 0.0, SETTS, shade(paving, 0.94)),
                 (12, 1, 19, 6.6, 0.0, SETTS, paving), (19, -7, WIDE, DEEP, 0.0, GRAVEL, STONES), (34.6, -24, WIDE, -7, 0.0, GRAVEL, STONES), (19, -4.6, 21.6, 32, 0.0, ASPHALT, (214, 212, 208)),
                 (-38, 3.4, -17, 20.6, 0.0, FLOOR, floor), (-38, -22, -15, -1.4, 0.0, FLOOR, floor), (12.4, -20, 18.6, 0.6, 0.0, FLOOR, slab)], step=2.4)
    rails(TRACK_A, -5.9, DEEP)
    rails(TRACK_B, -22.6, DEEP, concrete=True)
    buffer_stop(plan, TRACK_A, -6.42)
    buffer_stop(plan, TRACK_B, -23.0)


def packing_hall():
    """Narrow way in the west: three rows of shelves force a zigzag."""
    upper = (3.5, 5.1)
    hall_wall(plan, -38, 20.6, -16.6, 21, [(-23, -20.4, 0, 2.6)], [(-36.4, -33, *upper), (-31.4, -28, *upper), (-26.6, -23.6, *upper)], ("-z",))
    hall_wall(plan, -17, 3.4, -16.6, 20.6, [(8.4, 10.8, 0, 2.6)], [(4.4, 7.4, *upper), (11.8, 14.8, *upper), (16.4, 19.4, *upper)], ("-x",))
    hall_wall(plan, -38, 3, -16.6, 3.4, [(-35.4, -32.8, 0, 2.6)], [(-31, -27.6, *upper), (-26, -22.6, *upper), (-21, -17.8, *upper)], ("+z",))
    hall_wall(plan, -38.42, 3, -38.02, 21, [], [(5, 8.4, *upper), (10.2, 13.8, *upper), (15.6, 19, *upper)], ("+x",), solid=False)
    hall_roof(plan, -38, 3, -16.6, 21, [(-35, 6.4, -32.4, 17.6), (-28.6, 6.4, -26, 17.6), (-22.2, 6.4, -19.6, 17.6)], (-30.5, -24.1, -36.9, -18))
    for x0, z0, x1, z1 in ((-33.6, 16.4, -17, 17.2), (-38, 12, -20.2, 12.8), (-31.6, 7.6, -20.2, 8.4)):
        shelf(plan, x0, z0, x1, z1)
    for (x, z, s), kind in zip(((-36.9, 19.4, 1.2), (-18.2, 13.9, 1.0), (-36.8, 9.8, 1.2), (-26.4, 5.2, 1.0), (-25.3, 10.6, 0.9)), ("cartons", "wood", "steel", "cartons", "wood")):
        load(plan, x, z, x + s, z + s, 0, s, kind)
    for x in (-33.7, -27.3, -20.9):
        for z in (5.6, 10.2, 14.6, 18.9):
            tube_lamp(x, 4.9, z)


def store():
    """Target B: a hall with a gallery."""
    upper = (3.6, 5.2)
    hall_wall(plan, -38, -1.4, -14.6, -1, [(-31, -27, 0, 3.2)], [(-37, -32.6, *upper), (-25.6, -21.6, *upper), (-20, -16, *upper)], ("-z",))
    hall_wall(plan, -15, -22, -14.6, -1.4, [(-16.6, -13.8, 0, 2.8), (-8.4, -5.6, 1.1, 2.3)], [(-21, -17.8, *upper), (-12.6, -9.2, *upper), (-6.6, -2.6, *upper)], ("-x",))
    hall_wall(plan, -38, -22.4, -14.6, -22, [(-21.6, -18.8, 0, 2.8)], [(-34, -29.8, *upper), (-28, -23.8, *upper)], ("+z",))
    hall_wall(plan, -38.42, -22.4, -38.02, -1, [], [(-20.6, -16.8, 4.4, 5.4), (-13.6, -9.8, 4.4, 5.4), (-6.8, -3, 4.4, 5.4)], ("+x",), solid=False)
    hall_roof(plan, -38, -22.4, -14.6, -1, [(-31.6, -19, -28.4, -4.4), (-22, -19, -18.8, -4.4)], (-33.4, -25.2, -16.8))
    sliding_door(Face(np.array((-38, 0, -1.4)), np.array((-14.6, 6, -1)), "+z"), -26.8, -22.8, 3.2, (126, 78, 62))
    # Gallery along the west wall with stairs from both ends
    plan.solid((-38, 2.55, -15.8), (-34.8, 2.8, -7.6), CONCRETE, SLAB, 0, 2.4, "base:platform")
    face = Face(np.array((-38, 2.55, -15.8)), np.array((-34.8, 2.8, -7.6)), "+x")
    face.box(-15.8, 2.5, -7.6, 2.82, -0.02, 0.05, METAL, (70, 96, 116), 0)
    plan.solid((-35, 2.8, -13.6), (-34.8, 3.7, -9.8), METAL, (70, 96, 116), 0.01, 2.4, "base:cover")
    for side in around(np.array((-35, 2.8, -13.6)), np.array((-34.8, 3.7, -9.8)))[:2]:
        for z in np.linspace(-13.5, -9.9, 7):
            side.box(z - 0.03, 2.8, z + 0.03, 3.68, 0, 0.03, METAL, (54, 74, 92), 0)
        side.stripes(-13.6, -9.8, 3.6, 0.13, 0.034)
    for z in (-15.6, -11.7, -7.8):
        plan.hidden((-35.1, 0, z - 0.12), (-34.86, 2.55, z + 0.12), "round")
        for low, high in (((-35.1, 0, z - 0.12), (-34.86, 2.55, z - 0.1)), ((-35.1, 0, z + 0.1), (-34.86, 2.55, z + 0.12)), ((-34.99, 0, z - 0.1), (-34.97, 2.55, z + 0.1))):
            mesh.box(low, high, METAL, (70, 96, 116), 0)
    plan.stairs(-38, -20.3, -36.2, -15.8, 0, 2.8, "+z", **STEPS)
    plan.stairs(-38, -7.6, -36.2, -3.1, 0, 2.8, "-z", **STEPS)
    for (x0, z0, x1, z1, h), kind in zip(((-24.4, -17.6, -21.8, -16.4, 1.2), (-31.4, -15.4, -30.2, -12.6, 1.2), (-22, -8.6, -20.6, -5.2, 2.4), (-28.4, -6.6, -26.4, -5.4, 1.1), (-17.4, -21.2, -15.6, -19.4, 1.8), (-33.2, -20.8, -29.8, -19.6, 2.2)),
                                        ("wood", "cartons", "mixed", "sacks", "steel", "cartons")):
        load(plan, x0, z0, x1, z1, 0, h, kind)
    for x in (-31.4, -25, -18.6):
        for z in (-19.6, -11.7, -3.8):
            tube_lamp(x, 5.0, z, 2)
    kit.frame_lines(-30.2, -15.7, -21.8, -7.3, 0.14, kit.MARK_YELLOW)
    kit.ground("b", -26, -11.5, 2.6, 2.6, 180, sheet="markings", tint=kit.MARK_YELLOW, alpha=0.8)


def yard():
    """The middle: signal box on a solid base, open floor above it with a parapet."""
    hall_wall(plan, -16.6, 20.6, 12, 21, [(-12.6, -8.6, 0, 5), (3.6, 7.2, 0, 5)], [(-6.4, -3.4, 3.4, 5), (-1.6, 1.4, 3.4, 5)])
    hall_wall(plan, -14.6, -20.4, 12, -20, [(-13, -9.6, 0, 5), (5.4, 9, 0, 5)], [(-7, -4, 3.4, 5), (-0.8, 2.2, 3.4, 5)])
    for x0, z0, x1, z1 in ((-16.6, 20.6, 12, 21), (-14.6, -20.4, 12, -20)):
        mesh.box((x0, 5.98, z0 - 0.08), (x1, 6.12, z1 + 0.08), CONCRETE, SLAB, 0, 2.4)
        plan.hidden((x0, 5.98, z0 - 0.08), (x1, 6.12, z1 + 0.08), "canopy")
    south, north = Face(np.array((-16.6, 0, 20.6)), np.array((12, 6, 21)), "-z"), Face(np.array((-14.6, 0, -20.4)), np.array((12, 6, -20)), "+z")
    sliding_door(south, 7.4, 11.2, 5, (92, 112, 100))
    sliding_door(north, -9.4, -7.4, 5, (92, 112, 100))
    signal_box(plan)
    plan.stairs(-6, 5, -4.2, 11.2, 0, 2.8, "-z", **STEPS)
    plan.stairs(0.2, -9.2, 2, -3, 0, 2.8, "+z", **STEPS)
    container(-12.6, -13.6, -6.6, -11.2, (164, 74, 54), "3")
    container(5.6, 8.6, 8, 14.6, (74, 108, 138), "7")
    load(plan, -14.2, 13, -11.6, 14.2, 0, 1.2, "wood")
    barrier(-10.6, 0.4, -9.8, 3.4, 1.1)
    barrier(6, -4.6, 9, -3.8, 1.1)
    barrier(-2.6, 14.4, 0.4, 15.2, 1.1)
    drum(plan, 4.6, -14.6, 0.8, 1.05)
    load(plan, 3.4, -13.7, 5.8, -13.1, 0, 0.9, "pipes")


def office():
    """Way from the middle to A: two rooms with a bend. South of it a gap between the tracks and the yard, then the workshop."""
    hall_wall(plan, 12, -20.4, 12.4, 1, [(-6.4, -3.8, 0, 2.6), (-15.8, -13.4, 1.1, 2.3)], [], ("+x",))
    hall_wall(plan, 18.6, -20.4, 19, 1, [(-13.4, -10.8, 0, 2.6)], [], ("-x",))
    hall_wall(plan, 12.4, 0.6, 18.6, 1, [], [], ("-z",))
    hall_wall(plan, 12.4, -20.4, 18.6, -20, [], [], ("+z",))
    plan.wall(12.4, -9.2, 18.6, -8.9, 0, 3.6, PLASTER, LIME, [(15.8, 18.2, 0, 2.6)], step=2.4)
    for sign, side in (("+z", 1), ("-z", -1)):
        face = Face(np.array((12.4, 0, -9.2)), np.array((18.6, 3.6, -8.9)), sign)
        face.box(12.4, 0, 15.7, 1.3, 0, 0.012, PLASTER, OLD_GREEN, 0, 2.4)
        for a, b in ((15.68, 15.8), (18.2, 18.32)):
            face.box(a, 0, b, 2.72, -0.05, 0.03, METAL, DARK, 0)
        face.box(15.68, 2.6, 18.32, 2.72, -0.05, 0.03, METAL, DARK, 0)
    plan.solid((12.4, 3.6, -20), (18.6, 6.0, 0.6), PLASTER, (236, 234, 226), 0, 2.4)
    mesh.box((11.9, 5.98, -20.5), (19.1, 6.2, 1.1), CONCRETE, SLAB, 0.01, 2.4)
    for sign, x in (("-x", 12.0), ("+x", 19.0)):
        face = Face(np.array((12, 0, -20.4)), np.array((19, 6, 1)), sign)
        for a in np.arange(-18.2, 0.5, 2.75):
            kit.window(face, a, 1.3, 3.85, 5.3, 2, 2, 0.12, FRAME, 0, broken=0.04)
        if sign == "+x":
            for a in (-17.6, -7.4, -2.6):
                kit.window(face, a, 1.4, 1.2, 2.5, 2, 2, 0.15, FRAME, 0, broken=0.05)
        else:
            for a in (-10.6, -1.0):
                kit.window(face, a, 1.4, 1.2, 2.5, 2, 2, 0.15, FRAME, 0, broken=0.05)
    front = Face(np.array((12, 0, -20.4)), np.array((19, 6, 1)), "+z")
    kit.window(front, 14, 1.4, 1.2, 2.5, 2, 2, 0.1, FRAME, 0)
    for a in (13.9, 17.2):
        kit.window(front, a, 1.3, 3.85, 5.3, 2, 2, 0.1, FRAME, 0)
    load(plan, 13, -1.4, 14.2, 0.2, 0, 1.2, "wood")
    load(plan, 12.6, -18.6, 13.8, -17.2, 0, 1.2, "cartons")
    for x, z in ((15.5, -5), (15.5, -12.6), (15.5, -17.2)):
        tube_lamp(x, 3.3, z)
        plan.hidden((x - 0.78, 3.24, z - 0.12), (x + 0.78, 3.6, z + 0.12), "canopy")
    workshop()


def workshop():
    """Closed hall with roller doors."""
    low, high = plan.hidden((12, 0, 6.6), (19, HIGH, 21))
    for x0, z0, x1, z1 in ((12, 6.6, 12.4, 21), (18.6, 6.6, 19, 21), (12, 6.6, 19, 7), (12, 20.6, 19, 21)):
        hall_wall(plan, x0, z0, x1, z1, solid=False, bay=4.8 if z1 - z0 > 2 else 3.5)
    mesh.box((11.9, 5.98, 6.5), (19.1, 6.2, 21.1), CONCRETE, SLAB, 0.01, 2.4)
    for sign in ("-x", "+x"):
        face = Face(low, high, sign)
        for i, a in enumerate((9.0, 13.8, 18.6)):
            if i == 1:
                kit.shutter(face, a, 3.0, 3.2, "2" if sign == "+x" else "1", (96, 118, 128), back=0)
            else:
                kit.window(face, a, 2.6, 1.3, 3.2, 5, 3, 0.2, FRAME, 0, broken=0.1)
            kit.window(face, a, 2.6, 4.1, 5.3, 5, 2, 0.2, FRAME, 0, broken=0.08)
    front = Face(low, high, "-z")
    kit.door(front, 14.0, 1.1, 2.15, tint=(92, 118, 104), sign="exit")
    kit.window(front, 16.8, 1.8, 1.3, 2.7, 3, 2, 0.2, FRAME, 0, broken=0.1)
    kit.window(front, 15.5, 3.6, 4.1, 5.3, 6, 2, 0.2, FRAME, 0, broken=0.1)
    for x, z in ((14, 10), (17, 16)):
        kit.vent(x, 6.2, z, 0.4, 0.9)


def tracks():
    """The long way in the east. Wagons break the view without closing it."""
    box_wagon(plan, TRACK_A, 7, 18, number="4")
    tank_wagon(plan, TRACK_B, -20, -9)
    load(plan, 21, 1.6, 23.6, 2.6, 0, 1.1, "sleepers")
    load(plan, 31.6, 0.4, 34.4, 1.4, 0, 1.1, "sleepers")
    load(plan, 19.4, 16.8, 21.8, 19.2, 0, 2.4)
    load(plan, 24.6, 21.8, 27, 22.8, 0, 1.1, "pipes")
    load(plan, 23.6, 28.6, 28.1, 31, 0, 2.4, "wood")


def ramp():
    """Target A: loading platform, 1 m high."""
    platform(plan)
    plan.stairs(19.9, -13.6, 21.4, -10.6, 0, 1.0, "+x", **STEPS)
    plan.stairs(24, -7, 27, -5.5, 0, 1.0, "-z", **STEPS)
    plan.stairs(26, -21.5, 29, -20, 0, 1.0, "+z", **STEPS)
    for (x0, z0, x1, z1, h), kind in zip(((22.4, -18.8, 24.8, -17.6, 1.2), (32, -12.4, 33.2, -9.6, 1.2), (30.6, -19.2, 32.8, -17.8, 1.9), (23.4, -9.6, 25.8, -8.6, 1.1), (27, -10.2, 28.2, -9, 1.2)), ("wood", "cartons", "mixed", "sacks", "steel")):
        load(plan, x0, z0, x1, z1, 1.0, h, kind)
    kit.frame_lines(23.8, -17.4, 32.0, -10.4, 0.14, kit.MARK_YELLOW, 1.0)
    kit.ground("a", 28, -13.5, 2.6, 2.6, 180, 1.0, sheet="markings", tint=kit.MARK_YELLOW, alpha=0.8)
    # Container in the north east with crates as steps
    container(31, -27.4, 37, -25, (106, 128, 92), "5")
    load(plan, 29.4, -26.8, 31, -25.2, 0, 1.75, "wood")
    load(plan, 28.1, -26.7, 29.4, -25.4, 0, 0.9, "wood")


def north():
    """Start of the defenders with cover against views from the yard. The van is in the list of vehicles in decor.py."""
    hut(plan, -19, -32, -16, -26.8, 3.4, PLASTER, (226, 214, 186), {"+x": [("double", -30.2), ("louvre", -28.2)], "-x": [("window", -29)], "+z": [("door", -17.5)]})
    hut(plan, 13, -25.6, 16, -20.4, 3.4, BRICK, RED_BRICK, {"-x": [("door", -22)], "+x": [("window", -24), ("window", -22)], "-z": [("window", -99)]})
    barrier(-30, -26, -26, -25, 1.2)
    barrier(-2.4, -22.4, 2, -21.6, 1.2)


def south():
    """Two small buildings and a container divide the wide strip at the start of the attackers."""
    hut(plan, -18, 26, -15, 32, 3.4, BRICK, RED_BRICK, {"+x": [("door", 28), ("window", 30)], "-x": [("window", 29)], "-z": [("window", -16.5)]})
    hut(plan, 14.6, 21, 17.6, 26, 3.4, PLASTER, (226, 214, 186), {"-x": [("double", 23.6)], "+x": [("louvre", 22.6), ("door", 24.6)]})
    container(8.2, 23.7, 10.6, 29.7, (178, 132, 66), "1")


def marks():
    for letter, (x, y, z) in SITES.items():
        plan.zone(f"site_{letter}", (x, y + 1.1, z), (8, 2.2, 8))
    plan.zone("buy_attack", (-1, 1.5, 26.5), (27, 3, 10))
    plan.zone("buy_defend", (0, 1.5, -26.5), (26, 3, 9))
    for i in range(6):
        for k in range(3):
            plan.spawn(-5 + i * 1.6, 25.6 + k * 1.7, 0, "attack")
            plan.spawn(-3.2 + i * 1.6, -25.0 - k * 1.7, 180, "defend")
    for x, z in ((-26, 24.5), (-34, 24.5), (24, 26.5), (33, 27), (-35, 14.6), (-28, 10.2), (-12, 17.6), (9.6, 17), (-12.6, 6), (9.4, 1.6), (-11.6, -7.6), (9.4, -9.6),
                 (-32, -27), (24, -28), (33.6, -30), (22.6, 9.6), (33.6, 11), (33.2, -3.2), (15.6, -5.6), (15.4, -12.6), (-18, -11), (-32.6, -3.6), (-29.4, 0.9), (21.6, -23.6)):
        plan.spawn(x, z, clear_view(plan, x, z))


def main():
    folder = sys.argv[1]
    samples = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 48
    scars.use(plan)
    mesh.weld = True
    for part in (land, packing_hall, store, yard, office, tracks, ramp, north, south, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(folder, glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 18)
        return
    import freight_yard_look
    freight_yard_look.dress(plan)
    plan.finish(folder, samples, large=2.4, narrow=5.0, amount=0.012, high=0.0)


if __name__ == "__main__":
    main()
