"""What stands in the rooms, see furnish.py.

Positions are (x, y, z) of the map, y is the ground below the thing. Turn 0 looks north (-Z), 90 west, 180 south, -90 east.
Every room tells who uses it: things lie where somebody left them, not in a grid.
"""
import math

NORTH, WEST, SOUTH, EAST = 0, 90, 180, -90


class Furnished:
    """area: (low, high), everything that decor.py and details.py have put there is replaced."""

    def __init__(self, name, low, high):
        self.name, self.area, self.fixed, self.loose, self.lamps = name, (low, high), [], [], []

    def fix(self, model, position, yaw=0, scale=1.0, folder="rooms"):
        """model: file, or "file/part"."""
        file, _, part = model.partition("/")
        self.fixed.append((f"assets/{folder}/{file}.glb", part, position, yaw, scale))

    def prop(self, model, position, yaw=0, scale=1.0):
        """A thing from assets/props that nobody can break here."""
        self.fix(model, position, yaw, scale, "props")

    def light(self, position, reach=7, energy=1.0, color="#ffdcae"):
        """Light of a lamp, by day as well. The lamp itself is a thing of its own."""
        self.lamps.append((position, reach, energy, color))

    def put(self, kind, position, yaw=0):
        self.loose.append((kind, position, yaw))

    def group(self, origin, yaw, *things):
        """things: (kind, right, up, front, turn) seen from somebody who stands in front of the group and looks at it."""
        s, c = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
        for kind, right, up, front, turn in things:
            # Its front is -Z, so what is right for the viewer is -X of the group
            x, z = -right, -front
            self.put(kind, (origin[0] + x * c + z * s, origin[1] + up, origin[2] - x * s + z * c), (yaw + turn + 180) % 360 - 180)


def fischerdorf():
    church = Furnished("church", (0.3, 3.1, -25.7), (9.7, 9.4, -21.3))
    y = 3.2
    for x in (1.85, 3.25):
        church.fix("church/bench", (x, y, -23.9), EAST)
    church.fix("church/altar", (7.0, y, -24.2), WEST)
    church.fix("church/book", (7.02, y + 1.098, -24.2), EAST)
    church.put("candle_brass", (7.12, y + 1.1, -24.68), 20)
    church.put("candle_brass", (6.9, y + 1.1, -23.73), 70)
    church.put("goblet", (6.72, y + 1.1, -23.95), 0)
    # Flowers in tall vases beside the altar
    for x, z, turn in ((6.1, -25.2, 30), (7.95, -25.3, 200)):
        church.prop("vase_blue", (x, y, z), turn)
        church.fix("church/flowers", (x, y + 0.3, z), turn, 1.35)
    church.fix("church/cross", (7.0, y + 2.05, -25.7), SOUTH, 1.35)
    church.prop("candle_brass", (6.6, y + 1.6, -25.63), 0, 0.8)
    church.prop("candle_brass", (7.4, y + 1.6, -25.63), 45, 0.8)
    church.fix("church/plinth", (9.25, y, -25.25))
    church.prop("statue", (9.25, y + 0.8, -25.25), 135, 0.8)
    church.fix("church/candles", (4.6, y, -25.7), SOUTH)
    church.fix("carpet_red/floor", (5.0, y + 0.02, -23.3), 88, 0.95)
    church.fix("chandelier_iron", (2.6, 7.2, -23.5), 20, 1.75)
    church.fix("chandelier_iron", (7.2, 7.2, -23.5), 50, 1.75)
    for x, up, scale in ((1.9, 1.55, 1.9), (5.6, 2.3, 1.5)):
        church.prop("painting", (x, y + up, -25.7), SOUTH, scale)
    # The sacristan has left candles and books on the chest
    church.put("commode", (8.2, y, -21.6), NORTH)
    church.group((8.2, y + 1.03, -21.6), NORTH, ("candelabrum", -0.28, 0, 0, 10), ("books_pile", 0.22, 0, 0.02, 24))
    church.put("chair_gothic", (9.3, y, -23.9), 95)
    church.put("broom", (0.6, y, -21.5), -4)
    church.put("basket_lid", (0.62, y, -25.35), 100)
    return [church, staircase(), tavern(), bakery(), boat_shed()]


