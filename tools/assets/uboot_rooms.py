"""What lies and stands in the rooms of the submarine, see furnish.py and room_furniture.py. The machines belong to uboot.py."""
from room_furniture import EAST, NORTH, SOUTH, WEST, Furnished, set_table, shelf

LOW, MAIN, UPPER, TOWER = 0.0, 3.2, 6.4, 9.6


def torpedo_room():
    room = Furnished("torpedo room", (-45, -0.1, -8), (-35.2, 6.4, 8))
    y = LOW
    for z in (-7.3, -6.86, -6.42):
        room.put("locker", (-44.7, y, z), EAST)
    room.put("tool_chest", (-44.7, y, 5.2), EAST)
    room.put("toolbox", (-44.7, y + 0.652, 5.2), EAST + 8)
    room.put("tool_cart", (-43.8, y, 7.55), NORTH)
    for x, turn in ((-41.6, 3), (-40.6, -4)):
        room.put("crate_army", (x, y, 7.6), turn)
    room.put("crate_army", (-41.62, y + 0.3, 7.6), -2)
    room.put("extinguisher_stand", (-35.6, y, 6.6), WEST)
    for x, turn in ((-42.8, 0), (-42.1, 40)):
        room.put("barrel", (x, y, -7.55), turn)
    room.put("gas_bottle", (-41.3, y, -7.7), 0)
    room.put("gas_bottle", (-40.9, y, -7.7), 60)
    room.put("hand_truck", (-39.6, y, -7.5), SOUTH)
    room.put("crate_plastic", (-38.3, y, -7.65), 5)
    room.put("crate_plastic", (-38.3, y + 0.254, -7.65), -6)
    room.put("bucket", (-37.4, y, -7.7), 0)
    room.put("broom", (-40.2, y, -7.75), SOUTH)
    room.put("oil_can", (-44.6, y, 6.2), 40)
    return room


def fore():
    room = Furnished("foreship", (-34.8, -0.1, -13), (-29.2, 6.4, 13))
    room.put("locker", (-34.5, LOW, 6.8), EAST)
    room.put("locker", (-34.5, LOW, 6.38), EAST)
    room.put("canister", (-33.5, LOW, 12.7), 4)
    room.put("canister", (-33.05, LOW, 12.7), -5)
    room.put("barrel", (-32.2, LOW, 12.55), 0)
    room.put("carton_stack", (-34.4, LOW, 11.4), 80)
    room.put("extinguisher_stand", (-34.5, LOW, -7.0), EAST)
    room.put("cable_drum", (-34.2, LOW, -10.5), 0)
    room.put("carton", (-34.4, LOW, -12.6), 12)
    room.put("crate_small", (-33.6, LOW, -12.6), 0)
    room.put("canister", (-34.6, MAIN, -9.4), EAST)
    room.put("crate_army", (-34.3, MAIN, -12.5), 4)
    room.put("crate_army", (-34.3, MAIN + 0.3, -12.5), -3)
    room.put("bucket", (-29.6, MAIN, -8.6), 0)
    return room


