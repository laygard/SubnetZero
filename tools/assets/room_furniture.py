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
        church.prop("painting", (x, y + up, -25.67), SOUTH, scale)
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
    room.prop("painting", (-8.17, upper + 1.45, -9.35), EAST, 1.35)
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
    room.prop("painting", (-12.4, y + 1.4, 0.83), SOUTH, 1.2)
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
    set_table(room, -7.8, top, -18.7, NORTH, ("milk_jug", -1.2, 0.1, 40))
    room.fix("lamp_hanging", (-7.8, 5.16, -18.7), 0)
    room.light((-7.8, 5.2, -18.7), 5, 1.3)
    # Table for the dough, at the oven
    room.put("table_long", (-8.25, y, -24.6), SOUTH)
    room.fix("kitchen/tray", (-8.75, y + 0.742, -24.6), 4)
    set_table(room, -8.1, y + 0.74, -24.6, SOUTH, ("wood_bowl", 0.15, 0.1, 0), ("copper_pot", 0.55, -0.12, 60), ("tins", 0.95, -0.1, 10))
    room.fix("kitchen/towel", (-7.6, y + 0.744, -24.158), SOUTH, 0.9)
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
        room.fix(f"carpet_{kind}/floor", (18.1, 0.575, z), 0, 0.68)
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


# ---------- Castle on the hill ----------

def wine_cellar():
    room = Furnished("wine cellar", (16.4, -0.1, 2.4), (33.3, 4.6, 13.6))
    # Someone tastes the new wine between the barrels
    room.put("table_wood", (26.6, 0, 6.1), 12)
    set_table(room, 26.6, 0.8, 6.1, 12, ("wine_red", 0.1, 0.02, 0), ("goblet", -0.12, 0.14, 0), ("goblet", 0.3, 0.12, 50), ("candle_wood", -0.3, -0.12, 0), ("cheese_box", -0.02, -0.16, 12))
    room.put("stool_rustic", (26.35, 0, 5.3), 20)
    room.put("stool_rustic", (27.6, 0, 6.8), 45)
    # Bottles in the racks along the wall
    for x in (24.45, 25.75):
        room.prop("bookcase", (x, 0.01, 13.32), NORTH)
        for k, up in enumerate((0.352, 0.862, 1.152, 1.502)):
            if (x, k) in ((25.75, 3), (24.45, 1)):
                continue
            room.prop("wine_row", (x - 0.02 + 0.03 * (k % 2), up, 13.27), NORTH, 1.0 if up != 0.862 else 0.84)
    room.prop("copper_jug", (25.95, 1.512, 13.3), 40, 0.6)
    room.prop("wood_bowl", (25.45, 1.512, 13.3), 0)
    room.prop("lantern_oil", (24.3, 0.872, 13.3), 0)
    for x, z, turn in ((23.75, 13.1, 0), (27.0, 13.1, 90)):
        room.put("wine_barrel", (x, 0, z), turn)
    room.put("tub_wood", (32.9, 0, 12.7), 0)
    room.put("pail_wood", (32.25, 0, 13.2), 0)
    room.put("hand_truck", (32.9, 0, 5.6), WEST)
    room.put("crate_fruit", (24.9, 0, 2.75), 4)
    room.put("crate_fruit", (24.92, 0.27, 2.77), -6)
    room.put("broom", (28.6, 0, 8.4), SOUTH)
    for x, z, reach in ((24.4, 5.2, 8), (30.0, 7.9, 9), (26.4, 11.4, 8), (18.2, 7.4, 8)):
        room.light((x, 3.77, z), reach, 2.6)
    # Store room above
    y = 1.6
    for z, turn in ((3.0, 0), (3.62, 80)):
        room.put("sack", (16.75, y, z), turn)
    for z in (4.6, 5.3):
        room.put("jar_large", (16.86, y, z), 0)
    room.put("table_wood", (16.85, y, 6.9), EAST)
    set_table(room, 16.85, y + 0.8, 6.9, EAST, ("oil_lamp", 0.35, -0.08, 0), ("clipboard", 0.0, 0.06, 14), ("jar_small", -0.36, -0.03, 0))
    room.put("basket_lid", (16.72, y, 8.3), 86)
    return room


def parlour():
    room = Furnished("parlour", (16.4, 4.7, 2.4), (33.3, 7.7, 13.6))
    y = 4.8
    top = y + 0.9
    # The table is still laid, two have already got up
    set_table(room, 26.8, top, 9.2, NORTH, ("candelabrum", 0.02, 0, 15), ("breakfast", 0.85, 0.2, 8), ("bread_basket", -0.5, -0.12, -14), ("copper_jug", 0.5, -0.3, 0), ("wine_red", -0.3, 0.2, 0), ("goblet", -0.72, 0.35, 0), ("goblet", 0.4, 0.38, 0), ("goblet", -1.2, 0.05, 0))
    room.fix("kitchen/plates", (26.0, top + 0.003, 9.4))
    room.fix("kitchen/towel", (28.42, top + 0.012, 9.05), EAST, 0.9)
    for x, z, turn in ((26.1, 8.1, 176), (27.5, 7.95, 200), (26.3, 10.35, 5), (27.8, 10.55, -25), (24.55, 9.3, -84)):
        room.put("chair_gothic", (x, y, z), turn)
    room.fix("chandelier_iron", (28.0, 6.4, 8.0), 20, 0.95)
    room.fix("chandelier_iron", (20.0, 6.4, 8.0), 50, 0.95)
    room.light((28.0, 6.7, 8.0), 9, 2.4)
    room.light((20.0, 6.7, 8.0), 8, 2.2)
    # Without it, the low wall around the stairs is black for everybody who comes up
    room.fix("lamp_wall", (20.0, 6.6, 13.57), NORTH)
    room.light((20.0, 6.65, 13.2), 5.5, 1.8)
    # Corner to sit and read
    room.fix("carpet_red/floor", (31.3, y + 0.02, 5.6), 6, 1.35)
    room.put("low_table", (31.2, y, 5.5), 8)
    room.group((31.2, y + 0.4, 5.5), 8, ("tea_set", -0.1, 0, 0, 5), ("goblet", 0.32, 0, 0.05, 0))
    room.put("armchair", (30.0, y, 5.8), -80)
    room.put("bench_painted", (32.98, y, 5.7), WEST)
    room.prop("bookcase", (32.98, y, 8.4), WEST)
    for k, up in enumerate((0.352, 0.602, 0.862, 1.152, 1.502)):
        for i in range(4):
            if (k * 3 + i * 5) % 7 == 0:
                continue
            room.prop("books_row" if up != 0.602 else "books_pile", (32.98, y + up, 7.98 + i * 0.27), WEST if up != 0.602 else 80, 0.95)
    room.put("commode", (30.0, y, 13.3), NORTH)
    room.group((30.0, y + 1.03, 13.3), NORTH, ("clock_bell", -0.02, 0, -0.18, 0), ("candle_brass", -0.36, 0, 0, 0), ("vase_blue", 0.35, 0, 0, 0))
    room.fix("church/flowers", (29.65, y + 1.33, 13.3), 40)
    room.fix("church/plinth", (32.8, y, 13.1))
    room.prop("statue", (32.8, y + 0.8, 13.1), 40, 0.8)
    for x, up, scale in ((27.2, 1.3, 2.0), (24.4, 1.45, 1.5)):
        room.prop("painting", (x, y + up, 13.57), NORTH, scale)
    room.prop("painting", (29.9, y + 1.35, 2.43), SOUTH, 2.2)
    room.prop("painting", (33.27, y + 1.4, 11.2), WEST, 1.9)
    room.fix("carpet_red/floor", (26.8, y + 0.02, 9.2), 90, 1.85)
    room.put("cabinet_painted", (26.2, y, 2.7), SOUTH)
    room.group((26.2, y + 1.0, 2.7), SOUTH, ("copper_vase", -0.32, 0, 0, 0), ("wood_bowl", 0.2, 0, 0, 0))
    room.fix("carpet_blue/floor", (19.0, y + 0.02, 8.6), 85, 1.2)
    room.put("sofa_old", (16.92, y, 8.6), EAST)
    room.put("armchair", (18.5, y, 10.55), 12)
    room.put("chest_wood", (16.68, y, 4.6), EAST)
    room.fix("fabrics/coat_indigo", (16.42, y + 1.75, 10.6), EAST)
    return room


# ---------- Tower in the water ----------

