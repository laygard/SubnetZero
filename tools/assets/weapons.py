"""Builds the weapon models of the base game. Own designs without real manufacturers.

Usage: python weapons.py <output folder> [--preview folder] [weapon ...]
The origin is where the right hand holds the grip.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403


def surfaces():
    return {
        "metal": surface("metal", (0.036, 0.037, 0.04), 0.42, 0.75, 0.8, (0.34, 0.34, 0.35), bump=0.00006, bump_scale=900),
        "steel": surface("steel", (0.42, 0.42, 0.43), 0.28, 1.0, 0.4, (0.7, 0.7, 0.7), bump=0.00004, bump_scale=700),
        "polymer": surface("polymer", (0.026, 0.027, 0.028), 0.68, 0.0, 0.5, (0.1, 0.1, 0.1), bump=0.00022, bump_scale=1100),
        "tan": surface("polymer", (0.19, 0.145, 0.088), 0.7, 0.0, 0.5, (0.32, 0.26, 0.18), bump=0.00022, bump_scale=1100),
        "wood": surface("wood", (0.20, 0.082, 0.03), 0.42, 0.0, 0.5, (0.36, 0.2, 0.1), ((0.065, 0.024, 0.009), 60.0, 0.1), bump=0.0002),
        "glass": surface("glass", (0.02, 0.035, 0.05), 0.12, 0.5),
        "olive": surface("body", (0.075, 0.085, 0.045), 0.6, 0.1, 0.8, (0.25, 0.25, 0.22), bump=0.0002, bump_scale=500),
        "grey": surface("body", (0.16, 0.175, 0.165), 0.55, 0.1, 0.8, (0.4, 0.4, 0.4), bump=0.0001, bump_scale=500),
        "white": surface("stripe", (0.55, 0.55, 0.5), 0.5, 0.0),
        "red": surface("mark", (0.6, 0.02, 0.01), 0.4, 0.0),
    }


def optic(m, y, z):
    """Compact sight without magnification."""
    return [
        ring((0, y, z + 0.022), 0.0185, 0.0155, 0.05, m["metal"]),
        # Open tube, so that one can look through it.
        box((0, y + 0.012, z + 0.0085), (0.004, 0.004, 0.005), m["red"], 0.0008),
        box((0, y, z + 0.0035), (0.024, 0.036, 0.009), m["metal"], 0.0015),
        peg((0.019, y + 0.004, z + 0.022), 0.007, 0.009, m["metal"]),
        peg((0, y + 0.004, z + 0.042), 0.006, 0.008, m["metal"], axis="Z"),
        box((0.0145, y, z + 0.004), (0.006, 0.012, 0.012), m["metal"], 0.001),
    ]


def pistol_grip(m, material, top=0.018, lean=0.022, length=0.105):
    """The hand sits at the origin."""
    points = [(0.022, top), (-0.022, top), (-0.026, top - 0.015), (-0.022 - lean * 0.4, top - length * 0.45),
              (-0.024 - lean, top - length), (0.012 - lean, top - length - 0.004), (0.016 - lean * 0.5, top - length * 0.6), (0.017, top - length * 0.35)]
    parts = [plate(points, 0.027, material, 0.007, 3)]
    for i in range(6):
        z = top - 0.034 - i * 0.0105
        parts.append(box((0, -0.004 - (top - z) * lean / length, z), (0.0285, 0.026, 0.0035), material, 0.0012, 12))
    return parts


def pistol_standard(m):
    slide = [(-0.055, 0.032), (-0.055, 0.056), (-0.05, 0.06), (0.118, 0.06), (0.126, 0.052), (0.126, 0.032)]
    frame = [(-0.045, 0.033), (0.118, 0.033), (0.118, 0.02), (0.052, 0.018), (0.028, 0.012), (-0.03, 0.012), (-0.05, 0.024)]
    grip = [(0.026, 0.016), (-0.028, 0.016), (-0.036, 0.0), (-0.034, -0.03), (-0.044, -0.082), (-0.004, -0.088), (0.006, -0.04), (0.018, -0.008)]
    parts = [
        plate(slide, 0.027, m["metal"], 0.0035, 3), plate(frame, 0.025, m["polymer"], 0.003), plate(grip, 0.029, m["polymer"], 0.008, 3),
        lathe([(0.1, 0.0068), (0.131, 0.0068)], 0.047, m["steel"], hole=0.0045, bevel=0.0008),
        tube(0.1, 0.122, 0.005, 0.027, m["metal"]), trigger(0.022, 0.017, m["metal"], m["polymer"]),
        box((0, 0.112, 0.0625), (0.004, 0.008, 0.006), m["metal"], 0.0008), box((0, 0.1085, 0.0635), (0.0022, 0.0015, 0.0025), m["red"], 0.0003),
        box((-0.0065, -0.042, 0.063), (0.0065, 0.009, 0.007), m["metal"], 0.0008), box((0.0065, -0.042, 0.063), (0.0065, 0.009, 0.007), m["metal"], 0.0008),
        box((0.0105, 0.03, 0.053), (0.0075, 0.034, 0.0095), m["steel"], 0.001), box((0.0145, 0.004, 0.026), (0.003, 0.03, 0.005), m["metal"], 0.001),
        box((0, -0.024, -0.0905), (0.03, 0.05, 0.008), m["metal"], 0.002, 5), box((0, -0.052, 0.036), (0.012, 0.012, 0.012), m["metal"], 0.002),
    ]
    for i in range(7):
        for x in (-0.0136, 0.0136):
            parts.append(box((x, -0.047 + i * 0.0045, 0.045), (0.0014, 0.0022, 0.02), m["metal"], 0.0004, 8, 1))
    for i in range(7):
        parts.append(box((0, -0.018 - i * 0.0014, -0.012 - i * 0.0095), (0.0302, 0.03, 0.0032), m["polymer"], 0.001, 8, 1))
    return parts, (0, 0.132, 0.047), (-0.004, 0.0, -0.045)


def pistol_revolver(m):
    frame = [(-0.045, 0.012), (-0.05, 0.045), (-0.036, 0.074), (0.052, 0.074), (0.056, 0.064), (0.056, 0.018), (0.04, 0.008), (-0.02, 0.004)]
    grip = [(-0.012, 0.016), (-0.046, 0.03), (-0.054, 0.018), (-0.042, -0.012), (-0.05, -0.05), (-0.062, -0.082), (-0.028, -0.094), (-0.012, -0.06), (0.006, -0.014)]
    parts = [
        plate(frame, 0.018, m["steel"], 0.0035, 3), plate(grip, 0.031, m["wood"], 0.01, 4),
        lathe([(-0.022, 0.018), (-0.019, 0.0215), (0.034, 0.0215), (0.038, 0.019)], 0.043, m["steel"], sides=48),
        lathe([(0.045, 0.0105), (0.2, 0.0098)], 0.059, m["steel"], hole=0.0058, bevel=0.0012),
        plate([(0.05, 0.02), (0.05, 0.05), (0.2, 0.05), (0.198, 0.036), (0.1, 0.026)], 0.0135, m["steel"], 0.003, 3),
        box((0, 0.125, 0.0715), (0.0075, 0.146, 0.006), m["steel"], 0.001), plate([(0.17, 0.073), (0.194, 0.073), (0.19, 0.083), (0.184, 0.083)], 0.003, m["metal"], 0.0006),
        box((0, 0.1882, 0.079), (0.0032, 0.002, 0.007), m["red"], 0.0004, 20), box((0, -0.028, 0.0765), (0.013, 0.012, 0.006), m["metal"], 0.001),
        plate([(-0.044, 0.05), (-0.034, 0.05), (-0.04, 0.074), (-0.056, 0.086), (-0.062, 0.082), (-0.05, 0.07)], 0.007, m["metal"], 0.0012),
        trigger(0.004, 0.009, m["metal"], m["steel"], 0.007), peg((0, 0.044, 0.026), 0.0045, 0.02, m["steel"]), peg((0.0, -0.03, -0.022), 0.004, 0.034, m["steel"]),
        box((0.0112, -0.03, 0.036), (0.005, 0.014, 0.009), m["metal"], 0.0015),
    ]
    for i in range(6):
        a = math.pi / 6 + i * math.pi / 3
        parts.append(lathe([(0.004, 0.0028), (0.012, 0.0058), (0.0385, 0.0058)], 0.043 + 0.0205 * math.sin(a), m["metal"], 0.0205 * math.cos(a), sides=16))
        b = i * math.pi / 3
        parts.append(tube(-0.0245, -0.0215, 0.0062, 0.043 + 0.0135 * math.sin(b), m["metal"], 0.0135 * math.cos(b), sides=16, bevel=0.0006))
    return parts, (0, 0.202, 0.059), (-0.004, 0.0, -0.045)


def shotgun_pump(m):
    receiver = [(-0.105, 0.014), (-0.1, 0.052), (-0.075, 0.068), (0.105, 0.068), (0.112, 0.06), (0.112, 0.004), (0.02, 0.0), (-0.02, 0.008)]
    stock = [(-0.06, 0.05), (-0.11, 0.052), (-0.2, 0.034), (-0.37, 0.036), (-0.378, 0.02), (-0.372, -0.09), (-0.352, -0.096),
             (-0.2, -0.045), (-0.1, -0.048), (-0.05, -0.066), (-0.028, -0.03), (-0.03, 0.03)]
    fore = [(0.2, 0.036), (0.38, 0.036), (0.388, 0.026), (0.386, -0.004), (0.372, -0.012), (0.21, -0.01), (0.198, 0.0)]
    parts = [
        plate(receiver, 0.036, m["metal"], 0.005, 3), plate(stock, 0.034, m["wood"], 0.009, 3), plate(fore, 0.042, m["wood"], 0.012, 4),
        lathe([(0.1, 0.0135), (0.13, 0.0118), (0.6, 0.0108)], 0.052, m["metal"], hole=0.0088, bevel=0.001),
        lathe([(0.1, 0.0125), (0.545, 0.0125), (0.553, 0.0145), (0.572, 0.0145), (0.578, 0.01)], 0.02, m["metal"]),
        box((0, 0.55, 0.036), (0.012, 0.014, 0.03), m["metal"], 0.002), trigger(0.014, 0.003, m["metal"], m["metal"], 0.007),
        peg((0, 0.588, 0.0655), 0.0025, 0.005, m["steel"], axis="Z"), box((0.0165, 0.03, 0.048), (0.005, 0.07, 0.02), m["steel"], 0.0015),
        box((0, 0.045, 0.0005), (0.02, 0.07, 0.004), m["metal"], 0.001), box((0, -0.379, -0.03), (0.037, 0.014, 0.128), m["polymer"], 0.005, 2, 3),
        box((0, 0.02, 0.0705), (0.008, 0.16, 0.005), m["metal"], 0.0008),
    ]
    for i in range(9):
        parts.append(box((0, 0.222 + i * 0.0175, 0.013), (0.0445, 0.006, 0.034), m["wood"], 0.0025))
    for i in range(5):
        parts.append(tube(-0.035 + i * 0.021, -0.035 + i * 0.021 + 0.0001, 0.001, 0.0, m["metal"], bevel=0.00002, sides=6))
    return parts, (0, 0.601, 0.052), (0, 0.29, 0.0)


def smg_compact(m):
    upper = [(-0.13, 0.034), (-0.13, 0.066), (-0.12, 0.074), (0.15, 0.074), (0.158, 0.066), (0.158, 0.034)]
    lower = [(-0.07, 0.036), (0.13, 0.036), (0.126, 0.02), (0.105, -0.012), (0.066, -0.014), (0.06, 0.008), (-0.028, 0.01), (-0.066, 0.024)]
    hand = [(0.142, 0.07), (0.25, 0.068), (0.256, 0.06), (0.254, 0.03), (0.24, 0.02), (0.142, 0.02)]
    parts = [
        plate(upper, 0.036, m["metal"], 0.006, 3), plate(lower, 0.032, m["polymer"], 0.004), plate(hand, 0.04, m["polymer"], 0.009, 3), pistol_grip(m, m["polymer"]),
        lathe([(0.25, 0.0085), (0.29, 0.0085), (0.29, 0.0125), (0.335, 0.0125)], 0.05, m["metal"], hole=0.0055, bevel=0.001),
        trigger(0.018, 0.012, m["metal"], m["polymer"]), rail(-0.115, 0.14, 0.0735, m["metal"]), optic(m, 0.01, 0.081),
        plate([(0.07, 0.0), (0.103, 0.0), (0.108, -0.09), (0.114, -0.185), (0.08, -0.188), (0.073, -0.09)], 0.022, m["metal"], 0.003),
        box((0, 0.0975, -0.188), (0.0245, 0.04, 0.008), m["polymer"], 0.002, 2), box((0.0175, 0.03, 0.057), (0.004, 0.05, 0.016), m["steel"], 0.001),
        peg((-0.022, 0.08, 0.063), 0.005, 0.018, m["metal"]), peg((0, 0.045, 0.02), 0.004, 0.036, m["metal"]), peg((0, -0.035, 0.026), 0.004, 0.036, m["metal"]),
        # Folding stock made of two rods
        tube(-0.3, -0.12, 0.0045, 0.058, m["metal"], x=0.013), tube(-0.3, -0.12, 0.0045, 0.058, m["metal"], x=-0.013),
        plate([(-0.312, 0.074), (-0.296, 0.074), (-0.292, 0.04), (-0.298, -0.03), (-0.312, -0.032)], 0.034, m["polymer"], 0.004, 3),
        box((0, -0.13, 0.054), (0.038, 0.016, 0.034), m["metal"], 0.003), box((0, 0.13, 0.079), (0.01, 0.012, 0.012), m["metal"], 0.0015),
    ]
    for i in range(5):
        for x in (-0.0206, 0.0206):
            parts.append(box((x, 0.165 + i * 0.0165, 0.045), (0.0015, 0.0085, 0.022), m["metal"], 0.0006, 0, 1))
    return parts, (0, 0.336, 0.05), (0, 0.2, 0.012)


def rifle_allround(m):
    upper = [(-0.105, 0.036), (-0.105, 0.07), (-0.096, 0.078), (0.12, 0.078), (0.126, 0.072), (0.126, 0.036)]
    lower = [(-0.105, 0.038), (0.122, 0.038), (0.12, 0.006), (0.112, -0.022), (0.056, -0.022), (0.052, 0.006), (-0.03, 0.01), (-0.075, 0.018), (-0.1, 0.028)]
    stock = [(-0.15, 0.076), (-0.3, 0.078), (-0.308, 0.07), (-0.306, -0.05), (-0.29, -0.056), (-0.27, -0.03), (-0.2, 0.02), (-0.15, 0.03)]
    magazine = [(0.062, -0.006), (0.108, -0.006), (0.113, -0.07), (0.126, -0.13), (0.142, -0.176), (0.097, -0.19), (0.079, -0.135), (0.067, -0.07)]
    parts = [
        plate(upper, 0.034, m["metal"], 0.005, 3), plate(lower, 0.03, m["metal"], 0.004), pistol_grip(m, m["polymer"]), trigger(0.02, 0.012, m["metal"], m["metal"]),
        plate(stock, 0.034, m["polymer"], 0.007, 3), tube(-0.3, -0.1, 0.0145, 0.056, m["metal"]), box((0, -0.312, 0.012), (0.036, 0.014, 0.132), m["polymer"], 0.004),
        plate(magazine, 0.022, m["metal"], 0.003), box((0, 0.12, -0.187), (0.026, 0.056, 0.01), m["polymer"], 0.003, 17),
        lathe([(0.12, 0.023), (0.36, 0.022)], 0.056, m["polymer"], sides=8, bevel=0.002),
        lathe([(0.36, 0.0095), (0.44, 0.009), (0.44, 0.0125), (0.448, 0.0135), (0.49, 0.0135)], 0.056, m["metal"], hole=0.0055, bevel=0.001),
        box((0, 0.385, 0.06), (0.018, 0.026, 0.034), m["metal"], 0.003), rail(-0.095, 0.355, 0.0775, m["metal"]), optic(m, 0.0, 0.085),
        box((0.0165, 0.03, 0.06), (0.004, 0.06, 0.017), m["steel"], 0.001), box((0.018, -0.014, 0.062), (0.008, 0.02, 0.012), m["metal"], 0.002),
        box((0, -0.106, 0.073), (0.03, 0.02, 0.009), m["metal"], 0.002), peg((0, 0.05, 0.02), 0.004, 0.034, m["steel"]), peg((0, -0.05, 0.028), 0.004, 0.034, m["steel"]),
        peg((-0.0165, -0.012, 0.028), 0.006, 0.006, m["metal"]), box((-0.0195, -0.007, 0.03), (0.003, 0.018, 0.005), m["metal"], 0.001, 20),
        plate([(0.32, 0.09), (0.345, 0.09), (0.34, 0.118), (0.332, 0.118)], 0.011, m["metal"], 0.002),
        plate([(0.238, 0.038), (0.292, 0.038), (0.272, -0.038), (0.248, -0.038)], 0.024, m["polymer"], 0.007, 3),
    ]
    for i in range(3):
        parts.append(box((0, 0.459 + i * 0.011, 0.056), (0.0275, 0.0045, 0.009), m["steel"], 0.0008, 0, 1))
    for i in range(8):
        for side in (-1, 1):
            parts.append(box((side * 0.0208, 0.145 + i * 0.026, 0.056), (0.002, 0.017, 0.0065), m["metal"], 0.0009, 0, 1))
    for i in range(5):
        parts.append(box((0, 0.0885 + i * i * 0.0011 + i * 0.0015, -0.045 - i * 0.026), (0.0234, 0.03, 0.004), m["metal"], 0.0012, 3 + i * 3, 1))
    return parts, (0, 0.491, 0.056), (0, 0.262, 0.0)


def rifle_heavy(m):
    receiver = [(-0.13, 0.02), (-0.13, 0.05), (-0.115, 0.07), (-0.02, 0.078), (0.12, 0.074), (0.14, 0.062), (0.14, 0.01), (0.04, 0.006), (-0.04, 0.01)]
    stock = [(-0.115, 0.058), (-0.18, 0.048), (-0.36, 0.044), (-0.368, 0.03), (-0.36, -0.082), (-0.345, -0.088), (-0.23, -0.036), (-0.14, 0.0), (-0.115, 0.014)]
    magazine = [(0.052, 0.012), (0.108, 0.012), (0.122, -0.05), (0.146, -0.11), (0.172, -0.152), (0.126, -0.176), (0.094, -0.13), (0.068, -0.06)]
    lower_guard = [(0.142, 0.05), (0.34, 0.048), (0.344, 0.03), (0.33, 0.014), (0.2, 0.006), (0.142, 0.012)]
    parts = [
        plate(receiver, 0.036, m["metal"], 0.005, 3), plate(stock, 0.038, m["wood"], 0.011, 4), pistol_grip(m, m["wood"], 0.016, 0.03, 0.1), trigger(0.02, 0.008, m["metal"], m["metal"], 0.007),
        plate(magazine, 0.025, m["metal"], 0.003), plate(lower_guard, 0.044, m["wood"], 0.012, 4),
        plate([(0.15, 0.082), (0.3, 0.08), (0.306, 0.07), (0.3, 0.058), (0.15, 0.058)], 0.034, m["wood"], 0.01, 4),
        lathe([(0.14, 0.0115), (0.34, 0.0105), (0.545, 0.0095), (0.545, 0.0132), (0.6, 0.0148)], 0.047, m["metal"], hole=0.0065, bevel=0.0012),
        tube(0.29, 0.43, 0.0085, 0.075, m["metal"]), box((0, 0.425, 0.062), (0.022, 0.03, 0.044), m["metal"], 0.004),
        plate([(0.5, 0.05), (0.535, 0.05), (0.526, 0.098), (0.514, 0.098)], 0.012, m["metal"], 0.002), peg((0, 0.52, 0.103), 0.0022, 0.014, m["steel"], axis="Z"),
        box((0, 0.11, 0.082), (0.022, 0.05, 0.012), m["metal"], 0.003), box((0, 0.092, 0.092), (0.026, 0.008, 0.012), m["metal"], 0.001),
        box((0.019, -0.005, 0.054), (0.005, 0.11, 0.018), m["steel"], 0.001), peg((0.03, 0.045, 0.054), 0.0055, 0.026, m["steel"]),
        plate([(-0.03, 0.05), (0.03, 0.045), (0.034, 0.036), (-0.028, 0.034)], 0.004, m["metal"], 0.001, x=0.0205),
        box((0, -0.369, -0.02), (0.039, 0.012, 0.13), m["metal"], 0.003, -4), box((0, 0.345, 0.035), (0.036, 0.014, 0.036), m["metal"], 0.004),
    ]
    for i in range(5):
        parts.append(box((0, 0.088 + i * 0.0055 + i * i * 0.0014, -0.03 - i * 0.024), (0.0265, 0.034, 0.0045), m["metal"], 0.0014, 13 + i * 4, 1))
    for i in range(4):
        for a in (0, 90, 180, 270):
            slot = box((0, 0, 0.0118), (0.004, 0.008, 0.005), m["steel"], 0.0008, 0, 1)
            slot.data.transform(Matrix.Translation((0, 0.556 + i * 0.011, 0.047)) @ Matrix.Rotation(math.radians(a + 45), 4, "Y"))
            parts.append(slot)
    return parts, (0, 0.601, 0.047), (0, 0.24, 0.0)


def sniper_heavy(m):
    chassis = [(-0.13, 0.012), (-0.13, 0.04), (0.33, 0.04), (0.342, 0.03), (0.335, 0.008), (0.2, -0.002), (0.13, -0.006), (0.12, -0.018), (0.052, -0.018), (0.046, 0.0), (-0.03, 0.002)]
    stock = [(-0.12, 0.044), (-0.2, 0.052), (-0.23, 0.074), (-0.35, 0.074), (-0.358, 0.066), (-0.358, -0.062), (-0.346, -0.07), (-0.325, -0.06), (-0.25, -0.012), (-0.16, -0.004), (-0.12, 0.008)]
    action = [(-0.12, 0.036), (-0.12, 0.066), (-0.108, 0.074), (0.15, 0.074), (0.16, 0.066), (0.16, 0.036)]
    parts = [
        plate(chassis, 0.04, m["tan"], 0.007, 3), plate(stock, 0.038, m["tan"], 0.008, 3), plate(action, 0.034, m["metal"], 0.008, 3), pistol_grip(m, m["tan"], 0.012), trigger(0.02, 0.002, m["metal"], m["tan"]),
        lathe([(0.155, 0.017), (0.24, 0.0145), (0.72, 0.0115), (0.72, 0.0175), (0.728, 0.019), (0.79, 0.019), (0.798, 0.016)], 0.055, m["metal"], hole=0.007),
        plate([(0.058, 0.0), (0.116, 0.0), (0.118, -0.066), (0.06, -0.066)], 0.027, m["metal"], 0.003), box((0, 0.089, -0.068), (0.03, 0.064, 0.008), m["tan"], 0.002),
        rail(-0.1, 0.15, 0.0735, m["metal"]), box((0, -0.36, 0.002), (0.041, 0.018, 0.142), m["polymer"], 0.005, 0, 3),
        # Scope
        lathe([(-0.16, 0.019), (-0.155, 0.0215), (-0.105, 0.0215), (-0.085, 0.0152), (0.09, 0.0152), (0.14, 0.026), (0.2, 0.026), (0.204, 0.0245)], 0.122, m["metal"], sides=48),
        peg((0, 0.2035, 0.122), 0.0235, 0.002, m["glass"], axis="Y", sides=40), peg((0, -0.16, 0.122), 0.0175, 0.002, m["glass"], axis="Y", sides=40),
        peg((0, 0.005, 0.145), 0.0115, 0.022, m["metal"], axis="Z", sides=32), peg((0.024, 0.005, 0.122), 0.0115, 0.022, m["metal"], sides=32), box((0, 0.005, 0.122), (0.034, 0.03, 0.034), m["metal"], 0.006, 0, 3),
        # Bolt
        tube(-0.17, -0.115, 0.0095, 0.056, m["steel"]), box((0.026, -0.085, 0.05), (0.03, 0.009, 0.009), m["steel"], 0.003), peg((0.05, -0.085, 0.036), 0.0088, 0.03, m["polymer"], axis="Z"),
        box((0.0165, 0.045, 0.058), (0.004, 0.09, 0.016), m["steel"], 0.001),
    ]
    for y in (-0.055, 0.07):
        parts += [ring((0, y, 0.122), 0.0195, 0.0145, 0.018, m["metal"]), box((0, y, 0.094), (0.024, 0.018, 0.026), m["metal"], 0.002)]
    for i in range(4):
        parts.append(box((0, 0.738 + i * 0.0145, 0.055), (0.0395, 0.0065, 0.014), m["steel"], 0.001, 0, 1))
    for side in (-1, 1):
        # Folded bipod
        parts += [tube(0.12, 0.32, 0.006, -0.012, m["metal"], x=side * 0.018), tube(0.1, 0.124, 0.0075, -0.012, m["polymer"], x=side * 0.018)]
        for i in range(5):
            parts.append(box((side * 0.0203, 0.185 + i * 0.028, 0.025), (0.002, 0.018, 0.008), m["metal"], 0.0009, 0, 1))
    parts.append(box((0, 0.318, 0.0), (0.05, 0.02, 0.018), m["metal"], 0.003))
    return parts, (0, 0.8, 0.055), (0, 0.27, -0.005)


def knife(m):
    blade = [(0.055, 0.017), (0.185, 0.014), (0.222, 0.004), (0.236, -0.006), (0.21, -0.012), (0.12, -0.016), (0.072, -0.013), (0.055, -0.013)]
    bm = bmesh.new()
    # Sharp lower edge: the thickness goes to zero towards the bottom.
    ridge = [(y, max(min(z - 0.004, 0.009), -0.002)) for y, z in blade]
    outline = [bm.verts.new((0, y, z)) for y, z in blade]
    sides = [[bm.verts.new((x * (0.35 if 0.2 < y else 1), y, z * 0.55)) for y, z in ridge] for x in (-0.0022, 0.0022)]
    for ring_, flip in ((sides[0], False), (sides[1], True)):
        for i in range(len(blade)):
            j = (i + 1) % len(blade)
            face = (outline[i], outline[j], ring_[j], ring_[i])
            bm.faces.new(face if not flip else tuple(reversed(face)))
        bm.faces.new(ring_ if not flip else list(reversed(ring_)))
    mesh = bpy.data.meshes.new("blade")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    item = bpy.data.objects.new("blade", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(m["steel"])
    grip = [(0.05, 0.013), (0.02, 0.016), (-0.03, 0.013), (-0.062, 0.015), (-0.07, 0.008), (-0.066, -0.013), (-0.05, -0.012), (-0.02, -0.016), (0.01, -0.012), (0.034, -0.017), (0.05, -0.013)]
    parts = [item, plate(grip, 0.024, m["polymer"], 0.008, 4), plate([(0.048, 0.024), (0.056, 0.024), (0.057, -0.024), (0.05, -0.028)], 0.014, m["metal"], 0.002), box((0, -0.072, 0.0), (0.018, 0.01, 0.022), m["metal"], 0.003)]
    for i in range(8):
        parts.append(box((0, 0.03 - i * 0.011, 0), (0.0255, 0.004, 0.026), m["polymer"], 0.0016))
    return parts, (0, 0.236, 0.0), None


def upright(item):
    """Turns a part from the barrel direction to the vertical."""
    item.data.transform(Matrix.Rotation(math.radians(90), 4, "X"))
    return item


def fuse(m, z):
    """Head with lever and ring, the same for all grenades."""
    ring_ = ring((0.024, -0.012, z + 0.006), 0.012, 0.0098, 0.0018, m["steel"], 24)
    return [
        upright(lathe([(z - 0.008, 0.013), (z, 0.013), (z + 0.004, 0.0095), (z + 0.017, 0.0095), (z + 0.019, 0.008)], 0, m["metal"], sides=24)),
        plate([(-0.006, z + 0.022), (0.016, z + 0.022), (0.03, z + 0.008), (0.031, z - 0.052), (0.027, z - 0.052), (0.026, z + 0.006), (0.014, z + 0.018), (-0.006, z + 0.018)], 0.011, m["metal"], 0.0012),
        ring_, peg((0.006, -0.001, z + 0.012), 0.0016, 0.03, m["steel"]),
    ]


def grenade_frag(m):
    body = [(-0.038, 0.012), (-0.034, 0.021), (-0.02, 0.0285), (0.0, 0.031), (0.018, 0.0275), (0.03, 0.018), (0.034, 0.013)]
    parts = [upright(lathe(body, 0, m["olive"], sides=36))] + fuse(m, 0.038)
    for z in (-0.022, -0.008, 0.006, 0.02):
        radius = 0.0312 - abs(z) * abs(z) * 14
        parts.append(upright(lathe([(z - 0.0018, radius - 0.002), (z - 0.0012, radius + 0.0009), (z + 0.0012, radius + 0.0009), (z + 0.0018, radius - 0.002)], 0, m["olive"], sides=36)))
    return parts, (0, 0.03, 0), None


def grenade_flash(m):
    parts = [upright(lathe([(-0.052, 0.0185), (0.036, 0.0185)], 0, m["metal"], sides=36, bevel=0.0015))] + fuse(m, 0.044)
    for z in (-0.05, 0.028):
        parts.append(upright(lathe([(z, 0.0215), (z + 0.012, 0.0215)], 0, m["metal"], sides=6, bevel=0.002)))
    for i in range(6):
        a = i * math.pi / 3
        for z in (-0.022, 0.004):
            hole = peg((0, 0, 0), 0.0062, 0.002, m["polymer"], axis="Y")
            hole.data.transform(Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((0, 0.0182, z)))
            parts.append(hole)
    parts.append(upright(lathe([(0.018, 0.0189), (0.023, 0.0189)], 0, m["white"], sides=36)))
    return parts, (0, 0.03, 0), None


def grenade_smoke(m):
    parts = [upright(lathe([(-0.062, 0.0255), (-0.058, 0.0275), (0.04, 0.0275), (0.044, 0.0255), (0.044, 0.02)], 0, m["grey"], sides=40))] + fuse(m, 0.052)
    parts.append(upright(lathe([(-0.02, 0.0279), (-0.006, 0.0279)], 0, m["white"], sides=40)))
    for z in (-0.057, 0.036):
        parts.append(upright(lathe([(z - 0.002, 0.027), (z - 0.0012, 0.0286), (z + 0.0012, 0.0286), (z + 0.002, 0.027)], 0, m["grey"], sides=40)))
    return parts, (0, 0.03, 0), None


def charge(m):
    """Object of the tactical mode: packs with a control unit. The origin is the middle."""
    parts = [box((0, 0, -0.088), (0.32, 0.3, 0.018), m["metal"], 0.004)]
    for i in range(4):
        parts.append(box(((i - 1.5) * 0.074, 0.02, -0.03), (0.068, 0.22, 0.1), m["tan"], 0.009, segments=3))
    for y in (-0.05, 0.09):
        parts.append(box((0, y, -0.028), (0.306, 0.026, 0.108), m["polymer"], 0.004))
    parts += [
        box((0, 0.02, 0.042), (0.17, 0.13, 0.036), m["polymer"], 0.007, segments=3), box((0, 0.052, 0.0605), (0.12, 0.036, 0.004), m["glass"], 0.001),
        peg((0.062, -0.02, 0.064), 0.008, 0.012, m["red"], axis="Z"), peg((-0.05, -0.02, 0.064), 0.011, 0.01, m["steel"], axis="Z"),
        tube(-0.135, 0.13, 0.0045, 0.03, m["red"], x=0.115), tube(-0.135, 0.13, 0.0045, 0.03, m["metal"], x=-0.115),
        lathe([(-0.02, 0.0025), (0.0, 0.0025)], 0.06, m["metal"], 0.07),
    ]
    for x in range(3):
        for y in range(2):
            parts.append(box((-0.018 + x * 0.02, 0.004 - y * 0.02, 0.0615), (0.013, 0.013, 0.005), m["metal"], 0.0012))
    antenna = peg((0.075, 0.075, 0.1), 0.0025, 0.11, m["metal"], axis="Z", sides=10)
    parts.append(antenna)
    return parts, (0, 0, 0.1), None


BUILDERS = [pistol_standard, pistol_revolver, shotgun_pump, smg_compact, rifle_allround, rifle_heavy, sniper_heavy, knife, grenade_frag, grenade_flash, grenade_smoke, charge]


def main():
    arguments = sys.argv[1:]
    folder = os.path.abspath(arguments.pop(0))
    pictures = None
    if "--preview" in arguments:
        index = arguments.index("--preview")
        pictures = os.path.abspath(arguments[index + 1])
        del arguments[index:index + 2]
    for builder in BUILDERS:
        name = builder.__name__
        if arguments and name not in arguments:
            continue
        reset()
        parts, muzzle, support = builder(surfaces())
        item = join(parts)
        item.name = name
        bake(item, name, 1024 if len(item.data.polygons) > 5000 or name == "charge" else 512)
        anchor("muzzle", muzzle, item)
        if builder not in (knife, grenade_frag, grenade_flash, grenade_smoke, charge):
            anchor("support_hand", support, item)
        # The charge is not a weapon but an object of the tactical mode.
        export(os.path.join(folder, "..", "props", f"{name}.glb") if builder is charge else os.path.join(folder, f"{name}.glb"))
        print(name, triangles(item), "triangles")
        if pictures:
            low = min(v.co.y for v in item.data.vertices)
            high = max(v.co.y for v in item.data.vertices)
            preview(os.path.join(pictures, f"{name}.png"), (0, (low + high) / 2, 0.0), (high - low) * 1.9 + 0.08)


if __name__ == "__main__":
    main()
