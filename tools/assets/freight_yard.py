"""Builds the map "Freight yard": a depot between railway tracks, with a store, a packing hall, a signal box and a loading platform.

Usage: python freight_yard.py <mods/base> [rays] [--plan picture.png]
Attackers start in the south, defenders in the north. West: a narrow way through the packing hall into the store (B).
Middle: a yard with the signal box, whose upper floor looks down on it. East: long tracks up to the loading platform (A).
"""
import sys

from map_plan import Plan

WALL, CRATE, COVER, RAMP = "base:wall", "base:crate", "base:cover", "base:platform"
WIDE, DEEP = 38, 32
plan = Plan("freight_yard", WIDE, DEEP, 15)
HIGH = 6.0
DOOR = 2.6
SITES = {"a": (28, 1.0, -13.5), "b": (-26, 0.0, -11.5)}


def box(x0, z0, x1, z1, y0, y1, kind=WALL):
    return plan.hidden((x0, y0, z0), (x1, y1, z1), kind)


def wall(x0, z0, x1, z1, high=HIGH, openings=(), low=0.0):
    """openings: (from, to) along the longer side, or (from, to, bottom, top) for windows."""
    axis = x1 - x0 > z1 - z0
    place, end = (x0, x1) if axis else (z0, z1)
    for a, b, bottom, top in [(*o, 0.0, DOOR) if len(o) == 2 else o for o in sorted(openings)]:
        for p, q, y0, y1 in ((place, a, low, high), (a, b, low, low + bottom), (a, b, low + top, high)):
            if q - p > 0.01 and y1 - y0 > 0.01:
                box(*((p, z0, q, z1) if axis else (x0, p, x1, q)), y0, y1)
        place = b
    if end - place > 0.01:
        box(*((place, z0, end, z1) if axis else (x0, place, x1, end)), low, high)


def stairs(x0, z0, x1, z1, bottom, top, towards):
    count = max(1, round((top - bottom) / 0.2))
    along = towards[1] == "x"
    a0, a1 = (x0, x1) if along else (z0, z1)
    run = (a1 - a0) / count
    for i in range(count):
        y = bottom + (top - bottom) * (i + 1) / count
        p, q = (a0 + run * i, a1) if towards[0] == "+" else (a0, a1 - run * i)
        box(*((p, z0, q, z1) if along else (x0, p, x1, q)), bottom - 0.05, y, "stairs")


def land():
    plan.levels = [(-WIDE, -DEEP, WIDE, DEEP, 0.0)]
    box(-WIDE, -DEEP, WIDE, DEEP, -1, 0, "ground")


def packing_hall():
    """Narrow way in the west: three rows of shelves force a zigzag."""
    wall(-38, 20.6, -16.6, 21, openings=((-23, -20.4),))
    wall(-17, 3.4, -16.6, 20.6, openings=((8.4, 10.8),))
    wall(-38, 3, -16.6, 3.4, openings=((-35.4, -32.8),))
    for x0, z0, x1, z1 in ((-33.6, 16.4, -17, 17.2), (-38, 12, -20.2, 12.8), (-31.6, 7.6, -20.2, 8.4)):
        box(x0, z0, x1, z1, 0, 2.8, COVER)
    for x, z, s in ((-36.9, 19.4, 1.2), (-18.2, 13.9, 1.0), (-36.8, 9.8, 1.2), (-26.4, 5.2, 1.0), (-25.3, 10.6, 0.9)):
        box(x, z, x + s, z + s, 0, s, CRATE)