def staircase():
    room = Furnished("staircase", (-8.2, 1.5, -10.7), (-0.3, 7, -6.3))
    upper, lower = 3.2, 1.6
    room.fix("lamp_hanging", (-6.4, 5.62, -8.5), 30)
    room.fix("lamp_hanging", (-1.6, 5.2, -8.5), 0, 1.3)
    room.prop("painting", (-8.2, upper + 1.45, -9.35), EAST, 1.35)
    room.prop("clock_wall", (-8.2, upper + 1.6, -8.1), EAST, 1.15)
    # Somebody has come home: coats on the hooks, a hat, a bench to take the boots off
    room.fix("fabrics/coat_indigo", (-5.99, upper + 1.76, -6.3), NORTH)
    room.fix("fabrics/coat_olive", (-5.33, upper + 1.76, -6.3), NORTH, 0.94)
    room.put("bench_painted", (-5.62, upper, -6.62), NORTH)
    room.put("basket_flat", (-7.9, upper, -6.55), 20)
    room.fix("carpet_wool/floor", (-7.15, upper + 0.02, -9.7), 4, 0.62)
    room.fix("fabrics/hat", (-0.62, lower + 0.75, -10.42), 40)
    room.put("lantern_oil", (-1.2, lower + 0.75, -10.45), 15)
    room.put("milk_can", (-1.72, lower, -10.45), 10)
    room.put("broom", (-0.62, lower, -9.5), WEST + 6)
    return room


def set_table(room, x, y, z, turn, *things):
    """things: (kind, right, front, turn) on a table. Nothing lies exactly parallel to its edge."""
    room.group((x, y, z), turn, *((kind, right, 0, front, own) for kind, right, front, own in things))


def tavern():
    room = Furnished("tavern", (-16.7, 1.5, 0.8), (-8.3, 4.9, 5.7))
    y = 1.6
    top = y + 0.74
    for x, z in ((-15.6, 4.8), (-12, 4.9)):
        room.prop("table_wood", (x, y, z), 0, 0.925)
        room.fix("lamp_hanging", (x, 3.42, z), 0)
        room.light((x, 3.5, z), 4.5, 1.2)
    # One table is in use, at the other one somebody has just left
    set_table(room, -15.6, top, 4.8, NORTH, ("wine_red", -0.05, 0.02, 30), ("goblet", 0.12, 0.2, 0), ("goblet", -0.3, -0.1, 80), ("bread_basket", 0.24, -0.12, 25))
    room.fix("kitchen/plates", (-15.88, top + 0.002, 4.96), 0)
    room.put("chair_painted", (-15.75, y, 3.98), 186)
    room.put("chair_painted", (-14.62, y, 4.72), 72)
    set_table(room, -12, top, 4.9, NORTH, ("carafe", 0.1, 0.05, 0), ("candle_wood", -0.18, -0.02, 0), ("goblet", 0.33, -0.12, 0))
    room.put("chair_painted", (-12.2, y, 4.02), 160)
    room.put("chair_painted", (-10.98, y, 5.1), 100)
    # Long table below the window
    room.put("table_long", (-11.42, y, 1.42), SOUTH)
    set_table(room, -11.42, top, 1.42, SOUTH, ("breakfast", -0.72, 0.12, 8), ("copper_jug", 0.0, -0.18, 40), ("bread_basket", 0.42, 0.05, -20), ("oil_lamp", 0.95, -0.15, 0))
    for x, turn in ((-12.2, 8), (-11.3, -14), (-10.62, 5)):
        room.put("stool_rustic", (x, y, 2.18), turn)
    # Counter
    bar = y + 1.0
    set_table(room, -9.25, bar, 3.0, WEST, ("cheese_box", -1.3, 0.05, 0), ("wood_bowl", -0.95, 0.1, 0), ("goblet", -0.42, 0.12, 0), ("goblet", -0.28, 0.05, 40), ("goblet", -0.36, -0.08, 90), ("wine_white", 0.05, 0.0, 0), ("copper_vase", 1.35, -0.1, 0), ("milk_jug", 0.75, 0.05, 30))
    room.fix("kitchen/plates", (-9.12, bar + 0.004, 3.4))
    room.fix("kitchen/rolls", (-9.25, bar + 0.02, 2.05), 0, 0.42)
    for z in (2.35, 3.1, 3.95):
        room.put("stool_bar", (-10.02, y, z), int(z * 40) % 90)
    for k in range(3):
        for i in range(4):
            if (k, i) in ((1, 3), (0, 1)):
                continue
            room.prop("wine_row", (-8.37, y + 1.392 + k * 0.45, 1.86 + i * 0.77), WEST, 0.97 - 0.02 * ((i + k) % 2))
    room.prop("copper_pot", (-8.4, y + 1.842, 4.3), 0, 0.6)
    room.fix("kitchen/plates", (-8.41, y + 1.392, 2.55), 0, 0.55)
    room.put("wine_barrel", (-8.75, y, 5.24), 80)
    room.prop("clock_bell", (-13.3, y + 1.55, 5.7), NORTH)
    room.prop("painting", (-12.4, y + 1.4, 0.8), SOUTH, 1.2)
    room.fix("kitchen/garlic", (-9.95, y + 2.75, 5.68), NORTH)
    room.fix("kitchen/garlic", (-9.75, y + 2.7, 5.68), NORTH, 0.85)
    room.fix("lamp_wall", (-16.7, y + 1.7, 4.2), EAST)
    return room