def missile_hall():
    room = Furnished("missile hall", (-28.8, -0.1, -7.8), (0.8, 9.6, 7.8))
    for x, z, turn in ((-28.3, -7.3, 0), (-27.6, -7.35, 50)):
        room.put("barrel", (x, LOW, z), turn)
    room.put("tool_cart", (-28.1, LOW, 4.0), EAST)
    room.put("toolbox", (-28.1, LOW + 0.82, 4.0), EAST + 10)
    room.put("ladder", (-14.2, LOW, 7.4), NORTH)
    room.put("crate_plastic", (-16.4, LOW, 7.4), 8)
    room.put("canister", (-13.4, LOW, -7.6), SOUTH)
    room.put("canister", (-12.95, LOW, -7.6), SOUTH + 5)
    room.put("cable_drum", (-11.9, LOW, -7.3), 90)
    room.put("gas_bottle", (-9.2, LOW, -7.5), 0)
    room.put("gas_bottle", (-5.4, LOW, -7.5), 0)
    room.put("crate_army", (0.35, LOW, 6.6), 88)
    room.put("crate_army", (0.35, LOW + 0.3, 6.6), 92)
    room.put("extinguisher_stand", (0.5, LOW, 1.6), WEST)
    room.put("cone", (-9.4, LOW, -2.6), 0)
    room.put("cone", (-7.9, LOW, -0.5), 20)
    room.put("tool_chest", (-19.8, MAIN, -7.55), SOUTH)
    room.put("extinguisher_stand", (-17.9, MAIN, -7.5), SOUTH)
    room.put("bucket", (-26.4, MAIN, -7.5), 0)
    room.put("crate_plastic", (-28.45, MAIN, -5.1), 85)
    room.put("mug", (-14.75, MAIN + 1.2, -0.6), 30)
    room.put("ladder", (-3.0, UPPER, 7.4), NORTH)
    room.put("toolbox", (-6.6, UPPER, 7.5), 4)
    return room


def mess():
    room = Furnished("mess", (-28.8, 3.1, -13), (-17.6, 6.4, -8.2))
    y, top = MAIN, MAIN + 0.8
    set_table(room, -25.3, top, -10.35, NORTH, ("breakfast", -0.75, 0.05, 6), ("mug", -0.2, 0.12, 40), ("breakfast", 0.6, -0.05, 184), ("bottle", 0.12, -0.05, 0), ("mug", 0.95, 0.1, 0), ("bottle", 0.28, 0.1, 0))
    set_table(room, -21.1, top, -12.1, NORTH, ("tea_set", 0.3, 0, 8), ("mug", -0.2, 0.14, 0), ("mug", -0.55, -0.12, 80), ("breakfast", -0.95, 0.04, 4), ("books_pile", 0.9, 0, 20))
    room.put("chair", (-28.35, y, -12.3), EAST + 10)
    room.put("water_cooler", (-24.6, y, -8.45), NORTH)
    room.put("cabinet_painted", (-26.2, y, -8.5), NORTH)
    room.group((-26.2, y + 1.005, -8.5), NORTH, ("carafe", -0.3, 0, 0, 0), ("goblet", 0.0, 0, 0.05, 0), ("goblet", 0.2, 0, -0.05, 40))
    room.prop("painting", (-23.0, y + 1.6, -8.22), NORTH, 1.6)
    room.prop("painting", (-21.6, y + 1.6, -8.22), NORTH, 1.3)
    room.prop("clock_wall", (-17.64, y + 2.2, -9.6), WEST, 1.2)
    room.put("waste_bin", (-23.4, y, -8.45), 0)
    room.put("stool", (-24.6, y, -9.1 - 0.2), 20)
    return room


def galley():
    room = Furnished("galley", (-17.2, 3.1, -13), (-6.4, 6.4, -8.2))
    y, top = MAIN, MAIN + 0.9
    room.prop("copper_pot", (-12.1, top + 0.014, -8.68), 20, 0.95)
    room.prop("copper_pan", (-11.45, top + 0.014, -8.5), 0, 0.9)
    set_table(room, -10.9, top, -8.55, NORTH, ("wood_bowl", 0, 0, 0), ("bottle", -0.3 - 0.05, -0.1, 0), ("tins", -0.6, 0.02, 8))
    for z in (-12.6, -11.95):
        shelf(room, -16.85, y, z - 0.0 if z < -12.2 else z + 0.35, EAST, 1 if z < -12.2 else 2)
    room.put("crate_fruit", (-16.7, y, -8.6), 86)
    room.put("crate_fruit", (-16.7, y + 0.27, -8.6), 93)
    room.put("sack", (-15.9, y, -8.6), 20)
    room.put("milk_can", (-15.3, y, -8.5), 0)
    room.put("crate_fish", (-13.6, y, -8.5), 5)
    room.put("trash_bin", (-8.4, y, -8.7), NORTH)
    room.put("carton", (-6.8, y, -12.6), 80)
    room.put("carton_stack", (-6.75, y, -11.9), WEST)
    room.prop("clock_wall", (-9.4, y + 2.3, -8.22), NORTH, 1.1)
    return room


