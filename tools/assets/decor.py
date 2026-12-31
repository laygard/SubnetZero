"""Places the loose decoration on the maps of the base game and writes it into their files.

Usage: python decor.py <folder mods/base> [map ...]
       python decor.py <folder mods/base> --more [map ...]
Without names it does all maps. "--more" only adds the larger things of MORE to what is there, after furnish.py.
Scenes such as a desk or a storage corner are described once and set up at a wall. Every piece is checked: it has to
stand on something and must not touch walls, other pieces, starting points or the middle of a target area.
The result is the same every time.
"""
import json
import math
import os
import random
import re
import sys

NORTH, WEST, SOUTH, EAST = 0, 90, 180, -90
ROUND = {"barrel", "gas_bottle", "plant", "plant_tall", "tires", "bucket", "table_small", "waste_bin", "bottle", "mug", "cactus", "stool",
         "swim_ring", "jar_large", "jar_small", "basket", "sack", "buoy", "flower_pot"}
GAP = 0.2  # walls have pillars and pipes
LIMIT = 214  # pieces on one map

# Vehicles stand along walls or in wide places, where nobody has to pass: (type, position, turn, other colour of the paint).
# Only right angles, because they are solid.
VEHICLES = {
    "power_plant": [("van", (21.5, 0, 17.3), 90), ("compact", (-16.1, 0, -12.5), 180), ("pickup", (16.1, 0, -14.0), 0), ("compact", (-6.1, 0, 0.4), 0, "#6e1a12"),
                    ("truck", (22.4, 0, 1.6), 90), ("forklift", (-8.25, 0, -14.1), 0), ("wreck", (-33.4, 0, 13.2), 0)],
    "skigebiet": [("van", (38.4, 0, 24.6), 0, "#8c2f28"), ("compact", (38.4, 0, 30.6), 180, "#47586a"), ("pickup", (-38.4, 0, 31.0), 0), ("compact", (11.4, 0, 31.8), 0, "#aba590")],
    "fischerdorf": [("pickup", (-30.9, 0, 9.2), 0, "#a08a55"), ("compact", (-30.9, 0, 14.0), 180, "#b9b39c"), ("van", (-3.4, 0, 7.25), -90, "#7f9aa6"), ("moped", (11.4, 1.6, 0.58), 90)],
    "wadi": [("wreck", (-33.0, 0, -23.6), 90), ("moped", (-6.6, 0, 5.08), -90, "#1f4a60")],
    "karawanserei": [("tractor", (-26.9, 0, -28.3), -90), ("lorry", (37.4, 0, -17), 180)],
    "flugzeughalle": [("forklift", (17.6, 0, -18.4), 90), ("pickup", (28.0, 0, 11.4), 0, "#c9b458"), ("forklift", (-26.6, 0, -15.6), 0)],
    "freight_yard": [("truck", (-9.3, 0, -26.4), 0), ("van", (22.2, 0, -30.6), 90, "#7f9aa6"), ("pickup", (-33.4, 0, -30.2), 90), ("compact", (-33.4, 0, 30.6), 90, "#6e1a12"), ("forklift", (-15.6, 0, 5.8), 0)],
}


# A scene is a list of (type, along the wall, away from the wall, height, turn). Turn 0 looks away from the wall.
def desk_at_wall(rng):
    side = rng.choice((-1, 1))
    return [("desk", 0, 0.4, 0, 180), ("monitor", 0.02 * side, 0.3, 0.74, 6 * side), ("desk_lamp", 0.52 * side, 0.25, 0.74, -20 * side), ("mug", 0.32 * side, 0.55, 0.74, 60),
            (rng.choice(("binders", "cactus")), -0.5 * side, 0.27, 0.74, 0), ("office_chair", -0.05, 1.2, 0, 180 + rng.randint(-40, 40)), ("waste_bin", 1.0 * side, 0.3, 0, 0)]


def desk_free(rng):
    """Somebody sits with the back to the wall."""
    return [("desk", 0, 1.45, 0, 0), ("monitor", 0.1, 1.5, 0.74, 172), ("binders", -0.48, 1.5, 0.74, 180), ("mug", 0.45, 1.35, 0.74, 200), ("office_chair", 0.05, 0.55, 0, rng.randint(-25, 25)), ("waste_bin", -0.95, 1.2, 0, 0)]


def lockers(count):
    def build(rng):
        parts = [("locker", (i - (count - 1) / 2) * 0.43, 0.26, 0, 0) for i in range(count)]
        parts.append(("carton", (rng.randrange(count) - (count - 1) / 2) * 0.43, 0.25, 1.8, 90))
        parts.append(("stool", (count / 2) * 0.43 + 0.3, 0.6, 0, 0))
        return parts
    return build


def storage(rng):
    side = rng.choice((-1, 1))
    return [("pallet", 0, 0.45, 0, 0), ("carton_stack", -0.27 * side, 0.42, 0.15, 180), ("crate_small", 0.3 * side, 0.45, 0.15, 5), ("carton", 0.95 * side, 0.35, 0, 12), ("carton", 0.95 * side, 0.34, 0.34, -7), ("bottle", 0.8 * side, 0.75, 0, 0)]


def empties(rng):
    return [("pallet", 0, 0.45, i * 0.15, 3 * (i % 2)) for i in range(rng.randint(3, 4))] + [("bucket", 0.85, 0.35, 0, 0), ("canister", -0.85, 0.3, 0, 20)]


def barrels(rng):
    return [("barrel", -0.33, 0.33, 0, rng.randrange(360)), ("barrel", 0.33, 0.35, 0, rng.randrange(360)), ("oil_can", -0.3, 0.33, 0.9, 70), ("barrel", 0.05, 0.98, 0, rng.randrange(360)), ("bucket", 0.85, 0.35, 0, 0)]


def gas(rng):
    return [("gas_bottle", -0.2, 0.2, 0, 0), ("gas_bottle", 0.18, 0.2, 0, 40), ("extinguisher", 0.65, 0.18, 0, 0), ("sign_stand", -0.1, 0.8, 0, rng.randint(-20, 20))]


def workshop(rng):
    side = rng.choice((-1, 1))
    return [("trolley", 0, 0.3, 0, 0), ("toolbox", -0.05, 0.3, 0.87, 8), ("stool", 0.75 * side, 0.55, 0, 0), ("oil_can", 0.78 * side, 0.55, 0.6, 130), ("tires", -0.95 * side, 0.4, 0, 0), ("canister", 1.25 * side, 0.2, 0, 15)]


