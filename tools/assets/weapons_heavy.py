"""Machine guns of the base game. Own designs: each one mixes features that are common in its class."""
import math

from mathutils import Matrix, Vector

from weapon_parts import *  # noqa: F403


def carrying_handle(m, y, z, height, length, material="polymer", radius=0.0092):
    """Handle on a bent steel strut, turned to the left a little."""
    parts = [strip(rounded([(y - 0.004, z - 0.004), (y + 0.004, z + height * 0.72), (y + 0.02, z + height), (y + 0.034, z + height + 0.0015)], 0.012, 4), 0.0095, 0.0052, m["park"], 0.0014),
             lathe([(y + 0.028, radius * 0.6), (y + 0.0285, radius * 0.92), (y + 0.034, radius), (y + 0.034 + length * 0.5, radius * 1.1), (y + 0.028 + length, radius), (y + 0.032 + length, radius * 0.8), (y + 0.0325 + length, radius * 0.4)], z + height, m[material], sides=22)]
    for i in range(5):
        k = y + 0.044 + i * (length - 0.024) / 4
        parts.append(lathe([(k - 0.0022, radius), (k - 0.0014, radius * 1.17), (k + 0.0014, radius * 1.17), (k + 0.0022, radius)], z + height, m[material], sides=22))
    return move(parts, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(-14), 4, "Y") @ Matrix.Translation((0, 0, -z)))


def cone_hider(m, y0, y1, r0, r1, axis, bore_radius, slots=5):
    """Muzzle that opens like a funnel, with long slots."""
    tip = lathe([(y0, r0), (y0 + 0.001, r0 + 0.0012), (y0 + 0.012, r0 + 0.0012), (y0 + 0.013, r0), (y0 + 0.018, r0), (y1 - 0.004, r1), (y1 - 0.0008, r1), (y1, r1 - 0.0008)], axis, m["park"], sides=30)
    middle, length = (y0 + 0.018 + y1) / 2, y1 - y0 - 0.03
    cut(tip, lathe([(y0 + 0.02, bore_radius * 1.5), (y1 + 0.002, r1 * 0.74)], axis, None, sides=24), *[around(slot(middle, axis, length, 0.0044, x=r0 + 0.002, depth=r0 * 1.2), i * 360 / slots, axis) for i in range(slots)])
    return [tip, lathe([(y0 + 0.012, bore_radius * 1.4), (y0 + 0.0215, bore_radius * 1.4), (y0 + 0.0215, bore_radius), (y0 + 0.01, bore_radius)], axis, m["dark"], sides=18)]


def drum_window(m, cy, cz, r, length, count, radius, material, side):
    """Small window on the left side of a drum that follows its curve, behind it the last cartridges. side: degrees below the middle."""
    step = 2.25 * radius / r
    parts = []

    def at(angle, item):
        parts.append(move(item, Matrix.Translation((0, cy, cz)) @ Matrix.Rotation(math.radians(180 - side) + angle, 4, "Y")))

    fine = max(1, round(step * r / 0.007))
    for i in range(count * fine):
        # The floor and the short sides of the frame are made of small pieces, so that they lie flat on the round shell.
        angle, wide = ((i + 0.5) / fine - count / 2) * step, step * r / fine * 1.06
        at(angle, box((r - 0.0025, 0, 0), (0.0062, length * 2, wide), m["dark"], 0.0))
        for end in (-1, 1):
            at(angle, box((r - 0.0008, end * (length + 0.0011), 0), (0.0048, 0.0024, wide), m["steel"], 0.0))
    for end in (-1, 1):
        at(end * (count / 2 * step + 0.0011 / r), box((r - 0.0008, 0, 0), (0.0048, length * 2 + 0.0046, 0.0024), m["steel"], 0.0004))
    for i in range(count):
        at((i - (count - 1) / 2) * step, lathe([(-length + 0.0015, radius * 0.94), (-length + 0.003, radius), (length - 0.0015, radius)], 0, m[material], r - radius + 0.0022, sides=14))
    return parts