def bakery():
    room = Furnished("bakery", (-12.7, 3.1, -25.1), (-5.3, 6.5, -17.9))
    y = 3.2
    # What is sold today
    top = y + 0.95
    room.fix("kitchen/loaves", (-8.55, top, -18.72), 3)
    room.fix("kitchen/rolls", (-7.55, top, -18.7), 20, 0.9)
    set_table(room, -7.8, top, -18.7, NORTH, ("bread_basket", 1.1, 0.0, 12), ("milk_jug", -1.2, 0.1, 40))
    room.fix("lamp_hanging", (-7.8, 5.16, -18.7), 0)
    room.light((-7.8, 5.2, -18.7), 5, 1.3)
    # Table for the dough, at the oven
    room.put("table_long", (-8.25, y, -24.6), SOUTH)
    room.fix("kitchen/tray", (-8.75, y + 0.742, -24.6), 4)
    set_table(room, -8.1, y + 0.74, -24.6, SOUTH, ("wood_bowl", 0.15, 0.1, 0), ("copper_pot", 0.55, -0.12, 60), ("tins", 0.95, -0.1, 10))
    room.fix("kitchen/towel", (-7.72, y + 0.744, -24.42), SOUTH, 0.9)
    room.fix("kitchen/tray", (-11.15, y + 0.86, -23.45), 0, 0.55)
    room.light((-11.15, 4.6, -23.2), 3.5, 1.1, "#ff9c4a")
    room.put("broom", (-12.45, y, -23.1), EAST)
    # Shelf with bread that cools down
    room.prop("bookcase", (-5.58, y, -21.92), WEST)
    for up, model, scale in ((0.352, "loaves", 0.85), (0.602, "rolls", 1.0), (0.862, "loaves", 0.85), (1.152, "tray", 0.86)):
        room.fix(f"kitchen/{model}", (-5.58, y + up, -21.92), WEST, scale)
    room.prop("basket_flat", (-5.58, y + 1.86, -22.1), 70)
    # Flour and milk
    for x, z, turn in ((-12.3, -20.3, 0), (-12.26, -19.58, 50)):
        room.put("sack", (x, y, z), turn)
    room.put("tub_wood", (-12.3, y, -21.1), 0)
    room.put("milk_can", (-12.42, y, -21.75), 0)
    room.put("milk_can", (-12.38, y, -22.15), 40)
    room.put("crate_plastic", (-12.36, y, -18.4), 86)
    room.prop("clock_wall", (-9.5, y + 2.0, -17.9), NORTH, 1.2)
    # The baker's own breakfast
    room.put("table_wood", (-5.95, y, -24.35), WEST)
    set_table(room, -5.95, y + 0.8, -24.35, WEST, ("tea_set", 0.1, 0.0, 14))
    room.put("chair_painted", (-6.68, y, -23.95), -80)
    room.fix("kitchen/garlic", (-10.05, y + 2.3, -17.92), NORTH)
    return room


