"""Special weapons and tools for close combat. Own designs."""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

from weapon_parts import *  # noqa: F403
from weapons_pistols import pistol_grip


def arrow(m, y0, y1, z):
    """Bolt of the crossbow: shaft, head with three edges, three feathers and a nock."""
    parts = [lathe([(y0, 0.0036), (y1 - 0.022, 0.0036)], z, m["metal"], sides=12), lathe([(y1 - 0.03, 0.0039), (y1 - 0.029, 0.0046), (y1 - 0.0175, 0.0046), (y1, 0.0004)], z, m["steel"], sides=12), lathe([(y0 - 0.007, 0.0032), (y0 - 0.006, 0.0042), (y0 + 0.004, 0.0042), (y0 + 0.005, 0.0036)], z, m["red"], sides=12)]
    for a in (90, 210, 330):
        fin = plate([(y0 + 0.01, 0.0028), (y0 + 0.056, 0.0028), (y0 + 0.048, 0.009), (y0 + 0.034, 0.0128), (y0 + 0.014, 0.0136), (y0 + 0.008, 0.0118)], 0.0011, m["white"] if a != 90 else m["red"], 0.0003, 1)
        parts.append(move(fin, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(a - 90), 4, "Y")))
        blade = prism([(y1 - 0.026, 0.003), (y1 - 0.004, 0.0008), (y1 - 0.022, 0.0088)], 0.0007, m["steel"])
        parts.append(move(blade, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(a - 60), 4, "Y")))
    return parts


