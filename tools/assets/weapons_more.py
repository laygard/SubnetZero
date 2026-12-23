"""The second half of the weapons: quiet, heavy and special ones, and the remaining grenades. Built by weapons.py."""
import math

import bpy
from mathutils import Matrix

from modeling import *  # noqa: F403


def upright(item):
    """Turns a part from the barrel direction to the vertical."""
    item.data.transform(Matrix.Rotation(math.radians(90), 4, "X"))
    return item


def move(item, matrix):
    item.data.transform(matrix)
    return item


def grip(m, material, top=0.018, lean=0.022, length=0.105):
    points = [(0.022, top), (-0.022, top), (-0.026, top - 0.015), (-0.022 - lean * 0.4, top - length * 0.45),
              (-0.024 - lean, top - length), (0.012 - lean, top - length - 0.004), (0.016 - lean * 0.5, top - length * 0.6), (0.017, top - length * 0.35)]
    parts = [plate(points, 0.027, material, 0.007, 3)]
    for i in range(6):
        z = top - 0.034 - i * 0.0105
        parts.append(box((0, -0.004 - (top - z) * lean / length, z), (0.0285, 0.026, 0.0035), material, 0.0012, 12))
    return parts


def silencer(m, y0, y1, radius, z, material=None):
    """Long tube with turned grooves in front of the barrel."""
    material = material or m["polymer"]
    profile = [(y0, radius * 0.72), (y0 + 0.006, radius)]
    y = y0 + 0.018
    while y < min(y0 + 0.05, y1 - 0.03):
        profile += [(y, radius), (y + 0.001, radius - 0.0012), (y + 0.004, radius - 0.0012), (y + 0.005, radius)]
        y += 0.009
    profile += [(y1 - 0.02, radius), (y1 - 0.019, radius - 0.001), (y1 - 0.016, radius - 0.001), (y1 - 0.015, radius), (y1 - 0.002, radius), (y1, radius - 0.002)]
    return [lathe(profile, z, material, hole=0.0055, sides=48)]


def scope(m, y0, y1, z, tube_radius=0.0132, front=0.021):
    """Sight with magnification, two rings and two turrets. z is its axis."""
    middle = (y0 + y1) / 2
    parts = [
        lathe([(y0, front * 0.86), (y0 + 0.004, front * 0.94), (y0 + 0.04, front * 0.94), (y0 + 0.055, tube_radius), (y1 - 0.075, tube_radius), (y1 - 0.045, front), (y1 - 0.003, front), (y1, front - 0.0015)],
              z, m["metal"], sides=48),
        peg((0, y1 - 0.0005, z), front - 0.0025, 0.002, m["glass"], axis="Y", sides=40), peg((0, y0 + 0.0005, z), front * 0.8, 0.002, m["glass"], axis="Y", sides=40),
        peg((0, middle, z + tube_radius + 0.007), 0.0095, 0.018, m["metal"], axis="Z", sides=28), peg((tube_radius + 0.007, middle, z), 0.0095, 0.018, m["metal"], sides=28),
        box((0, middle, z), (tube_radius * 2.25, 0.026, tube_radius * 2.25), m["metal"], 0.005, 0, 3),
    ]
    for y in (middle - 0.045, middle + 0.04):
        parts += [ring((0, y, z), tube_radius + 0.0042, tube_radius - 0.0006, 0.015, m["metal"]), box((0, y, z - tube_radius - 0.0085), (0.022, 0.015, 0.018), m["metal"], 0.002)]
    return parts


def dot_sight(m, y, z):
    return [
        ring((0, y, z + 0.022), 0.0185, 0.0155, 0.05, m["metal"]), box((0, y + 0.012, z + 0.0085), (0.004, 0.004, 0.005), m["red"], 0.0008),
        box((0, y, z + 0.0035), (0.024, 0.036, 0.009), m["metal"], 0.0015), peg((0.019, y + 0.004, z + 0.022), 0.007, 0.009, m["metal"]),
    ]


def iron_sights(m, rear, front, z):
    return [
        plate([(front - 0.012, z), (front + 0.012, z), (front + 0.005, z + 0.026), (front - 0.005, z + 0.026)], 0.008, m["metal"], 0.0014),
        box((0, rear, z + 0.008), (0.022, 0.014, 0.014), m["metal"], 0.002), box((-0.007, rear, z + 0.019), (0.005, 0.01, 0.01), m["metal"], 0.001), box((0.007, rear, z + 0.019), (0.005, 0.01, 0.01), m["metal"], 0.001),
    ]


def ribs(material, y0, y1, count, size, z):
    """Raised bars for a better grip, evenly along the barrel direction."""
    return [box((0, y0 + (y1 - y0) * i / max(1, count - 1), z), size, material, min(size) * 0.3, 0, 1) for i in range(count)]


# ---------- Pistols ----------

# ---------- Shotguns ----------