def boat_shed():
    room = Furnished("boat shed", (6.2, -0.1, 9.7), (14.8, 3.6, 15.3))
    # The bench of the boat builder
    top = 0.86
    set_table(room, 7.3, top, 10.05, SOUTH, ("vice", 0.72, 0.02, 0), ("tins", 0.2, 0.08, 20), ("clipboard", -0.22, -0.05, 12), ("lantern_oil", -0.8, 0.1, 0), ("oil_can", -0.55, 0.12, 60))
    room.put("stool_rustic", (7.1, 0, 10.85), 20)
    room.put("tool_chest", (9.3, 0, 9.98), SOUTH)
    room.put("toolbox", (9.3, 0.65, 9.98), 172)
    room.put("ladder", (11.6, 0, 10.02), SOUTH)
    room.put("crate_plastic", (12.75, 0, 9.98), 4)
    room.put("crate_plastic", (12.77, 0.25, 9.98), -5)
    room.put("spade", (14.45, 0, 9.98), SOUTH)
    room.put("pail_wood", (9.15, 0, 13.1), 0)
    # Nets and floats wait beside the quay
    room.put("hand_truck", (6.62, 0, 14.75), EAST)
    room.put("buoy", (7.2, 0, 14.25), 40)
    room.put("tub_wood", (7.95, 0, 14.85), 10)
    room.put("wine_barrel", (12.98, 0, 14.88), 0)
    room.fix("lamp_caged", (10.5, 2.8, 10.4), 0, 0.9)
    room.light((10.5, 2.7, 10.4), 5, 1.1)
    return room


# ---------- Desert town ----------

def weaving_mill():
    room = Furnished("weaving mill", (-20.7, -0.1, 1.3), (-12.3, 3.8, 8.3))
    # Finished carpets hang where buyers see them, the best one lies on the ground
    for kind, z, up, scale in (("red", 2.75, 0.75, 1.0), ("wool", 4.6, 0.95, 0.92), ("blue", 6.55, 0.7, 1.06)):
        room.fix(f"carpet_{kind}/wall", (-20.7, up, z), EAST, scale)
    room.fix("carpet_teal/wall", (-17.0, 0.26, 4.4), WEST)
    room.fix("carpet_red/wall", (-16.7, 0.26, 4.3), EAST)
    room.fix("carpet_teal/wall", (-14.5, 0.95, 1.3), SOUTH, 0.95)
    room.fix("carpet_red/floor", (-18.85, 0.03, 5.5), 3, 1.15)
    room.fix("carpet_blue/floor", (-14.7, 0.03, 2.35), 88)
    for z, up, turn in ((1.48, 0, 0), (1.72, 0.004, 3), (1.6, 0.19, -2)):
        room.fix(f"carpet_{('teal', 'wool', 'blue')[round(turn) % 3]}/roll", (-19.75, up + 0.01, z), turn, 0.98)
    # The loom, and what the weaver needs within reach
    room.fix("loom", (-14.6, 0.012, 4.0), NORTH)
    for k, up in enumerate((1.386, 1.786, 2.186)):
        for z in (6.08, 7.42):
            room.fix("fabrics/cones", (-12.365, up, z), WEST if (k + int(z)) % 2 else EAST)
    for up in (1.336, 1.736):
        room.fix("fabrics/cones", (-17.75, up, 8.235), NORTH if up < 1.5 else SOUTH, 0.98)
    room.fix("fabrics/skeins", (-12.3, 1.15, 2.4), WEST)
    room.fix("fabrics/bales", (-12.72, 0.85, 7.18), WEST, 0.98)
    room.put("spinning_wheel", (-16.1, 0, 7.4), 160)
    room.put("stool_rustic", (-15.25, 0, 6.35), 20)
    room.put("basket_lid", (-16.1, 0, 6.35), 80)
    room.prop("chest_wood", (-18.0, 0.012, 8.0), NORTH)
    room.fix("fabrics/pile", (-18.0, 0.352, 8.0), 4)
    room.put("basket_flat", (-13.1, 0, 5.6), 0)
    room.put("lantern_oil", (-20.45, 0, 7.95), 0)
    return room