def cables(rng):
    return [("cable_drum", 0, 0.45, 0, rng.choice((0, 12))), ("cable_drum", 0.72, 0.45, 0, -8), ("toolbox", -0.7, 0.35, 0, 70), ("cone", 1.2, 0.35, 0, 0)]


def rest(rng):
    side = rng.choice((-1, 1))
    return [("table_small", 0, 0.7, 0, 0), ("mug", 0.12, 0.62, 0.55, 30), ("bottle", -0.1, 0.8, 0.55, 0), ("chair", -0.72, 0.62, 0, -80), ("chair", 0.72, 0.7, 0, 100), ("water_cooler", 1.3 * side, 0.2, 0, 0), ("plant_tall", -1.55 * side, 0.4, 0, rng.randrange(360))]


def green(rng):
    return [("plant_tall", -0.3, 0.42, 0, rng.randrange(360)), ("plant", 0.42, 0.32, 0, rng.randrange(360)), ("bucket", 0.95, 0.25, 0, 0)]


def rubbish(rng):
    return [("trash_bin", -0.33, 0.38, 0, 0), ("trash_bin", 0.33, 0.38, 0, 4), ("carton", 0.98, 0.3, 0, -20), ("bottle", 0.75, 0.75, 0, 0), ("bottle", -0.85, 0.3, 0, 0)]


def works(rng):
    return [("cone", -0.6, 0.35, 0, 0), ("sign_stand", 0, 0.45, 0, 6), ("cone", 0.6, 0.38, 0, 20), ("toolbox", 0.15, 0.95, 0, -30)]


def pair(first, second, turn=0):
    return lambda rng: [(first, -0.35, 0.4, 0, turn), (second, 0.4, 0.35, 0, rng.randint(-15, 15))]


def on_top(rng):
    """For the crates of the map."""
    return rng.choice(([("toolbox", 0, 0, 0, 15), ("bottle", 0.32, 0.12, 0, 0)], [("carton", 0, 0, 0, 20), ("mug", -0.33, 0.1, 0, 0)], [("canister", -0.15, 0, 0, 40), ("oil_can", 0.22, 0.05, 0, 100)],
                       [("bucket", -0.1, 0, 0, 0), ("bottle", 0.2, 0.15, 0, 0), ("bottle", 0.28, 0, 0, 0)], [("crate_small", 0, 0, 0, 12)]))


# Scene, point at the wall as (x, z), and the direction away from the wall.
ARENA_QUARTER = [
    (works, -8.5, -24, SOUTH), (storage, -17, -24, SOUTH), (barrels, 9.2, -24, SOUTH), (cables, 17.2, -24, SOUTH), (workshop, -12, -13.25, NORTH),
]
POWER_PLANT = [
    # Attackers' yard in the south
    (storage, -35, 32, NORTH), (barrels, -30, 32, NORTH), (workshop, -24.5, 32, NORTH), (cables, -18.5, 32, NORTH), (works, -7.2, 32, NORTH), (rubbish, 7.6, 32, NORTH), (storage, 14.5, 32, NORTH), (empties, 24.5, 32, NORTH), (rubbish, 30, 32, NORTH),
    # Along the barriers
    (works, -38, 24, EAST), (rubbish, -38, 16, EAST), (cables, -38, 6.6, EAST), (barrels, -38, -4, EAST), (storage, -38, -18, EAST), (works, -38, -29.5, EAST),
    (storage, 38, 25, WEST), (gas, 38, 17.5, WEST), (barrels, 38, 6.5, WEST), (works, 38, -3.5, WEST), (empties, 38, -20, WEST), (cables, 38, -28.5, WEST),
    # Defenders' yard in the north
    (barrels, -31.5, -32, SOUTH), (desk_at_wall, -25.6, -32, SOUTH), (lockers(3), -20.8, -32, SOUTH), (desk_at_wall, -7, -32, SOUTH), (storage, 0, -32, SOUTH), (rubbish, 21, -32, SOUTH), (workshop, 26, -32, SOUTH), (gas, 31, -32, SOUTH),
    # At the buildings
    (rest, -26, 16, SOUTH), (desk_free, -19, 16, SOUTH), (gas, -28, 2, NORTH), (workshop, -21, 2, NORTH), (green, -16, 2, NORTH), (rubbish, -14, 11.5, EAST),
    (storage, 18, 16, SOUTH), (lockers(3), 25.5, 16, SOUTH), (works, 14, 9, WEST),
    (cables, 2, 8, SOUTH), (green, -2.6, 8, SOUTH), (gas, 0.4, -3, NORTH),
    (rubbish, -15, -16.5, WEST), (barrels, -9, -18.5, EAST), (empties, 9, -18.5, WEST),
]
TEST_HALL = [(storage, -16.8, -15, SOUTH), (barrels, 16.8, 15, NORTH), (lockers(2), 16.8, -15, SOUTH), (green, -16.8, 15, NORTH), (works, 0, -15, SOUTH), (works, 0, 15, NORTH)]


# ---------- Outside: swimming pool, market, harbour ----------

def group(*parts, spread=6):
    """Fixed group with small differences. parts: (type, along, out, height, turn)."""
    def build(rng):
        side = rng.choice((-1, 1))
        return [(kind, along * side, out, up, turn * side + rng.randint(-spread, spread)) for kind, along, out, up, turn in parts]
    build.__name__ = parts[0][0]
    return build