class Twice(Furnished):
    """A room that exists a second time on the other side of the tower, turned by half a turn."""

    def __init__(self, name, low, high):
        super().__init__(name, low, high)
        self.other = Furnished(name + " opposite", (-high[0], low[1], -high[2]), (-low[0], high[1], -low[2]))

    def rooms(self):
        for kind, (x, y, z), yaw in self.loose:
            self.other.put(kind, (-x, y, -z), (yaw + 360) % 360 - 180)
        for model, part, (x, y, z), yaw, scale in self.fixed:
            self.other.fixed.append((model, part, (-x, y, -z), yaw + 180, scale))
        for (x, y, z), *rest in self.lamps:
            self.other.lamps.append(((-x, y, -z), *rest))
        return [self, self.other]


def tower_workshop():
    room = Twice("tower workshop", (8.5, 4.9, -17.6), (17.6, 8.55, -8.5))
    y = 5.0
    # Bench of the fitter, a pump is being repaired
    room.put("table_long", (12.4, y, -17.1), SOUTH)
    set_table(room, 12.4, y + 0.74, -17.1, SOUTH, ("vice", 0.85, 0.04, 0), ("toolbox", 0.25, -0.08, 8), ("oil_can", -0.2, 0.05, 40), ("tins", -0.6, -0.08, 0), ("clipboard", -0.95, 0.05, 15))
    room.fix("lamp_caged", (12.4, y + 1.9, -17.42), SOUTH, 0.8)
    room.light((12.4, y + 1.9, -16.9), 5, 1.4)
    room.put("stool", (12.0, y, -16.4), 0)
    room.put("tool_chest", (14.3, y, -17.38), SOUTH)
    room.put("tool_cart", (13.9, y, -16.0), 25)
    room.put("ladder", (15.6, y, -17.32), SOUTH)
    shelf(room, 17.28, y, -14.4, WEST, 0)
    shelf(room, 17.28, y, -13.4, WEST, 1)
    room.put("locker", (17.34, y, -12.3), WEST)
    room.put("locker", (17.34, y, -11.88), WEST)
    room.put("gas_bottle", (17.3, y, -11.1), 0)
    room.put("gas_bottle", (17.28, y, -10.7), 40)
    room.put("canister", (17.3, y, -10.15), WEST + 5)
    room.put("canister", (17.25, y, -9.72), WEST - 8)
    room.put("carton_stack", (12.6, y, -8.85), NORTH)
    room.put("hand_truck", (11.6, y, -8.95), NORTH)
    room.put("cable_drum", (10.6, y, -9.1), 10)
    room.put("crate", (9.3, y, -9.3), 6)
    room.put("bucket", (10.1, y, -17.2), 0)
    room.prop("extinguisher", (16.35, y + 0.7, -8.62), NORTH)
    return room.rooms()


def shelf(room, x, y, z, yaw, mix):
    """Metal shelf with what a caretaker has put there. Its boards are .43, .92, 1.41 and 1.9 high."""
    room.prop("metal_shelf", (x, y, z), yaw)
    s, c = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
    loads = [((0.435, (("canister", -0.25, 0.9), ("canister", 0.12, 0.9))), (0.925, (("toolbox", -0.15, 0.95), ("oil_can", 0.3, 1))), (1.415, (("tins", -0.22, 1), ("tins", 0.2, 0.9))), (1.905, (("carton", 0.05, 0.9),))),
             ((0.435, (("carton", 0.1, 0.9),)), (0.925, (("binders", -0.22, 1), ("binders", 0.18, 1))), (1.415, (("lantern_oil", -0.3, 1), ("tins", 0.1, 1))), (1.905, (("crate_plastic", -0.12, 0.9),))),
             ((0.435, (("crate_plastic", -0.05, 1),)), (0.925, (("carton", 0.12, 0.95), ("bottle", -0.3, 1))), (1.415, (("binders", -0.2, 1), ("clipboard", 0.25, 1))), (1.905, (("basket_flat", 0.15, 1),)))]
    for up, things in loads[mix]:
        for i, (kind, along, scale) in enumerate(things):
            room.prop(kind, (x + along * c, y + up, z - along * s), yaw + (7 if i % 2 else -5), scale)


def desk_things(room, x, y, z, yaw, *more):
    """Desk of somebody who comes back in a moment."""
    room.put("office_desk_metal", (x, y, z), yaw)
    set_table(room, x, y + 0.74, z, yaw, ("monitor", 0.1, -0.22, 180), ("desk_lamp", -0.78, -0.18, 150), ("mug", 0.55, 0.12, 40), *more)
    s, c = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
    room.put("office_chair", (x - 0.88 * s + 0.1 * c, y, z - 0.88 * c - 0.1 * s), (yaw + 180 + 28) % 360 - 180)


def tower_laboratory():
    """Here the water is tested. North-west and south-east."""
    room = Twice("tower laboratory", (-17.6, 9.9, -17.6), (-8.5, 13.55, -8.5))
    y = 10.0
    desk_things(room, -12.4, y, -17.12, SOUTH, ("clipboard", -0.3, 0.2, 12))
    room.put("table_long", (-17.1, y, -13.6), EAST)
    set_table(room, -17.1, y + 0.74, -13.6, EAST, ("bottle", -0.95, 0.0, 0), ("bottle", -0.8, -0.1, 0), ("bottle", -0.68, 0.05, 0), ("carafe", -0.4, -0.05, 0), ("carafe", -0.15, 0.06, 0), ("binders", 0.35, -0.1, 0), ("clipboard", 0.75, 0.05, -14))
    room.put("stool", (-16.35, y, -13.9), 0)
    shelf(room, -14.4, y, -17.28, SOUTH, 2)
    shelf(room, -10.0, y, -17.28, SOUTH, 0)
    room.put("water_cooler", (-17.32, y, -11.4), EAST)
    room.put("waste_bin", (-11.1, y, -17.3), 0)
    room.put("plant_tall", (-17.0, y, -9.2), 60)
    room.put("canister", (-17.35, y, -15.6), EAST)
    room.put("canister", (-17.33, y, -15.2), EAST + 6)
    room.put("cabinet_painted", (-12.4, y, -8.8), NORTH)
    room.group((-12.4, y + 1.0, -8.8), NORTH, ("binders", -0.25, 0, 0, 0), ("cactus", 0.3, 0, 0, 0))
    room.prop("clock_wall", (-11.0, y + 2.1, -17.6), SOUTH, 1.1)
    room.prop("extinguisher", (-13.4, y + 0.7, -8.62), NORTH)
    return room.rooms()


def tower_office():
    """Behind the big panes the shift sits and watches the filters."""
    room = Twice("tower office", (8.5, 14.9, -17.6), (17.6, 18.55, -8.5))
    y = 15.0
    desk_things(room, 11.6, y, -17.12, SOUTH, ("binders", -0.41, 0.05, 0), ("clipboard", 0.25, 0.22, -10))
    desk_things(room, 14.6, y, -17.12, SOUTH, ("cactus", -0.35, -0.25, 0), ("books_pile", 0.72, -0.2, 14))
    room.prop("bookcase", (17.32, y, -13.6), WEST)
    for k, up in enumerate((0.352, 0.862, 1.152, 1.502)):
        for i in range(3):
            if (k + 2 * i) % 5 != 3:
                room.prop("binders" if (k + i) % 3 else "books_row", (17.32, y + up, -14.0 + i * 0.4), WEST + (i - 1) * 4, 0.8 if up < 1 and k == 1 else 0.86)
    room.put("table_wood", (17.2, y, -11.4), WEST)
    set_table(room, 17.2, y + 0.8, -11.4, WEST, ("mug", 0.35, 0.05, 0), ("mug", 0.2, -0.12, 90), ("tea_set", -0.15, 0.0, 6))
    room.put("chair", (16.4, y, -11.2), -78)
    room.put("chair", (17.15, y, -10.3), 12)
    room.put("plant_tall", (17.05, y, -9.15), 200)
    room.put("water_cooler", (13.1, y, -8.75), NORTH)
    room.put("sofa_leather", (11.0, y, -8.98), NORTH)
    room.put("waste_bin", (13.05, y, -17.3), 0)
    room.put("locker", (9.3, y, -17.3), SOUTH)
    room.put("locker", (9.72, y, -17.3), SOUTH)
    room.prop("clock_wall", (13.1, y + 2.0, -17.6), SOUTH, 1.2)
    room.fix("fabrics/coat_olive", (17.58, y + 1.8, -12.6), WEST)
    room.prop("fire_alarm", (16.3, y + 1.5, -8.5), NORTH)
    return room.rooms()