def storehouse():
    room = Furnished("storehouse", (14.3, -0.1, -21.7), (19.7, 4.4, -9.7))
    room.fix("carpet_wool/wall", (17.7, 0.3, -14.8), SOUTH)
    # Rack: everything has its place, but it has been filled by hand
    x = 19.46
    for up, things in ((0.112, (("sack", -13.28, 30), ("sack", -12.62, 75), ("basket_lid", -11.45, 84), ("basket_lid", -10.8, 96))),
                       (0.772, (("jar_small", -13.35, 0), ("copper_pot", -12.98, 40), ("jar_small", -12.55, 70), ("crate_plastic", -11.5, 88), ("tins", -10.95, 80), ("jar_small", -10.62, 20))),
                       (1.432, (("basket_flat", -13.2, 10), ("basket_flat", -13.18, 50), ("copper_jug", -12.6, 0), ("cheese_box", -11.62, 0), ("cheese_box", -11.6, 40), ("copper_vase", -11.2, 0), ("wood_bowl", -10.8, 0)))):
        high = {}
        for kind, z, turn in things:
            key = round(z, 1)
            room.prop(kind, (x, up + high.get(key, 0), z), turn, 0.86 if kind in ("sack", "basket_flat") else 1.0)
            high[key] = high.get(key, 0) + (0.1 if kind == "basket_flat" else 0.07)
    room.put("lantern_oil", (14.75, 1.2, -20.3), 0)
    room.put("basket_flat", (15.3, 1.2, -20.8), 15)
    room.put("hand_truck", (16.25, 0, -21.3), SOUTH)
    room.put("wine_barrel", (19.28, 0, -15.7), 0)
    room.put("wine_barrel", (19.28, 0, -16.52), 90)
    for z, turn in ((-17.3, 0), (-17.92, 90)):
        room.put("sack", (19.36, 0, z), turn)
    for z, turn in ((-13.1, 90), (-12.4, 80)):
        room.put("basket_lid", (14.62, 0, z), turn)
    room.put("milk_can", (14.5, 0, -11.75), 0)
    for x, up, turn in ((16.72, 0, 90), (16.95, 0.004, 91), (16.83, 0.19, 88)):
        room.fix("carpet_red/roll" if up > 0.1 else "carpet_blue/roll", (x, 0.01 + up, -13.95), turn)
    # Here goods are weighed and written down
    room.put("table_wood", (18.0, 0, -10.12), NORTH)
    set_table(room, 18.0, 0.8, -10.12, NORTH, ("clipboard", 0.05, 0.1, 14), ("oil_lamp", 0.4, -0.12, 0), ("copper_pot", -0.35, -0.08, 0))
    room.put("stool_rustic", (17.85, 0, -10.85), 30)
    return room