LOUNGERS = group(("lounger", -0.5, 1.0, 0, 0), ("lounger", 0.5, 1.0, 0, 0), ("towels", 1.15, 0.45, 0, 10), ("bottle", 0.0, 0.3, 0, 0), spread=3)
LOUNGER = group(("lounger", 0, 1.0, 0, 0), ("wood_stool", 0.68, 0.6, 0, 0), ("mug", 0.68, 0.6, 0.43, 0), ("swim_ring", -0.85, 1.2, 0, 0), spread=3)
CAMP = group(("beach_chair", -0.55, 0.6, 0, 14), ("beach_chair", 0.55, 0.62, 0, -12), ("low_table", 0, 1.35, 0, 0), ("bottle", -0.2, 1.35, 0.4, 0), ("mug", 0.2, 1.3, 0.4, 40))
PLAY = group(("swim_ring", 0, 0.5, 0, 0), ("bucket", 0.65, 0.4, 0, 0), ("towels", -0.7, 0.35, 0, 0))
SHELF = group(("towels", -0.25, 0.25, 0, 0), ("basket", 0.4, 0.35, 0, 0), ("bottle", 0.85, 0.25, 0, 0))
CHANGING = group(("stool", 0, 0.3, 0, 0), ("towels", 0, 0.3, 0.6, 10), ("waste_bin", 0.55, 0.22, 0, 0))
KIOSK = group(("crate_fruit", 0, 0.3, 0, 0), ("crate_fruit", 0.02, 0.3, 0.27, 6), ("carton", 0.65, 0.3, 0, 8), ("bottle", -0.45, 0.2, 0, 0))
CAFE = group(("table_small", 0, 0.8, 0, 0), ("chair", -0.75, 0.75, 0, -85), ("chair", 0.75, 0.8, 0, 95), ("bottle", 0.1, 0.75, 0.55, 0), ("mug", -0.12, 0.85, 0.55, 30))
JARS = group(("jar_large", -0.32, 0.35, 0, 0), ("jar_large", 0.32, 0.38, 0, 40), ("jar_small", 0.0, 0.82, 0, 15), ("jar_small", 0.78, 0.3, 0, 60))
SPICES = group(("sack", -0.55, 0.36, 0, 0), ("sack", 0.02, 0.34, 0, 30), ("sack", 0.58, 0.38, 0, 70), ("basket", 1.12, 0.36, 0, 0), ("basket", -0.25, 0.9, 0, 0))
MARKET = group(("crate_fruit", -0.35, 0.3, 0, 0), ("crate_fruit", -0.33, 0.3, 0.27, 5), ("crate_fruit", 0.3, 0.32, 0, -6), ("basket", 0.9, 0.36, 0, 0), ("wood_stool", 0.2, 0.85, 0, 20))
TEA = group(("low_table", 0, 0.75, 0, 0), ("wood_stool", -0.7, 0.75, 0, 90), ("wood_stool", 0.72, 0.8, 0, 90), ("jar_small", 0.18, 0.75, 0.4, 0), ("mug", -0.2, 0.68, 0.4, 0), ("mug", -0.05, 0.85, 0.4, 60))
STORE = group(("crate_small", -0.35, 0.32, 0, 0), ("sack", 0.3, 0.34, 0, 0), ("jar_small", -0.35, 0.32, 0.45, 20), ("jar_large", 0.92, 0.36, 0, 0))
STABLE = group(("bucket", -0.5, 0.28, 0, 0), ("sack", 0, 0.34, 0, 0), ("basket", 0.58, 0.36, 0, 0), ("wood_stool", 0.1, 0.92, 0, 25))
POTTERY = group(("jar_small", -0.5, 0.28, 0, 0), ("jar_small", -0.1, 0.26, 0, 40), ("jar_small", 0.28, 0.3, 0, 10), ("jar_large", 0.78, 0.36, 0, 0), ("flower_pot", -0.95, 0.32, 0, 0))
POTS = group(("flower_pot", -0.3, 0.28, 0, 0), ("flower_pot", 0.25, 0.3, 0, 70), ("jar_small", 0.7, 0.26, 0, 0), spread=30)
POTS_CHAIR = group(("flower_pot", -0.45, 0.28, 0, 0), ("wood_stool", 0.12, 0.3, 0, 0), ("basket", 0.68, 0.34, 0, 0), spread=20)
NETS = group(("net_pile", 0, 0.5, 0, 0), ("buoy", 0.8, 0.35, 0, 0), ("buoy", -0.78, 0.36, 0, 60), ("bucket", 0.62, 0.92, 0, 0))
CATCH = group(("crate_fish", 0, 0.3, 0, 0), ("crate_fish", 0.02, 0.3, 0.22, 5), ("crate_fish", 0.7, 0.32, 0, -4), ("bucket", -0.55, 0.26, 0, 0))
FLOATS = group(("buoy", -0.3, 0.32, 0, 0), ("buoy", 0.25, 0.34, 0, 80), ("buoy", 0.0, 0.8, 0, 200), ("canister", 0.75, 0.25, 0, 10))
HARBOUR = group(("barrel", -0.35, 0.36, 0, 0), ("crate_small", 0.35, 0.34, 0, 5), ("net_pile", 1.15, 0.5, 0, 0), ("oil_can", 0.35, 0.34, 0.45, 40))
SHED = group(("toolbox", 0, 0.25, 0, 0), ("canister", 0.5, 0.25, 0, 15), ("buoy", -0.55, 0.35, 0, 0), ("wood_stool", 0.1, 0.8, 0, 30))
TAVERN = group(("low_table", 0, 0.7, 0, 0), ("wood_stool", -0.68, 0.7, 0, 90), ("wood_stool", 0.7, 0.72, 0, 90), ("bottle", 0.12, 0.7, 0.4, 0), ("mug", -0.18, 0.62, 0.4, 0))
STACK = group(("carton_stack", 0, 0.4, 0, 0), ("carton", 0.72, 0.35, 0, 20), ("carton", 0.7, 0.36, 0.33, -12))
EMPTY = group(("pallet", 0, 0.65, 0, 0), ("crate", -0.02, 0.62, 0.15, 6))
DRUM = group(("cable_drum", 0, 0.6, 0, 0), ("canister", 0.85, 0.3, 0, 15))
TOOLS = group(("toolbox", 0, 0.25, 0, 5), ("oil_can", 0.42, 0.22, 0, 40), ("bucket", -0.5, 0.3, 0, 0))
CONES = group(("cone", 0, 0.35, 0, 0), ("cone", 0.7, 0.4, 0, 30))
SMALL = [group(("mug", 0, 0, 0, 0), ("bottle", 0.22, 0.03, 0, 0)), group(("jar_small", 0, 0, 0, 0)), group(("bottle", 0, 0, 0, 0), ("bottle", 0.12, 0.05, 0, 0))]
RUBBISH = group(("trash_bin", 0, 0.38, 0, 0), ("carton", 0.65, 0.3, 0, -15), ("bottle", 0.45, 0.72, 0, 0))