def shotgun_semi(m):
    receiver = [(-0.11, 0.016), (-0.108, 0.05), (-0.09, 0.068), (0.115, 0.07), (0.122, 0.062), (0.122, 0.004), (0.02, 0.0), (-0.02, 0.008)]
    stock = [(-0.1, 0.056), (-0.17, 0.05), (-0.345, 0.052), (-0.354, 0.04), (-0.35, -0.072), (-0.334, -0.078), (-0.3, -0.056), (-0.22, -0.014), (-0.14, 0.006), (-0.1, 0.018)]
    fore = [(0.125, 0.036), (0.345, 0.036), (0.355, 0.024), (0.35, -0.004), (0.33, -0.014), (0.16, -0.012), (0.125, 0.004)]
    parts = [
        plate(receiver, 0.036, m["grey"], 0.006, 3), plate(stock, 0.036, m["polymer"], 0.009, 3), grip(m, m["polymer"]), plate(fore, 0.044, m["polymer"], 0.012, 4), trigger(0.02, 0.005, m["metal"], m["metal"], 0.007),
        lathe([(0.118, 0.014), (0.15, 0.0122), (0.56, 0.0112), (0.56, 0.0135), (0.602, 0.0135)], 0.055, m["metal"], hole=0.009, bevel=0.001),
        lathe([(0.12, 0.0125), (0.5, 0.0125), (0.507, 0.0142), (0.525, 0.0142), (0.53, 0.011)], 0.021, m["metal"]), box((0, 0.49, 0.038), (0.014, 0.018, 0.034), m["metal"], 0.003),
        box((0, 0.33, 0.0715), (0.0085, 0.5, 0.004), m["metal"], 0.0008), peg((0, 0.578, 0.0765), 0.0028, 0.007, m["red"], axis="Z"), rail(-0.075, 0.105, 0.0695, m["metal"]), dot_sight(m, 0.01, 0.0765),
        box((0.0168, 0.03, 0.05), (0.005, 0.075, 0.021), m["steel"], 0.0015), peg((0.03, 0.055, 0.05), 0.0055, 0.024, m["steel"]), box((0, 0.045, 0.001), (0.021, 0.08, 0.004), m["steel"], 0.001),
        box((0, -0.356, -0.012), (0.039, 0.016, 0.126), m["polymer"], 0.006, -2, 3),
    ]
    parts += ribs(m["polymer"], 0.155, 0.325, 9, (0.0462, 0.008, 0.03), 0.013)
    for y in (0.17, 0.25, 0.33, 0.41):
        parts.append(box((0, y, 0.068), (0.005, 0.008, 0.006), m["metal"], 0.0008))
    for i in range(4):
        # Spare cartridges at the side
        parts += [move(upright(lathe([(-0.026, 0.0095), (0.026, 0.0095)], 0, m["red"], sides=20, bevel=0.0008)), Matrix.Translation((-0.0275, -0.04 + i * 0.0225, 0.036))),
                  move(upright(lathe([(-0.031, 0.0102), (-0.018, 0.0102)], 0, m["brass"], sides=20, bevel=0.0008)), Matrix.Translation((-0.0275, -0.04 + i * 0.0225, 0.036)))]
    parts.append(box((-0.0215, -0.006, 0.036), (0.006, 0.1, 0.022), m["polymer"], 0.0015))
    return parts, (0, 0.604, 0.055), (0, 0.24, 0.0)


def shotgun_auto(m):
    """Heavy body with a drum below."""
    upper = [(-0.14, 0.034), (-0.142, 0.066), (-0.13, 0.08), (0.17, 0.08), (0.178, 0.072), (0.178, 0.03)]
    lower = [(-0.12, 0.036), (0.172, 0.036), (0.17, 0.01), (0.15, -0.006), (0.07, -0.006), (0.052, 0.006), (-0.03, 0.01), (-0.08, 0.02)]
    stock = [(-0.138, 0.078), (-0.33, 0.076), (-0.34, 0.066), (-0.338, -0.046), (-0.324, -0.052), (-0.3, -0.04), (-0.285, 0.022), (-0.138, 0.036)]
    guard = [(0.18, 0.08), (0.36, 0.076), (0.368, 0.066), (0.364, 0.022), (0.35, 0.014), (0.18, 0.016)]
    parts = [
        plate(upper, 0.044, m["metal"], 0.007, 3), plate(lower, 0.036, m["polymer"], 0.005), plate(stock, 0.036, m["polymer"], 0.008, 3), grip(m, m["polymer"]), trigger(0.02, 0.012, m["metal"], m["polymer"], 0.007),
        plate(guard, 0.052, m["polymer"], 0.012, 4), lathe([(0.36, 0.0145), (0.45, 0.0135), (0.45, 0.019), (0.515, 0.019), (0.52, 0.017)], 0.05, m["metal"], hole=0.0098, bevel=0.001),
        # Drum with its neck
        peg((0, 0.112, -0.07), 0.066, 0.052, m["polymer"], sides=56, bevel=0.005), peg((0, 0.112, -0.07), 0.024, 0.058, m["metal"], sides=32, bevel=0.002), box((0, 0.112, -0.005), (0.03, 0.058, 0.036), m["polymer"], 0.004),
        rail(-0.125, 0.165, 0.0795, m["metal"]), iron_sights(m, -0.1, 0.148, 0.086), box((0.0215, 0.03, 0.062), (0.004, 0.08, 0.02), m["steel"], 0.001), peg((-0.0275, 0.07, 0.068), 0.0065, 0.024, m["steel"]),
        box((0, -0.341, 0.012), (0.038, 0.014, 0.118), m["polymer"], 0.005), box((0, -0.03, 0.03), (0.0405, 0.008, 0.008), m["steel"], 0.002),
    ]
    for i in range(8):
        a = i * math.pi / 4
        parts.append(move(box((0, 0, 0.045), (0.0555, 0.012, 0.028), m["polymer"], 0.003, 0, 1), Matrix.Translation((0, 0.112, -0.07)) @ Matrix.Rotation(a, 4, "X")))
    for i in range(4):
        parts.append(box((0, 0.463 + i * 0.0135, 0.05), (0.0395, 0.006, 0.012), m["steel"], 0.001, 0, 1))
        for side in (-1, 1):
            parts.append(box((side * 0.0262, 0.205 + i * 0.038, 0.05), (0.002, 0.026, 0.012), m["metal"], 0.001, 0, 1))
    return parts, (0, 0.521, 0.05), (0, 0.27, 0.0)


# ---------- Submachine guns ----------

def smg_silenced(m):
    """The barrel is inside of the wide tube."""
    upper = [(-0.13, 0.034), (-0.13, 0.06), (-0.116, 0.074), (0.115, 0.074), (0.122, 0.066), (0.122, 0.034)]
    lower = [(-0.075, 0.036), (0.118, 0.036), (0.116, 0.016), (0.1, -0.01), (0.062, -0.01), (0.056, 0.008), (-0.03, 0.01), (-0.07, 0.024)]
    hand = [(0.125, 0.04), (0.24, 0.04), (0.25, 0.028), (0.246, 0.01), (0.23, 0.002), (0.14, 0.006), (0.125, 0.018)]
    parts = [
        plate(upper, 0.034, m["metal"], 0.009, 4), plate(lower, 0.031, m["polymer"], 0.004), plate(hand, 0.046, m["polymer"], 0.01, 4), grip(m, m["polymer"]), trigger(0.018, 0.012, m["metal"], m["polymer"]),
        silencer(m, 0.12, 0.42, 0.0225, 0.054), plate([(0.066, 0.0), (0.098, 0.0), (0.103, -0.06), (0.117, -0.12), (0.136, -0.172), (0.104, -0.182), (0.084, -0.128), (0.07, -0.062)], 0.022, m["metal"], 0.003),
        plate([(-0.128, 0.068), (-0.3, 0.064), (-0.31, 0.054), (-0.306, -0.05), (-0.292, -0.056), (-0.272, -0.034), (-0.2, 0.02), (-0.128, 0.034)], 0.032, m["polymer"], 0.008, 3), box((0, -0.311, 0.004), (0.034, 0.012, 0.112), m["polymer"], 0.004, -2),
        iron_sights(m, -0.095, 0.112, 0.072), box((0.0168, 0.028, 0.056), (0.004, 0.05, 0.016), m["steel"], 0.001), peg((-0.02, 0.09, 0.062), 0.0055, 0.022, m["metal"]),
        peg((-0.016, -0.014, 0.026), 0.0065, 0.006, m["metal"]), box((-0.019, -0.008, 0.028), (0.003, 0.018, 0.005), m["red"], 0.001, 20), peg((0, 0.045, 0.02), 0.004, 0.035, m["metal"]), peg((0, -0.035, 0.026), 0.004, 0.035, m["metal"]),
    ]
    parts += ribs(m["polymer"], 0.148, 0.226, 6, (0.048, 0.006, 0.026), 0.02)
    for i in range(5):
        parts.append(box((0, 0.0855 + i * i * 0.0012, -0.03 - i * 0.025), (0.0234, 0.028, 0.003), m["metal"], 0.001, 3 + i * 4, 1))
    return parts, (0, 0.422, 0.054), (0, 0.19, 0.0)


