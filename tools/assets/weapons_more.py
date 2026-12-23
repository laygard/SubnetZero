"""The remaining grenades, things that fly, and simple parts for the weapons of the mod "fun". Built by weapons.py."""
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


def dot_sight(m, y, z):
    return [
        ring((0, y, z + 0.022), 0.0185, 0.0155, 0.05, m["metal"]), box((0, y + 0.012, z + 0.0085), (0.004, 0.004, 0.005), m["red"], 0.0008),
        box((0, y, z + 0.0035), (0.024, 0.036, 0.009), m["metal"], 0.0015), peg((0.019, y + 0.004, z + 0.022), 0.007, 0.009, m["metal"]),
    ]


# ---------- Pistols ----------

# ---------- Shotguns ----------

# ---------- Submachine guns ----------

# ---------- Rifles ----------

# ---------- Precision rifles ----------

# ---------- Machine gun ----------

# ---------- Close combat ----------

# ---------- Special weapons ----------

def _bolt(m, y0, y1, z):
    parts = [tube(y0, y1 - 0.02, 0.0038, z, m["metal"], sides=14), lathe([(y1 - 0.024, 0.0045), (y1 - 0.016, 0.0052), (y1, 0.0006)], z, m["steel"], sides=12), tube(y0 - 0.004, y0 + 0.006, 0.0044, z, m["red"], sides=14)]
    for a in (90, 210, 330):
        fin = plate([(y0 + 0.012, 0.003), (y0 + 0.052, 0.003), (y0 + 0.042, 0.013), (y0 + 0.014, 0.014)], 0.0012, m["white"] if a != 90 else m["red"], 0.0003, 1)
        parts.append(move(fin, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(a - 90), 4, "Y")))
    return parts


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


GRENADES = [grenade_fire, grenade_decoy, grenade_sticky]
OBJECTS = [bolt, shell]