WINTER = [group(("sled", 0, 0.62, 0, 8)), group(("sled", -0.3, 0.62, 0, -6), ("cement_bag", 0.45, 0.34, 0, 0)), group(("barrel", -0.35, 0.36, 0, 0), ("pail_wood", 0.3, 0.3, 0, 20), ("spade", 0.7, 0.2, 0, 0)), group(("crate_small", -0.3, 0.32, 0, 0), ("lantern_wood", -0.3, 0.32, 0.45, 20), ("cement_bag", 0.35, 0.34, 0, 0)),
          group(("milk_can", -0.3, 0.3, 0, 0), ("milk_can", 0.1, 0.28, 0, 40), ("basket", 0.7, 0.34, 0, 0)), group(("cement_bag", -0.35, 0.34, 0, 0), ("cement_bag", 0.25, 0.36, 0, 40), ("spade", 0.75, 0.2, 0, 0))]
SKI_CAFE = group(("table_small", 0, 0.8, 0, 0), ("chair_painted", -0.75, 0.75, 0, -85), ("chair_painted", 0.75, 0.8, 0, 95), ("mug", 0.1, 0.75, 0.55, 0), ("mug", -0.12, 0.85, 0.55, 30))
PICNIC = group(("picnic_table", 0, 1.35, 0, 0), ("mug", 0.2, 1.1, 0.74, 20), ("mug", -0.25, 1.7, 0.74, 80), ("bottle", 0.05, 1.5, 0.74, 0))

AIRCRAFT = [group(("tool_chest", -0.3, 0.3, 0, 0), ("toolbox", -0.3, 0.3, 0.652, 10), ("oil_can", 0.35, 0.25, 0, 60)), group(("cable_drum", 0, 0.6, 0, 0), ("canister", 0.85, 0.3, 0, 15)), group(("generator", 0, 0.45, 0, 0), ("canister", 0.75, 0.3, 0, 20)),
            group(("crate_army", 0, 0.4, 0, 0), ("crate_army", 0.05, 0.4, 0.3, 7), ("carton", 0.8, 0.36, 0, 14)), group(("hand_truck", 0, 0.45, 0, 0), ("carton", 0.75, 0.4, 0, -10)), group(("ladder", 0, 0.5, 0, 0), ("bucket", 0.8, 0.3, 0, 0)),
            group(("tool_cart", 0, 0.5, 0, 0), ("mug", 0.2, 0.45, 0.82, 30))]

