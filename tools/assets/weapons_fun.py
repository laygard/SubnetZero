"""Weapons that nobody has to take seriously, for the mod "fun". Built by weapons.py."""
import math

import bmesh
from mathutils import Matrix, Vector

from modeling import *  # noqa: F403
from modeling import _finish
from weapons_more import dot_sight, grip, move, upright


def rubber_chicken(m):
    """Held by the legs. The head swings in front."""
    parts = [
        lathe([(0.06, 0.006), (0.075, 0.024), (0.12, 0.043), (0.17, 0.046), (0.22, 0.034), (0.26, 0.02), (0.33, 0.0145), (0.36, 0.018), (0.385, 0.024), (0.41, 0.022), (0.428, 0.01), (0.431, 0.002)], 0, m["yellow"], sides=40),
        # Beak, open as if it shouted
        lathe([(0.42, 0.012), (0.44, 0.008), (0.465, 0.001)], 0.008, m["orange"], sides=16), lathe([(0.418, 0.01), (0.435, 0.0065), (0.452, 0.001)], -0.008, m["orange"], sides=16),
        plate([(0.36, 0.014), (0.364, 0.034), (0.372, 0.026), (0.38, 0.042), (0.39, 0.03), (0.4, 0.04), (0.41, 0.016)], 0.008, m["red"], 0.003, 3), plate([(0.396, -0.018), (0.412, -0.016), (0.41, -0.04), (0.402, -0.046), (0.395, -0.036)], 0.01, m["red"], 0.004, 3),
        plate([(0.07, 0.014), (0.03, 0.046), (0.044, 0.05), (0.05, 0.062), (0.062, 0.056), (0.1, 0.034)], 0.02, m["yellow"], 0.006, 3),
    ]
    for side in (-1, 1):
        parts += [peg((side * 0.019, 0.398, 0.01), 0.0068, 0.006, m["white"], sides=20, bevel=0.002), peg((side * 0.0222, 0.4, 0.01), 0.003, 0.004, m["metal"], sides=14), plate([(0.1, 0.012), (0.12, 0.026), (0.19, 0.02), (0.23, -0.006), (0.18, -0.014), (0.12, -0.01)], 0.012, m["yellow"], 0.005, 3, x=side * 0.044)]
        leg = lathe([(-0.09, 0.0062), (0.08, 0.0075)], 0, m["orange"], side * 0.012, sides=16, bevel=0.002)
        parts.append(leg)
        for a in (-0.5, 0.0, 0.5):
            toe = lathe([(-0.036, 0.003), (0.0, 0.0052)], 0, m["orange"], 0, sides=12, bevel=0.001)
            parts.append(move(toe, Matrix.Translation((side * 0.012, -0.088, 0)) @ Matrix.Rotation(a, 4, "X") @ Matrix.Rotation(side * 0.25, 4, "Z")))
    return parts, (0, 0.45, 0.0), None


def confetti_cannon(m):
    parts = [
        grip(m, m["blue"]), trigger(0.02, 0.014, m["metal"], m["yellow"], 0.007), lathe([(-0.12, 0.03), (-0.112, 0.036), (0.06, 0.036), (0.07, 0.042), (0.3, 0.054), (0.33, 0.066), (0.338, 0.066), (0.34, 0.062)], 0.054, m["pink"], hole=0.05, sides=56),
        lathe([(-0.15, 0.01), (-0.14, 0.022), (-0.118, 0.024)], 0.054, m["yellow"], sides=40), rail(-0.08, 0.04, 0.089, m["blue"]), dot_sight(m, -0.02, 0.096),
        plate([(0.17, 0.012), (0.21, 0.01), (0.204, -0.056), (0.196, -0.068), (0.18, -0.068), (0.172, -0.056)], 0.028, m["blue"], 0.008, 3), box((0, 0.0, 0.02), (0.03, 0.14, 0.014), m["yellow"], 0.004),
    ]
    for i, color in enumerate(("yellow", "blue", "green", "orange")):
        y = 0.09 + i * 0.055
        radius = 0.042 + (y - 0.07) * 0.0522
        parts.append(lathe([(y, radius + 0.0004), (y + 0.001, radius + 0.0022), (y + 0.017, radius + 0.003), (y + 0.018, radius + 0.0012)], 0.054, m[color], sides=56))
    colors = ("yellow", "blue", "green", "red", "white", "orange")
    for i in range(26):
        # What is about to fly out
        a, r = i * 2.4, 0.011 * math.sqrt(i)
        parts.append(move(box((0, 0, 0), (0.013, 0.002, 0.009), m[colors[i % 6]], 0.0004, i * 37 % 60, 1), Matrix.Translation((r * math.cos(a), 0.312 + (i * 7 % 5) * 0.003, 0.054 + r * math.sin(a))) @ Matrix.Rotation(i * 0.9, 4, "Y")))
    return parts, (0, 0.342, 0.054), (0, 0.19, -0.03)