def teahouse():
    room = Furnished("teahouse", (12.4, -0.1, 1.4), (18.6, 3.2, 8.6))
    # Carpets on the divan and below the table
    for kind, z in (("red", 3.15), ("teal", 5.0), ("blue", 6.85)):
        room.fix(f"carpet_{kind}/floor", (18.1, 0.512, z), 0, 0.71)
    room.fix("carpet_red/floor", (16.0, 0.03, 5.9), 4, 1.1)
    room.fix("carpet_wool/wall", (18.6, 0.95, 3.3), WEST)
    room.fix("carpet_teal/wall", (18.6, 0.95, 6.6), WEST)
    set_table(room, 16.1, 0.42, 5.9, SOUTH, ("tea_set", -0.12, 0.12, 10), ("copper_jug", 0.34, -0.34, 0))
    room.put("stool_rustic", (15.15, 0, 6.05), 10)
    room.put("stool_rustic", (15.85, 0, 4.98), 60)
    room.put("low_table", (15.0, 0, 7.95), 0)
    set_table(room, 15.0, 0.4, 7.95, NORTH, ("mug", 0.25, 0.1, 40), ("mug", -0.05, -0.12, 0), ("copper_vase", -0.28, 0.05, 0))
    room.put("wood_stool", (15.75, 0, 7.9), 80)
    room.put("wood_stool", (14.95, 0, 7.4), 5)
    # Kettles of the host
    room.put("chest_wood", (16.95, 0, 1.68), SOUTH)
    set_table(room, 16.95, 0.35, 1.68, SOUTH, ("copper_pot", 0.2, 0, 0), ("goblet", -0.12, 0.05, 0), ("goblet", -0.27, 0.0, 0))
    room.fix("chandelier_iron", (16.0, 2.22, 4.2), 15, 0.86)
    room.light((16.0, 2.3, 4.2), 6, 1.3)
    return room


def pottery():
    room = Furnished("pottery", (0.4, -1.1, 18.4), (6.6, 2, 24.4))
    y = -1.0
    # Pots that dry on the shelf
    room.prop("bookcase", (6.32, y, 21.7), WEST)
    for up, things in ((0.352, (("wood_bowl", -0.4), ("wood_bowl", -0.05), ("milk_jug", 0.35))), (0.602, (("milk_jug", -0.35), ("wood_bowl", 0.05), ("milk_jug", 0.4))),
                       (0.862, (("copper_vase", -0.42), ("copper_vase", -0.22), ("wood_bowl", 0.2))), (1.152, (("vase_white", -0.38), ("vase_white", 0.0), ("vase_white", 0.36))), (1.862, (("jar_small", -0.35), ("jar_small", 0.15)))):
        for kind, along in things:
            room.prop(kind, (6.3, y + up, 21.7 + along), int(along * 200) % 180, 0.9)
    room.put("table_wood", (3.3, y, 18.85), SOUTH)
    set_table(room, 3.3, y + 0.8, 18.85, SOUTH, ("jar_small", 0.05, 0, 0), ("wood_bowl", -0.36, 0.05, 0), ("vase_white", 0.4, -0.1, 0))
    room.put("stool_rustic", (3.2, y, 19.6), 15)
    room.put("jar_small", (0.7, y + 1.6, 18.72), 0)
    room.put("lantern_oil", (0.7, y + 1.6, 19.3), 0)
    # Clay, water, wood for the oven
    for x, turn in ((5.0, 4), (5.62, -5)):
        room.put("cement_bag", (x, y, 18.85), turn)
    room.put("tub_wood", (1.0, y, 22.6), 0)
    room.put("pail_wood", (1.55, y, 23.9), 0)
    for x, z in ((2.3, 23.95), (0.95, 23.8)):
        room.put("jar_large", (x, y, z), 40)
    return room


def stable():
    room = Furnished("stable", (3.9, -0.1, -19.5), (7.6, 3, -8.1))
    room.put("ladder", (5.3, 0, -19.15), SOUTH)
    room.put("broom", (4.25, 0, -19.3), SOUTH)
    room.put("spade", (6.3, 0, -19.3), SOUTH)
    for z, turn in ((-18.6, 0), (-17.98, 90)):
        room.put("sack", (4.25, 0, z), turn)
    room.put("milk_can", (4.12, 0, -17.35), 0)
    room.put("pail_wood", (6.45, 0, -14.9), 0)
    room.put("tub_wood", (6.35, 0, -12.0), 0)
    room.put("basket_lid", (4.3, 0, -8.75), 80)
    room.put("lantern_oil", (7.2, 0.75, -12.65), 0)
    room.fix("lamp_wall", (3.9, 1.75, -17.4), EAST)
    room.light((4.4, 2.0, -17.4), 6, 1.2)
    return room


# ---------- Wadi ----------