def officers():
    room = Furnished("officers", (-6, 3.1, -13), (3.8, 6.4, -8.2))
    y, top = MAIN, MAIN + 0.8
    set_table(room, -2.2, top, -12.1, NORTH, ("clipboard", -0.7, 0.2, 12), ("books_pile", 0.75, 0.1, 25), ("wine_red", 0.1, -0.15, 0), ("goblet", -0.1, 0.1, 0), ("goblet", 0.35, 0.25, 0), ("desk_lamp", -0.95, -0.35, 150))
    room.put("chair_painted", (-3.75, y, -12.1), WEST + 180 - 12)
    room.put("chair_painted", (-0.55, y, -11.9), WEST - 8 + 180 + 180)
    room.put("chair_painted", (-2.4, y, -11.0), 8)
    room.fix("carpet_red/floor", (-2.2, y + 0.02, -11.4), 90, 1.2)
    room.put("bookcase", (2.6, y, -8.5), NORTH)
    room.put("commode", (1.0, y, -8.48), NORTH)
    set_table(room, 1.0, y + 1.03, -8.48, NORTH, ("clock_bell", 0, 0, 0), ("candle_brass", 0.35, 0, 0), ("vase_blue", -0.33, 0, 0))
    room.put("plant", (-5.6, y, -12.6), 30)
    room.put("chair_gothic", (0.5, y, -12.6), SOUTH)
    room.put("low_table", (1.5, y, -12.6), 0)
    room.prop("painting", (-3.4, y + 1.6, -8.22), NORTH, 1.5)
    room.prop("clock_wall", (-5.98, y + 2.0, -11.6), EAST, 1.0)
    return room


def crew():
    room = Furnished("crew", (-28.8, -0.1, 8.2), (-15.2, 2.95, 13))
    y = LOW
    for x in (-17.4, -16.98, -16.56, -16.14):
        room.put("locker", (x, y, 12.7), NORTH)
    room.put("table_wood", (-25.4, y, 12.55), SOUTH + 180)
    set_table(room, -25.4, y + 0.8, 12.55, NORTH, ("mug", -0.3, 0, 0), ("mug", 0.1, 0.12, 60), ("books_pile", 0.35, 0, 10), ("bottle", -0.1, -0.1, 0))
    room.put("chair", (-26.4, y, 12.4), -80)
    room.put("chair", (-24.4, y, 12.5), 75)
    room.put("stool", (-22.8, y, 8.6), 0)
    room.put("basket", (-22.2, y, 8.55), 20)
    room.put("locker", (-21.4, y, 8.5), SOUTH)
    room.put("locker", (-20.98, y, 8.5), SOUTH)
    room.put("chest_wood", (-19.9, y, 8.5), SOUTH)
    room.put("towels", (-19.95, y + 0.349, 8.5), SOUTH + 5)
    room.fix("fabrics/coat_indigo", (-18.6, y + 1.8, 8.22), SOUTH)
    room.fix("fabrics/coat_olive", (-18.0, y + 1.8, 8.22), SOUTH)
    return room


def stores():
    room = Furnished("stores", (-14.8, -0.1, 8.2), (3.8, 2.95, 13))
    y = LOW
    shelf(room, -8.6, y, 12.65, NORTH, 0)
    shelf(room, -7.6, y, 12.65, NORTH, 1)
    room.put("carton_stack", (-6.5, y, 12.7), 4)
    room.put("sack", (-5.7, y, 12.65), 0)
    room.put("crate_fruit", (-14.4, y, 12.7), 0)
    room.put("crate_fruit", (-14.4, y + 0.27, 12.7), 6)
    room.put("locker", (-9.6, y, 8.5), SOUTH)
    room.put("locker", (-9.18, y, 8.5), SOUTH)
    room.put("tool_chest", (-3.4, y, 9.4), EAST)
    room.put("toolbox", (-3.4, y + 0.652, 9.4), EAST - 7)
    room.put("canister", (1.4, y, 8.45), SOUTH)
    room.put("canister", (1.85, y, 8.45), SOUTH + 6)
    room.put("bucket", (2.5, y, 8.5), 0)
    return room