def paint_gun(m):
    body = [(-0.1, 0.03), (-0.1, 0.06), (-0.088, 0.072), (0.12, 0.072), (0.128, 0.064), (0.128, 0.024), (0.05, 0.012), (-0.04, 0.012)]
    parts = [
        plate(body, 0.034, m["blue"], 0.007, 3), grip(m, m["polymer"], 0.016), trigger(0.018, 0.012, m["metal"], m["polymer"], 0.007), lathe([(0.12, 0.0145), (0.4, 0.0135), (0.404, 0.0125)], 0.048, m["metal"], hole=0.01, sides=40),
        # Hopper full of paint balls
        upright(lathe([(0.095, 0.02), (0.1, 0.036), (0.125, 0.044), (0.15, 0.04), (0.16, 0.026)], 0, m["polymer"], sides=40)), upright(lathe([(0.066, 0.013), (0.1, 0.013)], 0, m["metal"])), upright(lathe([(0.158, 0.027), (0.166, 0.027), (0.169, 0.022)], 0, m["orange"], sides=40)),
        # Air bottle behind the grip
        lathe([(-0.31, 0.014), (-0.304, 0.026), (-0.29, 0.03), (-0.15, 0.03), (-0.13, 0.022), (-0.118, 0.012), (-0.096, 0.012)], 0.03, m["green"], sides=40), lathe([(-0.24, 0.0304), (-0.21, 0.0304)], 0.03, m["white"], sides=40),
        plate([(0.09, 0.02), (0.124, 0.022), (0.118, -0.05), (0.11, -0.062), (0.094, -0.062), (0.088, -0.05)], 0.026, m["polymer"], 0.007, 3), box((0.0, 0.37, 0.066), (0.004, 0.012, 0.008), m["orange"], 0.001),
    ]
    for i in range(6):
        for a in (45, 135, 225, 315):
            hole = move(peg((0, 0, 0.0128), 0.0034, 0.0025, m["polymer"], axis="Z", sides=14), Matrix.Translation((0, 0.25 + i * 0.022, 0.048)) @ Matrix.Rotation(math.radians(a), 4, "Y"))
            parts.append(hole)
    for i, color in enumerate(("pink", "yellow", "green", "orange", "pink")):
        parts.append(move(peg((0, 0, 0), 0.0085, 0.004, m[color], sides=18, bevel=0.0015), Matrix.Translation((0.0185, -0.06 + i * 0.03, 0.046 + (i % 2) * 0.008))))
    return parts, (0, 0.406, 0.048), (0, 0.105, -0.03)


def _potato(m, y, x=0.0, z=0.0, scale=1.0):
    body = lathe([(-0.045, 0.004), (-0.04, 0.017), (-0.022, 0.027), (0.005, 0.03), (0.028, 0.025), (0.043, 0.012), (0.046, 0.003)], 0, m["tan"], sides=32)
    body.data.transform(Matrix.Translation((x, y, z)) @ Matrix.Rotation(0.25, 4, "Z") @ Matrix.Diagonal((scale * 1.08, scale, scale * 0.86, 1)))
    parts = [body]
    for a, along in ((0.4, -0.02), (2.2, 0.015), (3.7, -0.008), (5.2, 0.022), (1.2, 0.03)):
        eye = peg((0, 0, 0), 0.0028 * scale, 0.0015, m["wood"], axis="Z", sides=10)
        parts.append(move(eye, Matrix.Translation((x + 0.0285 * scale * math.sin(a), y + along * scale, z + 0.0238 * scale * math.cos(a))) @ Matrix.Rotation(a, 4, "Y")))
    return parts