# For every map: (x0, z0, x1, z1, lowest, highest) and the groups that fit there. The first area that holds a place counts.
AREAS = {
    "switch": [
        ((-31, -24, 31, 17, -1, 0.3), [storage, barrels, empties, RUBBISH, group(("cone", 0, 0.3, 0, 0), ("cone", 0.7, 0.35, 0, 30)), group(("carton_stack", 0, 0.4, 0, 0), ("carton", 0.7, 0.35, 0, 20))]),
        ((-31, 17, 31, 24, -1, 0.3), [storage, RUBBISH, group(("crate_small", 0, 0.4, 0, 0), ("bottle", 0, 0.4, 0.5, 0)), group(("carton_stack", 0, 0.4, 0, 0)), group(("bucket", 0, 0.3, 0, 0), ("canister", 0.5, 0.3, 0, 15))]),
    ],
    "freibad": [
        ((-23.6, -10, -21, 8, -1, 0.1), [CHANGING, SHELF]), ((-21, -10, -14.6, 8, -1, 0.1), [CHANGING, SHELF, group(("stool", 0, 0.3, 0, 0), ("bottle", 0, 0.3, 0.6, 0))]),
        ((-12, -19, 9, -10, 0.2, 2), [group(("towels", 0, 0.2, 0, 0), ("bottle", 0.4, 0.1, 0, 0)), SMALL[0], group(("beach_chair", 0, 0.5, 0, 0), ("towels", 0.6, 0.3, 0, 0))]),
        ((10.6, 9.4, 16, 14.6, 0.5, 2), SMALL), ((13, 9.4, 18, 15, -1, 0.1), [KIOSK]), ((15, -18.7, 24, -8, -1, 0.1), [SHED, gas, workshop]),
        ((15, -5, 24.8, 5, -1, 0), [group(("bucket", 0, 0.3, 0, 0), ("swim_ring", 0.7, 0.5, 0, 0)), PLAY]), ((9, -19, 15, -9, -1, 0.1), [storage, empties]), ((-25, -19, -11.4, -10, -1, 0.1), [RUBBISH, POTS, empties]),
        ((3.4, 6.5, 20, 17, -1, 0.1), [CAFE, CAFE, LOUNGER, CAMP]), ((-13, -10.6, 15, 8.4, -1, 0.1), [LOUNGERS, LOUNGER, PLAY]), ((-25, 8, 25, 19, 0.2, 1), [LOUNGER, SHELF, CAMP]), ((-25, 8, 25, 19, -1, 0.1), [CAMP, LOUNGER, PLAY, LOUNGERS]),
    ],
    "karawanserei": [
        ((-40, -30, 40, 30, 0.5, 2), SMALL), ((-17.8, -24, 8, -19.5, 2, 4), [TEA, POTS, JARS]), ((11.5, 1, 19, 9, -1, 0.1), [TEA, TEA, POTS]), ((0, 17, 7, 25.5, -2, -0.5), [POTTERY]), ((-19, 11, 33, 26, -2, -0.5), [JARS, STORE, barrels]),
        ((-30, -5, 30, 1, -1, 0.1), [SPICES, MARKET, JARS, MARKET, SPICES, STORE]), ((3.6, -21, 14, -8.6, -1, 0.1), [STABLE, STORE]), ((-14.4, -19.5, 3.4, -8.6, -1, 0.1), [POTS, TEA, JARS]), ((28, -30, 40, 13, -1, 0.1), [storage, STORE, barrels, empties]),
        ((-40, -30, 40, 30, -1, 0.1), [STORE, JARS, POTS, SPICES, STABLE]),
    ],
    "wadi": [
        ((-28, -27.4, 1, -18, -3, -1.5), [JARS, STORE, barrels, SPICES]), ((1, -26, 6.5, -19, -1, 0.1), [SPICES, STORE, JARS]), ((7, -28, 21, -13, 2, 3), [TEA, POTS]), ((7, -28, 21, -13, -1, 0.1), [POTS, TEA, JARS, POTS_CHAIR]),
        ((-29, -6.5, 29, 5.5, -1, 0.1), [MARKET, SPICES, JARS, POTS_CHAIR, STORE, MARKET]), ((-38, 20, 27, 32, -2, -0.5), [barrels, NETS, STORE, POTTERY]), ((6, 5, 24, 19, 0.5, 4), [POTS, TEA, POTTERY]),
        ((1, 5, 29, 20, -1, 0.1), [POTTERY, MARKET, barrels, POTS]), ((-38, -34, -28, 20, -1, 0.1), [storage, empties, STORE, barrels, gas]), ((28, -34, 38, 20, -1, 0.1), [storage, STABLE, barrels, empties, STORE]), ((-38, -34, 38, 34, -3, 5), [POTS, STORE, JARS, STABLE]),
    ],
    # One row for every floor, the rooms first
    "pegelturm": [
        ((-18, -18, 18, 18, -1, 0.1), [barrels, storage, cables, works, empties]),
        ((8.5, -18, 18, -8.5, 4.9, 5.1), [storage, STORE, gas]), ((-18, 8.5, -8.5, 18, 4.9, 5.1), [storage, STORE, gas]), ((-18, -18, 18, 18, 4.9, 5.1), [workshop, barrels, gas, works]),
        ((-18, -18, -8.5, -8.5, 9.9, 10.1), [desk_at_wall, lockers(3), rest]), ((8.5, 8.5, 18, 18, 9.9, 10.1), [desk_at_wall, lockers(3), rest]), ((-18, -18, 18, 18, 9.9, 10.1), [barrels, RUBBISH, SHED, works]),
        ((8.5, -18, 18, -8.5, 14.9, 15.1), [desk_at_wall, desk_free, green]), ((-18, 8.5, -8.5, 18, 14.9, 15.1), [desk_at_wall, desk_free, green]), ((-18, -18, 18, 18, 14.9, 15.1), [cables, rest, lockers(2), storage]),
        ((-18, -18, 18, 18, 19.9, 20.1), [workshop, cables, gas, storage]), ((-18, -18, 18, 18, 24.9, 25.1), [works, empties, cables, RUBBISH]),
    ],
    "borgo": [
        ((16.4, 2.4, 33.3, 13.6, -1, 2), [barrels, STORE, empties, barrels]), ((16.4, 2.4, 33.3, 13.6, 4, 5), [TAVERN, POTS_CHAIR, STORE]), ((-36, 9, -25, 22, -1, 2), [MARKET, STORE, MARKET, POTS]),
        ((-26, -2, -19, 13, 1, 2), [MARKET, POTS, STORE]), ((14, -21, 34, 2, 1, 6), [POTS, TAVERN, JARS, POTS_CHAIR]), ((-36, -32, -10, -4, 3, 7), [POTS, POTS_CHAIR, TAVERN, JARS]),
        ((-36, 21, 36, 32, -1, 0.1), [barrels, POTS, TAVERN, STORE, MARKET]), ((-36, -32, 36, 32, -1, 7), [POTS, TAVERN, POTS_CHAIR, JARS, STORE]),
    ],
    "skigebiet": [
        ((-26, -12, -6, 10, 1, 6), [STORE]), ((-2, -8, 8, 6, 1, 3), [TOOLS]), ((13, -22.4, 34.4, 10, 1, 3), [group(("bucket", 0, 0.3, 0, 0))]),
        ((-40, -34, 40, -22, 4, 5.5), [PICNIC, *WINTER, SKI_CAFE, PICNIC, STACK, RUBBISH, gas]), ((-40, -22, 40, 10, 1, 3), [*WINTER, storage, RUBBISH, TOOLS, barrels, STACK]),
        ((-40, 10, 40, 34, -1, 0.2), [PICNIC, SKI_CAFE, *WINTER, RUBBISH, storage, STACK]), ((-40, -34, 40, 34, -1, 6), SMALL),
    ],
    "flugzeughalle": [
        ((-30, -22, -21, 22, -1, 0.1), [lockers(3), STACK, barrels, storage, AIRCRAFT[3], EMPTY, AIRCRAFT[4], gas]), ((21, -22, 30, 22, -1, 0.1), [storage, lockers(3), AIRCRAFT[1], STACK, AIRCRAFT[4], EMPTY, barrels]),
        ((-20.6, -22, 20.6, 22, -1, 0.1), [*AIRCRAFT, TOOLS, storage, CONES, gas, STACK]),
    ],
    "freight_yard": [
        ((12.4, -20, 18.6, 0.6, -1, 0.1), [desk_at_wall, lockers(3), group(("water_cooler", 0, 0.25, 0, 0), ("waste_bin", 0.5, 0.25, 0, 0)), desk_at_wall, STACK]), ((-6, -3, 2, 5, 2, 3), [group(("stool", 0, 0.4, 0, 0), ("mug", 0, 0.4, 0.6, 0)), STACK]),
        ((-38, 3.4, -17, 20.6, -1, 0.1), [STACK, EMPTY, group(("trolley", 0, 0.5, 0, 0)), STACK, RUBBISH]), ((-38, -22, -15, -1.4, -1, 3), [storage, EMPTY, STACK, group(("trolley", 0, 0.5, 0, 0), ("carton", 0.8, 0.3, 0, 10)), barrels]),
        ((21, -20, 35, -7, 0.5, 2), [STACK, EMPTY, storage]), ((19, -32, 38, 32, -1, 0.1), [DRUM, barrels, EMPTY, gas, TOOLS, RUBBISH]), ((-16.6, -20, 12, 20.6, -1, 0.1), [EMPTY, barrels, RUBBISH, DRUM, TOOLS, CONES, empties]),
        ((-38, -32, 38, 32, -1, 0.1), [barrels, EMPTY, RUBBISH, workshop, CONES, storage, gas, DRUM]),
    ],
    "fischerdorf": [
        ((6.4, 9.9, 14.6, 15.1, -1, 0.1), [SHED, FLOATS]), ((-17, 9, -7, 15, -1, 0.1), [CATCH]), ((-32, 6, 32, 9, -1, 0.1), [HARBOUR, CATCH, POTS, NETS]), ((-32, 9, 32, 17, -1, 0.1), [NETS, FLOATS, HARBOUR, CATCH]),
        ((-17, 1, -8, 6, 1.4, 1.8), [TAVERN]), ((-32, -6, 32, 6, 2, 2.9), SMALL), ((-32, -6, 32, 6, 1.4, 1.8), [POTS, POTS_CHAIR, POTS, MARKET]), ((-13, -25, -5, -17.8, 3, 3.4), [KIOSK, STORE]), ((-32, -26, 32, -6, 3, 3.4), [POTS, TAVERN, POTS_CHAIR, JARS, MARKET]),
    ],
}