def batteries():
    room = Furnished("batteries", (-19, -0.1, -13), (-3, 2.95, -8.2))
    y = LOW
    for z, turn in ((-10.5, 88), (-10.05, 94)):
        room.put("canister", (-18.8, y, z), turn)
    room.put("extinguisher_stand", (-4.0, y, -8.5), NORTH)
    room.put("cable_drum", (-9.2, y, -8.6), 90)
    room.put("crate_plastic", (-5.2, y, -12.7), 0)
    room.put("crate_plastic", (-5.2, y + 0.254, -12.7), 7)
    room.put("toolbox", (-6.2, y, -12.75), 10)
    return room


def pool():
    room = Furnished("pool", (-19, 3.1, 8.2), (-4.2, 6.4, 13))
    y = MAIN
    room.put("lounger", (-6.9, y, 8.62), EAST)
    room.put("towels", (-18.6, y, 8.5), EAST)
    room.put("swim_ring", (-10.4, MAIN, 11.5), 0)
    room.put("bench_painted", (-13.2, y, 8.5), SOUTH)
    room.put("towels", (-11.9, y, 8.45), SOUTH)
    room.put("plant_tall", (-4.75, y, 12.4), 60)
    room.put("tub_wood", (-16.2, y, 12.6), 0)
    room.put("pail_wood", (-15.5, y, 12.6), 20)
    room.prop("clock_wall", (-10.6, y + 2.3, 8.22), SOUTH, 1.2)
    return room


def gym():
    room = Furnished("gym", (-3.8, 3.1, 8.2), (3.8, 6.4, 13))
    y = MAIN
    room.put("bench_painted", (1.6, y, 12.7), NORTH)
    room.put("towels", (0.6, y, 12.75), NORTH)
    room.put("water_cooler", (2.6, y, 8.45), SOUTH)
    room.put("basket", (3.4, y, 9.5), 0)
    room.fix("carpet_blue/floor", (1.2, y + 0.02, 10.9), 90, 1.1)
    room.prop("clock_wall", (-3.78, y + 2.1, 11.2), EAST, 1.1)
    return room


def lock():
    room = Furnished("lock", (1.2, -0.1, -7.8), (3.8, 6.15, 7.8))
    room.put("extinguisher_stand", (3.5, LOW, 6.6), WEST)
    room.put("crate_army", (2.5, LOW, 7.5), 0)
    room.put("locker", (1.5, LOW, -7.4), EAST)
    room.put("canister", (3.6, LOW, -7.2), WEST)
    room.put("bench_painted", (3.5, MAIN, 6.9), WEST)
    room.put("locker", (1.5, MAIN, -7.4), EAST)
    room.put("locker", (1.5, MAIN, -6.98), EAST)
    return room


def control_room():
    room = Furnished("control room", (4.2, 3.1, -7.8), (17.8, 6.15, 7.8))
    y = MAIN
    # The chart table, in use
    set_table(room, 11.0, y + 1.1, 2.8, NORTH, ("clipboard", -0.6, 0.1, 14), ("books_pile", 0.9, -0.3, 20), ("desk_lamp", -1.1, -0.4, 160), ("binders", 0.2, -0.45, 0))
    for x, z, turn in ((10.0, -4.4, 172), (11.4, -4.45, 190), (16.2, 3.2, WEST + 6), (16.2, 4.7, WEST - 8)):
        room.put("office_chair", (x, y, z), (turn + 180 + 180) % 360 - 180)
    room.put("extinguisher_stand", (4.5, y, -6.0), EAST)
    room.put("waste_bin", (12.9, y, -7.55), 0)
    room.put("locker", (7.2, y, 7.5), NORTH)
    room.put("locker", (7.62, y, 7.5), NORTH)
    room.prop("clock_wall", (12.4, y + 2.1, 7.78), NORTH, 1.3)
    room.prop("clock_wall", (12.9, y + 2.1, 7.78), NORTH, 1.3)
    return room