def dyer():
    room = Furnished("dyer", (-12.1, -0.1, 5.8), (-5.9, 4.6, 19.7))
    # Dyed cloth dries below the ceiling
    for i, z in enumerate((8.0, 10.4, 14.2, 18.4)):
        for k, x in enumerate((-10.55, -7.45)):
            room.fix(f"fabrics/line_{1 + (i + k) % 2}", (x, 4.22, z), 180 * (i % 2) + 1.5 - k * 3, 0.96)
    room.fix("fabrics/skeins", (-8.0, 1.25, 12.4), NORTH, 1.05)
    room.fix("fabrics/skeins", (-7.95, 1.25, 12.7), SOUTH, 1.05)
    room.fix("carpet_teal/floor", (-9.3, 0.03, 8.7), 5, 1.05)
    # Customers choose their cloth here
    room.prop("table_long", (-10.6, 0.012, 6.32), SOUTH)
    room.fix("fabrics/bales", (-11.0, 0.755, 6.34), 4, 0.95)
    room.fix("fabrics/pile", (-9.86, 0.755, 6.3), SOUTH)
    room.put("chair_painted", (-10.4, 0, 7.15), 170)
    room.put("spinning_wheel", (-6.55, 0, 11.3), 60)
    room.put("stool_rustic", (-7.35, 0, 11.0), 0)
    room.put("basket_lid", (-8.6, 0, 11.95), 5)
    # Workshop: tubs around the vat, everything has got its share of dye
    room.put("tub_wood", (-9.3, 0, 17.9), 0)
    room.put("tub_wood", (-6.35, 0, 15.3), 30)
    room.put("pail_wood", (-8.75, 0, 15.7), 0)
    room.put("pail_wood", (-6.3, 0, 16.6), 0)
    room.put("table_wood", (-11.7, 0, 13.9), EAST)
    set_table(room, -11.7, 0.8, 13.9, EAST, ("wood_bowl", 0.3, 0, 0), ("copper_pot", -0.05, 0.05, 0), ("copper_jug", -0.38, -0.05, 0))
    room.put("ladder", (-11.2, 0, 19.3), NORTH)
    room.put("sack", (-11.75, 0, 18.3), 0)
    room.put("broom", (-6.2, 0, 13.0), SOUTH)
    return room


def cellar():
    room = Furnished("cellar", (-23.3, -1.9, -27), (-2.7, 0.9, -20.4))
    y = -1.8
    # Wine and oil lie here, because it stays cool
    for x, turn in ((-19.4, 0), (-18.5, 90), (-11.6, 0), (-10.7, 90)):
        room.put("wine_barrel", (x, y, -24.55), turn)
    room.prop("bookcase", (-13.3, y, -25.9), WEST)
    for up, kinds in ((0.352, ("jar_small", "jar_small", "copper_pot")), (0.862, ("copper_vase", "vase_white", "milk_jug")), (1.152, ("tins", "wood_bowl", "cheese_box"))):
        for i, kind in enumerate(kinds):
            room.prop(kind, (-13.32, y + up, -26.3 + i * 0.4), WEST, 0.56 if kind == "jar_small" and up < 0.4 else 0.95)
    for x, z in ((-17.1, -26.55), (-16.4, -26.6)):
        room.put("jar_large", (x, y, z), 30)
    room.put("table_wood", (-17.1, y, -21.2), EAST)
    set_table(room, -17.1, y + 0.8, -21.2, EAST, ("oil_lamp", 0.32, -0.1, 0), ("clipboard", -0.05, 0.05, 10), ("wine_red", -0.38, -0.05, 0))
    room.put("stool_rustic", (-16.35, y, -21.1), 0)
    room.put("chest_wood", (-14.2, y, -20.7), NORTH)
    room.put("lantern_oil", (-20.6, y + 1.0, -22.7), 0)
    room.put("basket_flat", (-6.4, y + 1.1, -24.4), 0)
    room.put("basket_lid", (-8.0, y, -24.6), 5)
    room.put("sack", (-8.9, y, -22.5), 0)
    room.put("tub_wood", (-14.0, y, -26.6), 0)
    return room


ROOMS = {"fischerdorf": fischerdorf(), "karawanserei": [weaving_mill(), storehouse(), teahouse(), pottery(), stable()], "wadi": [dyer(), cellar()]}