def tower_quarters():
    """The crane crew takes its break here. North-west and south-east."""
    room = Twice("tower quarters", (-17.6, 19.9, -17.6), (-8.5, 23.55, -8.5))
    y = 20.0
    room.put("table_long", (-13.0, y, -16.2), 8)
    set_table(room, -13.0, y + 0.74, -16.2, 8, ("breakfast", 0.7, 0.05, 6), ("mug", 0.25, 0.15, 0), ("mug", -0.35, -0.15, 90), ("bottle", 0.05, -0.1, 0), ("bread_basket", -0.7, 0.05, 20), ("oil_lamp", -0.12, 0.05, 0))
    for x, z, turn in ((-13.7, -17.12, 170), (-12.4, -17.2, 190), (-13.4, -15.24, 12), (-12.2, -15.25, -24)):
        room.put("chair", (x, y, z), turn)
    room.fix("lamp_hanging", (-13.0, y + 2.3, -16.2), 0, 1.6)
    room.light((-13.0, y + 2.3, -16.2), 5, 1.3)
    for z in (-14.5, -14.08, -13.66):
        room.put("locker", (-17.34, y, z), EAST)
    room.fix("fabrics/coat_indigo", (-17.58, y + 1.85, -12.7), EAST)
    room.fix("fabrics/coat_olive", (-17.58, y + 1.85, -12.0), EAST)
    room.fix("fabrics/hat", (-17.25, y + 1.8, -14.08), 30)
    shelf(room, -17.28, y, -10.65, EAST, 1)
    room.put("tool_chest", (-17.35, y, -9.6), EAST)
    room.put("toolbox", (-17.35, y + 0.65, -9.6), EAST + 8)
    room.put("crate_army", (-11.2, y, -8.85), 2)
    room.put("crate_army", (-11.22, y + 0.3, -8.85), -3)
    room.put("oil_can", (-11.4, y + 0.6, -8.85), 30)
    room.put("cable_drum", (-12.6, y, -9.05), 90)
    room.put("waste_bin", (-15.0, y, -17.3), 0)
    room.put("bed_iron", (-17.1, y, -12.25), 0)
    room.put("suitcase", (-16.3, y, -12.9), 70)
    room.put("armchair", (-9.75, y, -17.1), SOUTH + 14)
    room.prop("clock_wall", (-13.0, y + 1.95, -17.6), SOUTH, 1.2)
    return room.rooms()


# ---------- Goods yard ----------

def yard_office():
    room = Furnished("yard office", (12.4, -0.1, -20), (18.6, 3.6, 0.6))
    # Counter of the dispatcher
    desk_things(room, 16.3, 0, 0.12, NORTH, ("binders", -0.41, 0.05, 0), ("clipboard", 0.3, 0.2, 12))
    room.prop("bookcase", (18.32, 0, -7.4), WEST)
    for k, up in enumerate((0.352, 0.862, 1.152, 1.502)):
        for i in range(3):
            if (2 * k + i) % 5 != 2:
                room.prop("binders", (18.32, up, -7.8 + i * 0.4), WEST + (i - 1) * 3, 0.8 if k == 1 else 0.86)
    room.put("locker", (12.68, 0, -3.4), EAST)
    room.put("locker", (12.68, 0, -2.98), EAST)
    room.put("carton_stack", (14.2, 0, -8.55), SOUTH)
    shelf(room, 15.05, 0, -8.55, SOUTH, 2)
    # Second place in the middle, next to it people wait
    desk_things(room, 15.2, 0, -2.5, SOUTH, ("binders", -0.41, 0.05, 0), ("books_pile", 0.75, -0.2, 20))
    room.put("cabinet_painted", (16.75, 0, -2.5), 176)
    room.group((16.75, 1.0, -2.5), 176, ("cactus", 0.3, 0, 0, 0), ("binders", -0.2, 0, 0, 0))
    room.put("table_wood", (18.2, 0, -1.2), WEST)
    set_table(room, 18.2, 0.8, -1.2, WEST, ("tea_set", 0.15, 0, 4), ("mug", -0.35, 0.08, 0))
    room.put("chair", (17.4, 0, -1.1), -85)
    room.put("waste_bin", (15.0, 0, 0.35), 0)
    room.put("plant_tall", (13.0, 0, -2.2), 40)
    room.prop("clock_wall", (15.5, 2.2, 0.6), NORTH, 1.3)
    room.prop("extinguisher", (15.45, 0.75, -8.78), SOUTH)
    # Room for the breaks
    room.put("table_long", (14.0, 0, -15.6), 84)
    set_table(room, 14.0, 0.74, -15.6, 84, ("breakfast", 0.6, 0.05, 0), ("mug", 0.15, 0.12, 0), ("mug", -0.3, -0.14, 60), ("bottle", 0.0, -0.12, 0), ("bread_basket", -0.75, 0, 12))
    for x, z, turn in ((13.05, -15.2, -95), (14.95, -16.1, 80), (14.95, -14.9, 104)):
        room.put("chair", (x, 0, z), turn)
    for z in (-14.2, -14.62, -15.04):
        room.put("locker", (18.34, 0, z), WEST)
    room.put("bench_painted", (18.3, 0, -16.2), WEST)
    room.fix("fabrics/coat_olive", (18.58, 1.8, -16.4), WEST)
    room.fix("fabrics/coat_indigo", (18.58, 1.8, -15.75), WEST)
    room.put("water_cooler", (13.2, 0, -9.45), NORTH)
    # Corner to put the feet up
    room.fix("carpet_wool/floor", (13.7, 0.02, -12.1), 3, 1.0)
    room.put("sofa_leather", (12.86, 0, -12.0), EAST)
    room.put("low_table", (13.85, 0, -12.2), 86)
    room.group((13.85, 0.4, -12.2), EAST, ("tea_set", 0.05, 0, 0, 10))
    room.put("chair", (14.1, 0, -11.05), 10)
    room.put("plant_tall", (12.9, 0, -13.45), 80)
    room.put("stove", (15.2, 0, -19.6), SOUTH)
    room.put("kettle", (15.08, 0.86, -19.68), 200)
    room.put("table_wood", (18.2, 0, -10.0), WEST)
    set_table(room, 18.2, 0.8, -10.0, WEST, ("copper_pot", 0.3, 0, 0), ("mug", -0.05, 0.1, 0), ("mug", -0.2, -0.05, 60), ("bottle", -0.38, 0.05, 0))
    room.put("commode", (14.6, 0, -9.5), NORTH)
    room.group((14.6, 1.03, -9.5), NORTH, ("microwave", -0.15, 0, 0, 3), ("tins", 0.36, 0, 0, 0))
    for z in (-12.6, -5.0, -17.2):
        room.light((15.5, 2.79, z), 8.5, 2.6, "#f2f0e2")
    room.light((15.5, 3.2, -1.6), 6.5, 2.0, "#f2f0e2")
    room.fix("lamp_caged", (15.5, 3.1, -1.6), 90, 0.7)
    return room


def signal_box():
    room = Furnished("signal box", (-6, 2.7, -3), (2, 5.5, 5))
    y = 2.8
    room.put("office_desk_metal", (-0.9, y, 4.32), NORTH)
    set_table(room, -0.9, y + 0.74, 4.32, NORTH, ("desk_lamp", -0.7, -0.1, 160), ("clipboard", -0.2, 0.12, 8), ("binders", 0.3, -0.18, 0), ("mug", 0.62, 0.1, 0), ("clock_bell", 0.75, -0.1, 0))
    room.put("office_chair", (-1.1, y, 3.4), 200)
    room.put("table_small", (-5.4, y, 0.4), EAST)
    room.put("armchair", (-5.35, y, 1.55), EAST + 8)
    room.put("kettle", (-5.4, y + 0.55, 0.4), 60)
    room.put("cabinet_painted", (1.5, y, 2.0), WEST)
    room.group((1.5, y + 1.0, 2.0), WEST, ("tea_set", 0.12, 0, 0, 5), ("cactus", -0.38, 0, 0, 0))
    room.put("chair", (-0.4, y, -2.4), 170)
    room.fix("carpet_wool/floor", (-2.0, y + 0.02, 1.2), 4, 1.05)
    room.put("waste_bin", (-2.15, y, 4.55), 0)
    room.put("lantern_oil", (1.5, y, -2.2), 0)
    room.light((-2.0, 5.02, 2.6), 7, 1.6)
    room.light((-2.0, 5.02, -0.6), 7, 1.6)
    return room