PICNIC = group(("picnic_table", 0, 1.5, 0, 0), ("football", 1.4, 0.8, 0, 0))
GARDEN = group(("planter_wood", 0, 0.42, 0, 0), ("watering_can", 0.75, 0.35, 0, 40), ("compost", -0.85, 0.28, 0, 6))
PLANTER = group(("planter_wood", 0, 0.42, 0, 0), ("watering_can", -0.7, 0.35, 0, -60))
MENU = group(("chalkboard", 0, 0.5, 0, 0))
SEATS = group(("chair_plastic", -0.4, 0.45, 0, 12), ("chair_plastic", 0.42, 0.5, 0, -14))
POWER = group(("generator", 0, 0.42, 0, 0))
LUGGAGE = group(("suitcase", -0.1, 0.25, 0, 0), ("suitcase", 0.68, 0.28, 0, 14))
KICK = group(("football", 0, 0.5, 0, 40))
COMPOST = group(("compost", -0.38, 0.3, 0, 0), ("compost", 0.4, 0.32, 0, -8))
MORE_KINDS = {"picnic_table", "planter_wood", "watering_can", "compost", "chalkboard", "chair_plastic", "generator", "suitcase", "football"}
# Larger things, set up last where there is still much room: (group, how many, area as above)
EVERYWHERE = (-60, -60, 60, 60, -3, 9)
MORE = {
    "borgo": [(GARDEN, 2, EVERYWHERE), (PLANTER, 3, EVERYWHERE), (MENU, 3, EVERYWHERE), (LUGGAGE, 1, EVERYWHERE), (KICK, 2, EVERYWHERE)],
    "fischerdorf": [(GARDEN, 1, EVERYWHERE), (PLANTER, 2, EVERYWHERE), (MENU, 2, EVERYWHERE), (SEATS, 2, EVERYWHERE), (KICK, 2, EVERYWHERE)],
    "freibad": [(PICNIC, 3, (-20, 10, 20, 29, -1, 1)), (SEATS, 4, EVERYWHERE), (MENU, 1, (3, 6, 20, 17, -1, 0.1)), (KICK, 3, EVERYWHERE), (GARDEN, 1, EVERYWHERE)],
    "karawanserei": [(SEATS, 3, EVERYWHERE), (POWER, 2, EVERYWHERE), (LUGGAGE, 2, EVERYWHERE), (KICK, 2, EVERYWHERE)],
    "wadi": [(SEATS, 3, EVERYWHERE), (POWER, 2, EVERYWHERE), (PLANTER, 1, EVERYWHERE), (KICK, 2, EVERYWHERE)],
    "freight_yard": [(LUGGAGE, 3, (21, -20, 35, 20, 0.5, 2)), (POWER, 3, EVERYWHERE), (PICNIC, 1, (-14, -20, 12, 26, -1, 1)), (SEATS, 2, EVERYWHERE), (COMPOST, 2, EVERYWHERE)],
    "pegelturm": [(POWER, 3, EVERYWHERE), (SEATS, 1, (-18, -18, 18, 18, 24, 26))],
}