def mg_light(m):
    """Rifle-like machine gun with a big drum below, thick barrel and bipod."""
    axis = 0.0575
    receiver = body([S(-0.132, 0.0305, 0.0745, 0.0365, 0.0085, 0.0385, 0.002), S(-0.122, 0.0295, 0.0795, 0.0395, 0.0095, 0.0405, 0.002), S(0.144, 0.0295, 0.0795, 0.0395, 0.0095, 0.0405, 0.002), S(0.153, 0.0305, 0.0785, 0.0375, 0.0095, 0.0385, 0.002)], m["park"], steps=3)
    cut(receiver, *[slot(-0.062, 0.0545, 0.076, 0.0115, x=side * 0.0215, depth=0.0045) for side in (-1, 1)], slot(0.03, 0.0695, 0.13, 0.0062, x=0.0212, depth=0.008))
    parts = [ejection_port(receiver, 0.024, 0.096, 0.0455, 0.0635, 0.0201, m, cover=False, r=0.002, split=0.72), charging_knob(0.042, 0.0695, 0.0155, m, 1, 0.027, "steel"), box((0.0172, 0.0, 0.0695), (0.0008, 0.064, 0.0056), m["dark"], 0.0), number("mg_light", 0.02, 0.0525, 0.007, 0.0203, m)]
    parts += [lever([(0.084, 0.0405), (0.128, 0.0405), (0.128, 0.0445), (0.088, 0.0445)], 0.0205, m, 1, 0.0022)]
    lower = body([S(-0.124, 0.0205, 0.0305, 0.0345, 0.0015, 0.0305, 0.005), S(-0.07, 0.0128, 0.0305, 0.0365, 0.0015, 0.0325, 0.006), S(-0.02, 0.0112, 0.0305, 0.0365, 0.0015, 0.0325, 0.005), S(0.15, 0.0112, 0.0305, 0.0365, 0.0015, 0.0325, 0.005)], m["park"], steps=2)
    parts += [lower, joint(-0.122, 0.0302, 0.15, 0.0302, 0.0203, m), selector(-0.016, 0.0225, 0.0174, m, -90, 0.022), pin(0.013, 0.021, 0.0174, m, 0.0026), pin(0.046, 0.021, 0.0174, m, 0.0026), pin(-0.1, 0.0245, 0.017, m, 0.0038), pin(0.138, 0.0225, 0.0174, m, 0.0038), button(0.0715, 0.0195, 0.0172, m, 1, 0.009, 0.0085)]
    parts += [grip(m, "olive", 0.0175, 0.107, 17, 0.0305, 0.0435, "olive_stipple"), trigger_set(0.0178, 0.0112, m, "park", 0.0072, 0.0335, 0.0605, 0.003, 0.0145, "steel")]
    # Drum: the cartridges lie along the barrel, so it is round from the front and narrow from the side. Two pressed halves with ribs like a star, a neck above
    cy, cz, r = 0.1115, -0.0945, 0.0665
    neck = body([S(cy - 0.0272, -0.0405, 0.014, 0.0315, 0.004), S(cy + 0.0272, -0.0405, 0.014, 0.0315, 0.004)], m["park"], cap=0.002)
    parts += [neck, lever([(cy - 0.034, 0.0115), (cy - 0.0285, 0.0115), (cy - 0.0295, -0.0125), (cy - 0.0345, -0.0175)], 0.0, m, 1, 0.0145, "steel"), *drum_window(m, cy, cz, r, 0.021, 5, 0.0046, "brass", 28)]
    for end in (-1, 1):
        half = lathe([(0.0008, r + 0.0018), (0.0028, r + 0.0018), (0.0032, r), (0.0235, r - 0.0008), (0.0272, r - 0.0042), (0.0285, r - 0.0095), (0.0285, 0.049), (0.0264, 0.0465), (0.0264, 0.0255), (0.0292, 0.0235), (0.0302, 0.0215), (0.0302, 0.009), (0.029, 0.0085)], 0, m["park"], sides=48)
        turn = Matrix.Translation((0, cy, cz)) @ Matrix.Rotation(math.radians(0 if end > 0 else 180), 4, "Z")
        parts.append(move(half, turn))
        for i in range(8):
            rib = box((0, 0.0274, 0.038), (0.0064, 0.0036, 0.019), m["park"], 0.0014)
            parts.append(move(rib, turn @ Matrix.Rotation(math.radians(45 * i + 22), 4, "Y")))
        parts.append(move(lathe([(0.028, 0.0058), (0.0314, 0.0058), (0.032, 0.0048)], 0, m["steel"], sides=16), turn))
    # Stock and guard of olive plastic
    stock = body([S(-0.346, -0.0755, 0.0615, 0.0355, 0.0125, 0.0365, 0.0145), S(-0.32, -0.0715, 0.0635, 0.0385, 0.0135, 0.0405, 0.0165), S(-0.255, -0.0395, 0.0665, 0.0385, 0.0135, 0.0405, 0.0165), S(-0.205, 0.0005, 0.0685, 0.0375, 0.0125, 0.0395, 0.0135), S(-0.165, 0.0165, 0.0705, 0.0375, 0.0115, 0.0385, 0.0105), S(-0.126, 0.0225, 0.0735, 0.0385, 0.0105, 0.0385, 0.0085)], m["olive"], 4, 4, 0.0015)
    cut(stock, *[slot(-0.268, 0.0135, 0.078, 0.0215, x=side * 0.0225, depth=0.0095, r=0.008) for side in (-1, 1)])
    parts += [stock, pad(-0.346, -0.0775, 0.0625, 0.0365, m, thick=0.016, grooves=4, r=0.0135), sling_eye(-0.302, -0.0655, m, turn=-24)]
    guard = body([S(0.153, 0.0085, 0.0535, 0.0415, 0.0045, 0.0415, 0.0135), S(0.17, 0.0045, 0.0555, 0.0475, 0.0055, 0.0475, 0.0165), S(0.33, 0.0065, 0.0555, 0.0465, 0.0055, 0.0465, 0.0165), S(0.36, 0.0135, 0.0535, 0.0405, 0.0045, 0.0405, 0.0135)], m["olive"], 2, 4, 0.002)
    cut(guard, *[box((side * 0.0238, 0.25, 0.0195 + i * 0.0075), (0.0052, 0.13, 0.0032), None, 0.0) for side in (-1, 1) for i in range(3)], *[slot(0.19 + i * 0.026, 0.0465, 0.0155, 0.0055, depth=0.1) for i in range(6)])
    shield = body([S(0.153, 0.0505, 0.0815, 0.0325, 0.0125, 0.0385, 0.001), S(0.352, 0.0505, 0.0795, 0.0305, 0.0125, 0.0365, 0.001)], m["park"], steps=4)
    cut(shield, body([S(0.14, 0.045, 0.0795, 0.0285, 0.011, 0.0345, 0.001), S(0.37, 0.045, 0.0775, 0.0265, 0.011, 0.0325, 0.001)], m["park"], steps=3), *[slot(0.18 + i * 0.03, 0.0665, 0.0205, 0.0072, depth=0.1) for i in range(6)])
    parts += [guard, shield, barrel([(0.14, 0.0165), (0.2, 0.0152), (0.45, 0.0132), (0.57, 0.0122)], axis, m["park"], 0.0045, sides=30), lathe([(0.35, 0.0078), (0.4555, 0.0078)], 0.0325, m["park"], sides=18), move(gas_block(0.4425, 0, 0.0225, m, 0.0138, 0.034), Matrix.Translation((0, 0, axis)) @ Matrix.Rotation(math.pi, 4, "Y"))]
    parts += [cone_hider(m, 0.565, 0.63, 0.0128, 0.0172, axis, 0.0046), carrying_handle(m, 0.168, 0.0785, 0.0465, 0.086), bipod(m, 0.482, 0.0315, 0.215, 0.032)]
    parts += [lathe([(0.47, 0.0142), (0.471, 0.0155), (0.493, 0.0155), (0.494, 0.0142)], axis, m["park"], sides=28), body([S(0.51, axis + 0.009, 0.0855, 0.0085, 0.0014, 0.0145, 0.0014, 0.14), S(0.532, axis + 0.009, 0.0855, 0.0085, 0.0014, 0.0145, 0.0014, -0.14)], m["park"]), post_sight(0.521, 0.0845, 0.0215, m), lathe([(0.507, 0.0132), (0.508, 0.0142), (0.534, 0.0142), (0.535, 0.0132)], axis, m["park"], sides=28)]
    parts += [rail(-0.118, 0.142, 0.0795, m["metal"]), aperture_sight(-0.092, 0.0875, 0.0185, m)]
    return parts, (0, 0.632, axis), (0, 0.256, 0.006)