def packing_hall():
    room = Furnished("packing hall", (-38, -0.1, 3.4), (-17, 5.6, 20.6))
    # Bench where parcels are packed
    room.put("table_long", (-33.9, 0, 20.12), NORTH)
    set_table(room, -33.9, 0.74, 20.12, NORTH, ("carton", 0.7, 0.02, 6), ("carton", 0.05, -0.05, -10), ("clipboard", -0.4, 0.1, 14), ("tins", -0.85, -0.08, 0))
    room.put("stool", (-33.6, 0, 19.35), 0)
    shelf(room, -32.0, 0, 20.26, NORTH, 1)
    shelf(room, -31.0, 0, 20.26, NORTH, 2)
    room.put("carton_stack", (-29.9, 0, 20.25), 4)
    room.put("carton_stack", (-29.3, 0, 20.3), -5)
    room.put("waste_bin", (-30.45, 0, 20.35), 0)
    room.put("hand_truck", (-35.3, 0, 18.2), 170)
    for x, z, turn in ((-19.3, 14.6, 4), (-24.6, 14.6, -3), (-33.6, 9.2, 5)):
        room.put("pallet", (x, 0, z), turn)
        room.put("carton_stack", (x - 0.28, 0.15, z), turn)
        room.put("carton_stack", (x + 0.29, 0.15, z + 0.02), turn + 180)
    for x, z in ((-17.68, 18.63), (-17.7, 7.88), (-18.62, 4.1), (-17.68, 11.6)):
        room.put("pallet", (x, 0, z), 90)
        room.put("crate", (x, 0.15, z), 0)
    desk_things(room, -37.45, 0, 6.0, EAST, ("clipboard", -0.35, 0.18, 8))
    room.put("locker", (-37.7, 0, 7.6), EAST)
    room.put("locker", (-37.7, 0, 8.02), EAST)
    room.put("extinguisher_stand", (-37.6, 0, 4.0), EAST)
    room.put("trolley", (-22.4, 0, 9.4), 20)
    room.put("broom", (-37.75, 0, 11.6), EAST)
    for x in (-33.7, -27.3, -20.9):
        for z in (5.6, 10.2, 14.6, 18.9):
            room.light((x, 4.44, z), 8, 2.6, "#f4ecd8")
    return room


def store_hall():
    room = Furnished("store hall", (-38, -0.1, -22), (-15, 5.6, -1.4))
    for x, z, turn, load in ((-27.2, -21.3, 0, "carton_stack"), (-22.7, -21.3, 90, "crate"), (-15.9, -17.6, 90, "crate"), (-20.6, -17.0, 8, "carton_stack"), (-33.0, -9.6, 4, "cement_bag"), (-27.6, -16.6, 85, "crate_army")):
        room.put("pallet", (x, 0, z), turn)
        s, c = math.sin(math.radians(turn)), math.cos(math.radians(turn))
        if load == "crate":
            room.put("crate", (x, 0.15, z), turn)
        elif load == "carton_stack":
            for side in (-0.31, 0.3):
                room.put(load, (x + side * c, 0.15, z - side * s), turn + (2 if side > 0 else 178))
        else:
            for k in range(3):
                for side in (-0.25, 0.25):
                    if load == "cement_bag" and not (k == 2 and side > 0):
                        room.put(load, (x + side * c, 0.15 + k * 0.18, z - side * s), turn)
            if load == "crate_army":
                room.put(load, (x, 0.15, z), turn)
                room.put(load, (x, 0.45, z), turn + 4)
    # The storeman writes down what comes in
    desk_things(room, -29.2, 0, -1.9, NORTH, ("binders", -0.41, 0.05, 0), ("clipboard", 0.3, 0.2, 10))
    shelf(room, -31.2, 0, -1.75, NORTH, 0)
    shelf(room, -30.4 + 0.18, 0, -21.65, SOUTH, 2)
    room.put("cable_drum", (-34.4, 0, -21.3), 90)
    room.put("cable_drum", (-19.3, 0, -21.3), 80)
    room.put("hand_truck", (-18.2, 0, -1.9), NORTH)
    room.put("tool_cart", (-19.6, 0, -2.0), 4)
    room.put("oil_can", (-19.75, 0.82, -2.0), 30)
    room.put("extinguisher_stand", (-27.6, 0, -1.75), NORTH)
    room.put("barrel", (-15.6, 0, -14.6), 0)
    room.put("barrel", (-15.6, 0, -13.9), 0)
    for x in (-31.4, -25.0, -18.6):
        for z in (-19.6, -11.7, -3.8):
            room.light((x, 4.54, z), 8.5, 2.4, "#f4ecd8")
    return room


# ---------- Power plant ----------

def control_building():
    room = Furnished("control building", (-4.7, -0.1, -2.7), (4.7, 4.9, 7.7))
    # Below: the switch room with the corner of the electrician
    set_table(room, 1.7, 0.905, 6.95, NORTH, ("monitor", 0.3, -0.12, 180), ("desk_lamp", -0.7, -0.05, 160), ("mug", 0.72, 0.1, 0), ("clipboard", -0.2, 0.08, 10))
    room.put("office_chair", (1.5, 0, 6.1), 200)
    for x in (-4.48, -4.06):
        room.put("locker", (x, 0, -2.42), SOUTH)
    room.put("bench_painted", (1.2, 0, -2.42), SOUTH)
    room.fix("fabrics/coat_indigo", (0.9, 1.85, -2.68), SOUTH)
    room.fix("fabrics/coat_olive", (1.5, 1.85, -2.68), SOUTH)
    room.fix("fabrics/hat", (-4.06, 1.8, -2.4), 40)
    shelf(room, 4.38, 0, 1.6, WEST, 0)
    shelf(room, 4.38, 0, 2.6, WEST, 2)
    room.put("tool_cart", (4.3, 0, 3.9), WEST)
    room.put("toolbox", (4.3, 0.82, 3.8), 80)
    room.put("water_cooler", (-0.7, 0, 7.45), NORTH)
    room.put("waste_bin", (0.45, 0, 7.45), 0)
    room.put("table_wood", (-2.0, 0, 7.3), NORTH)
    set_table(room, -2.0, 0.8, 7.3, NORTH, ("breakfast", 0.2, 0, 6), ("mug", -0.2, 0.1, 30), ("bottle", -0.42, -0.1, 0))
    room.put("chair", (-2.1, 0, 6.45), 170)
    room.put("extinguisher_stand", (4.4, 0, 0.6), WEST)
    # Above: two sit here and watch
    y = 2.6
    set_table(room, 2.4, y + 0.952, 2.8, NORTH, ("mug", -0.8, 0.15, 0), ("clipboard", 0.72, 0.18, 14))
    room.put("office_chair", (1.9, y, 3.9), 14)
    room.put("office_chair", (3.0, y, 3.85), -30)
    desk_things(room, 0.8, y, 7.08, NORTH, ("binders", -0.41, 0.05, 0), ("cactus", 0.8, -0.2, 0))
    room.prop("bookcase", (4.42, y, 5.6), WEST)
    for k, up in enumerate((0.352, 0.862, 1.152, 1.502)):
        for i in range(3):
            if (k + i) % 4 != 3:
                room.prop("binders", (4.42, y + up, 5.2 + i * 0.4), WEST + (i - 1) * 3, 0.8 if k == 1 else 0.86)
    room.put("plant_tall", (4.1, y, 7.1), 30)
    room.put("sofa_leather", (0.4, y, -2.24), SOUTH)
    room.put("suitcase", (1.75, y, -2.5), SOUTH)
    room.put("table_wood", (-4.3, y, -0.2), EAST)
    set_table(room, -4.3, y + 0.8, -0.2, EAST, ("tea_set", 0.1, 0, 5), ("mug", -0.38, 0.05, 0))
    room.put("chair", (-3.5, y, -0.1), 84)
    room.put("chair", (-4.25, y, 0.95), 5)
    room.prop("clock_wall", (-2.7, y + 1.65, -2.7), SOUTH, 1.3)
    room.put("waste_bin", (-0.5, y, 7.4), 0)
    for x, up, z in ((2.2, 1.95, -0.6), (2.4, 1.95, 4.2), (-2, 1.95, 0.4), (3.4, 4.5, -0.6), (-1.8, 4.5, 0.4), (-1.8, 4.5, 5)):
        room.light((x, up, z), 7.5, 2.1, "#f3f1e4")
    return room