def potato_launcher(m):
    """Plumbing pipes, a gas lighter and a potato."""
    parts = [
        lathe([(-0.26, 0.044), (-0.254, 0.05), (-0.226, 0.05), (-0.22, 0.044), (0.06, 0.044), (0.066, 0.05), (0.1, 0.05), (0.14, 0.036), (0.15, 0.036)], 0.05, m["white"], sides=48), lathe([(0.145, 0.0315), (0.52, 0.0315), (0.522, 0.03)], 0.05, m["white"], hole=0.027, sides=48), lathe([(0.49, 0.036), (0.512, 0.036)], 0.05, m["white"], hole=0.03, sides=48, bevel=0.002),
        grip(m, m["wood"], 0.012), trigger(0.02, 0.0, m["metal"], m["metal"], 0.007), box((0, 0.0, 0.008), (0.034, 0.11, 0.012), m["wood"], 0.003), _potato(m, 0.505, 0, 0.05, 0.86),
        peg((0.05, -0.1, 0.05), 0.011, 0.03, m["red"], sides=24), peg((0.067, -0.1, 0.05), 0.0055, 0.01, m["metal"]), tube(-0.1, 0.02, 0.0025, 0.012, m["red"], x=0.034),
        plate([(0.24, 0.03), (0.28, 0.03), (0.272, -0.046), (0.264, -0.058), (0.25, -0.058), (0.242, -0.046)], 0.03, m["wood"], 0.009, 3), dot_sight(m, 0.02, 0.092),
    ]
    for y, radius in ((-0.17, 0.045), (-0.02, 0.045), (0.26, 0.0325), (0.4, 0.0325)):
        # Tape and clamps hold everything together.
        parts.append(lathe([(y, radius - 0.0005), (y + 0.001, radius + 0.0012), (y + 0.027, radius + 0.0012), (y + 0.028, radius - 0.0005)], 0.05, m["grey"] if y < 0.2 else m["steel"], sides=48))
    parts.append(box((0, 0.26 + 0.014, 0.085), (0.016, 0.012, 0.012), m["steel"], 0.002))
    return parts, (0, 0.55, 0.05), (0, 0.26, -0.02)


def potato(m):
    return _potato(m, 0), (0, 0.04, 0), None