def sonar():
    room = Furnished("sonar", (4.2, 3.1, -13), (17.8, 6.4, -8.2))
    y = MAIN
    room.put("office_chair", (8.9, y, -11.3), 172)
    room.put("office_chair", (10.2, y, -11.35), 190)
    shelf(room, 6.6, y, -12.65, SOUTH, 1)
    room.put("locker", (15.0, y, -12.7), SOUTH)
    room.put("locker", (15.42, y, -12.7), SOUTH)
    room.put("carton_stack", (17.3, y, -12.6), 0)
    room.put("waste_bin", (11.6, y, -12.75), 0)
    room.put("table_wood", (10.6, y, -8.6), NORTH)
    set_table(room, 10.6, y + 0.8, -8.6, NORTH, ("tea_set", 0.15, 0, 5), ("mug", -0.3, 0.05, 0))
    return room


def radio():
    room = Furnished("radio", (4.2, 3.1, 8.2), (17.8, 6.4, 13))
    y = MAIN
    room.put("office_chair", (13.0, y, 9.6), 185)
    room.put("bookcase", (6.0, y, 8.5), SOUTH)
    room.put("locker", (7.6, y, 12.7), NORTH)
    room.put("locker", (8.02, y, 12.7), NORTH)
    room.put("carton", (17.4, y, 12.7), 5)
    room.put("carton", (17.4, y + 0.34, 12.7), -8)
    room.put("waste_bin", (14.5, y, 8.45), 0)
    room.put("plant", (15.6, y, 8.5), 0)
    return room


def reactor_room():
    room = Furnished("reactor", (4.2, -0.1, -8), (23.8, 2.95, 13))
    y = LOW
    for x, turn in ((20.6, 0),):
        room.put("barrel", (x, y, 12.6), turn)
    room.put("canister", (22.2, y, 12.75), 0)
    room.put("canister", (22.65, y, 12.75), -6)
    room.put("tool_cart", (17.4, y, 12.4), NORTH)
    room.put("crate_army", (5.0, y, 12.5), 0)
    room.put("crate_army", (5.0, y + 0.3, 12.5), 5)
    room.put("locker", (4.5, y, 1.2), EAST)
    room.put("locker", (4.5, y, 1.62), EAST)
    room.put("locker", (4.5, y, 2.04), EAST)
    room.put("extinguisher_stand", (23.5, y, 1.6), WEST)
    room.put("sign_stand", (16.9, y, -5.9), 20)
    room.put("sign_stand", (21.6, y, -1.2), 200)
    room.put("cone", (18.6, y, 6.3), 0)
    room.put("gas_bottle", (4.7, y, -6.8), 0)
    room.put("gas_bottle", (4.7, y, -6.3), 0)
    room.put("bucket", (23.4, y, 11.9), 0)
    return room


def workshop():
    room = Furnished("workshop", (18.2, 3.1, -13), (23.8, 6.4, -8.2))
    y, top = MAIN, MAIN + 1.1
    set_table(room, 20.2, top, -12.35, SOUTH, ("vice", 0.9, 0.05, 0), ("toolbox", 0.2, -0.1, 8), ("oil_can", -0.35, 0.05, 40), ("tins", -0.8, -0.1, 0))
    room.put("stool", (20.6, y, -11.4), 0)
    room.put("tool_chest", (22.4, y, -12.75), SOUTH)
    room.put("tool_cart", (19.0, y, -8.75), SOUTH + 180)
    room.put("cable_drum", (22.9 + 0.3, y, -8.8), 0)
    return room