def turbine_hall():
    room = Furnished("turbine hall", (-29.7, -0.1, 2.3), (-14.3, 6.1, 15.7))
    # Everything for the inspection of the turbine lies ready
    room.put("table_long", (-17.2, 0, 15.24), NORTH)
    set_table(room, -17.2, 0.74, 15.24, NORTH, ("vice", 0.9, 0.04, 0), ("toolbox", 0.3, -0.06, 8), ("oil_can", -0.1, 0.06, 20), ("tins", -0.5, -0.06, 0), ("clipboard", -0.9, 0.05, 12))
    room.fix("lamp_caged", (-17.2, 1.95, 15.52), NORTH, 0.8)
    room.light((-17.2, 2.0, 15.0), 5, 1.5)
    # The lamps of the hall hang above the ends of the turbines, so these need light from the side
    room.fix("lamp_caged", (-14.33, 2.6, 7.1), WEST, 0.8)
    room.light((-14.85, 2.65, 7.1), 6, 2.0)
    room.fix("lamp_caged", (-29.67, 2.9, 12.0), EAST, 0.8)
    room.light((-29.15, 2.95, 12.0), 6.5, 2.0)
    room.put("stool", (-17.0, 0, 14.4), 0)
    shelf(room, -19.2, 0, 15.36, NORTH, 0)
    shelf(room, -20.2, 0, 15.36, NORTH, 1)
    room.put("tool_chest", (-15.4, 0, 15.45), NORTH)
    room.put("tool_cart", (-19.2, 0, 9.4), 78)
    room.put("toolbox", (-19.2, 0.82, 9.35), 60)
    room.put("ladder", (-22.4, 0, 15.4), NORTH)
    for x in (-23.6, -24.02, -24.44):
        room.put("locker", (x, 0, 15.42), NORTH)
    room.put("cable_drum", (-26.4, 0, 15.2), 90)
    room.put("barrel", (-14.7, 0, 6.2), 0)
    room.put("barrel", (-14.72, 0, 6.86), 0)
    room.put("canister", (-14.6, 0, 7.6), WEST)
    room.put("canister", (-14.6, 0, 8.0), WEST + 7)
    room.put("extinguisher_stand", (-14.55, 0, 5.2), WEST)
    room.put("pallet", (-18.6, 0, 3.0), 2)
    room.put("crate_army", (-18.6, 0.15, 3.0), 0)
    room.put("crate_army", (-18.62, 0.45, 3.0), 4)
    room.put("gas_bottle", (-21.0, 0, 2.6), 0)
    room.put("gas_bottle", (-21.42, 0, 2.62), 60)
    room.put("generator", (-14.75, 0, 9.5), WEST)
    room.put("broom", (-14.55, 0, 11.4), WEST)
    # Place of the machinist on the gallery
    y = 2.8
    desk_things(room, -28.0, y, 2.8, SOUTH, ("clipboard", 0.3, 0.2, 10), ("binders", -0.41, 0.05, 0))
    room.put("locker", (-29.42, y, 4.6), EAST)
    room.put("locker", (-29.42, y, 5.02), EAST)
    room.put("chair", (-29.35, y, 6.2), EAST)
    room.put("waste_bin", (-29.5, y, 3.4), 0)
    for x in (-25, -17.6):
        for z in (4.6, 9.4, 14.2):
            room.light((x, 4.6, z), 9.5, 2.9, "#f3f1e4")
    return room


def boiler_house():
    room = Furnished("boiler house", (14.3, -0.1, 3.3), (29.7, 6.1, 15.7))
    room.put("table_long", (17.0, 0, 15.24), NORTH)
    set_table(room, 17.0, 0.74, 15.24, NORTH, ("toolbox", 0.75, 0, 5), ("oil_can", 0.3, 0.05, 30), ("mug", -0.1, 0.1, 0), ("lantern_oil", -0.45, -0.06, 0), ("clipboard", -0.85, 0.04, 10))
    room.fix("lamp_caged", (17.0, 1.95, 15.52), NORTH, 0.8)
    room.light((17.0, 2.0, 15.0), 5, 1.5)
    room.put("chair", (17.2, 0, 14.4), 186)
    shelf(room, 19.1, 0, 15.36, NORTH, 2)
    shelf(room, 20.1, 0, 15.36, NORTH, 0)
    room.put("tool_chest", (15.1, 0, 15.45), NORTH)
    room.put("spade", (21.2, 0, 15.5), NORTH)
    room.put("broom", (21.8, 0, 15.5), NORTH)
    for x, turn in ((22.7, 0), (23.1, 6), (23.5, -4)):
        room.put("canister", (x, 0, 15.45), turn)
    room.put("hand_truck", (24.6, 0, 15.25), NORTH)
    for z in (6.6, 7.02):
        room.put("locker", (14.58, 0, z), EAST)
    room.put("bench_painted", (14.62, 0, 8.3), EAST)
    room.fix("fabrics/coat_olive", (14.32, 1.85, 8.3), EAST)
    room.put("gas_bottle", (14.6, 0, 10.0), 0)
    room.put("gas_bottle", (14.62, 0, 10.42), 40)
    room.put("barrel", (14.75, 0, 11.6), 0)
    room.put("barrel", (14.75, 0, 12.3), 0)
    room.put("extinguisher_stand", (29.45, 0, 9.4), WEST)
    room.put("pallet", (18.7, 0, 3.8), 0)
    for k in range(3):
        for side in (-0.25, 0.25):
            if not (k == 2 and side > 0):
                room.put("cement_bag", (18.7 + side, 0.15 + k * 0.18, 3.8), 3 if k % 2 else -2)
    room.put("crate_plastic", (20.3, 0, 3.6), 5)
    room.put("cable_drum", (26.3, 0, 3.8), 90)
    room.put("bucket", (26.9, 0, 11.3), 0)
    for x, up, z, reach in ((17.4, 5, 5, 10), (17.4, 5, 11, 10), (27.6, 5, 6, 10), (27.6, 5, 11.5, 10), (22.6, 5, 4.6, 9), (22.6, 5, 14, 9)):
        room.light((x, up, z), reach, 2.6, "#f6e8cc")
    return room


# ---------- Open-air pool ----------

def changing_rooms():
    room = Furnished("changing rooms", (-23.4, -0.1, -9.8), (-14.8, 2.7, 7.8))
    seat = 0.6
    for x, z in ((-23.05, 6.4), (-15.15, -9.2)):
        room.put("stool", (x, 0, z), 0)
    room.put("towels", (-23.05, seat, 6.4), EAST)
    room.put("bottle", (-15.15, seat, -9.2), 0)
    room.put("waste_bin", (-15.1, 0, 7.5), 0)
    room.put("swim_ring", (-22.95, 0, 5.4), 0)
    room.put("bucket", (-15.05, 0, 4.7), 0)
    room.put("basket_lid", (-20.8, 0, 7.5), 8)
    room.put("plant", (-18.0, 0, 7.4), 0)
    room.put("extinguisher_stand", (-18.0, 0, -9.5), SOUTH)
    room.put("low_table", (-21.4, 0, 1.2), 90)
    room.put("towels", (-21.4, 0.4, 1.2), 80)
    room.prop("clock_wall", (-19.4, 2.2, -9.8), SOUTH, 1.2)
    # Forgotten in the wash place
    room.put("bottle", (-15.2, 0.86, 3.95), 0)
    room.fix("fabrics/hat", (-23.15, 1.56, -7.0), 20)
    room.fix("kitchen/towel", (-17.185, 0.865, 2.5), 90, 0.9)
    return room


def pump_house():
    room = Furnished("pump house", (15.3, -0.1, -18.7), (23.7, 3.2, -8.3))
    room.put("table_wood", (15.72, 0, -13.5), EAST)
    set_table(room, 15.72, 0.8, -13.5, EAST, ("toolbox", 0.25, 0, 6), ("oil_can", -0.1, 0.06, 0), ("clipboard", -0.38, 0, 12))
    room.put("stool", (16.5, 0, -13.7), 0)
    shelf(room, 19.4, 0, -8.64, NORTH, 0)
    # Chlorine for the pool
    for x, z, turn in ((20.1, -18.4, 0), (20.5, -18.42, 6), (20.92, -18.4, -4), (21.35, -18.42, 0)):
        room.put("canister", (x, 0, z), turn + 180)
    room.put("barrel", (22.6, 0, -18.25), 0)
    room.put("barrel", (23.3, 0, -18.25), 0)
    room.put("tool_chest", (15.9, 0, -8.52), NORTH)
    room.put("ladder", (17.0, 0, -8.58), NORTH)
    room.put("locker", (15.6, 0, -18.2), EAST)
    room.put("locker", (15.6, 0, -17.78), EAST)
    room.put("extinguisher_stand", (15.55, 0, -14.75), EAST)
    room.light((18.06, 2.77, -9.4), 7.5, 1.7)
    room.light((18.06, 2.77, -17.6), 7.5, 1.7)
    return room