def mg_medium(m):
    """Belt-fed machine gun with a box of cartridges at the side, lid, heat shield and a handle for the barrel."""
    axis = 0.0555
    receiver = body([S(-0.152, 0.0125, 0.0735, 0.0455, 0.0035, 0.0465, 0.004), S(-0.142, 0.0085, 0.0775, 0.0495, 0.0035, 0.0505, 0.004), S(-0.03, 0.0035, 0.0775, 0.0495, 0.0035, 0.0505, 0.004), S(0.16, 0.0025, 0.0775, 0.0495, 0.0035, 0.0505, 0.004), S(0.17, 0.0055, 0.0755, 0.0465, 0.0035, 0.0465, 0.004)], m["park"], steps=2)
    cut(receiver, *[slot(-0.085, 0.0465, 0.09, 0.0145, x=side * 0.0262, depth=0.0045, r=0.004) for side in (-1, 1)], slot(0.07, 0.0285, 0.15, 0.0072, x=0.0262, depth=0.009), box((-0.02, 0.083, 0.0685), (0.018, 0.062, 0.021), None, 0.0))
    parts = [ejection_port(receiver, 0.046, 0.128, 0.0445, 0.0655, 0.0252, m, cover=False, r=0.003, split=0.7), box((0.0208, 0.05, 0.0285), (0.0008, 0.12, 0.0066), m["dark"], 0.0), charging_knob(0.102, 0.0285, 0.0195, m, 1, 0.032), number("mg_medium", -0.02, 0.0615, 0.0075, 0.0253, m), box((-0.0195, 0.083, 0.0585), (0.012, 0.06, 0.0015), m["steel"], 0.0003)]
    for side in (-1, 1):
        for y, z in ((-0.128, 0.0225), (-0.04, 0.0165), (0.03, 0.0125), (0.15, 0.0165), (0.15, 0.0655), (-0.128, 0.0665)):
            parts.append(sideways_peg(side, y, z, 0.0251, 0.0032, m["steel"], 12, 0.0009))
    # Lid with stiffening ribs on a hinge
    lid = body([S(-0.092, 0.0775, 0.0885, 0.0345, 0.0065, 0.0485, 0.001), S(-0.078, 0.0775, 0.0965, 0.0385, 0.0085, 0.0495, 0.001), S(0.12, 0.0775, 0.0985, 0.0385, 0.0085, 0.0495, 0.001), S(0.146, 0.0775, 0.0905, 0.0345, 0.0065, 0.0485, 0.001)], m["park"], steps=3)
    cut(lid, *[body([S(-0.05, 0.0965, 0.11, 0.0072, 0.0016), S(0.105, 0.0965, 0.11, 0.0072, 0.0016)], m["park"], x=x, steps=2) for x in (-0.011, 0.011)])
    parts += [lid, joint(-0.09, 0.0776, 0.146, 0.0776, 0.0252, m, 0.0011), peg((0, 0.1555, 0.0825), 0.0048, 0.044, m["steel"], sides=16), body([S(0.147, 0.0765, 0.0875, 0.0285, 0.003), S(0.1635, 0.0765, 0.0875, 0.0285, 0.003)], m["park"]), body([S(-0.1035, 0.0775, 0.0865, 0.0265, 0.003), S(-0.0885, 0.0775, 0.0905, 0.0265, 0.003)], m["park"])]
    parts += [body([S(-0.066, 0.0945, 0.1005, 0.0245, 0.002), S(-0.02, 0.0955, 0.1015, 0.0245, 0.002)], m["park"]), aperture_sight(-0.043, 0.1, 0.0265, m)]
    # Trigger unit and grip
    parts += [body([S(-0.062, -0.0015, 0.0075, 0.0265, 0.002, 0.0245, 0.004), S(0.082, -0.0045, 0.0075, 0.0265, 0.002, 0.0245, 0.004)], m["park"]), grip(m, "polymer", 0.0115, 0.108, 15, 0.0315, 0.0455, "stipple", beaver=False), trigger_set(0.0185, -0.0035, m, "park", 0.0078, 0.0325, 0.0565, 0.0032, 0.0155, "steel"), selector(-0.026, 0.0145, 0.0252, m, -70, 0.021), pin(0.045, 0.0015, 0.0131, m, 0.003), pin(-0.048, 0.0025, 0.0131, m, 0.003)]
    stock = body([S(-0.364, -0.0815, 0.0665, 0.0365, 0.0125, 0.0385, 0.0155), S(-0.335, -0.0775, 0.0695, 0.0405, 0.0145, 0.0425, 0.0175), S(-0.265, -0.0405, 0.0735, 0.0415, 0.0145, 0.0435, 0.0175), S(-0.215, -0.0005, 0.0745, 0.0415, 0.0135, 0.0435, 0.0145), S(-0.178, 0.0085, 0.0735, 0.0435, 0.0095, 0.0445, 0.0095), S(-0.148, 0.0085, 0.0725, 0.0455, 0.0045, 0.0465, 0.0055)], m["polymer"], 4, 4, 0.0015)
    cut(stock, *[slot(-0.285, 0.0125, 0.086, 0.0235, x=side * 0.0245, depth=0.0105, r=0.009) for side in (-1, 1)])
    parts += [stock, pad(-0.364, -0.0835, 0.0675, 0.0385, m, thick=0.018, grooves=5, r=0.014), sling_eye(-0.315, -0.0665, m, turn=-26)]
    # Heavy barrel with its shield, gas tube below
    shield = body([S(0.186, 0.0655, 0.0875, 0.0315, 0.0105, 0.0405, 0.001), S(0.47, 0.0655, 0.0845, 0.0285, 0.0105, 0.0375, 0.001)], m["park"], steps=4)
    cut(shield, body([S(0.18, 0.06, 0.0855, 0.0275, 0.009, 0.0365, 0.001), S(0.48, 0.06, 0.0825, 0.0245, 0.009, 0.0335, 0.001)], m["park"], steps=3), *[box((x, 0.216 + i * 0.0315, 0.086), (0.0075, 0.021, 0.014), None, 0.0015) for i in range(8) for x in (-0.0065, 0.0065)])
    parts += [shield, barrel([(0.165, 0.0212), (0.188, 0.0212), (0.189, 0.0172), (0.3, 0.0162), (0.632, 0.0142)], axis, m["park"], 0.0052, sides=32), lathe([(0.165, 0.0105), (0.49, 0.0105)], 0.0215, m["park"], sides=22), lathe([(0.486, 0.0122), (0.487, 0.0135), (0.522, 0.0135), (0.523, 0.0118), (0.532, 0.0098)], 0.0215, m["steel"], sides=20)]
    parts += [body([S(0.482, 0.0105, 0.0725, 0.0255, 0.009, 0.0285, 0.009), S(0.512, 0.0105, 0.0725, 0.0255, 0.009, 0.0285, 0.009)], m["park"], steps=4), pin(0.497, 0.0385, 0.0136, m, 0.003), body([S(0.17, 0.0085, 0.0405, 0.0385, 0.006), S(0.186, 0.0105, 0.0405, 0.0345, 0.006)], m["park"], steps=3)]
    parts += [cone_hider(m, 0.625, 0.698, 0.0148, 0.0205, axis, 0.0054, 6), carrying_handle(m, 0.196, 0.0845, 0.0585, 0.104, radius=0.0102), bipod(m, 0.545, 0.0265, 0.25, 0.036)]
    parts += [lathe([(0.533, 0.0152), (0.534, 0.0165), (0.557, 0.0165), (0.558, 0.0152)], axis, m["park"], sides=28), lathe([(0.572, 0.0148), (0.573, 0.0158), (0.603, 0.0158), (0.604, 0.0148)], axis, m["park"], sides=28), body([S(0.576, axis + 0.011, 0.0955, 0.0085, 0.0014, 0.0155, 0.0014, 0.12), S(0.6, axis + 0.011, 0.0955, 0.0085, 0.0014, 0.0155, 0.0014, -0.12)], m["park"]), post_sight(0.588, 0.0945, 0.0305, m)]
    # Handle for the left hand below the gas tube
    front = column([P(0.2555, 0.0105, 0.052, 0.0305, 0.007), P(0.2555, -0.0025, 0.0405, 0.0292, 0.0095), P(0.254, -0.028, 0.0335, 0.0305, 0.0125), P(0.2525, -0.062, 0.0345, 0.0315, 0.0135), P(0.252, -0.079, 0.0315, 0.0285, 0.0125)], m["polymer"], 3, 4, 0.003)
    paint(front, m["stipple"], lambda p, n: -0.072 < p.z < -0.008 and abs(n.z) < 0.5, z=(-0.072, -0.008))
    parts += [front, body([S(0.215, 0.0075, 0.0145, 0.0305, 0.003), S(0.296, 0.0075, 0.0145, 0.0305, 0.003)], m["park"])]
    # Box with the belt at the left
    box_ = body([S(0.0285, -0.128, -0.0085, 0.082, 0.006, 0.082, 0.008), S(0.149, -0.128, -0.0085, 0.082, 0.006, 0.082, 0.008)], m["olive"], steps=3, cap=0.0025, x=-0.0205)
    cut(box_, *[body([S(0.046, z - 0.005, z + 0.005, 0.0042, 0.0018), S(0.132, z - 0.005, z + 0.005, 0.0042, 0.0018)], m["olive"], x=x, steps=2) for x in (-0.0622, 0.0212) for z in (-0.045, -0.0685, -0.092)])
    # It hangs so far in front that the fingers of the firing hand have room.
    parts += [shift(item, y=0.037) for item in [box_, body([S(0.0265, -0.0145, -0.004, 0.0855, 0.004), S(0.151, -0.0145, -0.004, 0.0855, 0.004)], m["olive"], x=-0.0205), body([S(0.1495, -0.052, -0.0205, 0.0185, 0.002), S(0.1545, -0.052, -0.0205, 0.0185, 0.002)], m["steel"], x=-0.0205), wire(rounded3_box(-0.0205, 0.158, -0.0165), 0.0016, m["steel"], 8)]]
    parts += [plate([(0.054, -0.006), (0.112, -0.006), (0.112, 0.056), (0.106, 0.0635), (0.06, 0.0635), (0.054, 0.056)], 0.0026, m["park"], 0.0008, 1, x=-0.0545)]
    for i in range(9):
        # Cartridges on their way from the box into the gun, joined by steel links
        t = i / 8
        x, z = -0.0425 + 0.0215 * t ** 1.6, -0.0025 + 0.0665 * t
        parts += [lathe([(0.056, 0.0044), (0.0565, 0.0057), (0.058, 0.0057), (0.0585, 0.0048), (0.0598, 0.0055), (0.0935, 0.0052), (0.0985, 0.0036), (0.105, 0.0035)], z, m["brass"], x, sides=14), lathe([(0.1045, 0.0034), (0.1105, 0.0029), (0.1165, 0.0006)], z, m["steel"], x, sides=10), lathe([(0.069, 0.0052), (0.0692, 0.0063), (0.0838, 0.0061), (0.084, 0.0051)], z, m["park"], x, sides=12)]
    return parts, (0, 0.7, axis), (0, 0.255, -0.03)