def smg_large(m):
    """The magazine is a long drum below the barrel."""
    receiver = [(-0.13, 0.02), (-0.132, 0.056), (-0.118, 0.074), (0.14, 0.074), (0.15, 0.064), (0.15, 0.022), (0.05, 0.01), (-0.04, 0.012)]
    parts = [
        plate(receiver, 0.036, m["metal"], 0.006, 3), grip(m, m["polymer"], 0.016), trigger(0.018, 0.01, m["metal"], m["metal"], 0.0065),
        lathe([(0.062, 0.028), (0.07, 0.0325), (0.31, 0.0325), (0.318, 0.028), (0.324, 0.018)], -0.008, m["polymer"], sides=48), lathe([(0.052, 0.022), (0.066, 0.022)], -0.008, m["steel"], sides=40),
        lathe([(0.148, 0.0125), (0.3, 0.0105), (0.36, 0.0095), (0.36, 0.0125), (0.4, 0.0125)], 0.05, m["metal"], hole=0.0058, bevel=0.001),
        plate([(0.152, 0.074), (0.275, 0.07), (0.282, 0.06), (0.276, 0.032), (0.152, 0.03)], 0.036, m["polymer"], 0.01, 4), box((0, 0.302, 0.034), (0.022, 0.018, 0.044), m["metal"], 0.003),
        iron_sights(m, -0.06, 0.345, 0.06), box((0, -0.06, 0.071), (0.026, 0.05, 0.008), m["metal"], 0.002), box((0.0182, 0.04, 0.056), (0.004, 0.09, 0.017), m["steel"], 0.001), peg((0.029, 0.07, 0.056), 0.0055, 0.024, m["steel"]),
        # Skeleton stock folded around the end
        plate([(-0.13, 0.062), (-0.32, 0.058), (-0.32, 0.046), (-0.13, 0.048)], 0.02, m["metal"], 0.003), plate([(-0.13, 0.03), (-0.3, -0.04), (-0.31, -0.028), (-0.13, 0.044)], 0.018, m["metal"], 0.003), box((0, -0.32, 0.006), (0.034, 0.012, 0.114), m["polymer"], 0.004),
    ]
    for i in range(9):
        parts.append(lathe([(0.084 + i * 0.026, 0.0322), (0.085 + i * 0.026, 0.0336), (0.09 + i * 0.026, 0.0336), (0.091 + i * 0.026, 0.0322)], -0.008, m["polymer"], sides=48))
    for i in range(5):
        for side in (-1, 1):
            parts.append(box((side * 0.0182, 0.168 + i * 0.021, 0.052), (0.002, 0.011, 0.018), m["metal"], 0.0008, 15, 1))
    return parts, (0, 0.401, 0.05), (0, 0.2, -0.03)


def smg_piercing(m):
    """Angular plates, small calibre with long cases."""
    upper = [(-0.14, 0.04), (-0.15, 0.062), (-0.13, 0.082), (0.19, 0.082), (0.216, 0.06), (0.2, 0.034)]
    lower = [(-0.12, 0.042), (0.19, 0.038), (0.176, 0.012), (0.13, 0.004), (0.116, -0.016), (0.062, -0.016), (0.05, 0.006), (-0.03, 0.01), (-0.09, 0.026)]
    stock = [(-0.14, 0.078), (-0.22, 0.078), (-0.31, 0.07), (-0.318, 0.058), (-0.31, -0.03), (-0.298, -0.038), (-0.28, -0.028), (-0.25, 0.026), (-0.14, 0.044)]
    parts = [
        plate(upper, 0.038, m["tan"], 0.004, 2), plate(lower, 0.034, m["polymer"], 0.004), plate(stock, 0.03, m["polymer"], 0.005, 3), grip(m, m["polymer"]), trigger(0.02, 0.011, m["metal"], m["polymer"]),
        plate([(0.07, 0.0), (0.107, 0.0), (0.113, -0.08), (0.121, -0.172), (0.088, -0.176), (0.077, -0.08)], 0.02, m["metal"], 0.0025), box((0, 0.1045, -0.176), (0.024, 0.042, 0.008), m["tan"], 0.002, 4),
        plate([(0.15, 0.012), (0.184, 0.014), (0.176, -0.056), (0.17, -0.068), (0.154, -0.068), (0.148, -0.056)], 0.024, m["polymer"], 0.007, 3),
        lathe([(0.2, 0.0095), (0.27, 0.0085), (0.27, 0.012), (0.33, 0.012)], 0.055, m["metal"], hole=0.004, bevel=0.0008), rail(-0.125, 0.18, 0.0815, m["metal"]), dot_sight(m, 0.0, 0.089),
        box((0.0195, 0.02, 0.062), (0.004, 0.06, 0.016), m["steel"], 0.001), box((0.019, 0.1, 0.066), (0.012, 0.02, 0.008), m["metal"], 0.002), box((0, -0.316, 0.016), (0.032, 0.012, 0.096), m["polymer"], 0.004, -4),
    ]
    for i in range(4):
        for side in (-1, 1):
            parts.append(box((side * 0.0194, 0.118 + i * 0.022, 0.058), (0.0018, 0.012, 0.024), m["metal"], 0.0008, 30, 1))
        parts.append(box((0, 0.283 + i * 0.0125, 0.055), (0.0248, 0.0045, 0.008), m["steel"], 0.0008, 0, 1))
    return parts, (0, 0.331, 0.055), (0, 0.165, -0.03)