def kiosk():
    room = Furnished("kiosk", (11.2, -0.1, 10.2), (17.8, 2.7, 14.8))
    top = 0.96
    for kind, x, z, turn in (("bottle", 12.4, 10.44, 0), ("bottle", 12.52, 10.54, 0), ("bread_basket", 13.2, 10.48, 14), ("mug", 13.7, 10.44, 0), ("mug", 13.86, 10.54, 60)):
        room.prop(kind, (x, top, z), turn)
    room.put("crate_fruit", (15.0, 0, 14.5), 4)
    room.put("crate_fruit", (15.02, 0.27, 14.5), -5)
    room.put("crate_plastic", (13.6, 0, 11.2), 90)
    room.put("crate_plastic", (13.6, 0.25, 11.2), 84)
    room.put("waste_bin", (17.55, 0, 14.5), 0)
    room.put("stool_bar", (12.5, 0, 11.6), 0)
    room.prop("clock_wall", (17.8, 2.2 - 0.15, 10.9), WEST, 1.0)
    return room


# ---------- Ski resort ----------

def hotel_hall():
    room = Furnished("hotel hall", (-25.8, 1.9, -11.8), (-6.2, 9, 9.8))
    y, up = 2.0, 4.8
    # Around the fire: people have sat here with tea and wine
    room.fix("carpet_red/floor", (-22.9, y + 0.02, -3.9), 4, 1.3)
    room.fix("carpet_wool/floor", (-18.3, y + 0.02, -5.6), 86, 1.25)
    room.put("low_table", (-23.0, y, -3.8), 90)
    set_table(room, -23.0, y + 0.4, -3.8, EAST, ("tea_set", 0.05, 0.02, 8), ("mug", -0.33, 0.1, 40))
    room.put("chair_gothic", (-24.4, y, -3.4), EAST - 8)
    room.put("chair_gothic", (-24.05, y, -4.75), EAST + 14)
    room.put("armchair", (-22.9, y, -5.75), SOUTH + 8)
    room.put("low_table", (-18.4, y, -5.6), 90)
    set_table(room, -18.4, y + 0.4, -5.6, EAST, ("wine_red", 0.1, 0.05, 0), ("goblet", -0.15, 0.08, 0), ("goblet", 0.3, -0.12, 70))
    room.put("sofa_leather", (-17.0, y, -5.6), WEST + 2)
    room.put("armchair", (-18.6, y, -7.1), SOUTH - 12)
    # Two more places to sit, one on each side of the open middle
    room.fix("carpet_teal/floor", (-12.1, y + 0.02, 0.6), 88, 1.1)
    room.put("sofa_old", (-13.1, y, 0.6), EAST + 1)
    room.put("low_table", (-11.9, y, 0.6), 92)
    set_table(room, -11.9, y + 0.4, 0.6, EAST, ("books_pile", -0.3, 0, 14), ("tea_set", 0.18, 0.02, 0))
    room.put("plant_tall", (-13.1, y, -1.2), 0)
    room.fix("carpet_blue/floor", (-21.7, y + 0.02, 1.7), 86, 1.0)
    room.put("sofa_old", (-20.4, y, 1.6), WEST - 1)
    room.put("low_table", (-21.7, y, 1.6), 90)
    set_table(room, -21.7, y + 0.4, 1.6, EAST, ("mug", 0.2, 0.05, 40), ("books_pile", -0.2, 0, 80))
    room.put("armchair", (-23.0, y, 2.2), EAST - 14)
    # Wood for the night
    room.put("basket", (-19.3, y, -4.6), 0)
    room.put("pail_wood", (-19.4, y, -3.1), 30)
    # Corner with books at the west wall
    room.put("bookcase", (-25.3, y, 3.3), EAST)
    room.put("commode", (-25.33, y, -7.4), EAST)
    set_table(room, -25.33, y + 1.03, -7.4, EAST, ("clock_bell", 0, -0.02, 0), ("candle_brass", 0.33, 0, 0), ("vase_blue", -0.33, 0, 20))
    room.prop("painting", (-25.6, y + 1.55, 1.9), EAST, 1.5)
    room.prop("painting", (-25.6, y + 1.7, -8.5), EAST, 1.7)
    room.put("plant_tall", (-25.1, y, -8.9), 0)
    # Reception: keys, papers and a bell, luggage in front of it
    room.put("office_chair", (-14.6, y, 6.4), 170)
    set_table(room, -13.9, y + 1.1, 4.9, NORTH, ("monitor", 0.7, 0.05, 180), ("clipboard", 0.05, -0.08, 10), ("books_pile", -0.5, 0.05, 6), ("vase_white", -1.05, 0.08, 0), ("mug", 0.3, 0.2, 60))
    room.fix("church/flowers", (-12.95 + 0.1, y + 1.31, 4.98), 20, 0.9)
    room.put("cabinet_painted", (-14.6, y, 9.3), NORTH)
    set_table(room, -14.6, y + 1.005, 9.3, NORTH, ("books_row", -0.3, 0, 0), ("books_row", -0.05, 0, 0), ("lantern_wood", 0.33, 0, 0))
    room.prop("clock_wall", (-14.6, y + 2.2, 9.6), NORTH, 1.6)
    room.put("chest_wood", (-16.5, y, 5.0), 82)
    room.put("chest_wood", (-16.5, y + 0.349, 5.0), 88)
    room.put("carton", (-16.55, y, 5.85), 12)
    room.put("suitcase", (-14.75, y, 3.95), 8)
    room.put("suitcase", (-13.7, y, 3.8), -24)
    room.put("suitcase", (-16.6, y, 4.05), 80)
    room.put("chalkboard", (-19.0, y, 5.2), 160)
    # Breakfast tables in the south west
    for x, z, turn in ((-24.0, 6.6, 0), (-20.3, 7.6, 90), (-23.2, 8.7, 0)):
        room.put("table_wood", (x, y, z), turn)
    set_table(room, -24.0, y + 0.8, 6.6, NORTH, ("breakfast", 0.22, 0.12, 6), ("mug", -0.12, 0.15, 30), ("milk_jug", -0.32, -0.1, 20))
    set_table(room, -20.3, y + 0.8, 7.6, EAST, ("bread_basket", 0.0, 0, 12), ("carafe", 0.35, 0.02, 0), ("mug", -0.3, 0.12, 80))
    set_table(room, -23.2, y + 0.8, 8.7, NORTH, ("candle_wood", 0, 0, 0), ("goblet", 0.28, 0.1, 0), ("goblet", -0.25, -0.05, 0))
    room.put("chair_painted", (-24.0, y, 5.75), 178)
    room.put("chair_painted", (-24.98, y, 6.65), EAST + 5)
    room.put("chair_painted", (-19.45, y, 7.5), WEST - 6)
    room.put("chair_painted", (-21.15, y, 7.7), EAST + 12)
    room.put("chair_painted", (-22.2, y, 8.75), WEST + 8)
    # East side below the gallery: coats and boots, water
    room.put("bench_painted", (-6.72, y, 6.4), WEST)
    room.fix("fabrics/coat_indigo", (-6.42, y + 1.8, 6.15), WEST)
    room.fix("fabrics/coat_olive", (-6.42, y + 1.8, 6.75), WEST, 0.95)
    room.put("sign_stand", (-15.3, y, 8.0), 20)
    room.put("commode", (-10.8, y, -11.25), SOUTH)
    set_table(room, -10.8, y + 1.03, -11.25, SOUTH, ("candelabrum", 0.1, 0, 0), ("copper_jug", -0.32, 0, 40))
    room.prop("painting", (-9.2, y + 1.6, -11.6), SOUTH, 1.5)
    room.put("wine_barrel", (-6.9, y, -10.9), 0)
    room.put("plant", (-16.9, y, -11.2), 0)
    room.put("extinguisher_stand", (-6.6, y, -4.4), WEST)
    # Gallery
    for z, turn in ((-7.0, 90),):
        room.put("table_small", (-7.0, up, z), turn)
        set_table(room, -7.0, up + 0.55, z, WEST, ("books_pile", 0.08, 0, 20), ("mug", -0.2, 0.05, 0))
    room.put("bookcase", (-15.6, up, -11.3), SOUTH)
    room.put("armchair", (-14.2, up, -11.0), 172)
    room.put("sofa_leather", (-9.4, up, -11.1), SOUTH)
    room.put("bookcase", (-11.5, up, -11.3), SOUTH)
    room.put("plant_tall", (-6.95, up, -11.1), 0)
    room.fix("carpet_blue/floor", (-14.2, up + 0.02, -9.7), 90, 1.0)
    room.prop("painting", (-6.4, up + 1.55, -4.6), WEST, 1.6)
    room.fix("carpet_teal/wall", (-6.4, up + 0.5, -0.4), WEST)
    # Iron chandeliers in the hall, lanterns below the gallery and at the walls
    for x, z, turn in ((-15.4, -4.6, 20), (-15.4, 2.4, 50), (-22.6, 4.6, 5)):
        room.fix("chandelier_iron", (x, 6.8, z), turn, 1.75)
        room.light((x, 6.5, z), 12, 3.4)
    for x, z in ((-14.6, -9.9), (-8.0, -6.6)):
        room.fix("lamp_hanging", (x, 3.42, z), 0, 0.85)
        room.light((x, 3.3, z), 6, 1.6)
    for x, z, h, way in ((-25.6, -9.4, 1.75, EAST), (-25.6, 4.6, 1.75, EAST), (-19.2, 9.6, 1.75, NORTH), (-6.4, 4.4, 1.75, WEST), (-12.0, -11.6, 4.4, SOUTH), (-6.4, -8.0, 4.4, WEST)):
        room.fix("lamp_wall", (x, y + h, z), way)
    room.light((-9.0, 6.6, -9.8), 7, 1.7)
    room.light((-25.0, 4.0, -9.6), 5, 1.2)
    # The fire itself
    room.light((-22.3, 2.9, -3.8), 5.5, 2.4, "#ff9a4a")
    room.light((-19.1, 2.9, -3.8), 5.5, 2.4, "#ff9a4a")
    return room