class Placer:
    def __init__(self, data, kinds, seed):
        self.kinds, self.rng, self.pieces, self.problems, self.used = kinds, random.Random(seed), [], [], 0
        self.boxes = [([c - s / 2 for c, s in zip(b["center"], b["size"])], [c + s / 2 for c, s in zip(b["center"], b["size"])], b["material"]) for b in data["boxes"]]
        self.spawns = [spawn["position"] for spawn in data["spawns"]]
        self.vehicles = VEHICLES.get(seed, [])
        for kind, position, turn, *_ in self.vehicles:
            for part in kinds[f"base:{kind}"]["solids"]:
                (x, y, z), (wide, high, deep) = part["center"], part["size"]
                s, c = round(math.sin(math.radians(turn))), round(math.cos(math.radians(turn)))
                middle = position[0] + x * c + z * s, position[1] + y, position[2] + z * c - x * s
                half = (wide, high, deep) if s == 0 else (deep, high, wide)
                low, high_ = [m - h / 2 for m, h in zip(middle, half)], [m + h / 2 for m, h in zip(middle, half)]
                for a, b, material in self.boxes:
                    if material != "vehicle" and all(low[i] + 0.002 < b[i] and high_[i] > a[i] + 0.002 for i in range(3)):
                        raise ValueError(f"{kind} at {position} is inside of {material}")
                self.boxes.append((low, high_, "vehicle"))
        self.sites = [zone for zone in data.get("zones", []) if zone["name"].startswith("site_")]

    def bounds(self, kind, position, turn, extra=0.0):
        wide, high, deep = self.kinds[f"base:{kind}"]["size"]
        s, c = (0, 1) if kind in ROUND else (abs(math.sin(math.radians(turn))), abs(math.cos(math.radians(turn))))
        half = ((c * wide + s * deep) / 2 + extra, (s * wide + c * deep) / 2 + extra)
        return [position[0] - half[0], position[1] + 0.004, position[2] - half[1]], [position[0] + half[0], position[1] + high - 0.004, position[2] + half[1]]

    def problem(self, kind, position, turn):
        low, high = self.bounds(kind, position, turn)

        def touches(a, b):
            return all(low[i] < b[i] and high[i] > a[i] for i in range(3))

        if any(touches(a, b) for a, b, _ in self.boxes):
            return "inside of a wall"
        for other, place, other_turn in self.pieces:
            if touches(*self.bounds(other, place, other_turn, -0.02)):
                return f"touches {other}"
        if any(abs(position[0] - s[0]) < 0.75 + (high[0] - low[0]) / 2 and abs(position[2] - s[2]) < 0.75 + (high[2] - low[2]) / 2 and s[1] - 1.8 < position[1] < s[1] + 1.8 for s in self.spawns):
            return "too close to a starting point"
        for zone in self.sites:
            if abs(position[1] - zone["center"][1]) < 2.5 and all(abs(position[i] - zone["center"][i]) < zone["size"][i] * 0.33 for i in (0, 2)):
                return "in the way of the charge"
        if position[1] < 0.01 and self.room(position, low, high) < 1.7:
            return "in a narrow way"
        return None

    def room(self, position, low, high):
        """Free way beside a piece: from the nearest wall over the piece to the next wall on the other side."""
        best = None
        for axis, other in ((0, 2), (2, 0)):
            before, after = 60.0, 60.0
            for a, b, _ in self.boxes:
                if a[1] < position[1] + 1 < b[1] + 0.2 and a[other] < high[other] and b[other] > low[other]:
                    if b[axis] <= position[axis]:
                        before = min(before, low[axis] - b[axis])
                    elif a[axis] >= position[axis]:
                        after = min(after, a[axis] - high[axis])
            if best is None or min(before, after) < best[0]:
                best = min(before, after), max(before, after)
        return best[1]

    def corner_in_wall(self, kind, position, turn):
        """The game measures round things with a turned box, whose corners reach further."""
        wide, high, deep = self.kinds[f"base:{kind}"]["size"]
        s, c = abs(math.sin(math.radians(turn))), abs(math.cos(math.radians(turn)))
        half = ((c * wide + s * deep) / 2 + 0.005, (s * wide + c * deep) / 2 + 0.005)
        return any(a[0] < position[0] + half[0] and b[0] > position[0] - half[0] and a[2] < position[2] + half[1] and b[2] > position[2] - half[1] and a[1] < position[1] + high and b[1] > position[1] + 0.01 for a, b, _ in self.boxes)

    def stands(self, position, low, high):
        """Whether solid ground is below the middle and all corners."""
        def ground(x, z):
            return any(a[0] <= x <= b[0] and a[2] <= z <= b[2] and abs(b[1] - position[1]) < 0.015 for a, b, _ in self.boxes)
        return ground(position[0], position[2]) and all(ground(x, z) for x in (low[0], high[0]) for z in (low[2], high[2]))

    def wall_near(self, x, y, z, reach=1.7):
        """Closest wall beside a place: (point at the wall, direction away from it), or None."""
        best = None
        for a, b, _ in self.boxes:
            if not a[1] < y + 0.25 < b[1]:
                continue
            for axis, other, low_side, high_side in ((0, 2, EAST, WEST), (2, 0, SOUTH, NORTH)):
                place = (x, y, z)
                if not a[other] - 0.1 < place[other] < b[other] + 0.1:
                    continue
                for edge, facing in ((b[axis], low_side), (a[axis], high_side)):
                    distance = place[axis] - edge if facing in (EAST, SOUTH) else edge - place[axis]
                    if -0.05 < distance < reach and (best is None or distance < best[0]):
                        best = distance, (edge if axis == 0 else x, edge if axis == 2 else z), facing
        return best and best[1:]

    def spot(self, place, builds):
        """Sets up the group of a checked place that finds the most room there."""
        (x, y, z), small = place["position"], builds is SMALL
        near = None if small else self.wall_near(x, y, z)
        ways = [(*near[0], near[1], 0.08)] if near else [(x, z, facing, 0 if small else -0.6) for facing in (NORTH, EAST, SOUTH, WEST)]
        before, best = len(self.pieces), None
        state = self.rng.getstate()
        for number in range(len(builds)):
            for way in ways:
                self.rng.setstate(state)
                self.rng.seed(self.rng.random() + number + way[2])
                build = builds[(number + self.used) % len(builds)]
                quiet = len(self.problems)
                self.scene(build, way[0], way[1], way[2], y, way[3], True, not small)
                found, tried = self.pieces[before:], len(self.pieces) - before + len(self.problems) - quiet
                del self.pieces[before:], self.problems[quiet:]
                # The first type is the reason for the group.
                share = len(found) / max(tried, 1) - (0.5 if not found or found[0][0] != build.__name__ and len(found) < 2 else 0) - 0.02 * number
                if found and (best is None or share > best[0] + 1e-9):
                    best = share, found
        self.rng.setstate(state)
        self.rng.random()
        if best is None:
            self.problems.append(f"place {place['position']}: nothing fits")
            return
        self.used += 1
        self.pieces += best[1]

    def scene(self, build, x, z, facing, height=0.0, gap=GAP, solid=False, wide=False):
        turn = math.radians(facing)
        for kind, along, out, up, own in build(self.rng):
            if up == 0 and kind != "locker":
                own += self.rng.randint(-3, 3)
                along += self.rng.uniform(-0.03, 0.03)
            out += gap
            position = (round(x + along * math.cos(turn) - out * math.sin(turn), 2), round(height + up, 3), round(z - along * math.sin(turn) - out * math.cos(turn), 2))
            own = (facing + own + 180) % 360 - 180
            if solid and kind in ROUND and self.corner_in_wall(kind, position, own):
                own = round(own / 90) * 90
            reason = self.problem(kind, position, own)
            if reason is None and solid and self.corner_in_wall(kind, position, own):
                reason = "inside of a wall"
            if reason is None and solid and up == 0:
                low, high = self.bounds(kind, position, own)
                reason = "over an edge" if not self.stands(position, low, high) else "in a narrow way" if wide and self.room(position, low, high) < 1.5 else None
            if reason is None and up > 0 and not any(abs(p[1] + self.kinds[f"base:{k}"]["size"][1] - position[1]) < 0.03 and self.covers(k, p, t, position) for k, p, t in self.pieces):
                reason = "nothing below"
            if reason:
                self.problems.append(f"{build.__name__} at {x}, {z}: {kind} {position} {reason}")
            else:
                self.pieces.append((kind, position, own))

    def covers(self, kind, place, turn, point):
        wide, _, deep = self.kinds[f"base:{kind}"]["size"]
        x, z = point[0] - place[0], point[2] - place[2]
        s, c = math.sin(math.radians(turn)), math.cos(math.radians(turn))
        return abs(x * c - z * s) < wide / 2 and abs(x * s + z * c) < deep / 2

    def crates(self, share):
        """Small things on the crates of the map."""
        for low, high, material in self.boxes:
            free = not any(a[1] < high[1] + 0.05 < b[1] and a[0] < high[0] and b[0] > low[0] and a[2] < high[2] and b[2] > low[2] for a, b, _ in self.boxes)
            if material == "base:crate" and high[1] <= 2.25 and free and self.rng.random() < share:
                self.scene(on_top, (low[0] + high[0]) / 2, (low[2] + high[2]) / 2, self.rng.choice((NORTH, WEST, SOUTH, EAST)), high[1], 0)