def crossbow(m):
    """Modern crossbow with split limbs, wheels, cables and a sight with magnification."""
    rail_z = 0.0525
    shell_ = body([S(-0.132, 0.0165, 0.0475, 0.0345, 0.006, 0.0365, 0.009), S(-0.09, 0.0105, 0.0515, 0.0385, 0.006, 0.0385, 0.009), S(0.0, 0.0085, 0.0515, 0.0405, 0.005, 0.0385, 0.008), S(0.09, 0.0085, 0.0495, 0.0395, 0.005, 0.0375, 0.008), S(0.13, 0.0045, 0.0475, 0.0405, 0.005, 0.0435, 0.014), S(0.27, 0.0085, 0.0475, 0.0395, 0.005, 0.0415, 0.014), S(0.33, 0.0205, 0.0475, 0.0365, 0.005, 0.0355, 0.011), S(0.372, 0.0245, 0.0475, 0.0345, 0.005, 0.0335, 0.009)], m["polymer"], 2, 3, 0.002)
    cut(shell_, *[slot(0.3, 0.0325, 0.05, 0.0145, depth=0.1), slot(-0.09, 0.0315, 0.045, 0.012, x=0.021, depth=0.005), slot(-0.09, 0.0315, 0.045, 0.012, x=-0.021, depth=0.005)], *[box((side * 0.0222, 0.155 + i * 0.0145, 0.0255), (0.0055, 0.0052, 0.022), None, 0.0) for side in (-1, 1) for i in range(8)])
    parts = [shell_]
    # Track with its groove
    track = body([S(-0.02, 0.0455, 0.0562, 0.0235, 0.0012), S(0.378, 0.0455, 0.0562, 0.0235, 0.0012)], m["metal"])
    parts += [cut(track, lathe([(-0.05, 0.0046), (0.4, 0.0046)], rail_z + 0.0065, None, sides=14)), arrow(m, -0.012, 0.366, rail_z + 0.0068)]
    # Housing of the lock with the holding spring
    lock = body([S(-0.098, 0.0445, 0.0665, 0.0315, 0.0065, 0.0355, 0.002), S(-0.085, 0.0445, 0.0745, 0.0345, 0.0065, 0.0375, 0.002), S(-0.012, 0.0445, 0.0745, 0.0345, 0.0065, 0.0375, 0.002), S(-0.004, 0.0445, 0.0705, 0.0325, 0.0065, 0.0355, 0.002)], m["metal"], steps=2)
    parts += [cut(lock, box((0, 0.0, rail_z + 0.0078), (0.0135, 0.08, 0.0125), None, 0.0), slot(-0.045, 0.0625, 0.042, 0.0075, x=0.0185, depth=0.005), slot(-0.045, 0.0625, 0.042, 0.0075, x=-0.0185, depth=0.005)), strip([(-0.02, 0.0725), (0.004, 0.0715), (0.022, 0.0655), (0.031, 0.0645)], 0.0065, 0.0013, m["steel"], 0.0004)]
    parts += [selector(-0.062, 0.0545, 0.0186, m, -60, 0.015), rail(-0.094, -0.012, 0.0745, m["metal"]), scope(m, -0.142, 0.068, 0.1155, 0.0808, 0.0122, 0.0185, 0.0172, (-0.036, 0.034), 0.0165), number("crossbow", 0.055, 0.0305, 0.0065, 0.0202, m)]
    parts += [grip(m, "polymer", 0.0145, 0.106, 15, 0.0302, 0.0435, "stipple"), trigger_set(0.0178, 0.0085, m, "polymer", 0.0072, 0.0325, 0.0605, 0.0042, 0.0155, "steel")]
    stock = body([S(-0.332, -0.0585, 0.0595, 0.0325, 0.0105, 0.0335, 0.0125), S(-0.31, -0.0555, 0.0615, 0.0345, 0.0115, 0.036, 0.0145), S(-0.25, -0.0275, 0.0625, 0.0345, 0.0115, 0.0365, 0.0135), S(-0.195, 0.0055, 0.0585, 0.0335, 0.0105, 0.0355, 0.0115), S(-0.128, 0.0175, 0.0465, 0.0345, 0.0065, 0.0355, 0.0085)], m["polymer"], 3, 4, 0.0015)
    cut(stock, prism([(-0.299, 0.0275), (-0.298, -0.0165), (-0.282, -0.0255), (-0.219, 0.0145), (-0.217, 0.0275), (-0.224, 0.0345), (-0.29, 0.0345)], 0.1, m["polymer"]))
    parts += [stock, pad(-0.332, -0.0595, 0.0605, 0.0335, m, thick=0.015, grooves=4, r=0.0115)]
    # Riser that holds the limbs, foot bracket in front
    riser = body([S(0.352, 0.0175, 0.0545, 0.0745, 0.005), S(0.366, 0.0165, 0.0555, 0.0845, 0.005), S(0.392, 0.0185, 0.0535, 0.0785, 0.005), S(0.398, 0.0205, 0.0515, 0.0665, 0.005)], m["metal"], steps=2)
    parts += [cut(riser, box((0, 0.38, 0.0605), (0.0125, 0.08, 0.0215), None, 0.0), *[slot(0.381, 0.036, 0.0135, 0.018, x=side * 0.0245, depth=0.02) for side in (-1, 1)])]
    foot = [(-0.031, 0.394, 0.031), (-0.034, 0.415, 0.031), (-0.0345, 0.442, 0.031), (-0.0285, 0.4565, 0.031), (-0.015, 0.4605, 0.031), (0.015, 0.4605, 0.031), (0.0285, 0.4565, 0.031), (0.0345, 0.442, 0.031), (0.034, 0.415, 0.031), (0.031, 0.394, 0.031)]
    parts += [wire([Vector(p) for p in foot], 0.0048, m["metal"], 12), lathe([(-0.0155, 0.0058), (-0.0145, 0.0068), (0.0145, 0.0068), (0.0155, 0.0058)], 0, m["rubber"], sides=14)]
    move(parts[-1], Matrix.Translation((0, 0.4605, 0.031)) @ Matrix.Rotation(math.pi / 2, 4, "Z"))
    for side in (-1, 1):
        # Two thin laminated limbs one above the other, wider at the root
        line = curve([(0.028, 0.379), (0.075, 0.383), (0.135, 0.376), (0.195, 0.35), (0.244, 0.309)])
        for z in (0.0245, 0.0475):
            rings = []
            for i, (x, y) in enumerate(line):
                t = i / (len(line) - 1)
                (ax, ay), (bx, by) = line[max(i - 1, 0)], line[min(i + 1, len(line) - 1)]
                way = Vector((bx - ax, by - ay)).normalized()
                thick, high = 0.0088 - 0.0038 * t, 0.0145 - 0.0035 * t
                rings.append([(side * (x - way.y * a), y + way.x * a, z + h) for a, h in outline(-high / 2, high / 2, thick, thick, 0.0012, 0.0012, 1)])
            parts.append(loft(rings, m["tan"], "limb"))
        parts += [body([S(0.366, 0.0165, 0.0555, 0.0215, 0.003), S(0.3945, 0.0165, 0.0555, 0.0215, 0.003)], m["metal"], x=side * 0.0445, steps=2)]
        for z in (0.0245, 0.0475):
            parts.append(move(lathe([(0, 0.0046), (0.004, 0.0046), (0.005, 0.0036), (0.005, 0.002), (0.003, 0.0019)], 0, m["park"], sides=12), Matrix.Translation((side * 0.0445, 0.394, z))))
        # Wheel with spokes between the limb ends, its axle
        wheel = lathe([(-0.0045, 0.0185), (-0.004, 0.0205), (-0.0022, 0.0205), (-0.0012, 0.0182), (0.0012, 0.0182), (0.0022, 0.0205), (0.004, 0.0205), (0.0045, 0.0185)], 0, m["metal"], sides=28)
        cut(wheel, *[lathe([(-0.02, 0.0046), (0.02, 0.0046)], 0.0112 * math.sin(a), None, 0.0112 * math.cos(a), sides=12) for a in (2 * math.pi * i / 5 for i in range(5))])
        parts.append(move(wheel, Matrix.Translation((side * 0.2475, 0.3035, 0.036)) @ Matrix.Rotation(math.pi / 2, 4, "X")))
        parts.append(peg((side * 0.2475, 0.3035, 0.036), 0.0036, 0.036, m["steel"], axis="Z", sides=12))
        # String to the lock, cables across below the track
        tip = Vector((side * 0.2435, 0.2835, 0.036))
        parts += [wire([tip, Vector((side * 0.12, 0.1235, 0.0485)), Vector((side * 0.0085, -0.0195, 0.0592)), Vector((0, -0.0215, 0.0592))], 0.0016, m["white"], 7), lathe([(-0.012, 0.0021), (0.012, 0.0021)], 0, m["red"], sides=8)]
        move(parts[-1], Matrix.Translation((side * 0.0165, -0.0092, 0.0584)) @ Matrix.Rotation(math.atan2(side * -0.108, 0.143), 4, "Z"))
        for shift_, z in ((0.0, 0.0335), (0.004, 0.0385)):
            parts.append(wire([Vector((side * 0.236, 0.2885 - shift_, z)), Vector((side * 0.08, 0.258, 0.0325 + shift_ * 0.5)), Vector((-side * 0.2355, 0.3195, z))], 0.0011, m["metal"], 6))
    return parts, (0, 0.38, rail_z + 0.0068), (0, 0.2, 0.0045)