def cable_station():
    room = Furnished("cable car station", (-1.8, 1.9, -7.8), (7.8, 6.8, 5.8))
    y = 2.0
    desk_things(room, 0.5, y, -7.1, SOUTH, ("clipboard", -0.35, 0.18, 10))
    room.put("locker", (-1.32, y, -6.9), EAST)
    room.put("locker", (-1.32, y, -6.48), EAST)
    room.put("tool_chest", (7.38, y, -6.6), WEST)
    room.put("toolbox", (7.38, y + 0.652, -6.6), WEST + 8)
    shelf(room, 7.28, y, -5.2, WEST, 0)
    room.put("cable_drum", (6.9, y, -3.6), 0)
    room.put("oil_can", (7.3, y, -2.7), 30)
    room.put("spade", (7.4, y, 0.4), WEST)
    room.put("broom", (7.4, y, 0.9), WEST)
    room.put("bench_painted", (4.9, y, 5.25), NORTH)
    room.put("waste_bin", (5.8, y, 5.35), 0)
    room.put("sign_stand", (-1.1, y, 4.9), EAST + 20)
    room.put("extinguisher_stand", (-1.38, y, 2.0), EAST)
    room.prop("clock_wall", (3.0, y + 3.0, 5.6), NORTH, 1.9)
    room.put("crate_plastic", (6.9, y, 5.2), 6)
    room.put("crate_plastic", (6.92, y + 0.254, 5.2), -4)
    for x, z in ((0.2, -5.2), (0.2, 3.4), (6.2, -5.2), (6.2, 3.4)):
        room.fix("lamp_caged", (x, 6.0, z), 90)
        room.light((x, 5.7, z), 8.5, 2.3, "#f2efe2")
    return room


def ski_changing_rooms():
    room = Furnished("changing rooms", (13.3, 1.9, -22.1), (27.1, 8.6, -9.3))
    y = 2.0
    for z in (-20.6, -16.4):
        room.put("bench_painted", (26.68, y, z), WEST)
    room.put("towels", (26.65, y, -19.6), WEST)
    room.put("towels", (24.8, y, -21.5), 170)
    room.put("bench_painted", (20.4, y, -21.6), SOUTH)
    room.put("basket_lid", (21.6, y, -21.55), 176)
    room.put("stool", (22.2, y, -13.35), 0)
    room.put("towels", (22.2, y + 0.6, -13.35), 100)
    room.put("waste_bin", (26.7, y, -10.0), 0)
    room.put("plant_tall", (26.4, y, -11.2), 0)
    room.put("bench_painted", (14.2, y, -9.75), NORTH)
    room.put("bucket", (18.2, y, -21.4), 0)
    room.put("broom", (17.9, y, -20.7), WEST)
    room.put("bottle", (21.2, y + 1.8, -14.2), 0)
    room.fix("fabrics/hat", (22.6, y + 1.8, -14.2), 30)
    room.fix("fabrics/coat_olive", (26.98, y + 1.8, -13.4), WEST)
    room.fix("fabrics/coat_indigo", (26.98, y + 1.8, -14.1), WEST)
    room.prop("clock_wall", (26.0, y + 2.5, -9.4), NORTH, 1.6)
    room.put("extinguisher_stand", (13.7, y, -13.2), EAST)
    for x, z in ((15.9, -12.0), (15.9, -17.6), (21.4, -11.6), (21.4, -16.4), (22.8, -20.4), (25.6, -16.4)):
        room.fix("lamp_hanging", (x, 6.44, z), 0)
        room.light((x, 6.3, z), 8, 2.0, "#f7ead0")
    return room


def outdoor_bath():
    room = Furnished("outdoor bath", (12.3, 1.9, -9.0), (34.1, 6, 9.7))
    y = 2.0
    for z, turn in ((-5.9, WEST - 6), (6.6 - 11.0, WEST + 5)):
        room.put("lounger", (32.9, y, z), turn)
    room.put("wood_stool", (32.2, y, -7.6), 10)
    room.put("mug", (32.2, y + 0.43, -7.6), 0)
    for x in (27.2, 28.2):
        room.put("lounger", (x, y, 8.5), NORTH)
    room.put("towels", (29.1, y, 9.2), NORTH)
    room.put("towels", (19.2, y + 1.1, -6.2), 12)
    room.put("bottle", (20.5, y + 1.1, -6.1), 0)
    room.put("mug", (20.7, y + 1.1, -6.3), 0)
    room.put("basket", (13.0, y, -8.4), 0)
    room.put("plant_tall", (12.9, y, 9.0), 0)
    room.put("plant_tall", (33.4, y, 9.0), 0)
    room.put("bench_painted", (19.4, y, 9.2), NORTH)
    room.put("trash_bin", (16.4, y, 9.1), NORTH)
    room.put("towels", (30.6, y + 1.1, -6.7), 80)
    room.prop("clock_wall", (16.6, y + 2.9, -9.0), SOUTH, 1.9)
    return room


def hangar_cabin():
    """The aircraft from inside: whoever builds it has left tools, cables and cartons."""
    room = Furnished("cabin", (-14.9, 2.75, -1.95), (14.9, 5.35, 1.95))
    y = 2.8
    room.put("cable_drum", (-14.4, y, 1.2), 90)
    room.put("carton", (-14.5, y, 0.35), 12)
    room.put("carton_stack", (-14.4, y, -1.3), 90)
    room.put("toolbox", (-11.2, y, 1.6), NORTH)
    room.put("tool_cart", (-9.9, y, 1.45), NORTH)
    room.put("canister", (-10.7, y, 1.6), 20)
    room.put("bucket", (-8.6, y, 1.55), 0)
    room.put("carton_stack", (-6.0, y, 1.4), NORTH)
    room.put("carton", (-5.45, y, 1.0), 8)
    room.put("cable_drum", (-3.0, y, -1.35), 0)
    room.put("toolbox", (-3.0, y, 1.6), NORTH)
    room.put("tins", (-2.3, y, 1.6), NORTH)
    room.put("crate_army", (0.2, y, 1.5), NORTH)
    room.put("crate_army", (0.25, y + 0.3, 1.5), NORTH + 6)
    room.put("ladder", (-1.4, y, 1.4), NORTH)
    room.put("carton", (1.3, y, -1.5), 14)
    room.put("carton", (1.9, y, -1.55), -8)
    room.put("bucket", (3.2, y, -1.6), 0)
    # Kitchen: what is there already stands on top of it
    room.put("carton", (9.25, y + 1.1, 1.45), 6)
    room.put("carafe", (9.3, y + 1.1, 0.95), 30)
    for i, z in enumerate((0.5, 0.62, 0.74)):
        room.put("mug", (9.2 + 0.05 * (i % 2), y + 1.1, z), 40 * i)
    room.put("toolbox", (10.3, y, -1.6), SOUTH)
    room.put("oil_can", (13.3, y, -1.6), 40)
    room.put("canister", (13.7, y, -1.55), 10)
    room.put("cable_drum", (14.3, y, 0.6), 90)
    room.put("carton", (14.3, y, -1.3), -12)
    room.put("broom", (14.6, y, -0.6), WEST)
    room.put("extinguisher", (14.6, y, 1.35), WEST)
    for x in (-12.6, -7.0, -1.2, 4.9, 7.6, 10.6, 13.4):
        if not 3.5 < x < 9:
            room.fix("lamp_caged", (x, 5.66, 0), 90, 0.8)
        room.light((x, 5.0, 0), 6, 1.7, "#f4f1e6")
    return room