def store():
    """Target B: a hall with a gallery."""
    wall(-38, -1.4, -14.6, -1, openings=((-31, -27),))
    wall(-15, -22, -14.6, -1.4, openings=((-16.6, -13.8), (-8.4, -5.6, 1.1, 2.3)))
    wall(-38, -22.4, -14.6, -22, openings=((-21.6, -18.8),))
    # Gallery along the west wall with stairs from both ends
    box(-38, -15.8, -34.8, -7.6, 2.55, 2.8, RAMP)
    box(-35, -13.6, -34.8, -9.8, 2.8, 3.7, COVER)
    stairs(-38, -20.3, -36.2, -15.8, 0, 2.8, "+z")
    stairs(-38, -7.6, -36.2, -3.1, 0, 2.8, "-z")
    for x0, z0, x1, z1, h in ((-24.4, -17.6, -21.8, -16.4, 1.2), (-31.4, -15.4, -30.2, -12.6, 1.2), (-22, -8.6, -20.6, -5.2, 2.4), (-28.4, -6.6, -26.4, -5.4, 1.1), (-17.4, -21.2, -15.6, -19.4, 1.8), (-33.2, -20.8, -29.8, -19.6, 2.2)):
        box(x0, z0, x1, z1, 0, h, CRATE)


def yard():
    """The middle: signal box on a solid base, open floor above it with a parapet."""
    # Row between the start of the attackers and the yard
    wall(-16.6, 20.6, 12, 21, openings=((-12.6, -8.6, 0, 5), (3.6, 7.2, 0, 5)))
    # Signal box
    box(-6, -3, 2, 5, 0, 2.8, RAMP)
    stairs(-6, 5, -4.2, 11.2, 0, 2.8, "-z")
    stairs(0.2, -9.2, 2, -3, 0, 2.8, "+z")
    for x0, z0, x1, z1 in ((-6, -3, 0.2, -2.8), (-4.2, 4.8, 2, 5), (-6, -2.8, -5.8, 4.8), (1.8, -2.8, 2, 4.8)):
        box(x0, z0, x1, z1, 2.8, 3.8, COVER)
    for x, z in ((-6, -3), (1.8, -3), (-6, 4.8), (1.8, 4.8)):
        box(x, z, x + 0.2, z + 0.2, 3.8, 5.6)
    box(-6.4, -3.4, 2.4, 5.4, 5.6, 5.9)
    # North row
    wall(-14.6, -20.4, 12, -20, openings=((-13, -9.6, 0, 5), (5.4, 9, 0, 5)))
    # Freight containers and low cover
    for x0, z0, x1, z1, h in ((-12.6, -13.6, -6.6, -11.2, 2.6), (5.6, 8.6, 8, 14.6, 2.6), (-14.2, 13, -11.6, 14.2, 1.2), (-10.6, 0.4, -9.8, 3.4, 1.1), (6, -4.6, 9, -3.8, 1.1), (-2.6, 14.4, 0.4, 15.2, 1.1), (3.4, -15.2, 5.8, -14, 1.3)):
        box(x0, z0, x1, z1, 0, h, CRATE if h != 2.6 else COVER)


def office():
    """Way from the middle to A: two rooms with a bend. South of it a gap between the tracks and the yard, then the workshop."""
    wall(12, -20.4, 12.4, 1, openings=((-6.4, -3.8), (-15.8, -13.4, 1.1, 2.3)))
    wall(18.6, -20.4, 19, 1, openings=((-13.4, -10.8),))
    wall(12.4, 0.6, 18.6, 1)
    wall(12.4, -20.4, 18.6, -20)
    wall(12.4, -9.2, 18.6, -8.9, openings=((15.8, 18.2),))
    box(12.4, -20, 18.6, 0.6, 3.6, 4)
    box(13, -1.4, 14.2, 0.2, 0, 1.2, CRATE)
    box(12.6, -18.6, 13.8, -17.2, 0, 1.2, CRATE)
    # Workshop, closed
    box(12, 6.6, 19, 21, 0, HIGH)