# ---------- Rifles ----------

# ---------- Precision rifles ----------

def sniper_lever(m):
    """Lever below the grip, tube magazine, dark wood."""
    receiver = [(-0.07, 0.016), (-0.072, 0.05), (-0.055, 0.068), (0.095, 0.07), (0.104, 0.062), (0.104, 0.006), (0.02, 0.004), (-0.03, 0.008)]
    stock = [(-0.06, 0.056), (-0.11, 0.036), (-0.2, 0.034), (-0.345, 0.04), (-0.354, 0.03), (-0.346, -0.08), (-0.33, -0.086), (-0.2, -0.05), (-0.1, -0.04), (-0.05, -0.012), (-0.045, 0.012)]
    fore = [(0.106, 0.044), (0.31, 0.042), (0.316, 0.034), (0.31, 0.006), (0.106, 0.002)]
    parts = [
        plate(receiver, 0.034, m["steel"], 0.005, 3), plate(stock, 0.036, m["wood"], 0.011, 4), plate(fore, 0.042, m["wood"], 0.011, 4), box((0, 0.316, 0.024), (0.044, 0.018, 0.044), m["steel"], 0.006, 0, 3),
        lathe([(0.1, 0.0125), (0.58, 0.0098)], 0.056, m["metal"], hole=0.006, bevel=0.001), tube(0.31, 0.54, 0.0098, 0.03, m["metal"]), ring((0, 0.5, 0.043), 0.0205, 0.0165, 0.012, m["steel"]), trigger(0.002, 0.008, m["metal"], m["steel"], 0.006),
        # Lever with a wide loop
        plate([(0.04, 0.008), (0.046, 0.004), (0.036, -0.012), (-0.004, -0.02), (-0.03, -0.026), (-0.05, -0.05), (-0.09, -0.062), (-0.11, -0.05), (-0.106, -0.042), (-0.088, -0.052), (-0.056, -0.042), (-0.034, -0.016), (0.0, -0.01), (0.03, -0.004)], 0.009, m["steel"], 0.002, 3),
        plate([(-0.066, 0.054), (-0.05, 0.062), (-0.056, 0.074), (-0.078, 0.082), (-0.084, 0.076), (-0.07, 0.066)], 0.009, m["metal"], 0.002),
        box((0.0165, 0.025, 0.05), (0.004, 0.06, 0.018), m["metal"], 0.001), box((0.018, 0.045, 0.028), (0.003, 0.036, 0.012), m["brass"], 0.001), box((0, 0.02, 0.0725), (0.016, 0.12, 0.007), m["metal"], 0.002), scope(m, -0.09, 0.13, 0.11, 0.011, 0.0165),
        plate([(0.555, 0.062), (0.575, 0.062), (0.57, 0.082), (0.562, 0.082)], 0.004, m["metal"], 0.0008), box((0, -0.352, -0.024), (0.037, 0.012, 0.12), m["brass"], 0.004, -4), peg((0, -0.02, 0.026), 0.0045, 0.036, m["metal"]), peg((0, 0.08, 0.026), 0.0045, 0.036, m["metal"]),
    ]
    return parts, (0, 0.582, 0.056), (0, 0.21, 0.0)


def sniper_auto_b(m):
    """Open frame, long free barrel and a large magazine."""
    frame = [(-0.14, 0.03), (-0.14, 0.07), (-0.125, 0.082), (0.16, 0.082), (0.168, 0.074), (0.168, 0.012), (0.12, 0.002), (0.05, 0.002), (0.036, 0.008), (-0.04, 0.012)]
    parts = [
        plate(frame, 0.038, m["polymer"], 0.006, 3), grip(m, m["polymer"], 0.016), trigger(0.02, 0.008, m["metal"], m["polymer"]),
        # Frame stock with an adjustable cheek rest
        plate([(-0.138, 0.076), (-0.35, 0.076), (-0.35, 0.062), (-0.138, 0.058)], 0.026, m["metal"], 0.004, 3), plate([(-0.138, 0.036), (-0.33, -0.05), (-0.342, -0.04), (-0.138, 0.052)], 0.022, m["metal"], 0.004, 3), box((0, -0.35, 0.006), (0.038, 0.02, 0.144), m["polymer"], 0.006, 0, 3),
        box((0, -0.25, 0.087), (0.034, 0.1, 0.016), m["polymer"], 0.005, 0, 3), peg((0, -0.25, 0.07), 0.006, 0.036, m["steel"]),
        plate([(0.17, 0.08), (0.42, 0.078), (0.428, 0.068), (0.424, 0.034), (0.41, 0.026), (0.17, 0.022)], 0.042, m["metal"], 0.008, 3), lathe([(0.42, 0.0125), (0.67, 0.0102), (0.67, 0.0155), (0.735, 0.0155), (0.739, 0.0135)], 0.052, m["metal"], hole=0.0065, bevel=0.001),
        plate([(0.06, 0.006), (0.118, 0.006), (0.126, -0.076), (0.13, -0.104), (0.074, -0.112), (0.068, -0.08)], 0.027, m["metal"], 0.003), box((0, 0.1025, -0.111), (0.03, 0.06, 0.009), m["polymer"], 0.002, 7),
        rail(-0.13, 0.41, 0.0815, m["metal"]), scope(m, -0.13, 0.17, 0.127, 0.0145, 0.025), box((0.0195, 0.04, 0.06), (0.004, 0.08, 0.019), m["steel"], 0.001), peg((0.031, 0.085, 0.066), 0.006, 0.026, m["steel"]),
    ]
    for i in range(8):
        for side in (-1, 1):
            parts.append(box((side * 0.0212, 0.195 + i * 0.027, 0.053), (0.002, 0.018, 0.014), m["polymer"], 0.0009, 0, 1))
    for i in range(4):
        parts.append(box((0, 0.686 + i * 0.0125, 0.052), (0.0325, 0.0055, 0.011), m["steel"], 0.0008, 0, 1))
    for side in (-1, 1):
        parts += [tube(0.24, 0.42, 0.0055, 0.014, m["metal"], x=side * 0.017), tube(0.22, 0.242, 0.007, 0.014, m["polymer"], x=side * 0.017)]
    parts.append(box((0, 0.415, 0.02), (0.05, 0.018, 0.014), m["metal"], 0.003))
    return parts, (0, 0.741, 0.052), (0, 0.29, 0.018)