def hangar_workshop():
    """Engines are taken apart here."""
    room = Furnished("engine workshop", (-5.95, -0.05, 9.85), (14.55, 4.6, 21.95))
    y = 0.0
    for z in (10.5, 10.9):
        room.put("gas_bottle", (-5.7, y, z), 0)
    room.put("tool_chest", (-0.9, y, 10.05), SOUTH)
    room.put("toolbox", (-0.9, y + 0.652, 10.05), SOUTH + 8)
    room.put("tool_cart", (-0.1, y, 16.0), EAST)
    room.put("hand_truck", (-5.5, y, 20.9), EAST)
    room.put("crate_army", (-3.9, y, 21.5), NORTH)
    room.put("crate_army", (-3.9, y + 0.3, 21.5), NORTH + 5)
    room.put("crate_army", (-3.0, y, 21.5), NORTH - 3)
    shelf(room, -1.6, y, 21.6, NORTH, 0)
    shelf(room, -0.6, y, 21.6, NORTH, 1)
    room.put("stool_bar", (3.0, y, 19.05), 0)
    room.put("waste_bin", (5.4, y, 20.0), 0)
    room.put("cable_drum", (6.6, y, 21.3), 0)
    room.put("generator", (8.0, y, 21.5), NORTH)
    room.put("canister", (8.8, y, 21.6), 12)
    room.put("canister", (9.2, y, 21.55), -8)
    room.put("extinguisher_stand", (14.3, y, 13.2), WEST)
    room.put("barrel", (14.2, y, 17.1), 0)
    room.put("ladder", (10.6, y, 10.2), SOUTH)
    room.put("oil_can", (11.5, y, 10.05), 30)
    desk_things(room, 10.6, y, 21.4, NORTH, ("clipboard", -0.35, 0.18, 10))
    room.prop("clock_wall", (0.6, 3.0, 9.85), SOUTH, 1.8)
    for x, z in ((-3.4, 12.4), (-2.2, 19.0), (3.4, 12.2), (3.4, 18.6), (9.6, 12.2), (9.6, 18.6)):
        room.fix("lamp_hanging", (x, 4.3, z), 0, 1.0)
        room.light((x, 4.0, z), 8, 2.1, "#fbeed2")
    return room


def hangar_paint_shop():
    room = Furnished("paint shop", (-19.9, -0.05, 8.45), (-10.45, 4.4, 21.95))
    y = 0.0
    room.put("ladder", (-10.8, y, 12.6), WEST)
    room.put("barrel", (-18.9, y, 21.4), 0)
    room.put("barrel", (-18.2, y, 21.5), 40)
    room.put("bucket", (-14.4, y, 13.0), 0)
    room.put("bucket", (-13.9, y, 13.2), 0)
    room.put("canister", (-12.6, y, 11.2), 20)
    for i, x in enumerate((-13.6, -12.7, -11.8)):
        shelf(room, x, y, 21.6, NORTH, i % 2)
    room.put("waste_bin", (-11.0, y, 16.2), 0)
    room.put("locker", (-13.4, y, 8.72), SOUTH)
    room.put("locker", (-12.95, y, 8.72), SOUTH)
    room.put("locker", (-12.5, y, 8.72), SOUTH)
    room.put("extinguisher_stand", (-10.75, y, 11.9), WEST)
    for x in (-18.6, -15.4, -12.4):
        for z in (10, 14):
            room.light((x, 4.1, z), 7, 1.7, "#f3f6fa")
    room.light((-15, 4.0, 19), 8, 1.6, "#f3f6fa")
    return room


def hangar_hall():
    """Between the aircraft and the walls: what is needed for the work stands on both sides of the marked ways."""
    room = Furnished("hall", (-20.5, -0.05, -15.9), (20.5, 4.75, 9.3))
    y = 0.0
    for i, x in enumerate((-13.4, -12.4)):
        shelf(room, x, y, -15.7, SOUTH, i % 2)
    room.put("tool_chest", (-6.6, y, -15.6), SOUTH)
    room.put("toolbox", (-6.6, y + 0.652, -15.6), SOUTH + 8)
    room.put("tool_cart", (-5.2, y, -15.4), SOUTH)
    room.put("gas_bottle", (13.2, y, -15.0), 0)
    room.put("gas_bottle", (13.2, y, -14.6), 40)
    room.put("cable_drum", (3.2, y, -15.3), 0)
    room.put("carton_stack", (4.6, y, -15.5), SOUTH)
    room.put("hand_truck", (5.6, y, -15.5), SOUTH)
    room.put("generator", (12.0, y, -15.4), SOUTH)
    room.put("canister", (12.9, y, -15.6), 15)
    room.put("waste_bin", (-20.2, y, -10.8), EAST)
    room.put("bench_painted", (-20.2, y, 4.4), EAST)
    room.put("water_cooler", (-20.3, y, 3.0), EAST)
    room.put("locker", (-20.3, y, -12.4), EAST)
    room.put("locker", (-20.3, y, -11.95), EAST)
    room.put("locker", (-20.3, y, -11.5), EAST)
    room.put("barrel", (20.1, y, -13.4), 0)
    room.put("barrel", (20.1, y, -12.7), 30)
    room.put("pallet", (19.8, y, -5.4), 90)
    room.put("carton_stack", (19.8, y + 0.15, -5.4), WEST)
    room.put("extinguisher_stand", (20.2, y, 0.2), WEST)
    return room


def hangar_store():
    room = Furnished("store of parts", (-13.9, -0.05, -21.95), (13.55, 4.75, -16.45))
    y = 0.0
    for i, x in enumerate((-9.6, -8.6, -7.6)):
        shelf(room, x, y, -21.6, SOUTH, i % 2)
    room.put("trolley", (-3.4, y, -20.4), 84)
    room.put("carton_stack", (0.6, y, -21.5), SOUTH)
    room.put("carton", (1.4, y, -21.6), SOUTH + 9)
    room.put("hand_truck", (-0.2, y, -21.4), SOUTH)
    desk_things(room, 10.4, y, -21.4, SOUTH, ("binders", -0.45, -0.1, 0))
    room.put("locker", (13.2, y, -20.6), WEST)
    room.put("locker", (13.2, y, -20.15), WEST)
    room.put("crate_small", (11.9, y, -16.9), NORTH)
    room.put("crate_small", (-12.9, y, -16.9), NORTH + 6)
    room.put("pallet", (4.6, y, -17.2), 4)
    room.put("carton", (4.4, y + 0.15, -17.2), 14)
    # Goods that came in and wait on their pallets, next to the wall
    for x, turn in ((-7.0, 3), (-5.6, -4), (2.6, 90), (6.4, 2)):
        room.put("pallet", (x, y, -17.15), turn)
        room.put("carton_stack", (x - 0.15, y + 0.15, -17.15), turn + 90)
    room.put("trolley", (4.6, y, -20.9), 80)
    room.put("crate_army", (12.4, y, -21.4), SOUTH)
    room.put("crate_army", (12.4, y + 0.3, -21.4), SOUTH + 4)
    room.put("tires", (8.4, y, -21.3), 0)
    room.put("cable_drum", (-13.2, y, -18.6), 90)
    for x in (-10.6, -3.6, 3.6, 10.6):
        for z in (-17.6, -20.7):
            room.fix("lamp_caged", (x, 4.72, z), 90, 0.8)
        room.light((x, 4.2, -18.8), 8, 2.2, "#f2efe2")
    return room


ROOMS = {
    "fischerdorf": fischerdorf(),
    "karawanserei": [weaving_mill(), storehouse(), teahouse(), pottery(), stable()],
    "wadi": [dyer(), cellar()],
    "borgo": [wine_cellar(), parlour()],
    "pegelturm": tower_workshop() + tower_laboratory() + tower_office() + tower_quarters(),
    "freight_yard": [yard_office(), signal_box(), packing_hall(), store_hall()],
    "power_plant": [control_building(), turbine_hall(), boiler_house()],
    "skigebiet": [hotel_hall(), cable_station(), ski_changing_rooms(), outdoor_bath()],
    "flugzeughalle": [hangar_cabin(), hangar_workshop(), hangar_paint_shop(), hangar_store(), hangar_hall()],
    "freibad": [changing_rooms(), pump_house(), kiosk()],
}

import uboot_rooms  # noqa: E402  (uses what stands above)

ROOMS["uboot"] = uboot_rooms.submarine()