def grenade_launcher(m):
    """Short launcher with six turning chambers and a wide barrel."""
    z, up = 0.024, 0.0335
    axis = z + up
    parts = []
    # Frame: top strap, rear and front plate, stock tube
    parts += [body([S(-0.004, axis + 0.016, axis + 0.0325, 0.0255, 0.005), S(0.215, axis + 0.016, axis + 0.0325, 0.0255, 0.005)], m["metal"], steps=2, cap=0.0025)]
    rear = lathe([(0.018, 0.0525), (0.02, 0.0555), (0.037, 0.0555), (0.039, 0.0525)], z, m["metal"], sides=36)
    front = lathe([(0.197, 0.0505), (0.199, 0.0535), (0.211, 0.0535), (0.213, 0.0505)], z, m["metal"], sides=36)
    parts += [cut(rear, box((0.052, 0.03, z), (0.03, 0.05, 0.05), None, 0.0), box((-0.052, 0.03, z), (0.03, 0.05, 0.05), None, 0.0)), front]
    rear_body = body([S(-0.106, 0.0365, 0.0665, 0.0305, 0.0085, 0.0305, 0.006), S(-0.09, 0.0195, 0.0755, 0.0345, 0.0105, 0.0345, 0.006), S(-0.04, 0.0122, 0.0835, 0.0375, 0.0105, 0.0375, 0.006), S(0.022, 0.0112, 0.0885, 0.0405, 0.0105, 0.0405, 0.006)], m["metal"], 1, 3, 0.002)
    cut(rear_body, *[slot(-0.035, 0.0535, 0.062, 0.0155, x=side * 0.0205, depth=0.0085, r=0.004) for side in (-1, 1)])
    parts += [rear_body, grip(m, "polymer", 0.0178, 0.107, 15, 0.0305, 0.0435, "stipple"), trigger_set(0.0172, 0.0095, m, "park", 0.0085, 0.0355, 0.0555, 0.0032, 0.0155, "steel"), selector(-0.018, 0.0285, 0.0191, m, -90, 0.021), number("grenade_launcher", -0.032, 0.0525, 0.0068, 0.0166, m)]
    for y, h in ((-0.075, 0.0325), (0.004, 0.0225), (0.004, 0.0755)):
        parts.append(pin(y, h, 0.0176 if y < -0.05 else 0.0194, m, 0.0034))
    # Drum with milled hollows; the front of the chambers shows the grenades
    drum = lathe([(0.041, 0.0495), (0.0435, 0.0525), (0.0755, 0.0525), (0.077, 0.0515), (0.0835, 0.0515), (0.085, 0.0525), (0.1915, 0.0525), (0.194, 0.0495)], z, m["olive"], sides=48)
    cutters = []
    for i in range(6):
        a = i * math.pi / 3 + math.pi / 2
        cutters.append(lathe([(0.178, 0.0158), (0.2, 0.0158)], z + up * math.sin(a), None, up * math.cos(a), sides=18))
        b = a + math.pi / 6
        cutters.append(lathe([(0.094, 0.003), (0.104, 0.0125), (0.2, 0.0125)], z + 0.0612 * math.sin(b), None, 0.0612 * math.cos(b), sides=16))
        cutters.append(move(box((0, 0.0595, 0.0528), (0.0065, 0.0115, 0.0036), None, 0.0), Matrix.Translation((0, 0, z)) @ Matrix.Rotation(b, 4, "Y")))
    parts.append(cut(drum, *cutters))
    for i in range(1, 6):
        a = i * math.pi / 3 + math.pi / 2
        parts.append(lathe([(0.1765, 0.0155), (0.1782, 0.0152), (0.1822, 0.0128), (0.187, 0.0082), (0.1885, 0.003)], z + up * math.sin(a), m["yellow"] if i % 2 else m["brass"], up * math.cos(a), sides=18))
    parts += [lathe([(0.19, 0.0125), (0.2165, 0.0125), (0.2185, 0.0105), (0.2185, 0.005), (0.2165, 0.0045)], z, m["steel"], sides=20)]
    # Barrel, strengthening rings
    parts += [barrel([(0.208, 0.0288), (0.213, 0.0288), (0.214, 0.0262), (0.225, 0.0252), (0.398, 0.0245), (0.399, 0.0272), (0.4185, 0.0272)], axis, m["park"], 0.0202, sides=36, crown=0.002)]
    for y in (0.232, 0.34):
        parts.append(lathe([(y, 0.0247), (y + 0.0008, 0.0262), (y + 0.006, 0.0262), (y + 0.0068, 0.0247)], axis, m["park"], sides=32))
    # Handle in front on a clamp
    fore = column([P(0.29, 0.0365, 0.082, 0.0385, 0.009), P(0.29, 0.0215, 0.066, 0.0335, 0.01), P(0.2885, 0.0065, 0.042, 0.0302, 0.0115), P(0.2875, -0.02, 0.0355, 0.0312, 0.0128), P(0.286, -0.052, 0.0365, 0.0322, 0.0138), P(0.2855, -0.0705, 0.0335, 0.0292, 0.0128)], m["polymer"], 3, 4, 0.003)
    paint(fore, m["stipple"], lambda p, n: -0.064 < p.z < 0.0 and abs(n.z) < 0.5, z=(-0.064, 0.0))
    parts += [fore, body([S(0.248, 0.0285, axis - 0.004, 0.0535, 0.006, 0.0425, 0.008), S(0.332, 0.0285, axis - 0.004, 0.0535, 0.006, 0.0425, 0.008)], m["polymer"], steps=3, cap=0.002)]
    # Stock
    parts += [buffer_tube(-0.285, -0.099, 0.0135, 0.0515, m), pin(-0.125, 0.0515, 0.0128, m, 0.003)]
    stock = body([S(-0.306, -0.0555, 0.0705, 0.0325, 0.0095, 0.0325, 0.0115), S(-0.286, -0.0535, 0.0725, 0.0355, 0.0105, 0.0345, 0.0125), S(-0.254, -0.0265, 0.0735, 0.0365, 0.0115, 0.0345, 0.0125), S(-0.224, 0.0145, 0.0725, 0.0365, 0.0115, 0.0345, 0.0115), S(-0.194, 0.0265, 0.0705, 0.0345, 0.0115, 0.0335, 0.0105)], m["polymer"], 3, 4, 0.0015)
    parts += [stock, pad(-0.306, -0.0575, 0.0715, 0.0335, m, thick=0.021, grooves=5, r=0.0115), rail(0.002, 0.214, axis + 0.0325, m["metal"]), ring_sight(m, 0.082, axis + 0.0388), post_sight(0.2, axis + 0.0405, 0.0165, m), sling_eye(-0.282, -0.0505, m, turn=-20)]
    return parts, (0, 0.42, axis), (0, 0.288, -0.03)