# ---------- Machine gun ----------

def mg_heavy(m):
    """Six turning barrels and a motor."""
    z = 0.035
    parts = [
        lathe([(-0.12, 0.04), (-0.112, 0.048), (0.1, 0.048), (0.108, 0.044)], z, m["metal"], sides=48), lathe([(-0.2, 0.026), (-0.194, 0.031), (-0.12, 0.031)], z + 0.004, m["polymer"], sides=40), box((0, -0.02, z), (0.1, 0.12, 0.05), m["metal"], 0.008, 0, 3),
        grip(m, m["polymer"], 0.0), trigger(0.02, -0.008, m["metal"], m["metal"], 0.007), box((0, 0.0, -0.004), (0.036, 0.14, 0.014), m["metal"], 0.003),
        lathe([(0.108, 0.016), (0.62, 0.016)], z, m["steel"], sides=24), lathe([(0.125, 0.043), (0.13, 0.045), (0.15, 0.045), (0.155, 0.043)], z, m["steel"], sides=48), lathe([(0.36, 0.041), (0.376, 0.041)], z, m["steel"], sides=48, bevel=0.002), lathe([(0.585, 0.042), (0.606, 0.042)], z, m["steel"], sides=48, bevel=0.002),
        # Handle for the left hand on top
        box((0, 0.17, z + 0.062), (0.016, 0.02, 0.05), m["metal"], 0.003), box((0, 0.04, z + 0.066), (0.016, 0.02, 0.05), m["metal"], 0.003), tube(0.02, 0.19, 0.0135, z + 0.092, m["polymer"]),
        # Ammunition box and chute
        box((-0.082, -0.06, -0.075), (0.11, 0.2, 0.13), m["olive"], 0.008, 0, 3), box((-0.082, -0.06, -0.008), (0.114, 0.204, 0.01), m["olive"], 0.004), box((-0.082, 0.043, -0.03), (0.03, 0.006, 0.03), m["steel"], 0.002),
        tube(-0.17, -0.12, 0.012, -0.012, m["polymer"], x=0.03), peg((0.045, -0.155, z + 0.004), 0.006, 0.05, m["metal"]), box((0.052, -0.05, z + 0.01), (0.012, 0.07, 0.04), m["polymer"], 0.004),
    ]
    for i in range(6):
        a = i * math.pi / 3
        parts.append(lathe([(0.108, 0.0098), (0.66, 0.0088)], z + 0.03 * math.sin(a), m["metal"], 0.03 * math.cos(a), hole=0.0055, sides=20, bevel=0.0008))
        parts.append(move(box((0, 0, 0.048), (0.01, 0.17, 0.006), m["metal"], 0.0015, 0, 1), Matrix.Translation((0, 0.0, z)) @ Matrix.Rotation(a + 0.52, 4, "Y")))
    for i in range(8):
        # Belt from the box up to the gun
        t = i / 7
        x, height = -0.072 + 0.032 * t, 0.0 + 0.036 * math.sin(t * math.pi / 2)
        parts += [tube(-0.05, 0.0, 0.0055, height, m["brass"], x=x - 0.006, sides=14), tube(0.0, 0.016, 0.0045, height, m["steel"], x=x - 0.006, end_radius=0.0015, sides=12, bevel=0.0004)]
    return parts, (0, 0.662, z + 0.03), (0, 0.105, z + 0.092)


# ---------- Close combat ----------

def crowbar(m):
    path = [(-0.09, 0.0), (0.36, 0.0), (0.4, 0.006), (0.425, 0.024), (0.43, 0.05), (0.415, 0.072), (0.39, 0.078)]
    parts = []
    for (y0, z0), (y1, z1) in zip(path, path[1:]):
        length = math.hypot(y1 - y0, z1 - z0)
        piece = lathe([(-0.006, 0.0088), (length + 0.004, 0.0088)], 0, m["paint"], sides=6, bevel=0.0012)
        parts.append(move(piece, Matrix.Translation((0, y0, z0)) @ Matrix.Rotation(math.atan2(z1 - z0, y1 - y0), 4, "X")))
    parts += [
        plate([(0.4, 0.07), (0.396, 0.086), (0.35, 0.078), (0.336, 0.066), (0.34, 0.063)], 0.022, m["steel"], 0.0015), plate([(-0.085, 0.008), (-0.085, -0.009), (-0.15, -0.026), (-0.158, -0.022), (-0.11, 0.004)], 0.022, m["steel"], 0.0015),
        lathe([(-0.055, 0.0112), (0.06, 0.0112)], 0, m["polymer"], sides=16, bevel=0.002),
    ]
    for i in range(9):
        parts.append(lathe([(-0.048 + i * 0.0125, 0.011), (-0.0465 + i * 0.0125, 0.0124), (-0.043 + i * 0.0125, 0.0124), (-0.0415 + i * 0.0125, 0.011)], 0, m["polymer"], sides=16))
    return parts, (0, 0.43, 0.05), None