def gallery():
    room = Furnished("reactor gallery", (18.2, 3.1, -7.8), (23.8, 6.4, 13))
    y = MAIN
    room.put("tool_chest", (19.0, y, 12.7), NORTH)
    room.put("crate_plastic", (20.2, y, 12.7), 0)
    room.put("extinguisher_stand", (23.5, y, -1.6), WEST)
    return room


def turbine_hall():
    room = Furnished("turbines", (24.2, -0.1, -13), (34.8, 6.4, 13))
    for z, turn in ((8.7, 0),):
        room.put("barrel", (34.4, LOW, z), turn)
    room.put("tool_cart", (30.0, LOW, 12.4), NORTH)
    room.put("canister", (28.4, LOW, 12.75), 0)
    room.put("canister", (28.85, LOW, 12.75), 4)
    room.put("crate_army", (33.8, LOW, 12.5), 0)
    room.put("crate_army", (33.8, LOW + 0.3, 12.5), 4)
    room.put("ladder", (25.6, LOW, -12.6), SOUTH)
    room.put("pallet", (33.8, LOW, -11.8), 90)
    room.put("carton_stack", (33.8, LOW + 0.15, -11.8), 5)
    room.put("broom", (24.4, LOW, -10.6), EAST)
    room.put("bucket", (24.6, LOW, -11.4), 0)
    top = MAIN + 1.1
    set_table(room, 27.3, top, -12.3, SOUTH, ("vice", 1.0, 0.05, 0), ("toolbox", 0.3, -0.1, -8), ("tins", -0.7, -0.05, 0), ("oil_can", -0.2, 0.1, 0))
    room.put("stool", (27.6, MAIN, -11.3), 0)
    room.put("locker", (33.4, MAIN, -12.7), SOUTH)
    room.put("locker", (33.82, MAIN, -12.7), SOUTH)
    room.put("office_chair", (28.5, MAIN, 9.9), 175)
    room.put("canister", (30.4, MAIN, 12.75), 0)
    return room


def engine_room():
    room = Furnished("engine room", (35.2, 3.1, -8), (45, 6.4, 8))
    y = MAIN
    for z in (-7.2, -6.78, -6.36, 6.3, 6.72):
        room.put("locker", (44.7, y, z), WEST)
    room.put("office_chair", (38.4, y, -2.5), WEST + 8)
    room.put("office_chair", (38.4, y, 2.9), WEST - 8)
    room.put("tool_chest", (40.0, y, -7.75), SOUTH)
    room.put("tool_cart", (41.8, y, -7.6), SOUTH)
    room.put("crate_army", (39.6, y, 7.65), 0)
    room.put("crate_army", (39.6, y + 0.3, 7.65), 5)
    room.put("crate_army", (40.6, y, 7.65), -4)
    room.put("barrel", (37.0, y, 7.55), 0)
    room.put("barrel", (37.7, y, 7.55), 20)
    room.put("canister", (42.2, y, 7.75), 0)
    room.put("canister", (42.65, y, 7.75), 6)
    room.put("extinguisher_stand", (35.6, y, -3.6), EAST)
    room.put("extinguisher_stand", (35.6, y, 3.6), EAST)
    return room