def write(path, pieces):
    with open(path, encoding="utf-8") as file:
        text = file.read()
    old = json.loads(text)
    # What floats in a basin was put there by hand.
    basins = [[(c - s / 2, c + s / 2) for c, s in zip(pool["center"], pool["size"])] for pool in old.get("pools", [])]
    wet = [thing for thing in old.get("decor", []) if any(all(low < value < high for value, (low, high) in zip(thing["position"], basin)) for basin in basins)]
    text = re.sub(r',\n  "decor": \[.*?\n  \]', "", text, flags=re.DOTALL)
    pieces = pieces + [(thing["type"].removeprefix("base:"), thing["position"], thing["yaw"]) for thing in wet]
    # furnish.py hands over what already lies in the water, too.
    pieces = list({(piece[0], *map(float, piece[1])): piece for piece in pieces}.values())
    lines = ",\n".join(f'    {{"type": "base:{kind}", "position": {json.dumps(list(position))}, "yaw": {turn}{"".join(f', "paint": "{paint}"' for paint in more)}}}' for kind, position, turn, *more in pieces)
    text = text.rstrip().removesuffix("}").rstrip() + ',\n  "decor": [\n' + lines + "\n  ]\n}\n"
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


def outside(folder, name, kinds):
    """Maps whose scripts already name checked places."""
    path = os.path.join(folder, "maps", f"{name}.json")
    with open(path, encoding="utf-8") as file:
        placer = Placer(json.load(file), kinds, name)
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "decor_places", f"{name}.json"), encoding="utf-8") as file:
        places = json.load(file)["places"]
    # In a mixed order, so that no part of the map stays empty when the limit is reached
    placer.rng.shuffle(places)
    for place in places:
        x, y, z = place["position"]
        builds = next((builds for (x0, z0, x1, z1, low, high), builds in AREAS[name] if x0 <= x <= x1 and z0 <= z <= z1 and low <= y <= high), None)
        # Groups need room between them. Places that lie in one stay empty.
        if builds and not any(abs(p[1] - y) < 1 and math.hypot(p[0] - x, p[2] - z) < 0.75 for _, p, _ in placer.pieces) and len(placer.pieces) < LIMIT:
            placer.spot(place, builds)
    return path, placer


def more(folder, name, kinds):
    """Adds the things of MORE. What it has added before goes first, everything else stays as it is."""
    from furnish import clear_of
    from room_furniture import ROOMS
    path = os.path.join(folder, "maps", f"{name}.json")
    with open(path, encoding="utf-8") as file:
        text = file.read()
    data = json.loads(text)
    rooms = [room.area for room in ROOMS.get(name, [])]

    def in_room(position):
        return any(all(a - 0.01 <= p <= b + 0.01 for a, p, b in zip(low, position, high)) for low, high in rooms)

    kept = [thing for thing in data["decor"] if thing["type"].removeprefix("base:") not in MORE_KINDS or in_room(thing["position"])]
    placer = Placer(data, kinds, name)
    placer.rng = random.Random(name + " more")
    placer.pieces = [(thing["type"].removeprefix("base:"), tuple(thing["position"]), thing.get("yaw", 0)) for thing in kept]
    free = [clear_of(breach) for breach in data.get("breaches", [])]
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "decor_places", f"{name}.json"), encoding="utf-8") as file:
        places = [place for place in json.load(file)["places"] if not in_room(place["position"])]
    placer.rng.shuffle(places)
    for build, wanted, (x0, z0, x1, z1, lowest, highest) in MORE[name]:
        made = []
        # A table for picnics stands in the open, all other places are at walls.
        open_ground = [{"position": [x, 0, z]} for x in range(x0 + 1, x1, 3) for z in range(z0 + 1, z1, 3)] if build is PICNIC else []
        placer.rng.shuffle(open_ground)
        for place in open_ground or places:
            x, y, z = place["position"]
            if len(made) == wanted:
                break
            if not (x0 <= x <= x1 and z0 <= z <= z1 and lowest <= y <= highest) or any(math.hypot(x - a, z - b) < 7 for a, b in made):
                continue
            count = len(placer.pieces)
            placer.spot(place, [build])
            new = placer.pieces[count:]
            bounds = [placer.bounds(*thing) for thing in new]
            blocked = any(all(low[i] < b[i] and high[i] > a[i] for i in range(3)) for low, high in bounds for a, b in free)
            if not new or new[0][0] != build.__name__ or blocked:
                del placer.pieces[count:]
                continue
            made.append((x, z))
        print(f"{name}: {build.__name__} {len(made)} of {wanted}")
    lines = [json.dumps(thing) for thing in kept] + [json.dumps({"type": f"base:{kind}", "position": list(position), "yaw": turn}) for kind, position, turn in placer.pieces[len(kept):]]
    text = re.sub(r',\n  "decor": \[.*?\n  \]', lambda _: ',\n  "decor": [\n    ' + ",\n    ".join(lines) + "\n  ]", text, flags=re.DOTALL)
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


def main():
    folder = sys.argv[1]
    kinds = {}
    for name in sorted(os.listdir(os.path.join(folder, "decor"))):
        with open(os.path.join(folder, "decor", name), encoding="utf-8") as file:
            kind = json.load(file)
            kinds[kind["id"]] = kind
    if sys.argv[2:3] == ["--more"]:
        for name in sys.argv[3:] or MORE:
            more(folder, name, kinds)
        return
    plans = {
        # The arena looks the same from all four sides.
        "arena": ([(build, *turned, facing + 90 * quarter) for quarter in range(4) for build, x, z, facing in ARENA_QUARTER for turned in [[(x, z), (z, -x), (-x, -z), (-z, x)][quarter]]], 0.35),
        "power_plant": (POWER_PLANT, 0.45),
        "testhall": (TEST_HALL, 0),
    }
    wanted = sys.argv[2:]
    for name, (scenes, share) in plans.items():
        if wanted and name not in wanted:
            continue
        path = os.path.join(folder, "maps", f"{name}.json")
        with open(path, encoding="utf-8") as file:
            placer = Placer(json.load(file), kinds, name)
        for scene in scenes:
            placer.scene(*scene)
        placer.crates(share)
        write(path, placer.vehicles + placer.pieces)
        print(f"{name}: {len(placer.pieces)} pieces of {len({kind for kind, _, _ in placer.pieces})} kinds")
        for problem in placer.problems:
            print("  left out:", problem)
    for name in AREAS:
        if wanted and name not in wanted:
            continue
        path, placer = outside(folder, name, kinds)
        write(path, placer.vehicles + placer.pieces)
        print(f"{name}: {len(placer.pieces)} pieces of {len({kind for kind, _, _ in placer.pieces})} kinds")
        for problem in placer.problems:
            print("  left out:", problem)


if __name__ == "__main__":
    main()