def axe(m):
    shaft = [(-0.12, 0.018), (-0.09, 0.012), (0.0, 0.014), (0.2, 0.013), (0.44, 0.015), (0.44, -0.013), (0.2, -0.012), (0.0, -0.014), (-0.08, -0.02), (-0.115, -0.026), (-0.128, -0.012)]
    head = [(0.36, 0.034), (0.425, 0.034), (0.43, 0.014), (0.43, -0.03), (0.462, -0.1), (0.4, -0.112), (0.335, -0.098), (0.356, -0.03), (0.356, 0.014)]
    # The edge is a wedge below the flat head.
    bm = bmesh.new()
    curve = [(0.462, -0.1), (0.44, -0.12), (0.4, -0.128), (0.36, -0.12), (0.335, -0.098)]
    for side in (-1, 1):
        low = [bm.verts.new((0, y, z)) for y, z in curve]
        high = [bm.verts.new((side * 0.0055, y * 0.96 + 0.016, z * 0.7 - 0.012)) for y, z in curve]
        for i in range(len(curve) - 1):
            bm.faces.new((low[i], low[i + 1], high[i + 1], high[i]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("edge")
    bm.to_mesh(mesh)
    bm.free()
    edge = bpy.data.objects.new("edge", mesh)
    bpy.context.scene.collection.objects.link(edge)
    mesh.materials.append(m["steel"])
    parts = [plate(shaft, 0.022, m["wood"], 0.008, 4), plate(head, 0.013, m["paint"], 0.003, 2), plate([(0.365, 0.03), (0.42, 0.03), (0.424, -0.024), (0.362, -0.024)], 0.034, m["paint"], 0.007, 3), box((0, 0.392, 0.045), (0.03, 0.05, 0.03), m["steel"], 0.004), edge]
    for i in range(10):
        parts.append(box((0, -0.075 + i * 0.013, -0.001), (0.0245, 0.007, 0.032), m["polymer"], 0.003, -14, 1))
    return parts, (0, 0.42, -0.1), None


# ---------- Special weapons ----------

def taser(m):
    body = [(-0.05, 0.03), (-0.052, 0.054), (-0.04, 0.066), (0.07, 0.066), (0.084, 0.056), (0.084, 0.026), (0.05, 0.016), (0.026, 0.012), (-0.03, 0.012)]
    hand = [(0.026, 0.018), (-0.028, 0.018), (-0.038, 0.0), (-0.036, -0.03), (-0.046, -0.078), (-0.006, -0.084), (0.006, -0.04), (0.018, -0.008)]
    parts = [
        plate(body, 0.034, m["yellow"], 0.008, 4), plate(hand, 0.031, m["yellow"], 0.008, 3), trigger(0.022, 0.017, m["metal"], m["polymer"]), box((0, 0.098, 0.042), (0.034, 0.034, 0.036), m["polymer"], 0.004), box((0, 0.1165, 0.05), (0.024, 0.004, 0.009), m["white"], 0.001), box((0, 0.1165, 0.034), (0.024, 0.004, 0.009), m["white"], 0.001),
        box((0, -0.004, 0.0675), (0.02, 0.06, 0.004), m["polymer"], 0.0015), box((0, 0.062, 0.07), (0.004, 0.009, 0.007), m["polymer"], 0.001), box((0, -0.036, 0.07), (0.016, 0.008, 0.007), m["polymer"], 0.001), box((0, -0.024, -0.083), (0.033, 0.046, 0.01), m["polymer"], 0.003, 6),
        peg((-0.0185, -0.022, 0.045), 0.006, 0.006, m["metal"]), peg((0.0, 0.074, 0.02), 0.004, 0.008, m["glass"], axis="Y"),
    ]
    for side in (-1, 1):
        parts.append(plate([(0.0, 0.034), (0.052, 0.036), (0.056, 0.052), (0.002, 0.052)], 0.002, m["polymer"], 0.0008, x=side * 0.0172))
        parts.append(tube(0.115, 0.123, 0.0028, 0.042, m["steel"], x=side * 0.0145))
    for i in range(7):
        parts.append(box((0, -0.018 - i * 0.0014, -0.012 - i * 0.0092), (0.0322, 0.03, 0.0034), m["polymer"], 0.001, 8, 1))
    return parts, (0, 0.124, 0.042), (-0.004, 0.0, -0.045)


def _bolt(m, y0, y1, z):
    parts = [tube(y0, y1 - 0.02, 0.0038, z, m["metal"], sides=14), lathe([(y1 - 0.024, 0.0045), (y1 - 0.016, 0.0052), (y1, 0.0006)], z, m["steel"], sides=12), tube(y0 - 0.004, y0 + 0.006, 0.0044, z, m["red"], sides=14)]
    for a in (90, 210, 330):
        fin = plate([(y0 + 0.012, 0.003), (y0 + 0.052, 0.003), (y0 + 0.042, 0.013), (y0 + 0.014, 0.014)], 0.0012, m["white"] if a != 90 else m["red"], 0.0003, 1)
        parts.append(move(fin, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(a - 90), 4, "Y")))
    return parts


def crossbow(m):
    body = [(-0.13, 0.02), (-0.132, 0.048), (0.38, 0.048), (0.39, 0.04), (0.384, 0.024), (0.24, 0.01), (0.1, 0.006), (0.03, 0.006), (-0.04, 0.008)]
    stock = [(-0.125, 0.046), (-0.2, 0.05), (-0.33, 0.056), (-0.34, 0.046), (-0.336, -0.058), (-0.32, -0.064), (-0.28, -0.044), (-0.2, 0.004), (-0.125, 0.018)]
    parts = [
        plate(body, 0.038, m["polymer"], 0.007, 3), plate(stock, 0.036, m["polymer"], 0.009, 3), grip(m, m["polymer"], 0.014), trigger(0.02, 0.006, m["metal"], m["polymer"]), box((0, -0.34, -0.004), (0.038, 0.012, 0.118), m["metal"], 0.004, -2),
        box((-0.011, 0.15, 0.051), (0.012, 0.44, 0.008), m["metal"], 0.002), box((0.011, 0.15, 0.051), (0.012, 0.44, 0.008), m["metal"], 0.002), _bolt(m, -0.02, 0.36, 0.059), box((0, -0.07, 0.058), (0.036, 0.07, 0.022), m["metal"], 0.004, 0, 3),
        rail(-0.11, 0.0, 0.0695, m["metal"]), scope(m, -0.13, 0.07, 0.11, 0.0115, 0.0175), box((0, 0.375, 0.036), (0.062, 0.04, 0.034), m["metal"], 0.006, 0, 3),
        # Foot bracket at the front
        plate([(0.39, 0.05), (0.45, 0.05), (0.452, 0.024), (0.444, 0.024), (0.442, 0.042), (0.39, 0.042)], 0.05, m["metal"], 0.002),
    ]
    for side in (-1, 1):
        # Limb in three pieces, wheel and string
        points = [(0.03, 0.375), (0.11, 0.372), (0.19, 0.345), (0.255, 0.298)]
        for i, ((x0, y0), (x1, y1)) in enumerate(zip(points, points[1:])):
            length = math.hypot(x1 - x0, y1 - y0)
            limb = box((length / 2, 0, 0), (length + 0.008, 0.012 - i * 0.002, 0.03 - i * 0.005), m["tan"], 0.002)
            matrix = Matrix.Translation((x0, y0, 0.036)) @ Matrix.Rotation(math.atan2(y1 - y0, x1 - x0), 4, "Z")
            parts.append(move(limb, matrix if side > 0 else Matrix.Rotation(math.pi, 4, "Y") @ Matrix.Translation((0, 0, -0.072)) @ matrix))
        parts.append(peg((side * 0.257, 0.294, 0.036), 0.019, 0.008, m["metal"], axis="Z", sides=32))
        parts.append(peg((side * 0.257, 0.294, 0.036), 0.006, 0.026, m["steel"], axis="Z", sides=20))
        ends = ((side * 0.245, 0.283), (0.0, -0.024))
        length = math.hypot(ends[0][0], ends[0][1] - ends[1][1])
        string = tube(0, length, 0.0018, 0.058, m["white"], sides=8, bevel=0.0002)
        parts.append(move(string, Matrix.Translation((0, ends[1][1], 0)) @ Matrix.Rotation(-math.atan2(ends[0][0], ends[0][1] - ends[1][1]), 4, "Z")))
    return parts, (0, 0.38, 0.059), (0, 0.2, 0.004)


def grenade_launcher(m):
    """Short, with six chambers that turn."""
    frame = [(-0.1, 0.036), (-0.102, 0.06), (-0.085, 0.076), (0.03, 0.082), (0.05, 0.09), (0.21, 0.09), (0.22, 0.082), (0.21, 0.076), (0.056, 0.076), (0.044, 0.03), (0.03, 0.01), (-0.04, 0.012)]
    z = 0.024
    parts = [
        plate(frame, 0.034, m["metal"], 0.006, 3), grip(m, m["polymer"]), trigger(0.014, 0.012, m["metal"], m["metal"], 0.007), lathe([(0.052, 0.052), (0.058, 0.056), (0.186, 0.056), (0.192, 0.052)], z, m["olive"], sides=56), lathe([(0.046, 0.014), (0.2, 0.014)], z, m["steel"]),
        lathe([(0.194, 0.028), (0.21, 0.028), (0.214, 0.0255), (0.4, 0.0255), (0.402, 0.029), (0.42, 0.029)], z + 0.032, m["metal"], hole=0.0205, sides=48, bevel=0.001), box((0, 0.205, z + 0.006), (0.05, 0.018, 0.1), m["metal"], 0.006, 0, 3),
        plate([(0.25, 0.03), (0.33, 0.03), (0.326, 0.012), (0.308, 0.004), (0.304, -0.062), (0.296, -0.074), (0.276, -0.074), (0.27, -0.062), (0.27, 0.004), (0.254, 0.012)], 0.028, m["polymer"], 0.008, 3),
        tube(-0.28, -0.09, 0.013, 0.05, m["metal"]), plate([(-0.27, 0.07), (-0.3, 0.07), (-0.31, 0.06), (-0.306, -0.05), (-0.292, -0.056), (-0.276, -0.03), (-0.22, 0.03), (-0.22, 0.066)], 0.034, m["polymer"], 0.007, 3), box((0, -0.309, 0.004), (0.036, 0.014, 0.12), m["polymer"], 0.005),
        rail(0.05, 0.2, 0.0885, m["metal"]), dot_sight(m, 0.1, 0.096),
    ]
    for i in range(6):
        a = i * math.pi / 3 + math.pi / 2
        x, height = 0.0335 * math.cos(a), z + 0.0335 * math.sin(a)
        if i:
            parts.append(tube(0.188, 0.197, 0.0148, height, m["steel"], x=x, hole=0.012))
            parts.append(lathe([(0.17, 0.0125), (0.192, 0.0125), (0.2, 0.004)], height, m["brass"], x, sides=24))
        groove = lathe([(0.066, 0.009), (0.178, 0.009)], z + 0.0605 * math.sin(a + math.pi / 6), m["metal"], 0.0605 * math.cos(a + math.pi / 6), sides=20, bevel=0.003)
        parts.append(groove)
    return parts, (0, 0.422, z + 0.032), (0, 0.288, -0.03)


def flamethrower(m):
    """Two tanks below, a long lance with a pilot flame."""
    receiver = [(-0.12, 0.018), (-0.122, 0.052), (-0.106, 0.068), (0.13, 0.068), (0.14, 0.058), (0.14, 0.02), (0.04, 0.008), (-0.04, 0.01)]
    parts = [
        plate(receiver, 0.04, m["metal"], 0.007, 3), grip(m, m["polymer"], 0.014), trigger(0.02, 0.008, m["metal"], m["metal"], 0.007),
        lathe([(0.135, 0.017), (0.15, 0.014), (0.47, 0.0125), (0.47, 0.018), (0.482, 0.021), (0.55, 0.024), (0.556, 0.022)], 0.048, m["steel"], hole=0.014, sides=40), lathe([(0.26, 0.0225), (0.4, 0.0225)], 0.048, m["polymer"], sides=40, bevel=0.003),
        # Pilot flame with its own thin tube
        tube(0.16, 0.54, 0.004, 0.018, m["brass"]), lathe([(0.53, 0.0058), (0.566, 0.0075)], 0.018, m["metal"], hole=0.005), box((0, 0.49, 0.03), (0.012, 0.012, 0.024), m["metal"], 0.002),
        box((0, 0.1, -0.012), (0.09, 0.03, 0.012), m["metal"], 0.003), box((0, -0.075, -0.006), (0.09, 0.024, 0.022), m["metal"], 0.003),
        plate([(-0.12, 0.062), (-0.3, 0.056), (-0.31, 0.046), (-0.306, -0.054), (-0.292, -0.06), (-0.272, -0.044), (-0.2, 0.01), (-0.12, 0.024)], 0.034, m["polymer"], 0.008, 3), peg((0.028, 0.06, 0.044), 0.018, 0.016, m["white"], sides=32), peg((0.0365, 0.06, 0.044), 0.0155, 0.002, m["glass"], sides=32),
        peg((-0.028, 0.02, 0.044), 0.012, 0.018, m["red"], sides=6), iron_sights(m, -0.09, 0.44, 0.066), box((0, 0.44, 0.064), (0.02, 0.026, 0.012), m["metal"], 0.002),
        plate([(0.225, 0.03), (0.256, 0.03), (0.25, -0.05), (0.244, -0.062), (0.23, -0.062), (0.224, -0.05)], 0.024, m["polymer"], 0.007, 3), box((0, 0.24, 0.034), (0.046, 0.044, 0.016), m["metal"], 0.004),
    ]
    for side, material in ((-1, m["red"]), (1, m["red"])):
        tank = lathe([(-0.13, 0.008), (-0.124, 0.022), (-0.104, 0.032), (0.12, 0.032), (0.142, 0.022), (0.148, 0.01)], -0.045, material, side * 0.034, sides=40)
        parts += [tank, lathe([(0.146, 0.008), (0.168, 0.008)], -0.045, m["brass"], side * 0.034), lathe([(-0.03, 0.0326), (-0.028, 0.0338), (-0.006, 0.0338), (-0.004, 0.0326)], -0.045, m["metal"], side * 0.034, sides=40)]
    points = [(0.166, -0.045), (0.19, -0.03), (0.196, 0.0), (0.186, 0.03)]
    for (y0, z0), (y1, z1) in zip(points, points[1:]):
        length = math.hypot(y1 - y0, z1 - z0)
        parts.append(move(lathe([(-0.004, 0.0062), (length + 0.004, 0.0062)], 0, m["polymer"], sides=16), Matrix.Translation((0.022, y0, z0)) @ Matrix.Rotation(math.atan2(z1 - z0, y1 - y0), 4, "X")))
    for i in range(3):
        parts.append(lathe([(0.492 + i * 0.018, 0.0212 + i * 0.0008), (0.494 + i * 0.018, 0.0262), (0.5 + i * 0.018, 0.0262), (0.502 + i * 0.018, 0.0212 + i * 0.0008)], 0.048, m["steel"], sides=40))
    return parts, (0, 0.558, 0.048), (0, 0.24, -0.02)


# ---------- Grenades ----------

def fuse(m, z):
    ring_ = ring((0.024, -0.012, z + 0.006), 0.012, 0.0098, 0.0018, m["steel"], 24)
    return [
        upright(lathe([(z - 0.008, 0.013), (z, 0.013), (z + 0.004, 0.0095), (z + 0.017, 0.0095), (z + 0.019, 0.008)], 0, m["metal"], sides=24)),
        plate([(-0.006, z + 0.022), (0.016, z + 0.022), (0.03, z + 0.008), (0.031, z - 0.052), (0.027, z - 0.052), (0.026, z + 0.006), (0.014, z + 0.018), (-0.006, z + 0.018)], 0.011, m["metal"], 0.0012),
        ring_, peg((0.006, -0.001, z + 0.012), 0.0016, 0.03, m["steel"]),
    ]


def grenade_fire(m):
    parts = [upright(lathe([(-0.06, 0.022), (-0.056, 0.0265), (0.026, 0.0265), (0.038, 0.02), (0.044, 0.015)], 0, m["red"], sides=40))] + fuse(m, 0.05)
    parts += [upright(lathe([(-0.034, 0.0269), (-0.022, 0.0269)], 0, m["yellow"], sides=40)), upright(lathe([(-0.004, 0.0269), (0.008, 0.0269)], 0, m["yellow"], sides=40))]
    for z in (-0.054, 0.024):
        parts.append(upright(lathe([(z - 0.003, 0.026), (z - 0.002, 0.028), (z + 0.002, 0.028), (z + 0.003, 0.026)], 0, m["metal"], sides=40)))
    return parts, (0, 0.03, 0), None


def grenade_decoy(m):
    """Small box with a loudspeaker."""
    parts = [box((0, 0, -0.008), (0.044, 0.044, 0.084), m["polymer"], 0.008, 0, 4)] + fuse(m, 0.04)
    for a in range(4):
        turn = Matrix.Rotation(a * math.pi / 2, 4, "Z")
        parts.append(move(peg((0, 0.022, -0.02), 0.0155, 0.003, m["metal"], axis="Y", sides=32), turn))
        for i in range(3):
            parts.append(move(box((0, 0.0238, -0.029 + i * 0.009), (0.024 if i == 1 else 0.018, 0.0016, 0.0032), m["polymer"], 0.0006, 0, 1), turn))
        parts.append(move(box((0, 0.0222, 0.014), (0.026, 0.002, 0.007), m["white"], 0.0006), turn))
    parts.append(peg((-0.012, -0.012, 0.036), 0.0035, 0.008, m["red"], axis="Z"))
    return parts, (0, 0.03, 0), None


def grenade_sticky(m):
    """Flat charge with adhesive pads. It stays where it touches something."""
    parts = [upright(lathe([(-0.018, 0.034), (-0.014, 0.041), (0.012, 0.041), (0.018, 0.036)], 0, m["olive"], sides=48)), upright(lathe([(0.017, 0.022), (0.026, 0.022), (0.029, 0.019)], 0, m["metal"], sides=40)), box((0, 0.004, 0.0295), (0.022, 0.014, 0.003), m["glass"], 0.001), peg((0.008, -0.0105, 0.03), 0.0032, 0.005, m["red"], axis="Z"), peg((-0.008, -0.0105, 0.03), 0.0032, 0.005, m["steel"], axis="Z")]
    for i in range(6):
        a = i * math.pi / 3
        turn = Matrix.Rotation(a, 4, "Z")
        parts.append(move(box((0, 0.04, -0.002), (0.02, 0.008, 0.024), m["polymer"], 0.0025), turn))
        parts.append(move(peg((0, 0.022, -0.019), 0.0085, 0.005, m["yellow"], axis="Z", sides=20), turn))
    parts.append(ring((0, -0.052, 0.0), 0.012, 0.0095, 0.0022, m["steel"], 24))
    return parts, (0, 0.03, 0), None


# ---------- Things that fly ----------

def bolt(m):
    return _bolt(m, -0.19, 0.19, 0), (0, 0.19, 0), None


def shell(m):
    return [lathe([(-0.04, 0.0185), (-0.004, 0.0185), (-0.002, 0.02), (0.014, 0.02), (0.034, 0.0135), (0.042, 0.005)], 0, m["olive"], sides=32), lathe([(-0.043, 0.0195), (-0.036, 0.0195)], 0, m["brass"], sides=32, bevel=0.0008), lathe([(0.0, 0.0204), (0.006, 0.0204)], 0, m["yellow"], sides=32)], (0, 0.04, 0), None


WEAPONS = [shotgun_semi, shotgun_auto, smg_silenced, smg_large, smg_piercing, sniper_lever, sniper_auto_b, mg_heavy,
           crowbar, axe, taser, crossbow, grenade_launcher, flamethrower]
WITHOUT_LEFT_HAND = [crowbar, axe, grenade_fire, grenade_decoy, grenade_sticky]
OBJECTS = [bolt, shell]