def flamethrower(m):
    """Lance with a pilot flame, two bottles below, a gauge and a valve."""
    axis = 0.048
    receiver = body([S(-0.124, 0.0225, 0.0595, 0.0335, 0.0085, 0.0355, 0.006), S(-0.11, 0.0145, 0.0665, 0.0385, 0.0095, 0.0405, 0.007), S(-0.03, 0.0105, 0.0695, 0.0405, 0.0095, 0.0425, 0.007), S(0.128, 0.0115, 0.0695, 0.0405, 0.0095, 0.0425, 0.007), S(0.142, 0.0175, 0.0645, 0.0355, 0.0095, 0.0365, 0.007)], m["park"], steps=3)
    cut(receiver, *[slot(-0.062, 0.0455, 0.066, 0.0175, x=side * 0.0215, depth=0.0045, r=0.005) for side in (-1, 1)], *[box((0, 0.034 + i * 0.0125, 0.0702), (0.026, 0.0062, 0.0075), None, 0.0) for i in range(6)])
    parts = [receiver, joint(-0.112, 0.0255, 0.134, 0.0255, 0.0208, m), number("flamethrower", -0.062, 0.0465, 0.0072, 0.0194, m)]
    for y, z in ((-0.1, 0.0335), (0.012, 0.0195), (0.12, 0.0345), (0.12, 0.0585), (-0.012, 0.0585)):
        parts += [bolt_head(y, z, 0.0203, m, 0.0034, side) for side in (-1, 1)]
    parts += [grip(m, "polymer", 0.0155, 0.107, 15, 0.0305, 0.0435, "stipple"), trigger_set(0.0175, 0.0098, m, "park", 0.0092, 0.0355, 0.0605, 0.0032, 0.0155, "red")]
    # Lance: pipe, insulated part, nozzle with cooling holes
    parts += [lathe([(0.134, 0.0205), (0.136, 0.0225), (0.152, 0.0225), (0.154, 0.0205), (0.168, 0.0165)], axis, m["steel"], sides=8), lathe([(0.15, 0.0135), (0.47, 0.0135)], axis, m["steel"], sides=28)]
    wrap = [(0.262, 0.0188), (0.264, 0.0222)]
    for i in range(10):
        y = 0.268 + i * 0.0128
        wrap += [(y, 0.0222), (y + 0.001, 0.0208), (y + 0.0032, 0.0208), (y + 0.0042, 0.0222)]
    parts += [lathe([*wrap, (0.4, 0.0222), (0.402, 0.0188)], axis, m["rubber"], sides=28)]
    nozzle = lathe([(0.462, 0.0148), (0.464, 0.0182), (0.476, 0.0182), (0.478, 0.0168), (0.484, 0.0168), (0.492, 0.0215), (0.548, 0.0245), (0.555, 0.0245), (0.5565, 0.0232)], axis, m["park"], sides=36)
    cut(nozzle, lathe([(0.488, 0.0145), (0.558, 0.0208)], axis, None, sides=28), *[around(slot(0.5035 + (i % 2) * 0.0105 + (i // 12) * 0.021, axis, 0.0075, 0.0075, x=0.0215, depth=0.016), i * 30, axis) for i in range(24)])
    parts += [nozzle, lathe([(0.486, 0.0142), (0.4905, 0.0142), (0.4905, 0.0065), (0.4865, 0.006)], axis, m["steel"], sides=20)]
    # Pilot flame with its own thin pipe
    parts += [wire([Vector(p) for p in ((0, 0.142, 0.0205), (0, 0.165, 0.0185), (0, 0.3, 0.0165), (0, 0.45, 0.0165), (0, 0.515, 0.0175), (0, 0.532, 0.0185))], 0.0034, m["brass"], 10), lathe([(0.524, 0.0048), (0.526, 0.0062), (0.552, 0.0074), (0.562, 0.0074), (0.562, 0.0056), (0.545, 0.0048)], 0.0185, m["steel"], sides=16)]
    for y in (0.2, 0.425, 0.472):
        parts += [body([S(y - 0.0045, 0.0115, axis - 0.008, 0.0125, 0.003), S(y + 0.0045, 0.0115, axis - 0.008, 0.0125, 0.003)], m["park"], steps=2)]
        parts += [lathe([(y - 0.0045, 0.0142), (y - 0.004, 0.0152), (y + 0.004, 0.0152), (y + 0.0045, 0.0142)], axis, m["park"], sides=24)] if y < 0.45 else []
    # Two bottles with shoulders, straps and valves. They hang in front of the hand on the grip and behind the front handle.
    squeezed = lambda rows: [(y * 0.567 + 0.1525, radius) for y, radius in rows]
    for side in (-1, 1):
        x, z = side * 0.0345, -0.047
        tank = [(-0.142, 0.0085), (-0.1415, 0.0165), (-0.136, 0.0245), (-0.126, 0.0302), (-0.114, 0.0325), (0.108, 0.0325), (0.124, 0.0295), (0.136, 0.0225), (0.143, 0.0135), (0.1455, 0.0115), (0.152, 0.0115)]
        parts += [lathe(squeezed(tank), z, m["paint"], x, sides=32), lathe([(y + 0.0785, radius) for y, radius in ((0.157, 0.0092), (0.158, 0.0105), (0.166, 0.0105), (0.167, 0.0078), (0.172, 0.0078))], z, m["brass"], x, sides=6), lathe(squeezed([(0.0745, 0.0327), (0.0755, 0.0332), (0.0885, 0.0332), (0.0895, 0.0327)]), z, m["yellow"], x, sides=32)]
        for y in (0.103, 0.176):
            parts.append(lathe([(y - 0.0085, 0.0326), (y - 0.0075, 0.0342), (y + 0.0075, 0.0342), (y + 0.0085, 0.0326)], z, m["park"], x, sides=32))
    for y in (0.103, 0.176):
        parts += [body([S(y - 0.0095, -0.0285, 0.0155 if y < 0.14 else 0.037, 0.0285, 0.003, 0.0445, 0.003), S(y + 0.0095, -0.0285, 0.0155 if y < 0.14 else 0.037, 0.0285, 0.003, 0.0445, 0.003)], m["park"], steps=2), body([S(y - 0.006, -0.055, -0.0335, 0.0085, 0.002), S(y + 0.006, -0.055, -0.0335, 0.0085, 0.002)], m["steel"])]
    # Hoses from the bottles to the lance
    for side, points in ((1, ((0.0345, 0.248, -0.047), (0.0345, 0.264, -0.0435), (0.0325, 0.2745, -0.0275), (0.0275, 0.275, -0.0045), (0.0215, 0.265, 0.0175), (0.0165, 0.248, 0.0335), (0.0125, 0.234, 0.0415))),
                         (-1, ((-0.0345, 0.248, -0.047), (-0.0345, 0.264, -0.0445), (-0.0345, 0.2735, -0.0325), (-0.0335, 0.272, -0.0135), (-0.0305, 0.258, 0.0015), (-0.0255, 0.236, 0.0145), (-0.0185, 0.203, 0.026), (-0.0105, 0.155, 0.036)))):
        line = [Vector(p) for p in points]
        parts.append(wire(curve(line), 0.0056, m["rubber"], 10))
    # Gauge and valve
    dial = lathe([(-0.002, 0.0145), (0.0, 0.0178), (0.0108, 0.0178), (0.0125, 0.0165), (0.0125, 0.0152), (0.0088, 0.015)], 0, m["brass"], sides=28)
    parts += [move([dial, lathe([(0.0092, 0.0152), (0.0102, 0.0152)], 0, m["white"], sides=24), box((0.0025, 0.0106, 0.0035), (0.0014, 0.0008, 0.0125), m["red"], 0.0, 0), *[move(box((0, 0.0104, 0.0118), (0.0009, 0.0006, 0.0034), m["dark"], 0.0), Matrix.Rotation(math.radians(a), 4, "Y")) for a in range(-135, 136, 45)]], Matrix.Translation((0.0195, 0.075, 0.0435)) @ Matrix.Rotation(math.radians(-90), 4, "Z"))]
    wheel = [Vector((0.0145 * math.cos(a) * (1 + 0.09 * math.cos(6 * a)), 0.0105, 0.0145 * math.sin(a) * (1 + 0.09 * math.cos(6 * a)))) for a in (2 * math.pi * i / 36 for i in range(36))]
    valve = [wire(wheel, 0.0028, m["red"], 8, closed=True), lathe([(-0.002, 0.0055), (0.008, 0.0055), (0.0085, 0.0042), (0.0135, 0.0042)], 0, m["brass"], sides=14)] + [move(box((0, 0.0105, 0), (0.027, 0.0036, 0.0042), m["red"], 0.0008), Matrix.Rotation(math.radians(60 * i), 4, "Y")) for i in range(3)]
    parts += [move(valve, Matrix.Translation((-0.0195, 0.03, 0.0435)) @ Matrix.Rotation(math.radians(90), 4, "Z"))]
    # Handle in front
    fore = column([P(0.3455, 0.0265, 0.05, 0.0335, 0.007), P(0.3455, 0.0135, 0.0395, 0.0285, 0.009), P(0.3445, -0.0085, 0.0325, 0.0292, 0.0118), P(0.3435, -0.038, 0.0335, 0.0302, 0.0128), P(0.343, -0.0555, 0.0305, 0.0272, 0.0118)], m["polymer"], 3, 4, 0.003)
    paint(fore, m["stipple"], lambda p, n: -0.049 < p.z < 0.008 and abs(n.z) < 0.5, z=(-0.049, 0.008))
    parts += [fore, body([S(0.3205, 0.0215, axis + 0.0165, 0.0405, 0.009), S(0.3655, 0.0215, axis + 0.0165, 0.0405, 0.009)], m["park"], steps=3, cap=0.002)]
    stock = body([S(-0.306, -0.0575, 0.0525, 0.0325, 0.0115, 0.0335, 0.0135), S(-0.285, -0.0545, 0.0545, 0.0345, 0.0125, 0.0365, 0.0155), S(-0.235, -0.0265, 0.0585, 0.0345, 0.0125, 0.0365, 0.0145), S(-0.18, 0.0065, 0.0615, 0.0335, 0.0115, 0.0355, 0.0115), S(-0.121, 0.0205, 0.0605, 0.0345, 0.0085, 0.0365, 0.0065)], m["polymer"], 3, 4, 0.0015)
    cut(stock, prism([(-0.281, 0.0225), (-0.28, -0.0185), (-0.265, -0.0265), (-0.207, 0.0095), (-0.205, 0.0225), (-0.212, 0.0295), (-0.272, 0.0295)], 0.1, m["polymer"]))
    parts += [stock, pad(-0.306, -0.0585, 0.0535, 0.0335, m, thick=0.014, grooves=4, r=0.0125), post_sight(0.45, axis + 0.014, 0.0245, m), body([S(0.439, axis + 0.009, axis + 0.0165, 0.0165, 0.002), S(0.461, axis + 0.009, axis + 0.0165, 0.0165, 0.002)], m["park"]), notch_sight(-0.085, 0.0675, 0.0165, m, width=0.022)]
    return parts, (0, 0.559, axis), (0, 0.345, -0.02)


def taser(m):
    """Yellow shock device with an exchangeable cartridge in front."""
    shell_ = body([S(-0.0525, 0.0345, 0.0575, 0.0285, 0.0085, 0.0285, 0.007), S(-0.045, 0.0265, 0.0635, 0.0335, 0.0105, 0.0335, 0.007), S(-0.02, 0.0165, 0.0665, 0.0355, 0.0115, 0.0345, 0.006), S(0.05, 0.0165, 0.0675, 0.0355, 0.0115, 0.0345, 0.006), S(0.078, 0.0205, 0.0655, 0.0355, 0.0105, 0.0345, 0.006), S(0.0835, 0.0225, 0.0635, 0.0335, 0.0095, 0.0325, 0.006)], m["yellow"], 2, 4, 0.0012)
    cut(shell_, *[plate([(-0.012, 0.0335), (0.05, 0.0335), (0.062, 0.0445), (0.056, 0.0545), (-0.004, 0.0545), (-0.018, 0.0455)], 0.0045, None, 0.0004, 1, x=side * 0.0187) for side in (-1, 1)], *[box((side * 0.0175, -0.0425 + i * 0.0048, 0.046), (0.0036, 0.0019, 0.0165), None, 0.0) for side in (-1, 1) for i in range(4)])
    parts = [shell_, *[plate([(-0.01, 0.0345), (0.049, 0.0345), (0.06, 0.0447), (0.055, 0.0535), (-0.0035, 0.0535), (-0.0165, 0.0455)], 0.0016, m["stipple"], 0.0004, 1, x=side * 0.0168) for side in (-1, 1)]]
    parts += [pistol_grip(m, "yellow", "stipple", top=0.0255, bottom=-0.0805, lean=13, width=0.0312, depth=0.0455, neck=0.0325, tail=0.064), trigger_set(0.0222, 0.0185, m, "yellow", reach=0.0505, depth=0.0325, guard_width=0.0155, thick=0.0042, blade="polymer", flat_front=True), joint(-0.0385, 0.0575, 0.0765, 0.0575, 0.01765, m)]
    # Cartridge: two doors, two contacts, catches at the side
    parts += [body([S(0.0825, 0.0245, 0.0605, 0.0325, 0.004), S(0.1165, 0.0245, 0.0605, 0.0325, 0.004), S(0.1185, 0.0255, 0.0595, 0.0305, 0.004)], m["polymer"], steps=2)]
    for z in (0.0345, 0.0505):
        parts += [body([S(0.1165, z - 0.0062, z + 0.0062, 0.0225, 0.0016), S(0.1195, z - 0.0062, z + 0.0062, 0.0225, 0.0016)], m["white"], steps=2, cap=0.0004), box((0, 0.1198, z), (0.0155, 0.0006, 0.0011), m["dark"], 0.0)]
    for side in (-1, 1):
        parts += [body([S(0.088, 0.0365, 0.0485, 0.0032, 0.0012), S(0.1055, 0.0365, 0.0485, 0.0032, 0.0012)], m["polymer"], x=side * 0.0168), lathe([(0.1165, 0.0024), (0.1245, 0.0024), (0.1255, 0.0014)], 0.0425, m["steel"], side * 0.0132, sides=10)]
        parts += [box((side * 0.0187, 0.0915 + i * 0.0038, 0.0425), (0.0008, 0.0013, 0.0085), m["polymer"], 0.0002) for i in range(4)]
        parts += [slot_screw(-0.0285, 0.0285, 0.0168, m, 0.0026, side), slot_screw(0.069, 0.0275, 0.0172, m, 0.0026, side)]
        parts.append(lever([(-0.038, 0.0365), (-0.0225, 0.0365), (-0.02, 0.0415), (-0.0235, 0.0445), (-0.037, 0.0445)], 0.0182, m, side, 0.0032, "polymer", 2))
    # Light, laser, sights, small display at the rear
    parts += [body([S(0.056, 0.0085, 0.0185, 0.0185, 0.0035), S(0.081, 0.0085, 0.0185, 0.0185, 0.0035)], m["polymer"], steps=3), lathe([(0.0805, 0.0042), (0.0818, 0.0042), (0.0818, 0.0032), (0.0812, 0.003)], 0.0135, m["glass"], 0.0042, sides=14), lathe([(0.0805, 0.0024), (0.0818, 0.0024)], 0.0135, m["red"], -0.0048, sides=10)]
    parts += [body([S(-0.04, 0.0655, 0.0692, 0.0165, 0.0015), S(0.066, 0.0655, 0.0692, 0.0165, 0.0015)], m["polymer"]), notch_sight(-0.0315, 0.0685, 0.0056, m, "polymer", 0.0165), body([S(0.052, 0.0685, 0.0742, 0.0036, 0.0006, lean=0.25), S(0.061, 0.0685, 0.0735, 0.0036, 0.0006)], m["polymer"]), box((0, -0.0522, 0.0465), (0.0185, 0.0014, 0.0125), m["glass"], 0.0004)]
    slope = math.tan(math.radians(13))
    parts += [move(body([S(-0.0255, -0.0105, 0, 0.0305, 0.003), S(0.0215, -0.0105, 0, 0.0305, 0.003)], m["polymer"], steps=3), Matrix.Translation((0, -0.0105 - 0.069 * slope, -0.0795)) @ Matrix.Rotation(math.radians(-12), 4, "X")), number("taser", 0.022, 0.0442, 0.0062, 0.0177, m)]
    return parts, (0, 0.126, 0.0425), (-0.004, 0.0, -0.045)


# ---------- Close combat ----------

def _bar(path, sizes, material, sides=6, turn=0.5):
    """Bar with corners along a line in the side view. sizes are (half width, half height) at every point."""
    points = [Vector(p) for p in path]
    rings = []
    for i, point in enumerate(points):
        a, b = points[max(i - 1, 0)], points[min(i + 1, len(points) - 1)]
        way = (b - a).normalized()
        normal = Vector((-way.y, way.x))
        wide, high = sizes[i]
        ring_ = []
        for k in range(sides):
            for d in (-0.13, 0.13):
                angle = 2 * math.pi * (k + turn) / sides + d
                q = point + normal * high * math.sin(angle)
                ring_.append((wide * math.cos(angle), q.x, q.y))
        rings.append(ring_)
    return loft(rings, material, "bar")


def crowbar(m):
    """Six-sided steel bar, painted; both ends forged flat, bent hook with a slot for nails."""
    line = rounded([(-0.158, -0.0215), (-0.118, 0.0), (0.36, 0.0), (0.412, 0.0035), (0.434, 0.034), (0.424, 0.068), (0.398, 0.0835), (0.345, 0.0745)], 0.03, 5)
    sizes = []
    for i, p in enumerate(line):
        start, end = min(1, (p.x + 0.158) / 0.055), min(1, max(0, (len(line) - 1 - i) / 7))
        flat_ = min(start if p.x < 0 else 1, end if p.y > 0.05 else 1)
        sizes.append((0.0094 + 0.0042 * (1 - flat_), 0.0016 + 0.0078 * flat_))
    bar = _bar(line, sizes, m["paint"])
    paint(bar, m["steel"], lambda p, n: p.y < -0.128 or (p.z > 0.06 and p.y < 0.392))
    cut(bar, prism([(0.33, 0.05), (0.33, 0.1), (0.372, 0.1), (0.372, 0.05)], 0.0052, m["steel"]))
    # Wrapped with tape where it is held
    rows = [(-0.062, 0.0098)]
    for i in range(9):
        y = -0.06 + i * 0.0152
        rows += [(y, 0.0112), (y + 0.0132, 0.0118), (y + 0.0144, 0.0108)]
    return [bar, lathe([*rows, (0.0775, 0.0098)], 0, m["rubber"], sides=20)], (0, 0.434, 0.05), None


def axe(m):
    """Fire axe with a curved wooden handle. The painted head is thick at the eye and thin at the edge."""
    handle = body([S(-0.128, -0.0295, 0.0105, 0.0225, 0.0095), S(-0.112, -0.0305, 0.0145, 0.0255, 0.0115), S(-0.085, -0.0205, 0.0145, 0.0245, 0.0115), S(-0.045, -0.0145, 0.0135, 0.0235, 0.0112), S(0.02, -0.0145, 0.0148, 0.0242, 0.0115), S(0.12, -0.0132, 0.0138, 0.0232, 0.0108), S(0.24, -0.0128, 0.0142, 0.0222, 0.0102), S(0.34, -0.0145, 0.0155, 0.0215, 0.0095), S(0.43, -0.0155, 0.0162, 0.0212, 0.009)], m["wood"], 3, 5, 0.002)
    paint(handle, m["checker"], lambda p, n: -0.098 < p.y < 0.045 and abs(n.y) < 0.5, y=(-0.098, 0.045))
    # Sections from the spike at the top to the edge below: (z, half length, middle y, half width)
    rows = []
    for z, middle, long, wide in ((0.0785, 0.391, 0.0135, 0.0065), (0.0555, 0.391, 0.0215, 0.0125), (0.034, 0.3915, 0.0275, 0.0158), (0.0205, 0.392, 0.0302, 0.0182), (-0.0215, 0.392, 0.0302, 0.0178), (-0.036, 0.3925, 0.0292, 0.0125), (-0.0605, 0.3935, 0.0338, 0.0072), (-0.0905, 0.396, 0.0472, 0.0044), (-0.1085, 0.398, 0.0592, 0.0029)):
        rows.append([(a, middle + b, z) for a, b in outline(-long, long, 2 * wide, 2 * wide, min(wide, 0.004), min(wide, 0.004), 2)])
    head = loft(rows, m["paint"], "head")
    arc = []
    count = 13
    for i in range(count):
        t = -1 + 2 * i / (count - 1)
        arc.append((0.398 + 0.0615 * t, -0.1285 + 0.0165 * t * t))
    edge = loft([[(0.0029 * k, 0.398 + 0.0592 * (-1 + 2 * i / (count - 1)), -0.1085) for k in (-1, 1)] + [(0, *arc[i])] for i in range(count)], m["steel"], "edge")
    parts = [handle, head, edge, body([S(0.4285, -0.0095, 0.0105, 0.0075, 0.001), S(0.4335, -0.0095, 0.0105, 0.0045, 0.001)], m["steel"])]
    return parts, (0, 0.42, -0.1), None


def _handle(m, rows, material, pins_, half):
    """Two scales on a full tang with rivets."""
    parts = [body(rows, m[material], 3, 5, 0.0018)]
    for y, z in pins_:
        parts += [move(lathe([(-0.002, 0.0044), (0.0008, 0.0044), (0.0012, 0.0036), (0.0012, 0.0021), (0.0004, 0.002)], 0, m["brass"], sides=16), Matrix.Translation((side * half, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z")) for side in (-1, 1)]
    return parts


def machete(m):
    """Broad blade with a ground edge and a groove, wooden scales with brass rivets."""
    edge = [(0.459, 0.0035), (0.452, -0.0145), (0.4325, -0.0305), (0.4, -0.0382), (0.34, -0.0372), (0.24, -0.0282), (0.14, -0.0205), (0.078, -0.0185)]
    back = [(0.058, -0.004), (0.058, 0.0165), (0.15, 0.0182), (0.3, 0.0215), (0.395, 0.0255), (0.438, 0.0205)]
    blade = _ground(m["park"], back, edge, 0.0016, 0.0125)
    cut(blade, *[slot(0.21, 0.0085, 0.2, 0.0048, x=side * 0.0054, depth=0.0086) for side in (-1, 1)], slot(0.418, 0.0085, 0.0075, 0.0075, depth=0.02))
    _dark_blade(blade, m)
    rows = [S(-0.0885, -0.0275, 0.0085, 0.0215, 0.0085), S(-0.074, -0.0282, 0.0165, 0.0258, 0.0112), S(-0.055, -0.0185, 0.0185, 0.0262, 0.0118), S(-0.02, -0.0158, 0.0165, 0.0258, 0.0118), S(0.015, -0.0175, 0.0178, 0.0262, 0.0118), S(0.045, -0.0158, 0.0178, 0.0252, 0.0112), S(0.0645, -0.0192, 0.0182, 0.0225, 0.0098)]
    return [blade, _handle(m, rows, "wood", ((0.04, 0.0), (-0.004, 0.0), (-0.05, 0.0)), 0.0122), body([S(0.063, -0.0215, 0.0205, 0.0165, 0.003), S(0.0695, -0.0205, 0.0195, 0.0125, 0.003)], m["steel"], steps=3)], (0, 0.45, 0.0), None


def _dark_blade(blade, m):
    """Black finish against reflections, only the bevel that was ground afterwards is bright."""
    paint(blade, m["steel"], lambda p, n: 0.3 < abs(n.x) < 0.9985)
    return blade


def _ground(material, back, edge, half, height):
    """Blade: flat sides, then a bevel of the given height down to the sharp edge."""
    bm = bmesh.new()
    edge = [tuple(p) for p in curve(edge)]
    count = len(edge)
    rim = [bm.verts.new((0, *p)) for p in edge]
    sides = []
    for side in (-1, 1):
        inner = []
        for i, p in enumerate(edge):
            a, b = Vector(edge[max(i - 1, 0)]), Vector(edge[min(i + 1, count - 1)])
            way = (b - a).normalized()
            # The bevel gets narrower towards the point.
            depth = height * min(1.0, 0.25 + 0.12 * i)
            inner.append(bm.verts.new((side * half, p[0] + way.y * depth, p[1] - way.x * depth)))
        spine = [bm.verts.new((side * half * (0.55 if i in (len(back) - 1,) else 1), *p)) for i, p in enumerate(back)]
        sides.append((inner, spine))
        bm.faces.new([*inner, *spine])
        for i in range(count - 1):
            bm.faces.new((rim[i], rim[i + 1], inner[i + 1], inner[i]))
    (inner0, spine0), (inner1, spine1) = sides
    loop0, loop1 = [inner0[-1], *spine0, inner0[0]], [inner1[-1], *spine1, inner1[0]]
    for i in range(len(loop0) - 1):
        bm.faces.new((loop0[i], loop0[i + 1], loop1[i + 1], loop1[i]))
    bm.faces.new((rim[-1], inner0[-1], inner1[-1]))
    bm.faces.new((rim[0], inner1[0], inner0[0]))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    outwards(bm)
    mesh = bpy.data.meshes.new("blade")
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("blade", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(material)
    return item


def butter_knife(m):
    """Old table knife: thin blade without an edge, round tip, a short neck and a worn wooden handle with two pins."""
    edge = [(0.1905, 0.0074), (0.1943, 0.0028), (0.1935, -0.0035), (0.1885, -0.0092), (0.1775, -0.0124), (0.155, -0.0128), (0.115, -0.0108), (0.082, -0.0082), (0.068, -0.0052)]
    back = [(0.05, -0.0042), (0.05, 0.0042), (0.07, 0.0052), (0.115, 0.0068), (0.16, 0.0086), (0.176, 0.0093), (0.1845, 0.0091)]
    blade = _ground(m["steel"], back, edge, 0.00085, 0.0035)
    rows = [S(-0.0665, -0.0085, 0.0085, 0.0125, 0.0055), S(-0.0615, -0.0112, 0.0112, 0.0165, 0.0078), S(-0.042, -0.0118, 0.0112, 0.0168, 0.0082), S(-0.012, -0.0098, 0.0098, 0.0152, 0.0074), S(0.018, -0.0092, 0.0092, 0.0142, 0.0068), S(0.043, -0.0084, 0.0084, 0.0128, 0.0062), S(0.0475, -0.0078, 0.0078, 0.0118, 0.0056)]
    neck = body([S(0.0465, -0.0082, 0.0082, 0.0122, 0.0058), S(0.0525, -0.0078, 0.0078, 0.0108, 0.005), S(0.0585, -0.0062, 0.0062, 0.0046, 0.0022), S(0.073, -0.0066, 0.0062, 0.0021, 0.001)], m["steel"], steps=4)
    return [blade, _handle(m, rows, "wood", ((0.026, 0.0), (-0.034, 0.0)), 0.0078), neck], (0, 0.194, 0.0), None


def throwing_knife(m):
    """Throwing knife out of one piece of steel: point like a leaf, a hole at the end, cord around the handle."""
    rows = []
    for y, wide in ((0.04, 0.0072), (0.046, 0.0074), (0.056, 0.0092), (0.07, 0.0122), (0.084, 0.0144), (0.096, 0.0152), (0.108, 0.0148), (0.122, 0.0128), (0.136, 0.0094), (0.147, 0.0056), (0.155, 0.0022), (0.1585, 0.0004)):
        # Both edges are ground, in the middle the steel keeps its full thickness.
        flat_, thick = wide * 0.45, 0.0021 * min(1, 0.25 + wide / 0.012)
        rows.append([(0, y, -wide), (thick, y, -flat_), (thick, y, flat_), (0, y, wide), (-thick, y, flat_), (-thick, y, -flat_)])
    blade = loft(rows, m["steel"], "blade")
    tang = plate([(0.046, 0.0074), (0.046, -0.0074), (-0.02, -0.0084), (-0.066, -0.0112), (-0.074, -0.0078), (-0.074, 0.0078), (-0.066, 0.0112), (-0.02, 0.0084)], 0.0042, m["steel"], 0.0014, 3)
    cut(tang, slot(-0.0625, 0.0, 0.0085, 0.0085, depth=0.02))
    rows = [(-0.049, 0.0074)]
    for i in range(18):
        y = -0.0485 + i * 0.0048
        rows += [(y + 0.0004, 0.0078), (y + 0.0024, 0.0085), (y + 0.0044, 0.0078)]
    cord = lathe([*rows, (0.0385, 0.0074)], 0, m["rubber"], sides=18)
    # The cord lies around a flat piece of steel.
    for vertex in cord.data.vertices:
        vertex.co.x *= 0.62
        vertex.co.z *= 1.12
    return [blade, tang, cord], (0, 0.158, 0.0), None


def knife(m):
    """Field knife: ground blade with a groove, small teeth at the rear of the back, rough handle."""
    edge = [(0.2365, -0.0035), (0.2255, -0.0088), (0.2075, -0.0128), (0.18, -0.0152), (0.13, -0.0162), (0.076, -0.0158)]
    back = [(0.056, -0.0035), (0.056, 0.0142), (0.13, 0.0142), (0.176, 0.0135), (0.205, 0.0078), (0.226, 0.0012)]
    blade = _ground(m["park"], back, edge, 0.0021, 0.0112)
    cut(blade, *[slot(0.115, 0.0065, 0.09, 0.0042, x=side * 0.0058, depth=0.0088) for side in (-1, 1)], *[prism([(0.066 + i * 0.0055, 0.016), (0.0685 + i * 0.0055, 0.0118), (0.0702 + i * 0.0055, 0.016)], 0.02, m["steel"]) for i in range(7)])
    _dark_blade(blade, m)
    rows = [S(-0.066, -0.0125, 0.0125, 0.0205, 0.0085), S(-0.056, -0.0142, 0.0148, 0.0238, 0.0108), S(-0.03, -0.0138, 0.0135, 0.0242, 0.0112), S(-0.008, -0.0162, 0.0142, 0.0252, 0.0118), S(0.014, -0.0138, 0.0145, 0.0242, 0.0112), S(0.034, -0.0162, 0.0142, 0.0238, 0.0108), S(0.0485, -0.0138, 0.0135, 0.0215, 0.0098)]
    handle = body(rows, m["polymer"], 3, 5, 0.0015)
    paint(handle, m["checker_dark"], lambda p, n: -0.05 < p.y < 0.036 and abs(n.y) < 0.5, y=(-0.05, 0.036))
    guard = body([S(0.0475, -0.0285, 0.0235, 0.0125, 0.0035), S(0.0545, -0.0285, 0.0235, 0.0125, 0.0035)], m["park"], steps=3)
    cut(guard, lathe([(0.03, 0.0021), (0.07, 0.0021)], -0.0232, None, sides=10))
    return [blade, handle, guard, body([S(-0.0755, -0.0112, 0.0112, 0.0165, 0.006), S(-0.0655, -0.0125, 0.0125, 0.0205, 0.0075)], m["park"], steps=4), lathe([(-0.079, 0.0028), (-0.0785, 0.0042), (-0.075, 0.0048)], 0, m["park"], sides=6)], (0, 0.236, 0.0), None