def _sweep(points, radius, material, sides=14):
    """A cable along a smooth way through these points."""
    way = [Vector(p) for p in points]
    smooth = []
    for i in range(len(way) - 1):
        a, b, c, d = way[max(i - 1, 0)], way[i], way[i + 1], way[min(i + 2, len(way) - 1)]
        for step in range(6):
            t = step / 6
            smooth.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    smooth.append(way[-1])
    bm = bmesh.new()
    rings, side = [], None
    for i, here in enumerate(smooth):
        along = (smooth[min(i + 1, len(smooth) - 1)] - smooth[max(i - 1, 0)]).normalized()
        side = (side - along * side.dot(along)).normalized() if side else along.orthogonal().normalized()
        other = along.cross(side)
        rings.append([bm.verts.new(here + (side * math.cos(a) + other * math.sin(a)) * radius) for a in (2 * math.pi * k / sides for k in range(sides))])
    for a, b in zip(rings, rings[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            bm.faces.new((a[k], a[j], b[j], b[k]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    return _finish(bm, "cable", material, 0, 0)


def _network_plug(m):
    """Clear plug with eight contacts at the end of a network cable, pointing to +Y."""
    clear = surface("glass", (0.42, 0.5, 0.55), 0.12, 0.0)
    parts = [
        box((0, 0.012, 0), (0.0125, 0.023, 0.009), clear, 0.0008), box((0, 0.008, 0.0068), (0.0062, 0.02, 0.0016), clear, 0.0005, 9),
        lathe([(-0.022, 0.0036), (-0.018, 0.0046), (-0.004, 0.0066), (0.002, 0.0066)], 0, m["blue"], sides=20),
    ]
    for i in range(8):
        parts.append(box((-0.0042 + i * 0.0012, 0.0192, -0.0044), (0.0007, 0.0085, 0.0012), m["brass"], 0.0001, segments=1))
    return parts


def cable_whip(m):
    """A network cable on a handle. The coil sits above the hand and the end with the plug hangs down."""
    cable = surface("stripe", (0.02, 0.17, 0.62), 0.42, 0.0, 0.3, (0.1, 0.3, 0.7), bump=0.00005, bump_scale=900)
    parts = [
        lathe([(-0.085, 0.006), (-0.082, 0.0155), (-0.074, 0.0175), (-0.066, 0.0155), (-0.02, 0.0138), (0.03, 0.0146), (0.062, 0.0165), (0.07, 0.0185), (0.078, 0.0165), (0.082, 0.009)], 0, m["rubber"], sides=40),
        lathe([(0.08, 0.0125), (0.098, 0.0125), (0.104, 0.0085), (0.108, 0.0045)], 0, m["steel"], sides=32, bevel=0.0008), ring((0, -0.094, 0), 0.0125, 0.0095, 0.004, m["steel"], 28),
    ]
    for i in range(9):
        parts.append(lathe([(-0.056 + i * 0.013, 0.0135), (-0.055 + i * 0.013, 0.0158), (-0.05 + i * 0.013, 0.0158), (-0.049 + i * 0.013, 0.0135)], 0, m["rubber"], sides=32))
    # Four turns next to each other, held by a strap, and from there the free end
    way = [(0, 0.1, 0), (0, 0.125, 0.002)]
    turns, steps = 4, 12
    for k in range(turns * steps + 1):
        a = k / steps * 2 * math.pi
        loose = 1 + 0.05 * math.sin(k * 1.7)
        way.append((-0.016 + 0.0105 * k / steps + 0.002 * math.sin(k * 2.3), 0.185 - 0.055 * math.cos(a) * loose, -0.052 + 0.058 * math.sin(a + 0.9) * loose))
    parts.append(_sweep(way, 0.0036, cable))
    # The game lets this end swing and throws it out, see weapon_split.py.
    parts.append(_sweep([(0.002, 0.244, 0.004), (0.006, 0.249, -0.06), (-0.003, 0.246, -0.14), (0.004, 0.248, -0.21), (0.002, 0.247, -0.27)], 0.0036, cable))
    parts.append(box((0.002, 0.185, 0.009), (0.05, 0.013, 0.013), m["polymer"], 0.003))
    for part in _network_plug(m):
        parts.append(move(part, Matrix.Translation((0.002, 0.247, -0.3)) @ Matrix.Rotation(-math.pi / 2, 4, "X") @ Matrix.Scale(1.5, 4)))
    return parts, (0, 0.247, 0), None


def leaf_blower(m):
    """Petrol blower: the engine above the hand, a fan on its left and a long pipe."""
    shell = surface("body", (0.72, 0.2, 0.012), 0.42, 0.0, 0.5, (0.8, 0.45, 0.2), bump=0.00008, bump_scale=1100, rounding=0.0007, touch=0.4)
    body = [(-0.118, 0.034), (-0.124, 0.06), (-0.112, 0.094), (-0.08, 0.11), (0.03, 0.114), (0.072, 0.106), (0.09, 0.09), (0.09, 0.034), (0.06, 0.016), (-0.08, 0.016)]
    parts = [
        plate(body, 0.076, shell, 0.016, 4), grip(m, m["rubber"], 0.022), trigger(0.02, 0.014, m["polymer"], m["polymer"], 0.008),
        # Fan housing with its grille on the left, starter on the right
        peg((-0.046, -0.02, 0.062), 0.05, 0.036, m["polymer"], sides=56, bevel=0.006), peg((-0.066, -0.02, 0.062), 0.014, 0.008, shell, sides=32, bevel=0.002),
        peg((0.045, -0.02, 0.064), 0.038, 0.024, m["polymer"], sides=48, bevel=0.005), box((0.05, 0.026, 0.084), (0.014, 0.03, 0.012), m["red"], 0.004),
        # Fuel tank behind the grip with a cap
        plate([(-0.122, 0.02), (-0.132, -0.03), (-0.118, -0.045), (-0.074, -0.045), (-0.064, -0.03), (-0.064, 0.02)], 0.066, surface("glass", (0.5, 0.5, 0.42), 0.35, 0.0), 0.012, 3),
        peg((0.039, -0.096, -0.01), 0.014, 0.018, m["red"], sides=24, bevel=0.002),
        # Carrying handle
        plate([(-0.06, 0.1), (-0.055, 0.135), (-0.042, 0.146), (0.05, 0.146), (0.066, 0.135), (0.072, 0.1), (0.06, 0.1), (0.054, 0.126), (0.044, 0.133), (-0.034, 0.133), (-0.044, 0.126), (-0.048, 0.1)], 0.02, m["rubber"], 0.006, 3),
        # Pipe in two pieces with a clamp and a flat end
        lathe([(0.07, 0.043), (0.1, 0.043), (0.125, 0.038), (0.3, 0.036), (0.302, 0.04), (0.326, 0.04), (0.328, 0.0345), (0.56, 0.032)], 0.062, m["polymer"], sides=52),
        lathe([(0.085, 0.046), (0.097, 0.046)], 0.062, m["steel"], sides=52, bevel=0.001), lathe([(0.545, 0.0345), (0.56, 0.0345)], 0.062, shell, hole=0.03, sides=52, bevel=0.0015),
        plate([(0.155, 0.032), (0.19, 0.032), (0.184, -0.046), (0.174, -0.058), (0.156, -0.058), (0.15, -0.046)], 0.028, m["rubber"], 0.009, 3),
        peg((0.03, -0.085, 0.108), 0.006, 0.02, m["steel"], axis="Z", sides=24), peg((0.03, -0.085, 0.12), 0.009, 0.01, m["rubber"], axis="Z", sides=24, bevel=0.002),
    ]
    mouth = lathe([(0.56, 0.0325), (0.585, 0.035), (0.66, 0.041), (0.7, 0.043)], 0, m["polymer"], hole=0.036, sides=52)
    parts.append(move(mouth, Matrix.Translation((0, 0, 0.062)) @ Matrix.Diagonal((1.35, 1, 0.68, 1))))
    for i in range(10):
        a = i * math.pi / 5
        parts.append(move(box((0, 0, 0.03), (0.004, 0.004, 0.031), m["metal"], 0.0015), Matrix.Translation((-0.0645, -0.02, 0.062)) @ Matrix.Rotation(a, 4, "X")))
    for radius in (0.024, 0.035, 0.045):
        hoop = ring((0, 0, 0), radius + 0.002, radius - 0.002, 0.005, m["metal"], 48)
        parts.append(move(hoop, Matrix.Translation((-0.0645, -0.02, 0.062)) @ Matrix.Rotation(math.radians(90), 4, "Z")))
    for i in range(6):
        parts.append(box((0.0385, -0.108 + i * 0.008, 0.072), (0.003, 0.004, 0.03), m["dark"], 0.001))
        if i < 4:
            parts.append(box((0, -0.1225 + abs(i - 1) * 0.0012, 0.047 + i * 0.008), (0.044, 0.006, 0.0035), m["metal"], 0.0012))
    return parts, (0, 0.705, 0.062), (0, 0.17, -0.03)


def shrink_ray(m):
    """A ray gun as in old films."""
    shell = surface("body", (0.11, 0.42, 0.4), 0.3, 0.55, 0.5, (0.6, 0.65, 0.62), bump=0.00004, bump_scale=900, rounding=0.0006, touch=0.5)
    glow = surface("glass", (0.85, 0.08, 0.75), 0.15, 0.0)
    parts = [
        grip(m, m["wood"], 0.02), trigger(0.02, 0.014, m["brass"], m["brass"], 0.007),
        lathe([(-0.085, 0.004), (-0.082, 0.014), (-0.07, 0.027), (-0.04, 0.037), (0.0, 0.0395), (0.035, 0.036), (0.06, 0.026), (0.07, 0.02)], 0.055, shell, sides=56),
        lathe([(-0.104, 0.002), (-0.1, 0.008), (-0.09, 0.0095), (-0.08, 0.006)], 0.055, m["brass"], sides=28),
        # Glass tube with what makes people small
        lathe([(0.066, 0.0175), (0.15, 0.0155)], 0.055, glow, sides=40), lathe([(0.145, 0.021), (0.15, 0.0235), (0.158, 0.0235), (0.163, 0.018)], 0.055, m["brass"], sides=44),
        lathe([(0.06, 0.025), (0.064, 0.027), (0.07, 0.027), (0.074, 0.021)], 0.055, m["brass"], sides=44),
        lathe([(0.16, 0.0085), (0.222, 0.0065)], 0.055, m["steel"], sides=28), lathe([(0.222, 0.006), (0.226, 0.0105), (0.233, 0.0125), (0.24, 0.0105), (0.244, 0.004)], 0.055, glow, sides=32),
    ]
    for i, radius in enumerate((0.034, 0.028, 0.022)):
        y = 0.17 + i * 0.017
        parts.append(lathe([(y, 0.006), (y + 0.0012, radius), (y + 0.004, radius), (y + 0.0052, 0.006)], 0.055, m["steel"] if i % 2 else m["brass"], sides=52))
    coil = [(0.0205 * math.cos(k * math.pi / 4), 0.076 + k * 0.0017, 0.055 + 0.0205 * math.sin(k * math.pi / 4)) for k in range(41)]
    parts.append(_sweep(coil, 0.0016, m["brass"], 10))
    for angle in (0, 120, 240):
        fin = plate([(-0.075, 0.022), (-0.1, 0.062), (-0.078, 0.06), (-0.02, 0.036), (-0.02, 0.03)], 0.004, m["red"], 0.0015, 2)
        parts.append(move(fin, Matrix.Translation((0, 0, 0.055)) @ Matrix.Rotation(math.radians(angle), 4, "Y")))
    # Dial on the left and a small antenna
    parts += [
        peg((-0.039, 0.0, 0.058), 0.0165, 0.008, m["brass"], sides=36, bevel=0.0015), peg((-0.0435, 0.0, 0.058), 0.0135, 0.0015, m["white"], sides=32), box((-0.0447, 0.002, 0.062), (0.001, 0.0018, 0.012), m["red"], 0.0002, 30),
        peg((0, 0.03, 0.105), 0.0018, 0.03, m["steel"], axis="Z", sides=12), move(lathe([(-0.006, 0.001), (-0.0045, 0.0042), (0, 0.006), (0.0045, 0.0042), (0.006, 0.001)], 0, m["red"], sides=24), Matrix.Translation((0, 0.03, 0.124))),
    ]
    for i in range(3):
        parts.append(peg((0.0385 - i * 0.0006, -0.022 + i * 0.02, 0.06), 0.005, 0.005, m[("red", "yellow", "green")[i]], sides=18, bevel=0.0012))
    return parts, (0, 0.248, 0.055), (0, -0.02, -0.045)


def _peel(way, turn, widths, outside, inside, tip):
    """One flap of a banana peel. way is its middle line as (distance from the stem, height)."""
    parts = []
    across = 8
    for material, lift, thick in ((outside, 0.0, 0.0022), (inside, 0.0022, 0.0018)):
        bm = bmesh.new()
        layers = []
        for top in (0, 1):
            grid = []
            for i, (out, up) in enumerate(way):
                a, b = Vector(way[max(i - 1, 0)]), Vector(way[min(i + 1, len(way) - 1)])
                along = (b - a).normalized()
                normal = Vector((-along.y, along.x))
                row = []
                for k in range(across + 1):
                    u = k / across * 2 - 1
                    # The edges still remember that they were once around something.
                    away = (lift + top * thick) + 0.3 * widths[i] * u * u
                    row.append(bm.verts.new((widths[i] * u * 0.94, out + normal.x * away, up + normal.y * away)))
                grid.append(row)
            layers.append(grid)
        low, high = layers
        rows = len(way)
        for i in range(rows - 1):
            for k in range(across):
                bm.faces.new((low[i][k], low[i + 1][k], low[i + 1][k + 1], low[i][k + 1]))
                bm.faces.new((high[i][k], high[i][k + 1], high[i + 1][k + 1], high[i + 1][k]))
            bm.faces.new((low[i][0], high[i][0], high[i + 1][0], low[i + 1][0]))
            bm.faces.new((low[i][across], low[i + 1][across], high[i + 1][across], high[i][across]))
        for k in range(across):
            bm.faces.new((low[0][k], low[0][k + 1], high[0][k + 1], high[0][k]))
            bm.faces.new((low[-1][k], high[-1][k], high[-1][k + 1], low[-1][k + 1]))
        parts.append(move(_finish(bm, "peel", material, 0, 0), Matrix.Rotation(turn, 4, "Z")))
    end = Vector(way[-1])
    parts.append(move(box((0, end.x, end.y), (widths[-1] * 1.7, 0.006, 0.006), tip, 0.002), Matrix.Rotation(turn, 4, "Z")))
    return parts


def _peel_surfaces():
    spots = (0.16, 0.07, 0.015)
    return (
        surface("body", (0.72, 0.47, 0.03), 0.5, 0.0, 0.25, spots, (spots, 55.0, 0.5), bump=0.0001, bump_scale=300), surface("cloth", (0.75, 0.64, 0.4), 0.8, 0.0, bump=0.0002, bump_scale=500),
        surface("wood", (0.09, 0.045, 0.014), 0.8, 0.0),
    )


def banana_peel(m):
    """In the hand: held by the stem, the flaps hang down in front."""
    outside, inside, tip = _peel_surfaces()
    parts = [lathe([(-0.045, 0.0085), (-0.04, 0.0095), (-0.01, 0.0075), (0.02, 0.0115), (0.045, 0.019), (0.06, 0.021)], 0, outside, sides=20), lathe([(-0.05, 0.0088), (-0.0445, 0.0094)], 0, tip, sides=20, bevel=0.001)]
    for i, (droop, length) in enumerate(((0.55, 1.0), (0.85, 0.92), (1.0, 1.05), (0.7, 0.95))):
        way = []
        for step in range(13):
            t = step / 12
            # Out of the stem and then over
            a = droop * 1.9 * t
            way.append((0.014 + 0.145 * length * t * math.sin(min(a + 0.25, 1.9)), 0.05 + 0.16 * length * t * math.cos(a) * (1 - 0.35 * t)))
        widths = [0.0145 + 0.013 * math.sin(math.pi * min(step / 12 * 1.15, 1)) - 0.008 * (step / 12) ** 3 for step in range(13)]
        for part in _peel(way, math.pi / 4 + i * math.pi / 2, widths, outside, inside, tip):
            # Built upwards, the weapon points ahead.
            parts.append(move(part, Matrix.Rotation(math.radians(-90), 4, "X")))
    return parts, (0, 0.2, 0), None


def banana_trap(m):
    """On the ground: the flaps lie in all directions and the stem points up. The origin is the middle of its height."""
    outside, inside, tip = _peel_surfaces()
    parts = [
        upright(lathe([(0.03, 0.021), (0.042, 0.0165), (0.062, 0.0095), (0.085, 0.0075), (0.1, 0.0088)], 0, outside, sides=20)), upright(lathe([(0.099, 0.0088), (0.105, 0.0088)], 0, tip, sides=20, bevel=0.001)),
    ]
    for i, length in enumerate((1.0, 0.9, 1.08, 0.95)):
        way = [(0.012, 0.038), (0.022, 0.034), (0.034, 0.024), (0.048, 0.0125), (0.064, 0.005), (0.082, 0.002), (0.1, 0.0015), (0.118, 0.002), (0.136, 0.004), (0.152, 0.009), (0.165, 0.0165)]
        way = [(out * length, up) for out, up in way]
        widths = [0.0145, 0.018, 0.0215, 0.0245, 0.0265, 0.027, 0.026, 0.0235, 0.0195, 0.0145, 0.009]
        # The inner side looks up, so the flap is turned over.
        parts += _peel(way, i * math.pi / 2 + (0.2, -0.15, 0.1, -0.25)[i], widths, outside, inside, tip)
    for part in parts:
        move(part, Matrix.Translation((0, 0, -0.05)))
    return parts, (0, 0, 0.05), None


WEAPONS = [rubber_chicken, confetti_cannon, paint_gun, potato_launcher, cable_whip, leaf_blower, shrink_ray, banana_peel]
WITHOUT_LEFT_HAND = [rubber_chicken, cable_whip, banana_peel]
OBJECTS = [potato, banana_trap]