def tracks():
    """The long way in the east. Wagons break the view without closing it."""
    for x0, z0, x1, z1 in ((28.2, 7, 31, 18), (34.6, -20, 37.4, -9)):
        box(x0, z0, x1, z1, 0, 3.6, COVER)
    for x0, z0, x1, z1, h in ((21, 1.6, 23.6, 2.6, 1.1), (33.4, 0.4, 36.4, 1.4, 1.1), (19.4, 16.8, 21.8, 19.2, 2.4), (24.6, 21.8, 27, 22.8, 1.1), (25, 28.6, 29.5, 31, 2.4)):
        box(x0, z0, x1, z1, 0, h, CRATE)


def platform():
    """Target A: loading platform, 1 m high."""
    box(21.4, -20, 34.6, -7, 0, 1.0, RAMP)
    stairs(19.9, -13.6, 21.4, -10.6, 0, 1.0, "+x")
    stairs(24, -7, 27, -5.5, 0, 1.0, "-z")
    stairs(26, -21.5, 29, -20, 0, 1.0, "+z")
    for x0, z0, x1, z1, h in ((22.2, -18.8, 24.6, -17.6, 1.2), (32, -12.4, 33.2, -9.6, 1.2), (30.6, -19.2, 32.8, -17.8, 1.9), (23.4, -9.6, 25.8, -8.6, 1.1), (27, -10.2, 28.2, -9, 1.2)):
        box(x0, z0, x1, z1, 1.0, 1.0 + h, CRATE)
    # Container in the north east with crates as steps
    box(31, -27.4, 37, -25, 0, 2.6, COVER)
    box(29.4, -26.8, 31, -25.2, 0, 1.75, CRATE)
    box(28.1, -26.7, 29.4, -25.4, 0, 0.9, CRATE)


def north():
    """Start of the defenders with cover against views from the yard."""
    for x0, z0, x1, z1, h in ((-19, -32, -16, -26.8, 3.4), (-30, -26, -26, -25, 1.2), (13, -25.6, 16, -20.4, 3.4), (-2.4, -22.4, 2, -21.6, 1.2)):
        box(x0, z0, x1, z1, 0, h, CRATE)


def south():
    """Two small buildings divide the wide strip at the start of the attackers."""
    box(-18, 26, -15, 32, 0, 3.4)
    box(14.6, 21, 17.6, 26, 0, 3.4)


def marks():
    for letter, (x, y, z) in SITES.items():
        plan.zone(f"site_{letter}", (x, y + 1.1, z), (8, 2.2, 8))
    plan.zone("buy_attack", (-1, 1.5, 26.5), (27, 3, 10))
    plan.zone("buy_defend", (0, 1.5, -26.5), (26, 3, 9))
    for i in range(6):
        for k in range(3):
            plan.spawn(-5 + i * 1.6, 25.6 + k * 1.7, 0, "attack")
            plan.spawn(-3.2 + i * 1.6, -25.0 - k * 1.7, 180, "defend")
    for x, z, yaw in ((-26, 24.5, 90), (-34, 24.5, 90), (24, 26.5, 0), (33, 27, 0), (-35, 14.6, 90), (-28, 10.2, 90), (-12, 17.6, 0), (9.6, 17, 330), (-12.6, 6, 270), (9.4, 1.6, 90), (-11.6, -7.6, 180), (9.4, -9.6, 180),
                      (-32, -27, 90), (24, -28, 180), (33.6, -29.4, 200), (22.6, 9.6, 0), (33.6, 11, 0), (33.6, -3.2, 180), (15.6, -5.6, 0), (15.4, -12.6, 90), (-18, -11, 90), (-32.6, -3.6, 0), (-29.4, 0.9, 90), (21.6, -23.6, 180)):
        plan.spawn(x, z, yaw)


def main():
    for part in (land, packing_hall, store, yard, office, tracks, platform, north, south, marks):
        part()
    plan.border()
    if "--plan" in sys.argv:
        from map_plan import Walk
        plan.finish(sys.argv[1], glb=False)
        Walk(plan).picture(sys.argv[sys.argv.index("--plan") + 1], 20)


if __name__ == "__main__":
    main()