def rounded3_box(x, y, z, width=0.024, height=0.0115):
    """Bow of thin wire on the front of the box."""
    return [Vector(p) for p in ((x - width / 2, y - 0.005, z), (x - width / 2, y, z - 0.002), (x - width / 2 + 0.002, y + 0.001, z - height), (x + width / 2 - 0.002, y + 0.001, z - height), (x + width / 2, y, z - 0.002), (x + width / 2, y - 0.005, z))]


def mg_heavy(m):
    """Six turning barrels and an electric motor, carried with a handle on top."""
    z = 0.035
    # Housing of the gears: cast rings with screws, cooling ribs on the motor
    rows = [(-0.122, 0.036), (-0.121, 0.0445), (-0.118, 0.0465), (-0.106, 0.0465), (-0.105, 0.0445), (-0.052, 0.0445), (-0.051, 0.0485), (-0.041, 0.0485), (-0.04, 0.0445), (0.058, 0.0445), (0.059, 0.0495), (0.078, 0.0495), (0.079, 0.0465), (0.0985, 0.0465), (0.1005, 0.0445)]
    housing = lathe(rows, z, m["metal"], sides=40)
    cut(housing, *[around(slot(0.009, z, 0.072, 0.0135, x=0.0455, depth=0.0085), a, z) for a in (-25, 25, 155, 205)])
    parts = [housing, body([S(-0.098, z - 0.029, z + 0.029, 0.1, 0.006), S(0.05, z - 0.029, z + 0.029, 0.1, 0.006)], m["metal"], steps=2, cap=0.003)]
    motor = [(-0.198, 0.0165), (-0.1965, 0.0272), (-0.194, 0.0292)]
    for i in range(8):
        y = -0.19 + i * 0.0082
        motor += [(y, 0.0292), (y + 0.0008, 0.0318), (y + 0.0044, 0.0318), (y + 0.0052, 0.0292)]
    parts += [lathe([*motor, (-0.121, 0.0292)], z, m["park"], sides=32), lathe([(-0.2065, 0.0085), (-0.2055, 0.0125), (-0.197, 0.0135)], z, m["park"], sides=20)]
    for i in range(8):
        a = math.radians(45 * i + 22.5)
        parts.append(lathe([(0.0985, 0.0036), (0.1015, 0.0036), (0.1022, 0.003)], z + 0.039 * math.sin(a), m["steel"], 0.039 * math.cos(a), sides=6))
    # Plates and screws at the side, name plate
    for side in (-1, 1):
        for y in (-0.088, 0.04):
            for h in (-0.0205, 0.0205):
                parts.append(bolt_head(y, z + h, 0.0499, m, 0.0036, side))
    parts += [marking_plate(m, "mg_heavy", -0.024, z + 0.004, 0.0503)]
    parts += [grip(m, "polymer", 0.0045, 0.108, 13, 0.0315, 0.0455, "stipple", beaver=False), trigger_set(0.0185, -0.0055, m, "park", 0.0078, 0.0325, 0.0545, 0.0036, 0.0155, "steel"), body([S(-0.062, -0.0065, 0.0125, 0.0335, 0.004), S(0.086, -0.0065, 0.0125, 0.0335, 0.004)], m["metal"], steps=2)]
    # Barrels on three star shaped holders and a core
    parts += [lathe([(0.1, 0.0135), (0.6, 0.0135), (0.606, 0.0105), (0.612, 0.0105)], z, m["park"], sides=20)]
    for y0, y1, r in ((0.1045, 0.1295, 0.0435), (0.352, 0.366, 0.0415), (0.584, 0.602, 0.0425)):
        disc = lathe([(y0, r - 0.0014), (y0 + 0.0014, r), (y1 - 0.0014, r), (y1, r - 0.0014)], z, m["park"], sides=40)
        cut(disc, *[around(shift(lathe([(y0 - 0.01, 0.0088), (y1 + 0.01, 0.0088)], z, None, sides=14), z=r + 0.0022), 60 * i, z) for i in range(6)])
        parts.append(disc)
    for i in range(6):
        a = i * math.pi / 3
        parts.append(barrel([(0.1, 0.0102), (0.24, 0.0098), (0.26, 0.0088), (0.605, 0.0082), (0.606, 0.0094), (0.6615, 0.0094)], z + 0.0295 * math.sin(a), m["park"], 0.0048, 0.0295 * math.cos(a), sides=16))
    # Handle for the left hand on top of two struts
    top = z + 0.093
    for y in (0.038, 0.172):
        base = 0.0455 if y < 0.1 else 0.0
        parts.append(body([S(y - 0.0085, z + base + 0.002 if base else z + 0.05, top + 0.009, 0.0165, 0.004, 0.0215, 0.003), S(y + 0.0085, z + base + 0.002 if base else z + 0.05, top + 0.009, 0.0165, 0.004, 0.0215, 0.003)], m["metal"], steps=3))
    bridge = strip(rounded([(0.05, z + 0.052), (0.105, z + 0.0565), (0.1805, z + 0.0565)], 0.012, 4), 0.0235, 0.0068, m["metal"], 0.0016)
    handle = lathe([(0.044, 0.0128), (0.0465, 0.0138), (0.105, 0.0148), (0.1635, 0.0138), (0.166, 0.0128)], top, m["polymer"], sides=26)
    paint(handle, m["stipple"], lambda p, n: abs(n.y) < 0.5)
    parts += [bridge, handle, bolt_head(0.038, top, 0.0082, m, 0.0036), bolt_head(0.172, top, 0.0082, m, 0.0036), bolt_head(0.038, top, 0.0082, m, 0.0036, -1), bolt_head(0.172, top, 0.0082, m, 0.0036, -1)]
    # Box for the belt with lid, handle and catches
    case = body([S(-0.162, -0.1415, -0.0125, 0.105, 0.006, 0.105, 0.009), S(0.038, -0.1415, -0.0125, 0.105, 0.006, 0.105, 0.009)], m["olive"], steps=3, cap=0.003, x=-0.0845)
    cut(case, *[body([S(-0.142, h - 0.0065, h + 0.0065, 0.0046, 0.002), S(0.018, h - 0.0065, h + 0.0065, 0.0046, 0.002)], m["olive"], x=x, steps=2) for x in (-0.1378, -0.0312) for h in (-0.048, -0.0775, -0.107)])
    parts += [case, body([S(-0.1655, -0.0205, -0.0065, 0.111, 0.005), S(0.0415, -0.0205, -0.0065, 0.111, 0.005)], m["olive"], steps=2, x=-0.0845, cap=0.002)]
    for y in (0.0395, -0.1635):
        parts += [body([S(y - 0.003, -0.045, -0.0125, 0.0225, 0.002), S(y + 0.003, -0.045, -0.0125, 0.0225, 0.002)], m["steel"], x=-0.0845)]
    parts += [body([S(-0.148, -0.0075, 0.012, 0.018, 0.003), S(-0.128, -0.0075, 0.012, 0.018, 0.003)], m["metal"], x=-0.0375), body([S(0.004, -0.0075, 0.012, 0.018, 0.003), S(0.024, -0.0075, 0.012, 0.018, 0.003)], m["metal"], x=-0.0375)]
    for i in range(9):
        # Belt from the box up to the gun
        t = i / 8
        x, height = -0.0865 + 0.0365 * t, -0.0045 + 0.0405 * math.sin(t * math.pi / 2)
        parts += [lathe([(-0.052, 0.0046), (-0.0515, 0.0058), (-0.05, 0.0058), (-0.0495, 0.005), (-0.0482, 0.0056), (-0.0145, 0.0053), (-0.0095, 0.0037), (-0.003, 0.0036)], height, m["brass"], x, sides=14), lathe([(-0.0035, 0.0035), (0.0025, 0.003), (0.0085, 0.0006)], height, m["steel"], x, sides=10), lathe([(-0.039, 0.0052), (-0.0388, 0.0064), (-0.0242, 0.0062), (-0.024, 0.0052)], height, m["park"], x, sides=12)]
    # Cable of the motor
    parts += [wire([Vector(p) for p in ((0.021, -0.172, z - 0.023), (0.027, -0.169, z - 0.034), (0.029, -0.152, z - 0.0455), (0.027, -0.125, z - 0.049), (0.0215, -0.095, z - 0.0435), (0.0165, -0.075, z - 0.0345), (0.0145, -0.062, z - 0.0265))], 0.0048, m["rubber"], 10), lathe([(-0.084, 0.0062), (-0.058, 0.0062)], z - 0.0305, m["park"], x=0.0145, sides=14)]
    parts += [body([S(-0.082, z - 0.016, z + 0.016, 0.0125, 0.0025), S(-0.034, z - 0.016, z + 0.016, 0.0125, 0.0025)], m["polymer"], x=0.0525), move(lathe([(0, 0.0044), (0.004, 0.0044), (0.005, 0.0036)], 0, m["red"], sides=14), Matrix.Translation((0.0585, -0.066, z + 0.004)) @ Matrix.Rotation(math.radians(-90), 4, "Z"))]
    return parts, (0, 0.664, z + 0.0295), (0, 0.105, top)


def marking_plate(m, name, y, z, x):
    """Small riveted plate with the number of the weapon."""
    parts = [box((-x, y, z), (0.0012, 0.046, 0.017), m["steel"], 0.0003), number(name, y, z, 0.0085, x + 0.0007, dict(m, mark_light=m["dark"]))]
    return parts + [sideways_peg(-1, y + dy, z + dz, x + 0.0004, 0.0013, m["park"], 8, 0.0006) for dy in (-0.0205, 0.0205) for dz in (-0.006, 0.006)]