def charts():
    room = Furnished("chart room", (1.2, 6.3, 0.2), (11.8, 9.6, 7.8))
    y = UPPER
    set_table(room, 5.7, y + 0.9, 3.8, NORTH, ("clipboard", -0.7, 0.15, 14), ("binders", 0.95, -0.4, 0), ("books_pile", 0.5, 0.3, 30), ("desk_lamp", -1.05, -0.45, 160), ("mug", 0.05, 0.45, 0))
    room.put("chair", (5.0, y, 5.2), 10)
    room.put("chair", (6.4, y, 2.4), 186)
    room.put("bookcase", (1.6, y, 2.0), EAST)
    room.put("bookcase", (1.6, y, 3.4), EAST)
    room.put("office_desk_metal", (10.4, y, 7.3), NORTH)
    set_table(room, 10.4, y + 0.74, 7.3, NORTH, ("monitor", 0.1, -0.22, 180), ("binders", -0.45, 0.05, 0), ("mug", 0.55, 0.1, 0))
    room.put("office_chair", (10.3, y, 6.3), 160)
    room.put("plant_tall", (8.4, y, 7.3), 0)
    room.put("commode", (3.4, y, 0.5), SOUTH)
    set_table(room, 3.4, y + 1.03, 0.5, SOUTH, ("clock_bell", 0, 0, 0), ("candle_brass", 0.35, 0, 0), ("mug", -0.36, 0, 0))
    room.prop("painting", (5.4, y + 1.6, 0.22), SOUTH, 1.8)
    room.prop("painting", (6.9, y + 1.6, 0.22), SOUTH, 1.4)
    return room


def captain():
    room = Furnished("captain", (1.2, 6.3, -7.8), (11.8, 9.6, -0.2))
    y = UPPER
    room.fix("carpet_red/floor", (5.7, y + 0.02, -3.4), 90, 1.35)
    set_table(room, 5.7, y + 0.8, -2.8, NORTH, ("desk_lamp", -0.7, -0.3, 160), ("clipboard", 0, 0.15, 6), ("books_pile", 0.6, -0.2, 14), ("wine_red", 0.35, 0.3 - 0.1, 0), ("goblet", 0.6, 0.25, 0))
    room.put("chair_painted", (5.3, y, -1.7), 8)
    room.put("bookcase", (3.0, y, -0.55), NORTH)
    room.put("commode", (1.55, y, -4.4), EAST)
    set_table(room, 1.55, y + 1.03, -4.4, EAST, ("clock_bell", 0, 0, 0), ("candle_brass", 0.33, 0, 0), ("vase_blue", -0.33, 0, 0))
    room.put("chest_wood", (4.8, y, -7.5), SOUTH)
    room.put("plant_tall", (1.8, y, -1.0), 20)
    room.put("chair_gothic", (7.2, y, -7.4), SOUTH)
    room.prop("painting", (11.78, y + 1.65, -5.6), WEST, 1.8)
    room.prop("painting", (1.22, y + 1.7, -3.0), EAST, 1.5)
    return room


def periscope_room():
    room = Furnished("periscope room", (12.2, 6.3, -7.8), (23.8, 9.6, 7.8))
    y = UPPER
    room.put("office_chair", (20.2, y, 5.7), WEST + 175)
    room.put("office_chair", (18.2, y, 5.9), 5)
    room.put("locker", (12.5, y, -7.4), EAST)
    room.put("locker", (12.5, y, -6.98), EAST)
    room.put("locker", (12.5, y, 4.2), EAST)
    room.put("extinguisher_stand", (23.5, y, 0.4), WEST)
    room.put("crate_army", (22.6, y, -7.45), 0)
    room.put("crate_army", (22.6, y + 0.3, -7.45), 5)
    room.put("tool_chest", (13.4, y, 7.5), NORTH)
    return room


def tower():
    room = Furnished("tower", (7, 9.5, -3.2), (22.8, 12.2, 3.2))
    y = TOWER
    room.put("crate_army", (10.8, y, 2.85), 0)
    room.put("crate_army", (10.8, y + 0.3, 2.85), 6)
    room.put("extinguisher_stand", (14.4, y, 2.9), NORTH)
    room.put("locker", (22.5, y, -2.8), WEST)
    room.put("lantern_oil", (15.0, y, 3.0), 0)
    return room


def submarine():
    return [torpedo_room(), fore(), missile_hall(), mess(), galley(), officers(), crew(), stores(), batteries(), pool(), gym(), lock(), control_room(), sonar(), radio(), reactor_room(), workshop(), gallery(),
            turbine_hall(), engine_room(), charts(), captain(), periscope_room(), tower()]
